"""Generate offline review of neutral openings. Requires numpy, scipy. No engine needed."""
from pathlib import Path
from collections import Counter,defaultdict
import json,base64,argparse
from atlas_pairs import annotate
from atlas_inventory import read_layout
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra
from atlas_catalog import discover,terrain
ranges={'gun':9,'missile_cannon':12,'howitzer':16,'gatling':7}
value=dict(gun=90,missile_cannon=190,howitzer=150,gatling=60,light=100,medium=180,heavy=300,apc=100,crane=90,jeep=60,missile_launcher=300)
names={'gun':'Canon','howitzer':'Obusier','gatling':'Gatling','missile_cannon':'Canon à missiles','medium':'Char moyen','heavy':'Char lourd','light':'Char léger','apc':'Transport','crane':'Grue','missile_launcher':'Lance-missiles','jeep':'Jeep','flag':'Drapeau','robot_factory':'Usine de robots','vehicle_factory':'Usine de véhicules','repair':'Réparation','radar':'Radar','bridge_vert':'Pont','bridge_horz':'Pont','grenades':'Grenades','fort_front':'Fort','fort_back':'Fort'}
def stress(graph,W,origins,items,added,screen=False):
 # One objective per squad. Use a second metric, independent of production points
 # and territory weights. Same route perturbations in both arms of each trial.
 from scipy.optimize import linear_sum_assignment
 rng=np.random.default_rng(20261218)
 objects=items+added
 cols=[o['y']*W+o['x'] for o in objects]
 costs=[dijkstra(graph,indices=np.array(starts))[:,cols] for starts in origins]
 count=32 if screen else 256
 scores=np.zeros((count,2,len(costs)))
 for j in range(count):
  if screen:
   times=[]
   for side,a in enumerate(costs):
    k=(j//2)*29+np.arange(len(a))[:,None]*17+(side^(j%2))*11
    times.append(np.floor(a*(85+(k*13+7)%31)/100)+(k*73+19)%251)
  else:times=[a*rng.uniform(.85,1.15,(len(a),1))+rng.uniform(0,250,(len(a),1)) for a in costs]
  for mode,n in enumerate([len(items),len(objects)]):
   arrivals=np.full((len(costs),n),np.inf)
   for side,t in enumerate(times):
    ii,jj=linear_sum_assignment(np.minimum(t[:,:n],1e8))
    arrivals[side,jj]=t[ii,jj]
   first=arrivals.min(axis=0)
   wins=(arrivals==first) & np.isfinite(first)
   scores[j,mode]=(wins & (wins.sum(axis=0)==1)).sum(axis=1)
 return [round(float(np.ptp(x)),3) for x in scores.mean(axis=0)]

def run(m):
 id=m['id']
 a=json.loads(m['grid'].read_text(encoding='utf-8-sig'))
 img=m['preview'].read_bytes() if m['preview'].exists() else terrain(a)
 teams=[t for t in ['red','blue','green','yellow','purple','teal','white','black','brown','cyan'] if any(o['owner']==t and ':fort_' in o['kind'] for o in a['objects'])]
 N=len(teams)
 assert N>=2 and N==sum(':fort_' in o['kind'] for o in a['objects']),id
 W,H=a['width'],a['height']
 tiles=np.array(a['classes']).reshape(H,W)
 walk=tiles<3; free=tiles<2
 z=np.full((H,W),-1)
 for i,b in enumerate(a['zones']):
  x,y=b['x'],b['y'];z[y:y+b['h'],x:x+b['w']]=i
 forts={}; robots=defaultdict(list);items=[];targets=[];zones=Counter()
 for o in a['objects']:
  k=o['kind'].split(':')[-1];x,y=o['x'],o['y'];team=o['owner'];cat=o['ot']
  if not(0<=x<W and 0<=y<H):continue
  links=o['extra_links'] if 0<=o['extra_links']<100 else 0
  w,h={'vehicle_factory':(4,5),'robot_factory':(4,5),'repair':(5,4),'radar':(4,3),'bridge_vert':(4,5+links),'bridge_horz':(5+links,4),'fort_front':(10,12),'fort_back':(10,11)}.get(k,(2,2) if cat in (3,4) else (1,1))
  free[y:y+h,x:x+w]=False
  if k.startswith('fort_'):
   forts[team]=(x+5,y+2)
   walk[y:y+9,x:x+10]=False
   if k=='fort_front':walk[y+6:y+10,x+4:x+6]=True
   else:walk[y:y+3,x+4:x+6]=True
  elif k in ('vehicle_factory','robot_factory','repair','radar','hut') or k.startswith('map_object'):walk[y:y+h,x:x+w]=False
  elif k=='rock':walk[y+2:y+3,x]=False
  elif k.startswith('bridge_'):
   walk[y:y+h,x:x+w]=False
   if o['health_percent']>0:
    if k=='bridge_vert':walk[y:y+h,x+1:x+3]=True
    else:walk[y+1:y+3,x:x+w]=True
  if cat==5 and team in teams:robots[team].append((x,y))
  if o['health_percent']<=0:continue
  if cat in (3,4) and team=='neutral':items.append(dict(k=k,x=x+1,y=y+1,hp=o['health_percent']))
  if k in names and (k not in value or team=='neutral' or k in ranges):
   level=max(0,min(5,o['blevel']))
   v={'vehicle_factory':12+4*level,'robot_factory':8+3*level,'radar':6,'repair':8,'bridge_vert':7,'bridge_horz':7,'grenades':2}.get(k,3+value[k]//25 if k in value else 0)
   if z[y,x]>=0:zones[z[y,x]]+=v
   targets.append((k,x+w/2,y+h/2,v,z[y,x]))
 # Directional terrain cost; robots cannot cut a blocked corner.
 # Gates and intact bridges can reopen otherwise impassable terrain.
 tiles[walk & (tiles>=3)]=0
 Y,X=np.nonzero(walk);rows=[];cols=[];weights=[]
 for dx in [-1,0,1]:
  for dy in [-1,0,1]:
   if dx==dy==0:continue
   keep=(X+dx>=0)&(X+dx<W)&(Y+dy>=0)&(Y+dy<H)
   x,y=X[keep],Y[keep];ok=walk[y+dy,x+dx]&walk[y,x+dx]&walk[y+dy,x]
   x,y=x[ok],y[ok];rows.extend(y*W+x);cols.extend((y+dy)*W+x+dx)
   weights.extend(np.array([141,64,202] if dx*dy else [100,45,142])[tiles[y+dy,x+dx]])
 graph=coo_matrix((weights,(rows,cols)),shape=(W*H,W*H)).tocsr()
 D=[];pred=[];origins=[]
 for t in teams:
  starts=[y*W+x for x,y in robots[t] if walk[y,x]]
  if not starts:
   x,y=forts[t];idx=np.argmin((X-x)**2+(Y-y)**2);starts=[Y[idx]*W+X[idx]]
  origins.append(starts)
  dist,pr,_=dijkstra(graph,indices=starts,min_only=True,return_predecessors=True)
  D.append(dist.reshape(H,W));pred.append(pr)
 def get(k,x,y):
  times=[int(d[y,x]) if np.isfinite(d[y,x]) else None for d in D]
  side=-1;lead=0;best=0
  if sum(t is not None for t in times)>=2:
   best,next_time=sorted(t for t in times if t is not None)[:2];lead=next_time-best
   if lead>max(300,best//8):side=times.index(best)
  prof=[zones[z[y-1,x-1]]//3]+[0]*9;covered=[]
  for t,u,v,q,zone in targets:
   if (u==x and v==y) or (x-u)**2+(y-v)**2>ranges.get(k,4)**2:continue
   channel={'flag':1,'fort_front':2,'fort_back':2,'vehicle_factory':3,'robot_factory':4,'repair':5,'radar':6,'bridge_vert':7,'bridge_horz':7}.get(t,8 if t in ranges else 9)
   prof[channel]+=10+zones[zone] if channel==1 else 20 if channel==2 else q
   covered.append([names[t],round(u,1),round(v,1),int(zone)+1])
  return dict(k=k,x=x,y=y,t=times,s=side,l=lead,b=best,p=prof,v=int((value[k]+sum(prof)*3)*2000/(2000+best)),c=covered)
 counts=Counter((i['k'],i['hp']) for i in items)
 paths=[]
 def route(x,y,s):
  if not np.isfinite(D[s][y,x]):return []
  n=y*W+x;r=[]
  while n>=0:r.append([int(n%W)+.5,int(n//W)+.5]);n=pred[s][n]
  return r
 for i in items:
  i.update(get(i['k'],i['x'],i['y']));i['odd']=counts[i['k'],i['hp']]%2;i['only']=counts[i['k'],i['hp']]==1
  i['path']=[route(i['x'],i['y'],j) for j in range(N)]
 initial=[sum(i['v'] for i in items if i['s']==s) for s in range(N)]
 totals=initial[:];added=[];veto=[];baseline=0
 valid=free&walk
 good=np.zeros_like(valid);good[1:,1:]=valid[1:,1:]&valid[:-1,1:]&valid[1:,:-1]&valid[:-1,:-1]
 yy,xx=np.nonzero(good&np.logical_and.reduce([np.isfinite(d) for d in D]))
 for k,hp in sorted(counts,key=lambda t:-value[t[0]]):
  if hp!=100:continue
  group=[[i for i in items if i['k']==k and i['hp']==hp and i['s']==j] for j in range(N)]
  richer=max(range(N),key=lambda j:(len(group[j]),totals[j]))
  for s in sorted(range(N),key=lambda j:totals[j]):
   if len(group[richer])<=len(group[s]):continue
   left=group[s][:]
   for source in sorted(group[richer],key=lambda i:-i['v']):
    def gap(p):return sum(abs(a-b) for a,b in zip(p,source['p']))
    if left:
     left.remove(min(left,key=lambda i:gap(i['p'])+abs(i['b']-source['b'])/50));continue
    deficit=totals[richer]-totals[s]
    if source['p'][2] or deficit<=source['v']/2 or sum(i['s']==s for i in added)>=2:continue
    t=D[s][yy,xx];lead=np.minimum.reduce([D[j][yy,xx] for j in range(N) if j!=s])-t
    mask=(abs(t-source['b'])<=300)&(lead>np.maximum(300,t/8))
    fx,fy=forts[teams[richer]];gx,gy=forts[teams[s]]
    mx=gx+(source['x']-fx)*(-1 if abs(fx-gx)>W*.2 else 1);my=gy+(source['y']-fy)*(-1 if abs(fy-gy)>H*.2 else 1)
    if any(i is not source and i['k']==k and i['hp']==hp and i['s']!=richer and min((i['x']-mx)**2+(i['y']-my)**2,(i['x']+source['x']-W)**2+(i['y']+source['y']-H)**2)<=16 for i in items):continue
    ids=np.flatnonzero(mask)
    cost=abs(t-source['b'])+abs(np.minimum(1200,lead)-min(1200,source['l']))/3
    md=(xx-mx)**2+(yy-my)**2
    best=None
    for n in ids[np.lexsort((md[ids],cost[ids],md[ids]!=0))[:128]]:
     x,y=int(xx[n]),int(yy[n])
     if any((x-u)**2+(y-v)**2<100 for u,v in forts.values()) or any(abs(x-i['x'])<2 and abs(y-i['y'])<2 for i in added):continue
     q=get(k,x,y);g=gap(q['p']);score=g+int(abs(t[n]-source['b'])//50)+int(abs(min(1200,lead[n])-min(1200,source['l']))//100)
     if q['s']!=s or q['p'][2] or g>min(12,sum(source['p'])//4) or score>16 or deficit-abs(deficit-q['v'])<max(1,sum(totals)//(10*N)):continue
     if best is None or score<best[0]:best=(score,q)
     if not md[n] and not g:break
    if best:
     trial=stress(graph,W,origins,items,added+[best[1]],True)
     if abs(trial[1]) > (baseline if added else abs(trial[0])):
      veto.append([k,trial]);continue
     baseline=abs(trial[1])
     q=best[1];q.update(src=items.index(source),path=[route(q['x'],q['y'],j) for j in range(N)])
     added.append(q);totals[s]+=q['v']
 assert max(totals)-min(totals)<=max(initial)-min(initial)
 test=stress(graph,W,origins,items,added) if items else None
 # Discard the whole batch when the independent accessibility check regresses.
 if added and test[1]>test[0]:
  veto.extend([[q['k'],test] for q in added])
  added=[];totals=initial[:];test=[test[0],test[0]]
 print(id,test)
 result=dict(veto=veto,test=test,teams=teams,archive=m['archive'],schematic=not m['preview'].exists(),id=id,name=m['name'],w=W,h=H,world=a['planet'],img=base64.b64encode(img).decode(),items=items,add=added,before=initial,after=totals,odd=sum(v%2 for v in counts.values()),forts=forts)
 annotate(result,a)
 return result

if __name__=='__main__':
 parser=argparse.ArgumentParser()
 parser.add_argument('--layout',type=Path)
 parser.add_argument('--output',type=Path,default=Path('OpenZ-Player-Balance.html'))
 parser.add_argument('--require-complete',action='store_true',help='Reject an incomplete official level pack')
 args=parser.parse_args()
 entries,missing=discover()
 if missing:print('Missing Unity grids:',', '.join(missing))
 if missing and args.require_complete:parser.error('Restore the Unity resources before a complete audit')
 maps=[run(m) for m in entries]
 if args.layout:
  engine=read_layout(args.layout)
  matched=0
  for m in maps:
   if m['id'] not in engine:continue
   m['engine']=engine[m['id']]
   matched+=1
  if matched!=len(engine):raise ValueError("Unknown engine maps: "+str(set(engine)-{m["id"] for m in maps}))
 print(len(maps),sum(len(m['items']) for m in maps),sum(len(m['add']) for m in maps))
 for m in maps:
  if m['add']:print(m['id'],m['before'],m['after'],[i['k'] for i in m['add']])
 names.update(grunt="Grunt",psycho="Psycho",tough="Tough",sniper="Sniper",laser="Laser",pyro="Pyro")
 data=json.dumps(dict(maps=maps,missing=missing,names=names,ranges=ranges),ensure_ascii=False,separators=(',',':'),default=int).replace('<',r'\u003c')
 args.output.write_text(Path(__file__).with_name('minimap_balance.html').read_text().replace('/*DATA*/',data),encoding='utf-8')
