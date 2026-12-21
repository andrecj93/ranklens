"""Independent arithmetic and sign checks of the exported trials with Python 3 and PARI/GP."""
import csv
from fractions import Fraction as Q
import math
from pathlib import Path
import subprocess
import sys

def require(test, text):
    if not test:
        raise ValueError(text)

def verify(matrix, a, b, points):
    s, c = a*a+b*b, a*a-2*b*b
    for z in points:
        w2=z*(z*z+c*z+s*s)
        require(math.isqrt(w2.numerator)**2==w2.numerator and
                math.isqrt(w2.denominator)**2==w2.denominator, "Not a rational point")
    rows=[]
    for record in matrix.split():
        p,t,word=record.split(':')
        p,t=int(p),int(t)
        require(5<=p<500 and all(p%k for k in range(2,math.isqrt(p)+1)), "Prime")
        require(3*a*s*(a*a+4*b*b)%p and t%p and (t*t+c*t+s*s)%p==0, "Reduction")
        symbols=[pow((z.numerator-t*z.denominator)*z.denominator,(p-1)//2,p) for z in points]
        require(0 not in symbols and word==''.join('1' if v==p-1 else '0' for v in symbols), "Certificate")
        rows.append(int(word,2))
    # No nonzero binary combination of the columns may vanish.
    for mask in range(1,1<<len(points)):
        require(any(bin(mask&row).count("1")%2 for row in rows), "Dependent columns")

def main(path):
    with open(path,encoding='utf-8') as f:
        rows=list(csv.DictReader(f))
    commands=[]
    outputs=[]
    for r in rows:
        a,b,sign=(int(r[k]) for k in ('a','b','sign'))
        require(0<a<=512 and 0<b<=512 and math.gcd(a,b)==1 and a%8==0,"Direction")
        s=a*a+b*b
        pts=[Q(0),Q(s*s,4*b*b)]
        verify(r['base_certificate'],a,b,pts)
        commands.append(f'print(ellrootno(ellinit([0,{a*a-2*b*b},0,{s*s},0])))')
        if r['hit']=='0':
            continue
        coords=[int(r[k]) for k in ('ux','uy','vx','vy','kx','ky')]
        x,y,m,n,i,j=coords
        require((x+m,y+n)==(i,j) and x*m*i and x*n!=y*m and i*b==j*a and i>0,"Vector relation")
        require(math.gcd(*coords)==1 and max(map(abs,coords))==int(r['height'])>5000,"Normalization")
        norms=[x*x+y*y,m*m+n*n,i*i+j*j]
        require(len(set(norms))==3 and Q(x,norms[0])+Q(m,norms[1])==Q(i,norms[2]),"Frequency")
        z=Q(r['z'])
        require(z==Q(s*norms[1],norms[0]),"Projection")
        verify(r['hit_certificate'],a,b,pts+[z])
        outputs.append((a,b))
    p=subprocess.run(['gp','-fq'],input='\n'.join(commands)+'\n',text=True,capture_output=True,check=True)
    require(not p.stderr and p.stdout.splitlines()==[r['sign'] for r in rows],"Root numbers")
    require(len(rows)==len(set((r['a'],r['b']) for r in rows))==6483 and len(outputs)==1145,"Counts")
    print(f'PASS  {len(rows)} base certificates and signs, {len(outputs)} additional points and resonances')

if __name__=='__main__':
    main(Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).parent/'results/trials.csv')
