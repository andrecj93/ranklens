using System.Text;
using System.Text.Json;
using System.Security.Cryptography;

if (args is not [var file, var result, var benchmark, var output])
{
    Console.Error.WriteLine("Usage: Explorer signs.tsv report.json regression.csv new-file.html");
    return 2;
}
var bytes = File.ReadAllBytes(file);
var report = JsonDocument.Parse(File.ReadAllBytes(result)).RootElement;
if (report.GetProperty("inputSignsSha256").GetString() != Convert.ToHexStringLower(SHA256.HashData(bytes))
    || !report.GetProperty("complete").GetBoolean())
    throw new InvalidDataException("A matching complete audit is required.");
var data = File.ReadLines(file).Skip(1).Select(line=>line.Split('\t').Select(int.Parse).ToArray()).ToArray();
if (data.Length!=15003 || data.Where((r,i)=>r.Length!=3 || r[0]!=i+2 ||
    r[1]<13 || r[1]>21 || Math.Abs(r[2])!=1).Any())
    throw new InvalidDataException("Invalid signed ranks.");
int changed = data.Count(r=>(r[1]%2==0?1:-1)!=r[2]);
if(changed != report.GetProperty("improvedLowerBoundsUsingBsd").GetInt32() ||
   changed != report.GetProperty("independenceCertifiedLocally").GetInt32())
    throw new InvalidDataException("Expected full local independence verification.");
var samples = File.ReadLines(benchmark).Skip(1).Select(line=>line.Split(',').Select(int.Parse).ToArray()).ToArray();
if (samples.Length!=4 || samples.Any(r=>r.Length!=8 || r[7]!=r.Take(6).Max(x=>Math.Abs(x))))
    throw new InvalidDataException("Expected the four small examples.");
static JsonElement Read(string name) =>
    JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"reports",name+".json")));
var runs=Read("examples").EnumerateArray().Concat(Read("direction-64-97").EnumerateArray()).ToArray();
var cross=Read("crosscheck");
var search=Read("summary");
var grid=Read("catalog-bench");
var radius=Read("radius");
if (runs.Length!=4||runs.Any(r=>r.GetProperty("samples").GetArrayLength()!=41||
    !r.GetProperty("exactAccepted").GetBoolean()||r.GetProperty("maxEnergyDrift").GetDouble()>1e-10)
    || cross.GetProperty("signsSha256").GetString()!=report.GetProperty("inputSignsSha256").GetString()
    || cross.GetProperty("evidence").GetProperty("extendedCertifiedMinimum").GetInt32()!=19
    || search.GetProperty("all").GetProperty("directions").GetInt32()!=6483
    || !grid.GetProperty("samePairs").GetBoolean() || grid.GetProperty("matched").GetInt32()!=472
    || radius.GetProperty("conventionStudy").GetArrayLength()!=10
    || radius.GetProperty("conventionStudy").EnumerateArray().Any(r=>
        r.GetProperty("uniquePairs").GetInt32()!=r.GetProperty("published").GetInt32()))
    throw new InvalidDataException("Expected the reference experiment reports.");
string doc=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"template.html"))
    .Replace("__REPORTS__",JsonSerializer.Serialize(new{runs,cross,search,grid,radius}))
    .Replace("__COUNT__",changed.ToString("N0").Replace(","," "))
    .Replace("__RANKS__", JsonSerializer.Serialize(data.Select(r=>r[1]*r[2])))
    .Replace("__SAMPLES__",JsonSerializer.Serialize(samples));
using var fs = new FileStream(output, FileMode.CreateNew);
fs.Write(Encoding.UTF8.GetBytes(doc));
return 0;
