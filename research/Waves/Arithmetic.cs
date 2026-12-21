using B = System.Numerics.BigInteger;

namespace RankLens.Waves;

readonly record struct Vector(B X, B Y)
{
    public B Norm => X*X + Y*Y;
    public B Max => B.Max(B.Abs(X),B.Abs(Y));
    public B Scale => B.GreatestCommonDivisor(X,Y);
    public Vector Direction => new(B.Abs(X)/Scale, B.Abs(Y)/Scale);
    public static Vector operator *(B d, Vector v) => new(d*v.X,d*v.Y);
    public static Vector operator -(Vector p, Vector q) => new(p.X-q.X,p.Y-q.Y);
    public override string ToString() => $"({X},{Y})";
}

readonly record struct Triad(Vector U, Vector V, Vector K)
{
    public B Height => B.Max(K.Max, B.Max(U.Max,V.Max));
    public bool Valid =>
        K-U==V && U.X*V.X*K.X!=0 && U.X*V.Y!=U.Y*V.X &&
        U.Norm!=V.Norm && U.Norm!=K.Norm && V.Norm!=K.Norm &&
        B.GreatestCommonDivisor(K.Scale,U.Scale)==1 &&
        U.X*V.Norm*K.Norm + V.X*U.Norm*K.Norm == K.X*U.Norm*V.Norm;

    public IEnumerable<Triad> Orientations()
    {
        yield return this;
        yield return new(K,-1*V,U);
        yield return new(K,-1*U,V);
    }

    // Kopp (2017), eq. (3.8) simplified using the exact resonance equation.
    public Rat Z => new(K.Direction.Norm * V.Norm,U.Norm);

    // Keep K and the line through U fixed. The cubic in t for t*U and K-t*U
    // has the known root 1. Solve the remaining quadratic over the rationals.
    public IEnumerable<Triad> ExtendRay()
    {
        B r=U.Norm, s=K.Norm, c=K.X*U.X+K.Y*U.Y;
        B a=K.X*r*r, b=a-2*K.X*r*c, d=b*b-4*a*U.X*s*s;
        if(!Arithmetic.Square(d,out var root)) yield break;
        foreach(B numerator in new[]{-b+root,-b-root}.Distinct())
        {
            Rat t=new(numerator,2*a);
            if(t.N==0 || t.N==t.D) continue;
            var u=t.N*U;
            var k=t.D*K;
            B g=B.GreatestCommonDivisor(u.Scale,k.Scale);
            u=new(u.X/g,u.Y/g);
            k=new(k.X/g,k.Y/g);
            var candidate=new Triad(u,k-u,k);
            if(candidate.Valid) yield return candidate;
        }
    }
}

readonly record struct Rat
{
    public B N { get; }
    public B D { get; }
    public Rat(B n,B d)
    {
        if(d==0) throw new DivideByZeroException();
        B g=B.GreatestCommonDivisor(n,d)*d.Sign;
        N=n/g; D=d/g;
    }
    public override string ToString() => D==1?N.ToString():$"{N}/{D}";
    public static implicit operator Rat(int n)=>new(n,1);
    public static Rat operator +(Rat a,Rat b)=>new(a.N*b.D+b.N*a.D,a.D*b.D);
    public static Rat operator -(Rat a,Rat b)=>new(a.N*b.D-b.N*a.D,a.D*b.D);
    public static Rat operator *(Rat a,Rat b)=>new(a.N*b.N,a.D*b.D);
    public static Rat operator /(Rat a,Rat b)=>new(a.N*b.D,a.D*b.N);
}

static class Arithmetic
{
    public static bool Square(B n,out B root)
    {
        root=0;
        if(n.Sign<0) return false;
        if(n.IsZero) return true;
        root=B.One << checked((int)((n.GetBitLength()+1)/2));
        for(;;)
        {
            var next=(root+n/root)/2;
            if(next>=root) return root*root==n;
            root=next;
        }
    }

    public static int[] Factors(int n)
    {
        if(n<=0) throw new ArgumentOutOfRangeException(nameof(n));
        var factors=new List<int>();
        for(int p=2;p<=n/p;p++)
        {
            if(n%p!=0) continue;
            factors.Add(p);
            while(n%p==0) n/=p;
        }
        if(n>1) factors.Add(n);
        return factors.ToArray();
    }
}

sealed class Fiber
{
    public Vector Direction { get; }
    public Rat P { get; }
    public int[] Split { get; }
    public int Sign => Split.Length%2==0 ? -1 : 1;
    public int D { get; }
    private readonly int A,S;
    private readonly B constant;

    public Fiber(Vector direction)
    {
        var (x,y)=direction;
        if(x<=0 || y<=0 || x%8!=0 || direction.Scale!=1 || direction.Max>5000)
            throw new ArgumentOutOfRangeException(nameof(direction));
        Direction=direction;
        int a=(int)x,b=(int)y;
        A=a*a-2*b*b;
        S=a*a+b*b;
        D=a*a+4*b*b;
        constant=(B)S*S;
        P=new Rat(constant,4*b*b);
        var odd=Arithmetic.Factors(a).Concat(Arithmetic.Factors(S))
            .Concat(Arithmetic.Factors(D)).Where(p=>p>=5).Distinct();
        var split=odd.Where(p=>a%p==0 || p%12==1).ToList();
        if(a%16==0) split.Add(2);
        if(a%3==0 || b%3==0) split.Add(3);
        Split=split.Order().ToArray();
        if(!OnCurve(P)) throw new InvalidDataException("Invalid reference point.");
    }

    // Squareness of W² tested after multiplying by the positive square D^4.
    public bool OnCurve(Rat z)
    {
        B n=z.N,d=z.D;
        return Arithmetic.Square(n*d*(n*n+A*n*d+constant*d*d),out _);
    }

    // Independently certify T,P,Q[,R] in E(Q)/2E(Q) using evaluations at
    // simple nonzero roots modulo good primes. Failure is inconclusive.
    public bool Independent(Rat? q,Rat? extra,out string certificate)
    {
        if(q is null && extra is not null) throw new ArgumentException("Third point without a second.");
        Rat[] points=q is not Rat first ? [new(0,1),P] :
            extra is Rat r ? [new(0,1),P,first,r] : [new(0,1),P,first];
        if(!points.All(OnCurve)) throw new InvalidDataException("Off-curve input.");
        var pivots=new int[points.Length];
        var rows=new List<string>();
        for(int p=5;p<500;p+=2)
        {
            if(Arithmetic.Factors(p)[0]!=p || Direction.X%p==0 || S%p==0 || D%p==0) continue;
            for(int t=1;t<p;t++)
            {
                if((t*t+(long)A*t+constant)%p!=0) continue;
                int bits=0;
                foreach(var z in points)
                {
                    var value=(z.N-t*z.D)*z.D%p;
                    if(value==0){bits=0;break;}
                    bits=2*bits+(B.ModPow((value+p)%p,(p-1)/2,p)==1?0:1);
                }
                int reduced=bits;
                for(int j=points.Length-1;j>=0;j--)
                {
                    if((reduced&(1<<j))==0) continue;
                    if(pivots[j]!=0){reduced^=pivots[j];continue;}
                    pivots[j]=reduced;
                    rows.Add($"{p}:{t}:{Convert.ToString(bits,2).PadLeft(points.Length,'0')}");
                    break;
                }
                if(rows.Count==points.Length)
                {
                    certificate=string.Join(' ',rows);
                    return true;
                }
            }
        }
        certificate="";
        return false;
    }
}
