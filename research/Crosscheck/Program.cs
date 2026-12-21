using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using B = System.Numerics.BigInteger;

if (args is not [_, _, _] and not [_, _, _, "--test"])
{
    Console.Error.WriteLine("Usage: Crosscheck ten_point_lower_bound.tsv.gz database.json signs.tsv [--test]");
    return 2;
}
try
{
    var report = Crosscheck.Run(args[0], args[1], args[2], args.Length == 4);
    Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or FormatException or JsonException
    or InvalidOperationException or KeyNotFoundException or UnauthorizedAccessException or OverflowException)
{
    Console.Error.WriteLine($"No report. {error.Message}");
    return 1;
}

static class Crosscheck
{
    const string WaterlooSha = "74884405de14aa70daea108a6f36454712293d953337edb677126ba5f39cb91d";
    const string SignsSha = "8dba97154a5866f534ddf0ebbf3ba1e84d7e0851879916ea7570c4a8dc1ccbde";
    const string ReferenceSha = "8bf7b755b71376b1c2e14375d77fa15b91898613ac1351cf99c064771f1e08c9";
    const int CaseLine = 441, CaseId = 6378;
    static readonly int[] Watch = [248, 14883, 14913, 14914, 14992];

    static string Digest(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidDataException(error);
    }

    readonly record struct Point(B X, B D, B Y, B E)
    {
        public static Point Parse(string x, string y)
        {
            static (B n,B d) Rational(string s)
            {
                string[] fields=s.Split('/');
                Check(fields.Length is 1 or 2, "Invalid fraction.");
                B d=fields.Length==1 ? B.One : B.Parse(fields[1]);
                Check(d>0, "Invalid denominator.");
                return (B.Parse(fields[0]),d);
            }
            var (u,d) = Rational(x);
            var (v,e) = Rational(y);
            return new(u,d,v,e);
        }

        public static Point FromWaterloo(string s)
        {
            string[] xy=s.Split(',');
            Check(xy.Length==2,"Invalid Waterloo coordinates.");
            return Parse(xy[0],xy[1]);
        }

        public static Point FromIcarm(JsonElement item)
        {
            Check(item.GetArrayLength()==2,"Invalid ICARM coordinates.");
            return Parse(item[0].GetString()!,item[1].GetString()!);
        }
    }

    sealed class Model
    {
        public readonly B[] A;
        public readonly B B2, B4, B6, C4, C6, Delta;
        public Model(IEnumerable<string> coefficients)
        {
            A=coefficients.Select(s=>B.Parse(s)).ToArray();
            Check(A.Length==5,"Invalid model.");
            B2=A[0]*A[0]+4*A[1];
            B4=A[0]*A[2]+2*A[3];
            B6=A[2]*A[2]+4*A[4];
            C4=B2*B2-24*B4;
            C6=-B2*B2*B2+36*B2*B4-216*B6;
            Delta=B.DivRem(C4*C4*C4-C6*C6,1728,out var rem);
            Check(rem==0 && Delta!=0,"Invalid discriminant.");
        }

        public string Key => $"{C4}:{C6}";
        public bool Contains(Point p)
        {
            var (x,d,y,e)=p;
            // x/d, y/e satisfy (2y+a1*x+a3)^2 = F(x) after clearing denominators.
            B v=2*y*d+A[0]*x*e+A[2]*d*e;
            return d*v*v==e*e*(((4*x+B2*d)*x+2*B4*d*d)*x+B6*d*d*d);
        }

        public B F(B x) => ((4*x+B2)*x+2*B4)*x+B6;
    }

    sealed record Row(int prime,int root,string bits);
    sealed record Proof(int noRootPrime,int columnCount,int matrixRank,int[] columns,List<Row> rows);

