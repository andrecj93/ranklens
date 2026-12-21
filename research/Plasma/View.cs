using System.Numerics;
using System.Text.Json;

namespace RankLens.Plasma;

public static class View
{
    // Check image consistency against the magnitude of the Fourier
    // amplitude at K, allowing half a quantization level of rounding.
    static string[] Validate(JsonElement data, Trial run)
    {
        const int n = 64;
        double scale = data.GetProperty("scale").GetDouble();
        var frames = data.GetProperty("frames").EnumerateArray().ToArray();
        if (data.GetProperty("n").GetInt32() != n || !(scale > 0 && scale < 1) || frames.Length != run.Samples.Length)
            throw new InvalidDataException("Invalid field display dimensions.");
        double units = scale * Math.Sqrt(1 + 8 / run.F) / run.Epsilon;
        var roots = Enumerable.Range(0, n).Select(i => Complex.FromPolarCoordinates(1, -2 * Math.PI * i / n)).ToArray();
        string[] encoded = new string[frames.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            byte[] pixels = frames[i].GetBytesFromBase64();
            if (pixels.Length != n * n) throw new InvalidDataException("Wrong number of pixels.");
            Complex amplitude = 0;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    amplitude += (pixels[x + n * y] - 128) * roots[2 * (x + y) % n];
            double normalized = amplitude.Magnitude * units / (127 * n * n);
            if (Math.Abs(normalized - Math.Sqrt(run.Samples[i].Field)) > units / 254 + 1e-10)
                throw new InvalidDataException("Field image and modal energy disagree.");
            encoded[i] = Convert.ToBase64String(pixels);
        }
        return encoded;
    }

    public static object Export(string folder, string output)
    {
        var report = Audit.Run(folder);
        using var field = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "reference", "frames.json")));
        using var stress = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "reference", "stress-frames.json")));
        if (field.RootElement.GetArrayLength() != report.Runs.Length) throw new InvalidDataException("Missing field data.");
        var frames = report.Runs.Select((run, i) => Validate(field.RootElement[i], run))
            .Append(Validate(stress.RootElement, report.Stress.Trial)).ToArray();
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "template.html"))
            .Replace("/*REPORT*/", JsonSerializer.Serialize(report, options))
            .Replace("/*FRAMES*/", JsonSerializer.Serialize(frames).Replace("\\u002B", "+"));
        using var file = new StreamWriter(new FileStream(output, FileMode.CreateNew, FileAccess.Write));
        file.Write(html);
        return new { output, images = frames.Sum(r => r.Length) };
    }
}
