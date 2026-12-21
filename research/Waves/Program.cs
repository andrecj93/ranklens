using B = System.Numerics.BigInteger;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using RankLens.Waves;

try
{
    if(args.Length==0 || args is ["demo"])
    {
        Audit.Demo();
        return 0;
    }
    if(args is ["audit",var input,var seeds,var directory])
    {
        Audit.Run(input,seeds,directory);
        return 0;
    }
    Console.Error.WriteLine("Use demo or audit appendix.txt witnesses.tsv new-output-directory");
    return 2;
}
catch(Exception e)
{
    Console.Error.WriteLine($"Audit stopped. {e.Message}");
    return 1;
}

static class Audit
{
    // Deliberately naïve control for small wave numbers, never used for acceptance.
    static bool NaiveEquality(Triad t)
    {
        static double F(Vector v) => (double)v.X / (double)v.Norm;
        return F(t.U) + F(t.V) == F(t.K);
    }

    static Triad Canonical(Triad t)
    {
        var p=new[]{t.U,t.V,-1*t.K}.Select(v=>v.X<0 ? -1*v : v).OrderBy(v=>v.X).ToArray();
        if(p[0].Y>0) p=p.Select(v=>new Vector(v.X,-v.Y)).ToArray();
        var result=new Triad(p[0],p[1],p[2]);
        Check(result.Valid && result.Height==t.Height && p[0].Y<0,"Canonical orientation");
        return result;
    }

    const string Pin="d71e048a7f8015aa0a03dffb436f39612cb1944afc3ad94f414d006b8b7c3a3d";
    static void Check(bool success, string message)
    {
        if(!success) throw new InvalidDataException(message);
    }

    public static void Demo()
    {
        Triad old=new(new(99,-335),new(253,739),new(352,404));
        var f=new Fiber(old.K.Direction);
        Check(old.Valid && f.Sign==-1 && old.Z==new Rat(89725,1),"Original triad");
        Check(f.Independent(old.Z,null,out var proof),"First two generators");
        Console.WriteLine($"Direção {f.Direction}. Limite do catálogo = 5000.");
        Console.WriteLine($"Original  {old.U} + {old.V} = {old.K}");
        Console.WriteLine($"Teste exato = {old.Valid}   Igualdade direta com double = {NaiveEquality(old)}");
        Check(!NaiveEquality(old),"Unexpected result from double equality");
        Console.WriteLine($"Dois pontos independentes. Certificado {proof}");
        Console.WriteLine("Sinal −1. Com BSD, o posto é ímpar e pelo menos 3.");
        int n=0;
        foreach(var t in old.ExtendRay())
        {
            if(!f.Independent(old.Z,t.Z,out var cert)) continue;
            Console.WriteLine($"Extensão  {t.U} + {t.V} = {t.K}   H = {t.Height}");
            Console.WriteLine($"Certificado independente de BSD  {cert}");
            if(t.Height==5025) n++;
        }
        Check(n==1,"Expected the witness at H = 5025");
        Check(!(old with {K=new(352,405)}).Valid,"Corrupt triad accepted");
        Check(!f.Independent(old.Z,old.Z,out _),"Duplicate accepted");
        Check(new Fiber(new(8,3)).Sign==-1 && new Fiber(new(8,1)).Sign==1,"Sign controls");
    }

    static Triad Parse(B[] c, int k=0) =>
        new(new(c[k],c[k+1]),new(c[k+2],c[k+3]),new(c[k+4],c[k+5]));

    static List<Triad> Appendix(string file)
    {
        var text=File.ReadAllText(file).Replace('−','-');
        const string xy=@"\{(-?\d+),\s*(-?\d+)\}";
        var rows=Regex.Matches(text,xy+@"\s*"+xy+@"\s*"+xy)
            .Select(m=>m.Groups.Cast<Group>().Skip(1).Select(c=>B.Parse(c.Value)).ToArray()).ToArray();
        var normalized=string.Concat(rows.Select(r=>string.Join(' ',r)+"\n"));
        var digest=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
        Check(rows.Length==472 && digest==Pin,"Unexpected appendix data. Use pdftotext -raw on pages 8–11.");
        var triples=rows.Select(r=>Parse(r)).ToList();
        Check(triples.Distinct().Count()==rows.Length && triples.All(t=>t.Valid && t.Height<=5000 &&
            t.U.X>0 && t.U.X<=t.V.X && t.U.Y<0),"Invalid published resonance");
        return triples;
    }

