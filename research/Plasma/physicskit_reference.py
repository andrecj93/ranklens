"""Run PhysicsKit's unmodified spectral solver. Usage in README.md. Python 3.12 and NumPy 2.3.5."""
from pathlib import Path
import math
import base64
import hashlib
import json
import sys
import zipfile
import tempfile
import importlib.util
import platform
from concurrent.futures import ProcessPoolExecutor
import numpy as np

WHEEL_SHA = "397bab8e786d939fe602b05fb7544add3aeaabd5a10c85a6dcc1895ce99d5ee3"
MODULE_SHA = "a51336ff1dc0d244b907dc903cd0f3580732cb69de7342645ff084e2c5c45a68"
# Rotate RankLens (x,y) to PhysicsKit (-y,x). FFT array order is ij.
U, V, K = (4,1), (-2,1), (2,2)
CASES = [(1.,0.01),(1.01,0.01),(2.,0.01),(4.,0.01),(8.,0.01),
         (1.,0.0025),(1.,0.005),(1.,0.02)]
T = 100
def require(cond, reason):
    if not cond:
        raise ValueError(reason)

def module_file(wheel, target):
    require(hashlib.sha256(wheel.read_bytes()).hexdigest()==WHEEL_SHA,"Wrong wheel")
    with zipfile.ZipFile(wheel) as z:
        source=z.read("physicskit/plasma/turbulence.py")
    require(hashlib.sha256(source).hexdigest()==MODULE_SHA,"Wrong module")
    target.write_bytes(source)

def solve(job):
    filename,f,eps,n,dt,chunk=job
    spec=importlib.util.spec_from_file_location('external_hm',filename)
    hm=importlib.util.module_from_spec(spec)
    spec.loader.exec_module(hm)
    length=math.tau*math.sqrt(f)
    theta=np.arange(n)*math.tau/n
    x,y=np.meshgrid(theta,theta,indexing='ij')
    ij=np.fft.fftfreq(n)*n
    D=1+(ij[:,None]**2+ij[None,:]**2)/f
    phi0=2*eps*(.5*np.cos(4*x+y)/np.sqrt(D[U])+np.sqrt(.75)*np.cos(-2*x+y)/np.sqrt(D[V]))
    field=phi0.copy()
    # Check the solver's initial quadratic forcing, including its sign and FFT normalization.
    q=np.fft.ifft2(-np.fft.fft2(field)*D).real
    gx,gy,g2=hm._spectral_grid(n,length)
    initial=-np.fft.fft2(hm.hasegawa_mima_rhs(q,gx,gy,g2))/(n*n*D)
    slope=initial[K]
    drift=1j*eps*.5/(math.sqrt(f)*D[U]**1.5)
    require(abs(initial[U]-drift)<1e-10*abs(drift),'Signed linear drift at U')
    expected=6/f*(D[V]-D[U])/D[K]*(eps**2*math.sqrt(.25*.75/(D[U]*D[V])))
    require(abs(slope-expected)<1e-10*abs(expected),'Initial forcing at K')
    steps=round(chunk/dt)
    require(steps*dt==chunk and T%chunk==0,"Time grid")
    samples=[]
    frames=[]
    for tick in range(0,T+1,chunk):
        if tick:
            field=hm.simulate_hasegawa_mima(field,dt=dt,steps=steps,length=length,nu=0.)['phi']
        require(np.isfinite(field).all(),"Non-finite field")
        modal=D*np.abs(np.fft.fft2(field)/(n*n))**2/eps**2
        total=float(modal.sum()/2)
        enstrophy=float((D*modal).sum()/(2*D[K]))
        e1,e2,e3=[float(modal[v]) for v in (U,V,K)]
        samples.append(dict(t=tick,e1=e1,e2=e2,e3=e3,other=total-e1-e2-e3,
            energyDrift=total-1,enstrophyDrift=enstrophy-1))
        if n==64 and chunk==5:
            frames.append(field.T.copy())
    require(abs(samples[0]['e1']-.25)<1e-12 and abs(samples[0]['e2']-.75)<1e-12
            and samples[0]['e3']<1e-25,"Initial condition")
    result=dict(n=n,dt=dt,f=f,epsilon=eps,initialSlope=float(slope.real),samples=samples)
    images={}
    if frames:
        scale=float(np.max(np.abs(frames)))
        images=dict(n=n,scale=scale,frames=[base64.b64encode(
            np.rint(127*frame/scale+128).astype('uint8').tobytes()).decode('ascii') for frame in frames])
    return result,images

def main():
    if len(sys.argv)!=3:
        raise SystemExit("python3 physicskit_reference.py path/to/physicskit-0.4.1-py3-none-any.whl fresh-directory")
    dst=Path(sys.argv[2])
    if dst.exists():
        raise ValueError("Choose a fresh output directory")
    with tempfile.TemporaryDirectory() as tmp:
        source=Path(tmp)/'turbulence.py'
        module_file(Path(sys.argv[1]),source)
        # Main trajectory. Then independent full-length runs isolating grid and step changes.
        jobs=[(str(source),f,eps,n,dt,chunk) for n,dt,chunk in
            [(64,.125,5),(64,.0625,100),(96,.125,100),(96,.0625,100)] for f,eps in CASES]
        with ProcessPoolExecutor(3) as pool:
            outputs=list(pool.map(solve,jobs))
    count=len(CASES)
    primary=[r for r,_ in outputs[:count]]
    frames=[img for _,img in outputs[:count]]
    checks=[r for r,_ in outputs[count:]]
    maxdiff=0
    for i,r in enumerate(checks):
        v=primary[i%count]
        diff=abs(r["samples"][-1]["e3"]-v["samples"][-1]["e3"])
        maxdiff=max(maxdiff,diff)
        print(r['f'],r['epsilon'],r['n'],r['dt'],r['samples'][-1]['e3'],diff,flush=True)
    dst.mkdir(parents=True)
    data=dict(physicskit="0.4.1",wheelSha256=WHEEL_SHA,moduleSha256=MODULE_SHA,
              python=platform.python_version(),numpy=np.__version__,nu=0,finalTime=T,
              modes=[U,V,K],maxFinalE3Difference=maxdiff,runs=primary,checks=checks)
    (dst/'field.json').write_text(json.dumps(data,indent=2,allow_nan=False)+'\n')
    (dst/'frames.json').write_text(json.dumps(frames,separators=(',',':'),allow_nan=False)+'\n')
    print("Maximum change in E3 at final time:",maxdiff)

if __name__=="__main__":
    main()
