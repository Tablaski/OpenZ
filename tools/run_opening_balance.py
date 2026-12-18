"""One command from a prepared OpenZ checkout. Never changes tracked assets directly."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import datetime
import csv
from opening_balance import report
from atlas_inventory import read_layout

ROOT = Path(__file__).resolve().parents[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--unity',default=os.getenv('UNITY') or shutil.which('Unity'))
    parser.add_argument('--seeds',type=int,default=1)
    parser.add_argument('--start',type=int,default=1)
    parser.add_argument('--seconds',type=int,default=1800)
    parser.add_argument('--level',choices=['Skilled','Zod','Alright','Noob'],default='Skilled')
    parser.add_argument('--map',default='*')
    parser.add_argument('--out',type=Path,default=ROOT/'balance-runs'/datetime.datetime.now().strftime('%Y%m%d-%H%M%S'))
    args=parser.parse_args()
    if not args.unity:
        candidates=sorted(Path(os.environ.get('ProgramFiles',r'C:\Program Files')).glob('Unity/Hub/Editor/6000.3.*/Editor/Unity.exe'))
        if candidates:args.unity=str(candidates[-1])
    if not args.unity:parser.error('Unity 6000.3 not found. Set UNITY or pass --unity.')
    if not (ROOT/'source/ProjectSettings/ProjectVersion.txt').exists():parser.error('Missing prepared Unity project')
    if not (1<=args.seeds<=10000 and 1<=args.seconds<=7200 and 1<=args.start<=100000000):
        parser.error('Invalid seeds, duration or start')
    out=args.out.resolve()
    out.mkdir(parents=True,exist_ok=False)
    results=out/'duels.csv'
    subprocess.run([args.unity,'-batchmode','-nographics','-quit','-projectPath',str(ROOT/'source'),
                    '-executeMethod','OpenZ.Sim.OpeningBalanceBenchmark.Run','-balanceMap',args.map,
                    '-balanceLevel',args.level,'-balanceSeeds',str(args.seeds),'-balanceStart',str(args.start),
                    '-balanceSeconds',str(args.seconds),'-balanceCsv',str(results),'-logFile',str(out/'editor.log')],
                   check=True,cwd=ROOT)
    positions=Path(str(results)+'.layout.csv')
    layouts=read_layout(positions)
    with results.open(encoding='utf-8-sig',newline='') as stream:
        counts={}
        for row in csv.DictReader(stream):
            key=row['map'].removesuffix('_grid')
            counts[key]=counts.get(key,0)+1
    if not counts or counts.keys()!=layouts.keys() or any(n!=4*args.seeds for n in counts.values()):
        raise RuntimeError('Incomplete engine output')
    report([results])
    subprocess.run([sys.executable,str(ROOT/'tools/minimap_balance.py'),'--layout',str(positions),
                    '--output',str(out/'atlas.html')],cwd=ROOT,check=True)
    print(out)


if __name__=='__main__':
    main()