    public static void Run(string path,string file,string folder)
    {
        var catalog=Appendix(path);
        var all=catalog.SelectMany((t,i)=>t.Orientations().Select(v=>(Id:i+1,T:v)))
            .GroupBy(x=>x.T.K.Direction).OrderBy(g=>g.Key.X).ThenBy(g=>g.Key.Y).ToArray();
        var cases=new Dictionary<Vector,(int Row,Triad Old,Fiber Curve,string Proof)>();
        List<string> signs=["a,b,occurrences,sign,split_primes"];
        int eligible=0,odd=0;
        foreach(var g in all)
        {
            if(g.Key.X%8!=0 || g.Key.Y==0) continue;
            var f=new Fiber(g.Key);
            signs.Add($"{g.Key.X},{g.Key.Y},{g.Count()},{f.Sign},{string.Join(' ',f.Split)}");
            if(g.Count()!=1) continue;
            eligible++;
            if(f.Sign!=-1) continue;
            odd++;
            var (row,t)=g.Single();
            if(!f.Independent(t.Z,null,out var proof)) continue;
            cases.Add(g.Key,(row,t,f,proof));
        }

        // All predictions are fixed before any new triad is read.
        var found=new Dictionary<Vector,(Triad T,string Proof)>();
        foreach(var line in File.ReadLines(file).Skip(1))
        {
            var c=line.Split('\t').Select(v=>B.Parse(v)).ToArray();
            Check(c.Length==8,"Expected eight columns");
            var d=new Vector(c[0],c[1]);
            var t=Parse(c,2);
            Check(t.Valid && t.Height>5000 && t.K.Direction==d && cases.ContainsKey(d),
                $"Bad witness for {d}");
            var w=cases[d];
            Check(w.Curve.Independent(w.Old.Z,t.Z,out var proof),$"Independence failed for {d}");
            Check(found.TryAdd(d,(t,proof)),"Duplicate direction");
        }
        Check(found.Count==cases.Count,"Witness file does not cover the predictions");
        List<string> result=["a,b,source_row,root_number,lower_bound_with_bsd,lower_bound_by_witness,height,z_original,z_extra,certificate_before,certificate_after"];
        foreach(var (d,w) in cases)
        {
            var e=found[d];
            result.Add($"{d.X},{d.Y},{w.Row},{w.Curve.Sign},3,3,{e.T.Height},{w.Old.Z},{e.T.Z},{w.Proof},{e.Proof}");
        }
        List<string> regression=["u_x,u_y,v_x,v_y,k_x,k_y,reject_at_H,accept_at_H"];
        foreach(var t in found.Values.Select(w=>w.T).Where(t=>t.Height<=10000).OrderBy(t=>t.Height))
        {
            var (u,v,k)=Canonical(t);
            regression.Add($"{u.X},{u.Y},{v.X},{v.Y},{k.X},{k.Y},{t.Height-1},{t.Height}");
        }
        int missed=catalog.Count(t=>!NaiveEquality(t));
        Check(regression.Count==5 && missed==105,"Control results changed");
        string[] summary=[
            $"Exact source triads = {catalog.Count}",
            $"Missed by the naive double equality control = {missed}",
            $"Distinct primitive absolute directions = {all.Length}",
            $"Supported directions = {signs.Count-1}",
            $"Observed once = {eligible}",
            $"Observed once with negative sign = {odd}",
            $"Independent P and Q, predicting at least rank 3 under BSD = {cases.Count}",
            $"Third independent points confirmed without BSD = {found.Count}",
            $"Witnesses at H <= 10000 = {found.Values.Count(e=>e.T.Height<=10000)}",
            $"Smallest H among supplied witnesses = {found.Values.Min(e=>e.T.Height)}"
        ];
        Check(!Directory.Exists(folder),"Please choose a new output directory");
        Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder,"directions.csv"),signs);
        File.WriteAllLines(Path.Combine(folder,"regression.csv"),regression);
        File.WriteAllLines(Path.Combine(folder,"evidence.csv"),result);
        File.WriteAllLines(Path.Combine(folder,"summary.txt"),summary);
        foreach(var item in summary) Console.WriteLine(item);
    }
}