    static Proof Certify(Model m,Point[] points)
    {
        int n=points.Length;
        Check(n is >=1 and <=62 && points.All(m.Contains),"Invalid points to certify.");
        long[] basis=new long[n];
        List<Row> rows=[];
        int irreducible=0;
        for(int p=3;p<500;p+=2)
        {
            if(m.Delta%p==0 || Enumerable.Range(2,(int)Math.Sqrt(p)-1).Any(d=>p%d==0))continue;
            bool hasRoot=false;
            for(int t=0;t<p;t++)
            {
                if(m.F(t)%p!=0)continue;
                hasRoot=true;
                long bits=0;
                for(int i=0;i<n;i++)
                {
                    var q=points[i];
                    B unit=(q.X-t*q.D)*q.D%p;
                    if(unit==0){bits=0;break;}
                    if(B.ModPow((unit+p)%p,(p-1)/2,p)==p-1)bits|=1L<<i;
                }
                long reduced=bits;
                for(int j=0;j<n;j++)
                {
                    if((reduced&(1L<<j))==0)continue;
                    if(basis[j]!=0){reduced^=basis[j];continue;}
                    basis[j]=reduced;
                    // Store bits in input order, first point at the LEFT.
                    rows.Add(new Row(p,t,new string(Enumerable.Range(0,n)
                        .Select(k=>(bits & (1L<<k))!=0 ? '1' : '0').ToArray())));
                    break;
                }
            }
            if(!hasRoot && irreducible==0)irreducible=p;
            if(irreducible!=0 && rows.Count==n)break;
        }
        Check(irreducible!=0,"Could not rule out rational 2-torsion.");
        var pivots=Enumerable.Range(0,n).Where(i=>basis[i]!=0).Select(i=>i+1).ToArray();
        return new Proof(irreducible,n,rows.Count,pivots,rows);
    }

    static object ProveCase(Model m,Point[] waterloo,Point[] icarm,bool test)
    {
        Check(waterloo.Length==16 && icarm.Length>=19,"Missing historical points.");
        var icarmProof=Certify(m,icarm);
        Check(icarmProof.matrixRank>=19,"Independent ICARM lower bound not reproduced.");
        var joint=Certify(m,[..waterloo,..icarm]);
        Check(joint.columns.Take(16).SequenceEqual(Enumerable.Range(1,16)) && joint.matrixRank>=19,
            "Could not extend the published 16 points.");
        var extra=joint.columns.Skip(16).Take(3).Select(i=>i-16).ToArray();
        Point[] extended=[..waterloo,..extra.Select(i=>icarm[i-1])];
        var extendedProof=Certify(m,extended);
        Check(extendedProof.matrixRank==19,"Extension recheck failed.");
        if(test)
        {
            var bad=extended.ToArray();
            bad[^1]=bad[0];
            Check(Certify(m,bad).matrixRank<19,"Duplicate passed.");
            var q=extended[^1];
            Check(!m.Contains(q with { Y=q.Y+q.E }),"Corrupted point passed.");
            bad[^1]=q with {Y= -q.Y-m.A[2]*q.E}; // a1=0 for this curve.
            bad[0]=q;
            Check(m.A[0]==0 && Certify(m,bad).matrixRank<19,"Inverse pair passed.");
        }
        return new {
            sourceLine=CaseLine, icarmId=CaseId,
            url="https://elliptic-rank.icarm.cloud/curve/6378",
            originalFinder="ercumentyildirim (Layr challenge)", icarmSubmitter="apkorte",
            oldMinimum=waterloo.Length, parityMinimum=17, icarmCertifiedMinimum=icarmProof.matrixRank,
            extraIcarmIndicesOneBased=extra, extendedCertifiedMinimum=extendedProof.matrixRank,
            exactRankKnownByThisCheck=false, usesBsdForCertificates=false,
            bitOrder="first point on the left", icarmProof,extendedProof
        };
    }

