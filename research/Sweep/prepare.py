"""Recompute the sign file using Python 3 and PARI/GP. No downloaded code or packages."""
import argparse
import csv
import gzip
import hashlib
import io
import json
import subprocess
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

SOURCE = "74884405de14aa70daea108a6f36454712293d953337edb677126ba5f39cb91d"
PRELUDE = '''default(parisizemax,300000000);
report(n,v,lo,N)={my(E=ellinit(v),G=ellglobalred(E),p=G[4][,1],w=ellrootno(E));if(G[1]!=N||!vecmin(apply(isprime,p)),error("factorization"));print(n,"|",lo,"|",w,"|",if((-1)^lo==w,lo,lo+1),"|",p~)}
'''

def jobs(data):
    with gzip.open(io.BytesIO(data), 'rt', encoding='ascii') as f:
        for i, row in enumerate(csv.DictReader(f, delimiter='\t'), 2):
            abc = json.loads(row['a_invs'])
            if len(abc)!=5 or not all(type(j) is int for j in abc):
                raise ValueError(f'Invalid model on line {i}')
            n, low = int(row['conductor']), int(row['rank_low'])
            yield i, low, n, f"report({i},{json.dumps(abc,separators=(',',':'))},{low},{n})\n"

def decode(rows, output):
    lines = output.splitlines()
    if len(lines) != len(rows):
        raise RuntimeError(f"Expected {len(rows)} results, received {len(lines)}")
    records = []
    for (i, low, n, _), line in zip(rows, lines):
        idx, bound, sign, improved, primes = line.split('|')
        w = int(sign)
        if int(idx)!=i or int(bound)!=low or w not in [-1,1] or int(improved)!=low+int((-1)**low!=w):
            raise ValueError(f'Unexpected PARI result at {i}')
        for p in json.loads(primes):
            if type(p) is not int or p<2 or n%p!=0:
                raise ValueError(f'Unexpected prime at {i}')
            while n%p==0:
                n//=p
        if n!=1:
            raise ValueError(f'Incomplete conductor at {i}')
        records.append((i,low,w))
    return records

def run(rows):
    settings = 'default(nbthreads,1);default(threadsizemax,128000000);default(threadsize,16000000);\n'
    gp = subprocess.run(['gp','-fq'], input=settings+PRELUDE.rstrip()+';\n'+''.join(r[-1] for r in rows),
                        capture_output=True, text=True, check=True)
    if any('Warning:' not in line for line in gp.stderr.splitlines() if line.strip()):
        raise RuntimeError(gp.stderr[-2500:])
    return decode(rows, gp.stdout)

def source(path):
    data = Path(path).read_bytes()
    if hashlib.sha256(data).hexdigest()!=SOURCE:
        raise ValueError('Incorrect archive checksum')
    rows = list(jobs(data))
    if len(rows)!=15003:
        raise ValueError('Wrong number of curves')
    return rows

def hinted(rows, path):
    """Speed up factorization with integer divisors, still checked with isprime by PARI."""
    hints = Path(path).read_text(encoding="ascii").splitlines()
    if len(hints)!=len(rows):
        raise ValueError('Missing factor records')
    batch = []
    for (i,low,n,cmd), hint in zip(rows,hints):
        primes = [int(p) for p in hint.split()]
        if any(p<2 or n%p!=0 for p in primes):
            raise ValueError(f'Bad divisor at {i}')
        large = [p for p in primes if p>100000]
        if large:
            cmd = f"addprimes({large});{cmd.strip()};removeprimes({large});\n"
        batch.append((i,low,n,cmd))
    return batch

def save(records, path):
    results = sorted(records)
    if [r[0] for r in results]!=list(range(2,15005)):
        raise ValueError('Missing or duplicate lines')
    with open(path,'x',encoding='ascii',newline='') as f:
        f.write("line\trank_low\troot_number\n")
        for i,low,w in results:
            f.write(f"{i}\t{low}\t{w}\n")

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive')
    parser.add_argument('new_output')
    parser.add_argument('--factors', help='Optional conductor prime divisors, one row per curve')
    parser.add_argument('--workers', type=int, default=2, choices=range(1,17))
    args = parser.parse_args()
    all_rows = source(args.archive)
    if args.factors:
        all_rows = hinted(all_rows, args.factors)
    with ThreadPoolExecutor(args.workers) as pool:
        shards = pool.map(run, [all_rows[i::args.workers] for i in range(args.workers)])
        save((r for shard in shards for r in shard), args.new_output)
