using B = System.Numerics.BigInteger;
using System.Security.Cryptography;
using System.Text.Json;
using RankLens.Waves;

try
{
    if (args is ["test"])
    {
        Experiment.SelfTest();
        return 0;
    }
    if (args is [var exclusions, var destination])
    {
        Experiment.Run(exclusions,destination);
        return 0;
    }
    Console.Error.WriteLine("Use Search test or Search path/to/directions.csv new-output-directory");
    return 2;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static class Experiment
{
    const int Umax=128, Vmax=16;
    static readonly string Pin="9b6df42f394542bea409c75cfb159a79cc2b974e6920e39a5fb802c6daae9954";
    static void Check(bool condition,string error)
    {
        if(!condition) throw new InvalidDataException(error);
    }

    // Invert the rational map in Kopp (2017), section 3, then clear common denominators.
    static Triad? Project(int x,int y,Rat z,Rat w)
    {
        Rat a=x,b=y,s=x*x+y*y, m=w+b*z;
        if(m.N==0||z.N==0) return null;
        var u=(b*m-s*s)/(a*m);
        var k=(s-s*s/z)/a;
        var v=((1-z/s)*k-2*a)/(2*b);
        if(u==v)return null;
        var delta=(0-z/(2*b)-s*z/m)/(u-v);
        var q=a+delta;
        var r=b-z/(2*b)+v*delta;
        var scale=q.D/B.GreatestCommonDivisor(q.D,r.D)*r.D;
        var output=new Vector(x*scale,y*scale);
        var first=new Vector(q.N*(scale/q.D),r.N*(scale/r.D));
        var t=new Triad(first,output-first,output);
        if(!t.Valid)return null;
        Check(t.Z==z && t.K.Direction==new Vector(x,y),"Incorrect inverse map");
        return t;
    }

    static bool ExactSquare(long n,out long root)
    {
        if(n<0) throw new InvalidDataException("A negative quartic value is impossible");
        root=(long)Math.Sqrt(n);
        while(checked(root*root)>n) root--;
        while(checked((root+1)*(root+1))<=n) root++;
        return checked(root*root)==n;
    }

    static int Gcd(int a,int b)
    {
        while(b>0) (a,b)=(b,a%b);
        return a;
    }
    static int[] Divisors(int s)
    {
        List<int> values=[1];
        foreach(int p in Arithmetic.Factors(s))
        {
            int n=values.Count;
            for(int i=0;i<n;i++)values.Add(p*values[i]);
        }
        return values.Order().ToArray();
    }

    record Hit(Triad Triple,Rat Z,string Certificate);
    record Trial(int Box,int A,int Bp,int Sign,int Tested,int Squares,Hit? Found,string Before);

    // Search is sign-blind. Exhaust the full declared rectangle, including after a hit.
    static Trial Probe(int box,int a,int b,Fiber curve,string before)
    {
        int s=a*a+b*b, c=a*a-2*b*b, tested=0,squares=0;
        Hit? best=null;
        foreach(int d in Divisors(s))
        for(int v=1;v<=Vmax;v++)
        {
            if(Gcd(d,v)!=1) continue;
            long vv=v*v, middle=c*vv, end=checked((long)s*s/d*vv*vv);
            for(int u=1;u<=Umax;u++)
            {
                if(Gcd(u,v)!=1) continue;
                long uu=u*u;
                tested++;
                long h=checked(((long)d*uu+middle)*uu+end);
                if(!ExactSquare(h,out var root))continue;
                squares++;
                var z=new Rat(d*uu,vv);
                if(!curve.Independent(z,null,out var proof))continue;
                foreach(int sign in new[]{1,-1})
                {
                    var w=new Rat((B)sign*d*u*root,vv*v);
                    var triad=Project(a,b,z,w);
                    if(triad is not Triad t)continue;
                    if(best==null||t.Height<best.Triple.Height) best=new(t,z,proof);
                }
            }
        }
        return new(box,a,b,curve.Sign,tested,squares,best,before);
    }

    public static void SelfTest()
    {
        Check(Divisors(450).SequenceEqual(new[]{1,2,3,5,6,10,15,30}),"Squarefree divisors");
        long high=134217729L*134217729;
        Check(ExactSquare(high,out var r)&&r==134217729&&!ExactSquare(high-1,out _)
            && !ExactSquare(high+1,out _),"Square root rounding");
        var f=new Fiber(new Vector(88,101));
        Check(f.Independent(null,null,out _)&&!f.Independent(f.P,null,out _),"Base point");
        Rat z=89725;
        B n=z.N*(z.N*z.N+(88*88-2*101*101)*z.N+(B)17945*17945);
        Check(Arithmetic.Square(n,out var root),"Source point ordinate");
        var t=new[]{1,-1}.Select(i=>Project(88,101,z,new Rat(i*root,1)));
        Check(t.Any(x=>x is Triad a && a.Height==739),"Recover source triad");
        Check(Project(88,101,0,0) is null,"Exceptional point");
        Console.WriteLine("PASS  Projective inverse, dependence, squarefree enumeration and exact square tests");
    }

    static object Stats(IEnumerable<Trial> set)
    {
        var rows=set.ToList();
        return new {
            directions=rows.Count, candidates=rows.Sum(r=>(long)r.Tested),
            exactSquares=rows.Sum(r=>r.Squares),
            confirmedDirections=rows.Count(r=>r.Found!=null),
            heightUpTo10000=rows.Count(r=>r.Found!=null&&r.Found.Triple.Height<=10000)
        };
    }

    public static void Run(string file,string directory)
    {
        Check(!Directory.Exists(directory),"Choose a fresh output directory");
        Check(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)))==Pin,"Unexpected exclusion data");
        // Use only the directions of the published catalogue. Never read old signs or witnesses.
        var excluded=File.ReadLines(file).Skip(1).Select(line=>line.Split(','))
            .Select(c=>(int.Parse(c[0]),int.Parse(c[1]))).ToHashSet();
        List<Trial> trials=[];
        List<object> summaries=[];
        foreach(int low in new[]{1,257})
        {
            int end=low+255, seen=0,removed=0,failed=0;
            List<Trial> rows=[];
            for(int a=low+7;a<=end;a+=8)
            for(int b=low;b<=end;b+=2)
            {
                if(Gcd(a,b)!=1) continue;
                seen++;
                if(excluded.Contains((a,b))) { removed++;continue; }
                var f=new Fiber(new Vector(a,b));
                if(!f.Independent(null,null,out string proof)) { failed++;continue; }
                rows.Add(Probe(low,a,b,f,proof));
            }
            trials.AddRange(rows);
            summaries.Add(new{from=low,to=end,primitive=seen,alreadyInCatalogue=removed,
                baseCertificateInconclusive=failed,
                positiveSign=Stats(rows.Where(r=>r.Sign==1)),negativeSign=Stats(rows.Where(r=>r.Sign==-1))});
        }
        var result=new {uMax=Umax,vMax=Vmax,boxes=summaries,
            positiveSign=Stats(trials.Where(r=>r.Sign==1)),negativeSign=Stats(trials.Where(r=>r.Sign==-1)),
            all=Stats(trials)};
        string json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"summary.json"),json+"\n");
        using var output=File.CreateText(Path.Combine(directory,"trials.csv"));
        output.WriteLine("box_start,a,b,sign,candidates,squares,hit,height,ux,uy,vx,vy,kx,ky,z,base_certificate,hit_certificate");
        foreach(var row in trials)
        {
            var hit=row.Found;
            var t=hit?.Triple;
            output.WriteLine($"{row.Box},{row.A},{row.Bp},{row.Sign},{row.Tested},{row.Squares},{(hit==null?0:1)},{t?.Height},{t?.U.X},{t?.U.Y},{t?.V.X},{t?.V.Y},{t?.K.X},{t?.K.Y},{hit?.Z},{row.Before},{hit?.Certificate}");
        }
        Console.WriteLine(json);
    }
}