    public static object Run(string input,string icarmPath,string signPath,bool test)
    {
        byte[] source=File.ReadAllBytes(input), signBytes=File.ReadAllBytes(signPath), db=File.ReadAllBytes(icarmPath);
        Check(Digest(source)==WaterlooSha && Digest(signBytes)==SignsSha,"Unexpected Waterloo or sign snapshot.");
        string dbHash=Digest(db);
        bool original=dbHash==ReferenceSha;
        using var root=JsonDocument.Parse(db);
        var curves=root.RootElement.GetProperty("curves");
        var index=new Dictionary<string,JsonElement>();
        foreach(var c in curves.EnumerateArray())
        {
            var m=new Model(c.GetProperty("ainvs").EnumerateArray().Select(v=>v.GetString()!));
            Check(c.GetProperty("curve_key").GetString()==m.Key && index.TryAdd(m.Key,c),
                "Duplicate or inconsistent ICARM key.");
        }
        Check(index.Count==root.RootElement.GetProperty("count").GetInt32(),"Incorrect ICARM count.");
        using var reader=new StreamReader(new GZipStream(new MemoryStream(source),CompressionMode.Decompress));
        using var signs=new StreamReader(new MemoryStream(signBytes));
        _=reader.ReadLine(); _=signs.ReadLine();
        int rows=0, matched=0, points=0, selected=0, selectedMatched=0, alreadyCovered=0;
        var seen=new HashSet<string>();
        var exceptions=new List<object>();
        var watch=new List<object>();
        object? evidence=null;
        while(reader.ReadLine() is { } line)
        {
            int number=++rows+1;
            var cols=line.Split('\t');
            int low=int.Parse(cols[0]);
            var sw=signs.ReadLine()!.Split('\t');
            Check(int.Parse(sw[0])==number && sw[1]==cols[0],"Sign mismatch.");
            bool priority=(low%2==0?1:-1)!=int.Parse(sw[2]);
            if(priority)selected++;
            var m=new Model(cols[5][1..^1].Split(','));
            Check(seen.Add(m.Key),"Duplicate Waterloo model.");
            bool found=index.TryGetValue(m.Key,out var hit);
            if(Watch.Contains(number))watch.Add(new { sourceLine=number, matched=found,
                icarmId=found ? hit.GetProperty("id").GetInt32() : (int?)null });
            if(!found)continue;
            matched++;
            int id=hit.GetProperty("id").GetInt32(),minimum=hit.GetProperty("rank_lower_bound").GetInt32();
            var model=new Model(hit.GetProperty("ainvs").EnumerateArray().Select(v=>v.GetString()!));
            Check(m.A.SequenceEqual(model.A) && hit.GetProperty("conductor").GetString()==cols[2],
                $"Model or conductor mismatch on line {number}.");
            var other=hit.GetProperty("points").EnumerateArray().Select(Point.FromIcarm).ToArray();
            var published=cols[6][2..^2].Split("],[").Select(Point.FromWaterloo).ToArray();
            Check(other.Length==minimum && published.Length==low && other.All(m.Contains) && published.All(m.Contains),
                $"Invalid witness on line {number}.");
            points+=other.Length+published.Length;
            if(priority)
            {
                selectedMatched++;
                if(minimum>=low+1)alreadyCovered++;
            }
            if(minimum!=low) exceptions.Add(new { sourceLine=number, icarmId=id, waterloo=low, icarm=minimum });
            if(number==CaseLine)
            {
                Check(id==CaseId && priority,"Historical case mismatch.");
                evidence=ProveCase(m,published,other,test);
            }
        }
        Check(rows==15003 && selected==1178 && evidence!=null && signs.ReadLine()==null,"Incomplete comparison.");
        if(original)Check(index.Count==9129 && matched==145 && exceptions.Count==1 && selectedMatched==1 &&
            alreadyCovered==1,"Unexpected snapshot comparison.");
        if(test)Console.Error.WriteLine("PASS  Duplicate, inverse and corrupted point controls.");
        return new {
            waterlooSha256=WaterlooSha, signsSha256=SignsSha, icarmSha256=dbHash, referenceSnapshot=original,
            icarmUrl="https://elliptic-rank.icarm.cloud/database.json",
            icarmAcknowledgement="ICARM, supported by U.S. National Science Foundation Grant DMS 2425401",
            waterlooRows=rows,icarmRows=index.Count, matched, equalPublishedMinimum=matched-exceptions.Count,
            checkedCoordinatesInMatchedLists=points, paritySelections=selected, paritySelectionsMatched=selectedMatched,
            paritySelectionsAlreadyCovered=alreadyCovered, paritySelectionsNotCoveredHere=selected-alreadyCovered,
            watch, differingMinima=exceptions, evidence
        };
    }
}
