using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace RankLens;

public sealed record ReplayCheck(string Tool, int ExitCode, string Verdict);
public sealed record ReplayReport(string Theorem, string Commit, DateTimeOffset StartedUtc,
    DateTimeOffset FinishedUtc, IReadOnlyList<ReplayCheck> Checks);

/// <summary>Recheck the pinned, self-contained Lean exports for one precise theorem.</summary>
public static class ProofReplay
{
    public const string Theorem = "WeierstrassCurve.Affine.Rat.weakBSD";
    public const string Commit = "25d68c071b4859f800ddbe07a3d51f37830104d2";
    const string Challenge = "BSD-challenge.ndjson";
    const string Solution = "BSD-solution.ndjson";

    // Data: https://math.mit.edu/~drew/openai-bsd/exports/SHA256SUMS
    // Executables: Linux x64 archive from the Lean v4.37.0-rc2 release.
    internal static readonly (string Name, long Bytes, string Sha256)[] Files =
    [
        (Challenge, 277797271, "13da703ca49ddd72d4c15e900abb12a7814aae1aeb587e7a3aa1ab32c53cca3f"),
        (Solution, 9330341358, "f66afb7644f13b6a445796484080d253efd4f4417edd397941f5989379419e7e"),
        ("con-leche", 23108048, "4f427da707e247bb9fc63e67ec92fdde3dd73a172d3945af84bec56485324f06"),
        ("con-ron", 3789840, "ef7244959fe53aa85dfab5ce08ae0d53c3830f24258871620c8c10957287d5de")
    ];

    internal static async Task ValidateFileAsync(string path, long length, string digest, CancellationToken ct)
    {
        if (new FileInfo(path).LinkTarget != null)
            throw new InvalidDataException($"Refusing symbolic link: {path}");
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            1 << 20, FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (stream.Length != length)
            throw new InvalidDataException($"Wrong size: {path}. Expected {length} bytes.");
        var actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct));
        if (actual != digest)
            throw new InvalidDataException($"SHA-256 mismatch: {path} (got {actual}).");
    }

    public static async Task AuditAsync(string directory, TextWriter log, CancellationToken ct = default)
    {
        foreach (var file in Files)
        {
            await ValidateFileAsync(Path.Combine(directory, file.Name), file.Bytes, file.Sha256, ct);
            await log.WriteLineAsync($"SHA-256 OK  {file.Sha256}  {file.Name}");
        }
    }

    internal static ReplayCheck Interpret(string tool, bool control, int exitCode, string output)
    {
        string verdict = $"{tool}: theorem {Theorem} justified by the solution";
        if (control)
        {
            if (exitCode != 2 || !output.Contains("sorryAx") || !output.Contains(Theorem))
                throw new InvalidDataException("Negative control failed. Expected an unfinished proof.");
            return new(tool, exitCode, "Control: sorryAx detected in the challenge alone.");
        }
        if (exitCode != 0 || !output.Split(['\n','\r']).Contains(verdict)
            || !output.Contains("457755 declarations accepted) (--verified)"))
            throw new InvalidDataException($"{tool} did not confirm the pinned theorem (exit {exitCode}).");
        return new(tool, exitCode, verdict);
    }

    // Only the pinned executables run, without a shell. Use a private, trusted directory.
    private static async Task<ReplayCheck> RunAsync(string directory, string tool, bool control,
        TextWriter log, CancellationToken ct)
    {
        var info = new ProcessStartInfo(Path.Combine(directory, tool))
        {
            UseShellExecute = false, WorkingDirectory = directory,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        info.Environment.Clear();
        info.Environment["LC_ALL"] = "C";
        info.Environment["MALLOC_ARENA_MAX"] = "2";
        info.ArgumentList.Add("--verified");
        info.ArgumentList.Add(control ? "--jobs=2" : $"--jobs={Math.Clamp(Environment.ProcessorCount, 1, 5)}");
        if (!control)
        {
            info.ArgumentList.Add("--progress=10%");
            info.ArgumentList.Add("--compare");
        }
        info.ArgumentList.Add(Challenge);
        if (!control) info.ArgumentList.Add(Solution);
        await log.WriteLineAsync($"Running {tool} {string.Join(' ', info.ArgumentList)}");
        using var proc = Process.Start(info) ?? throw new IOException($"Could not start {tool}.");
        var stdout = proc.StandardOutput.ReadToEndAsync();
        var stderr = proc.StandardError.ReadToEndAsync();
        try { await proc.WaitForExitAsync(ct); }
        catch (OperationCanceledException)
        {
            if (!proc.HasExited) proc.Kill(entireProcessTree: true);
            await proc.WaitForExitAsync();
            throw;
        }
        string output = await stdout + "\n" + await stderr;
        await log.WriteLineAsync(output.Trim());
        return Interpret(tool, control, proc.ExitCode, output);
    }

    public static async Task<ReplayReport> VerifyAsync(string directory, TextWriter log,
        CancellationToken ct = default)
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("The pinned checkers need Linux x64. Try WSL2.");
        var started = DateTimeOffset.UtcNow;
        directory = Path.GetFullPath(directory);
        await AuditAsync(directory, log, ct);
        var control = await RunAsync(directory, "con-leche", true, log, ct);
        var first = await RunAsync(directory, "con-leche", false, log, ct);
        var second = await RunAsync(directory, "con-ron", false, log, ct);
        return new(Theorem, Commit, started, DateTimeOffset.UtcNow, [control, first, second]);
    }
}
