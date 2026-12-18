"""Pair equivalent equipment across independent seats without modifying any grid."""
from collections import defaultdict
from scipy.optimize import linear_sum_assignment

def annotate(m, grid):
    teams=m['teams']
    owned=m['owned']=[]
    for o in grid['objects']:
        if o['owner'] not in teams or o['ot'] not in (3,4,5) or o['health_percent']<=0:continue
        side=teams.index(o['owner'])
        fx,fy=m['forts'][teams[side]]
        tower=(o['x']-fx,o['y']-fy) in [(-4,-2),(2,-2),(-4,1),(2,1)]
        offset=.5 if o['ot']==5 else 1
        owned.append(dict(x=o['x']+offset,y=o['y']+offset,k=o['kind'].split(':')[1],s=side,
                          kind=('tower' if tower else 'ground') if o['ot']==3 else 'mobile'))
    changes=m['changes']=[]
    for i,add in enumerate(m['add']):
        changes.append(dict(kind='neutral',k=add['k'],s=add['s'],ref='n'+str(add['src']),end='a'+str(i)))
    m['inventory']=[[[] for _ in teams] for _ in range(2)]
    book=defaultdict(lambda:[[] for _ in teams])
    for prefix,entries in [('n',m['items']),('o',owned)]:
        for i,item in enumerate(entries):
            if item['s']>=0:book[(item.get('kind','neutral'),item['k'],item.get('hp',100))][item['s']].append((prefix+str(i),item))
    def distance(i,j):
        fx,fy=m['forts'][teams[i['s']]];gx,gy=m['forts'][teams[j['s']]]
        d=min(((gx+u*(i['x']-fx)-j['x'])**2+(gy+v*(i['y']-fy)-j['y'])**2)**.5+
              .2*(abs(gx+u*fx-(m['w'] if u<0 else 2*fx))+abs(gy+v*fy-(m['h'] if v<0 else 2*fy)))
              for u,v in ((-1,-1),(-1,1),(1,-1)))
        return d+abs(i.get('b',0)-j.get('b',0))/100+sum(abs(x-y) for x,y in zip(i.get('p',[]),j.get('p',[])))
    for (kind,k,hp),groups in book.items():
        a=max(groups,key=len)
        for side,b in enumerate(groups):
            if b is a:continue
            matched=set()
            if b:
                for u,v in zip(*linear_sum_assignment([[distance(i,j) for _,j in b] for _,i in a])):
                    ka,i=a[u];kb,j=b[v]
                    i.setdefault('peer',kb);j['peer']=ka;matched.add(ka)
            if kind in ('tower','mobile'):
                for ref,item in a:
                    if ref in matched:continue
                    fx,fy=m['forts'][teams[side]]
                    changes.append(dict(kind=kind,k=k,s=side,ref=ref,x=fx,y=fy))
                    m['inventory'][int(kind=='mobile')][side].append(k)
