// OpenZ-VK (GPL-3.0).
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Experimental
{
    public partial class OzConversionTerrainV2
    {
        // World-space wind drifts continue across adjacent rock cells.
        static float WindDrift(Vector3 p)
        {
            float along = .18f*p.x + .09f*p.z;
            float across = .28f*p.z - .14f*p.x;
            float swell = Mathf.PerlinNoise(along+11, across+37);
            float ripple = Mathf.PerlinNoise(2.4f*along+7, 2.4f*across+swell);
            return 1.4f*(swell-.5f) + .32f*(ripple-.5f);
        }

        static float CornerHeightWeight(int layer) => layer switch
        {
            0 or 1 => 1f,
            2 => .95f,
            3 => .9f,
            _ => .85f
        };

        // The rock's own intact object controls visibility. Every shared edge is sampled
        // in world space so the plateau closes and a neighbour can break independently.
        internal void SnowLedges(ZGame game, OzArcticV6Assets kit)
        {
            var library = Resources.Load<OzBiomeV7Assets>(OzBiomeV7Assets.Resource);
            if (!library || !library.snowCap) return;
            var cliffLook = TiledRock(kit.basalt, true);
            cliffLook.SetFloat("_TriScale", .16f);
            cliffLook.SetFloat("_OzAiRockV5",5);
            cliffLook.SetFloat("_OzAiRockV5Detail",2);
            var cap = TiledRock(library.snowCap, true);
            cap.SetColor("_BaseColor", new Color(.80f,.86f,.93f));
            cap.SetFloat("_OzAiSnowDrift", 1f);
            cap.SetFloat("_Smoothness", .24f);
            var rocks = new Dictionary<Vector2Int, Transform>();
            foreach (var o in game.World.Objects)
            {
                if (o.Type != "rock" || o.Destroyed || o.Source == null ||
                    !game.StaticViews.TryGetValue(o.Id,out var go) || !go) continue;
                var r = go.GetComponent<RockPillar>();
                if (r && r.pillar) rocks[new Vector2Int(o.LocX/16,o.LocY/16+2)] = r.pillar.transform;
            }
            int joins=0, drifts=0;
            var offsets = new[]{Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left};
            foreach (var pair in rocks)
            {
                var cell=pair.Key;
                var pillar=pair.Value;
                var center=new Vector3(2*cell.x+1,0,-2*cell.y-1);
                var pts=new List<Vector3>();
                var faces=new[]{new List<int>(),new List<int>()};
                var uv=new List<Vector2>();
                var capNormals=new Dictionary<Vector3,Vector3>();
                var topVertices=new List<(int index,Vector3 point)>();
                var toLocalNormal=pillar.localToWorldMatrix.transpose;
                void Tri(Vector3 a,Vector3 b,Vector3 c,int sub,bool topSurface=false)
                {
                    foreach(var p in new[]{a,b,c})
                    {
                        if(topSurface)
                        {
                            topVertices.Add((pts.Count,p));
                            if(!capNormals.ContainsKey(p))
                            {
                                const float step=.12f;
                                float dx=BlanketHeight(p+Vector3.right*step)-BlanketHeight(p-Vector3.right*step);
                                float dz=BlanketHeight(p+Vector3.forward*step)-BlanketHeight(p-Vector3.forward*step);
                                capNormals[p]=toLocalNormal.MultiplyVector(new Vector3(-dx,2*step,-dz)).normalized;
                            }
                        }
                        faces[sub].Add(pts.Count);
                        pts.Add(pillar.InverseTransformPoint(p));
                        uv.Add(new Vector2(p.x+p.z,p.y)*.3f);
                    }
                }
                float Crest(Vector3 p) => 4.12f+3.1f*Mathf.PerlinNoise(p.x*.095f+15,p.z*.095f)
                    +.28f*Mathf.PerlinNoise(p.x*.49f,p.z*.49f)+WindDrift(p);
                var exposedSides=System.Array.FindAll(offsets,offset=>!rocks.ContainsKey(cell+offset));
                float BlanketHeight(Vector3 p)
                {
                    float distance=1;
                    foreach(var offset in exposedSides)
                    {
                        float t=1-(p.x-center.x)*offset.x+(p.z-center.z)*offset.y;
                        distance=Mathf.Min(distance,t);
                    }
                    return Crest(p)-.29f*(1-Mathf.SmoothStep(0,1,distance/.68f));
                }
                var summit=center+Vector3.up*BlanketHeight(center);
                var map=game.World.Map;
                bool SnowAt(Vector2Int p) => p.x>=0 && p.y>=0 && p.x<map.width && p.y<map.height
                    && !rocks.ContainsKey(p) && !Wet(map,p.y*map.width+p.x) && !Road(map,p.y*map.width+p.x);
                Vector3 Drift(Vector3 p,Vector3 dir,int band)
                {
                    float snow=Mathf.PerlinNoise(p.x*.62f+5,p.z*.62f+11);
                    float width=.33f+.52f*snow;
                    float depth=.34f+1.07f*snow;
                    return band switch {
                        0 => p+dir*width-Vector3.up*.29f,
                        1 => p+dir*width*.72f+Vector3.up*depth*.17f,
                        2 => p+dir*width*.26f+Vector3.up*depth*.73f,
                        _ => p-dir*.28f+Vector3.up*depth
                    };
                }
                for(int s=0;s<4;s++)
                {
                    var delta=offsets[s];
                    bool seam=rocks.ContainsKey(cell+delta);
                    if (seam) joins++;
                    var n=new Vector3(delta.x,0,-delta.y);
                    var tangent=new Vector3(-n.z,0,n.x);
                    // Keep the bevel aligned from the snow drift to the crest.
                    Vector3 RockCornerInset(Vector3 corner)
                    {
                        var dx=new Vector2Int(corner.x>center.x ? 1 : -1,0);
                        var dy=new Vector2Int(0,corner.z<center.z ? 1 : -1);
                        if(rocks.ContainsKey(cell+dx) || rocks.ContainsKey(cell+dy) ||
                            rocks.ContainsKey(cell+dx+dy)) return Vector3.zero;
                        float width=Mathf.Lerp(.43f,.52f,Mathf.PerlinNoise(corner.x*.36f,corner.z*.33f+8));
                        return new Vector3(-dx.x,0,dy.y)*width;
                    }
                    var startInset=RockCornerInset(center+n-tangent);
                    var endInset=RockCornerInset(center+n+tangent);
                    Vector3 CornerInset(int j) => j switch
                    {
                        0=>startInset,1=>startInset*.28f,3=>endInset*.28f,4=>endInset,_=>Vector3.zero
                    };
                    Vector3 Edge(int j,int layer)
                    {
                        var p=center+n+tangent*(j*.5f-1);
                        float grit=Mathf.PerlinNoise(p.x*1.83f+13,p.z*1.83f+11)-.5f;
                        float recess=seam ? (layer<3 ? .006f : 0) :
                            Mathf.Sin(j*.785398f)*(layer==3 ? -.13f-grit*.21f : .16f+grit*.44f);
                        float top=Crest(p);
                        float y=layer switch {0 => -1f, 1 => top*.53f+.46f*grit, 2 => top-.53f+grit*.43f, _ => top};
                        var point=p-n*recess+CornerInset(j)*CornerHeightWeight(layer);
                        point.y=layer==3 ? BlanketHeight(point) : y;
                        return point;
                    }
                    // Keep the drift on the intact pillar so a destroyed cell leaves no snow wall.
                    bool drift=SnowAt(cell+delta);
                    bool left=drift && SnowAt(cell+offsets[(s+3)%4]);
                    bool right=drift && SnowAt(cell+offsets[(s+1)%4]);
                    Vector3 Foot(int j,int band)
                    {
                        var p=center+n+tangent*(j*.5f-1);
                        bool corner=band==3 && (j==0 && left || j==4 && right);
                        return Drift(p,corner ? Vector3.zero : n,band)+CornerInset(j);
                    }
                    // Round each outside corner once. The two sides and the join
                    // belong to the same intact pillar, even after its neighbours break.
                    if(right)
                    {
                        var corner=center+n+tangent;
                        Vector3 Arc(int arc,int band) => Drift(corner,
                            arc==0 ? n : arc==2 ? tangent : (n+tangent).normalized,band)+endInset;
                        for(int arc=0;arc<2;arc++)
                        for(int band=0;band<2;band++)
                        {
                            var a=Arc(arc,band); var b=Arc(arc+1,band);
                            var c=Arc(arc,band+1); var d=Arc(arc+1,band+1);
                            Tri(a,c,b,1); Tri(b,c,d,1);
                        }
                        var tip=Foot(4,3);
                        for(int arc=0;arc<2;arc++) Tri(Arc(arc,2),tip,Arc(arc+1,2),1);
                    }
                    if(drift) drifts++;
                    for(int j=0;j<4;j++)
                    {
                        for(int layer=0;layer<3;layer++)
                        {
                            var a=Edge(j,layer); var b=Edge(j+1,layer);
                            var c=Edge(j,layer+1); var d=Edge(j+1,layer+1);
                            int sub=layer==2?1:0;
                            Tri(a,c,b,sub); Tri(b,c,d,sub);
                        }
                        Vector3 Shoulder(Vector3 lip)
                        {
                            var p=Vector3.Lerp(summit,lip,.67f);
                            // Roll the upper surface into the rock face. The endpoints
                            // share the same height wherever consecutive sides meet.
                            p.y=BlanketHeight(p);
                            return p;
                        }
                        var lipA=Edge(j,3);
                        var lipB=Edge(j+1,3);
                        var innerA=Shoulder(lipA);
                        var innerB=Shoulder(lipB);
                        Tri(summit,innerB,innerA,1,true);
                        Tri(innerA,innerB,lipB,1,true);
                        Tri(innerA,lipB,lipA,1,true);
                        if(drift)
                        {
                            for(int band=0;band<3;band++)
                            {
                                var a=Foot(j,band); var b=Foot(j+1,band);
                                var c=Foot(j,band+1); var d=Foot(j+1,band+1);
                                Tri(a,c,b,1); Tri(b,c,d,1);
                                if(j==0 && !left) Tri(a,center-Vector3.up*.29f,c,1);
                                if(j==3 && !right) Tri(b,d,center-Vector3.up*.29f,1);
                            }
                        }
                    }
                }
                foreach(var old in pillar.GetComponentsInChildren<MeshRenderer>(true)) old.forceRenderingOff=true;
                var mesh=NewMesh("Snow ledge",pts);
                mesh.SetUVs(0,uv);
                mesh.subMeshCount=2;
                mesh.SetTriangles(faces[0],0);
                mesh.SetTriangles(faces[1],1);
                mesh.RecalculateNormals();
                var normals=mesh.normals;
                var sums=new Dictionary<Vector3,Vector3>();
                foreach(int i in faces[1])
                {
                    sums.TryGetValue(pts[i],out var normal);
                    sums[pts[i]]=normal+normals[i];
                }
                foreach(int i in faces[1]) normals[i]=sums[pts[i]].normalized;
                foreach(var vertex in topVertices) normals[vertex.index]=capNormals[vertex.point];
                mesh.normals=normals;
                mesh.RecalculateBounds();
                var item=new GameObject("Joined rock",typeof(MeshFilter),typeof(MeshRenderer));
                item.transform.SetParent(pillar,false);
                item.GetComponent<MeshFilter>().sharedMesh=mesh;
                item.GetComponent<MeshRenderer>().sharedMaterials=new[]{cliffLook,cap};
            }
            Debug.Log($"[V7 ledges] {mapId}: {rocks.Count} independent rocks, {joins/2} shared edges, {drifts} snow drifts");
        }

        // L07's ground shader reads G as distance to the split, B as half-width
        // divided by 0.4 m and A as heat. Trace branching faults away from roads.
        static void LavaFaults(ZMapData map, Color32[] field, int width, int height)
        {
            var random=new System.Random(712+map.width*37+map.height);
            float Next() => (float)random.NextDouble();
            float density=width/(2f*map.width);
            void Trace(Vector2 start,float angle,int count,float radius,bool branch)
            {
                var a=start;
                for(int step=0;step<count;step++)
                {
                    angle+=(Next()-.5f)*1.14f;
                    var b=a+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(.45f+Next()*.92f);
                    if (b.x<1 || b.y<1 || b.x>=map.width*2-1 || b.y>=map.height*2-1 ||
                        Mask(map,b.x,b.y,Road)>.16f || Mask(map,b.x,b.y,Solid)>.55f) break;
                    float t=(step+1f)/count;
                    float half=radius*(.54f+Next()*.67f)*(1-.8f*t);
                    var ab=b-a;
                    for(int y=Mathf.Max(0,(int)((Mathf.Min(a.y,b.y)-1)*density));y<Mathf.Min(height,(Mathf.Max(a.y,b.y)+1)*density);y++)
                    for(int x=Mathf.Max(0,(int)((Mathf.Min(a.x,b.x)-1)*density));x<Mathf.Min(width,(Mathf.Max(a.x,b.x)+1)*density);x++)
                    {
                        int k=(height-y-1)*width+x;
                        if(field[k].r>35) continue;
                        var p=new Vector2((x+.5f)/density,(y+.5f)/density);
                        float u=Mathf.Clamp01(Vector2.Dot(p-a,ab)/ab.sqrMagnitude);
                        float d=Vector2.Distance(p,a+ab*u);
                        if(d>=field[k].g/255f) continue;
                        float crust=Mathf.PerlinNoise(p.x*1.24f,p.y*1.24f);
                        field[k]=new Color(field[k].r/255f,d,half*(.56f+crust)/.4f,Mathf.Clamp01(.14f+.84f*crust-.2f*t));
                    }
                    if(branch && step>1 && Next()<.23f)
                        Trace(b,angle+(Next()<.5f?1:-1)*.92f,3+random.Next(5),radius*.59f,false);
                    a=b;
                }
            }
            for(int y=1;y<map.height-1;y++)
            for(int x=1;x<map.width-1;x++)
            {
                int k=y*map.width+x;
                if(Road(map,k) || Solid(map,k)) continue;
                if(Lava(map,k))
                {
                    foreach(var dir in new[]{Vector2Int.right,Vector2Int.left,Vector2Int.up,Vector2Int.down})
                        if(!Wet(map,k+dir.x+dir.y*map.width) && Next()<.29f)
                            Trace(new Vector2(2*x+1,2*y+1),Mathf.Atan2(dir.y,dir.x),6+random.Next(10),.19f,true);
                }
                else if(Next()<.007f) Trace(new Vector2(2*x+1,2*y+1),Next()*6.28f,9+random.Next(8),.13f,true);
            }
        }

        // Place sparse service lamps at existing building approaches. Never register avoidance discs.
        internal void ServiceLights(ZMapData map)
        {
            StreetLights.Clear();
            int w=map.width,h=map.height;
            var bridges=OzAiTerrainV4.Bridges(map);
            var taken=new bool[w*h];
            foreach(var o in map.objects)
            {
                int size=o.ot==2 ? (o.Type.StartsWith("fort_")?8:5) : 2;
                int row=o.y+(o.Type=="rock"?2:0);
                for(int y=Mathf.Max(0,row-1);y<Mathf.Min(h,row+size);y++)
                for(int x=Mathf.Max(0,o.x-1);x<Mathf.Min(w,o.x+size);x++) taken[y*w+x]=true;
            }
            var directions=new[]{Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
            foreach(var site in map.objects)
            {
                if(site.ot!=2 || site.Type.StartsWith("bridge_")) continue;
                int size=site.Type.StartsWith("fort_")?8:5;
                NightLampPlacement choice=null;
                float best=float.MaxValue;
                for(int y=Mathf.Max(1,site.y-6);y<Mathf.Min(h-1,site.y+size+6);y++)
                for(int x=Mathf.Max(1,site.x-6);x<Mathf.Min(w-1,site.x+size+6);x++)
                {
                    if(taken[y*w+x] || map.ClassAt(x,y)!=ZClass.Ground) continue;
                    float px=2*x+1,pz=2*y+1;
                    bool clear=true;
                    foreach(var b in bridges) if(b.DistanceOutsideApproaches(px,pz)<2) clear=false;
                    foreach(var other in StreetLights)
                        if((other.x-px)*(other.x-px)+(other.z+pz)*(other.z+pz)<225) clear=false;
                    var aim=Vector2Int.zero;
                    foreach(var d in directions)
                    {
                        int n=(y+d.y)*w+x+d.x;
                        if(Wet(map,n) || Solid(map,n)) clear=false;
                        if(Road(map,n)) aim=d;
                    }
                    if(!clear || aim==Vector2Int.zero) continue;
                    float dx=px-2*site.x-size,dz=pz-2*site.y-size;
                    float score=dx*dx+dz*dz;
                    if(score>=best) continue;
                    best=score;
                    choice=new NightLampPlacement{id=$"v7_service_{x}_{y}",x=px,z=-pz,yaw=Mathf.Atan2(aim.x,-aim.y)*Mathf.Rad2Deg};
                }
                if(choice!=null) StreetLights.Add(choice);
            }
        }

        internal readonly List<NightLampPlacement> StreetLights = new List<NightLampPlacement>();

        // A single blocked tile must have a crest as well as a wall. A height field with
        // just one sample in that tile turns a narrow spur into a pyramid instead.
        static List<int> PermanentLedges(ZMapData map,List<Vector3> v,List<Vector2> uv,OzAiTerrainV4.Bridge[] bridges,bool[] backing=null)
        {
            int w=map.width,h=map.height;
            var cells=new bool[w*h];
            var indices=new List<int>();
            bool In(int x,int y) => x>=0 && y>=0 && x<w && y<h && cells[y*w+x];
            bool Level(int x,int y) => In(x,y) || (backing!=null && x>=0 && y>=0 && x<w && y<h && Solid(map,y*w+x));
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                if(!Solid(map,y*w+x) && (backing==null || !backing[y*w+x])) continue;
                bool clear=true;
                foreach(var b in bridges)
                    if(b.DistanceOutsideApproaches(2*x+1,2*y+1)<.25f) {clear=false;break;}
                cells[y*w+x]=clear;
            }
            for(int i=0;i<v.Count;i++)
            {
                var p=v[i];
                if(p.y<0 || p.x<0 || p.z>0 || p.x>2*w || p.z< -2*h) continue;
                int x=Mathf.FloorToInt(p.x*.5f),y=Mathf.FloorToInt(-p.z*.5f);
                int l=Mathf.FloorToInt((p.x-.1f)*.5f),u=Mathf.FloorToInt((-p.z-.1f)*.5f);
                // Level residual bank peaks at cleared bridge shoulders too. This
                // array belongs to the display mesh, separate from the collider.
                if(!Level(x,y) && !Level(l,y) && !Level(x,u) && !Level(l,u)) continue;
                v[i]=new Vector3(p.x,Mathf.Min(.03f,p.y),p.z);
            }
            int Add(Vector3 p)
            {
                int i=v.Count;
                v.Add(p);
                uv.Add(new Vector2(p.x/(2*w),1+p.z/(2*h)));
                return i;
            }
            bool snow=map.planet=="arctic";
            bool rim=backing!=null;
            bool sandstone=map.planet=="desert";
            float EdgeDistance(Vector3 p) => Mathf.Min(Mathf.Min(p.x,2*w-p.x),Mathf.Min(-p.z,2*h+p.z));
            float Crest(Vector3 p)
            {
                float baseLevel=(snow?3.77f:rim?3.15f:2.85f)+2.25f*Mathf.PerlinNoise(p.x*.105f+7,p.z*.117f+81)
                    +.49f*Mathf.PerlinNoise(p.x*.63f+3,p.z*.59f);
                if(!rim) return snow ? baseLevel+WindDrift(p) : baseLevel;
                float run=Mathf.PerlinNoise(p.x*.145f+17,p.z*.13f+4);
                float distance=EdgeDistance(p);
                // Benches meet at the same world coordinates on all four sides.
                // Keep the steps broad along the wall and short across its depth.
                float bed=Mathf.PerlinNoise(p.x*.081f+33,p.z*.094f+9);
                float seam=Mathf.PerlinNoise(p.x*.147f+37,p.z*.143f+21);
                float shelf=Mathf.PerlinNoise(p.x*.052f+71,p.z*.058f+11);
                float terrace=distance+3.1f*(run-.5f)+2.4f*(bed-.5f);
                float lip=Mathf.SmoothStep(0,1,(seam+.31f*bed-.56f)*7);
                float spire=Mathf.SmoothStep(0,1,(bed+.24f*run-.52f)*8);
                if(sandstone)
                {
                    float rimWeight=1-Mathf.SmoothStep(0,1,(distance-11)/6);
                    float high=1-Mathf.SmoothStep(0,1,(terrace-6.3f)/1.35f);
                    float mid=1-Mathf.SmoothStep(0,1,(terrace-10.4f)/1.12f);
                    float mesa=6.9f+3.1f*high+2.55f*mid+2.63f*spire+1.07f*lip;
                    return Mathf.Lerp(baseLevel,mesa+1.9f*(shelf-.5f)+.3f*(run-.5f),rimWeight);
                }
                float shoulder=1-Mathf.SmoothStep(0,1,(terrace-5.7f)/1.38f);
                float ledge=1-Mathf.SmoothStep(0,1,(terrace-9.3f)/1.17f);
                float outcrop=4.8f+2.35f*shoulder+1.78f*ledge+3.2f*spire+1.66f*lip+.85f*(shelf-.5f);
                float city=Mathf.Lerp(baseLevel,outcrop,1-Mathf.SmoothStep(0,1,(distance-8)/6));
                return Mathf.Lerp(city,CityShelf,1-Mathf.SmoothStep(0,1,distance/2.5f));
            }
            var dirs=new[]{Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
            var start=new Vector3[5];
            var end=new Vector3[5];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                if(!In(x,y)) continue;
                var center=new Vector3(2*x+1,0,-2*y-1);
                int top=Add(center+Vector3.up*Crest(center));
                foreach(var side in dirs)
                {
                    bool exposed=!In(x+side.x,y+side.y);
                    var normal=new Vector3(side.x,0,-side.y);
                    var across=new Vector3(-normal.z,0,normal.x);
                    Vector3 SnowCorner(Vector3 corner)
                    {
                        int right=Mathf.RoundToInt(corner.x*.5f), bottom=Mathf.RoundToInt(-corner.z*.5f);
                        int nw=In(right-1,bottom-1)?1:0, ne=In(right,bottom-1)?1:0;
                        int sw=In(right-1,bottom)?1:0, se=In(right,bottom)?1:0;
                        // Bevel convex toes into the solid footprint. Collinear
                        // edges, concave joins and diagonal contacts retain their seam.
                        if(nw+ne+sw+se!=1 || right==0 || bottom==0 || right==w || bottom==h)
                            return Vector3.zero;
                        float width=Mathf.Lerp(.33f,.41f,Mathf.PerlinNoise(corner.x*.36f,corner.z*.33f+8));
                        return new Vector3(ne+se-nw-sw,0,nw+ne-sw-se)*width;
                    }
                    var startBevel=snow && exposed ? SnowCorner(center+normal-across) : Vector3.zero;
                    var endBevel=snow && exposed ? SnowCorner(center+normal+across) : Vector3.zero;
                    // Each cell computes the same inset at a shared corner.
                    Vector3 Profile(int j,int layer)
                    {
                        var p=center+normal+across*(j*.5f-1);
                        int i=Mathf.FloorToInt(p.x*.5f),k=Mathf.FloorToInt(-p.z*.5f);
                        int l=Mathf.FloorToInt((p.x-.1f)*.5f),u=Mathf.FloorToInt((-p.z-.1f)*.5f);
                        int a=In(l,u)?1:0,b=In(i,u)?1:0,c=In(l,k)?1:0,d=In(i,k)?1:0;
                        var inside=new Vector3(b+d-a-c,0,a+b-c-d).normalized;
                        float bend=Mathf.PerlinNoise(p.x*.34f+9,p.z*.41f);
                        float face=(a+b+c+d==1?.26f:.035f)+.14f*bend;
                        float z=Crest(p);
                        float rise=layer switch {0=>-1.6f,1=>z*.42f,2=>z*.46f,3=>z-.27f,_=>z};
                        float inset=layer switch {0=>-.06f,1=>.01f,2=>.11f,3=>.08f,_=>.23f};
                        if(rim && EdgeDistance(p)<15)
                        {
                            float fracture=Mathf.PerlinNoise(p.x*.64f+9,p.z*.49f+2);
                            float ledge=Mathf.PerlinNoise(p.x*.18f,p.z*.17f+11);
                            float step=z*(.34f+ledge*.29f)+.29f*(fracture-.5f);
                            rise=layer switch {0=>-1.6f,1=>step,2=>step+.21f,3=>z-.35f,_=>z};
                            // Leave room for short concrete footings within the blocked
                            // tile. A wider bevel takes the square tips off exposed spurs.
                            float cutback=Mathf.SmoothStep(0,1,(bend+.31f*fracture-.44f)*3.25f);
                            face=.21f+.39f*cutback+.08f*fracture;
                            float bench=.43f*Mathf.SmoothStep(0,1,(ledge-.37f)*4.6f);
                            inset=layer switch {0=>-.035f,1=>.025f,2=>.05f+bench,3=>.01f+bench,_=>.19f+bench};
                            if (a+b+c+d==1) inset+=.13f;
                            inset=Mathf.Min(.84f-face,inset);
                            if(sandstone)
                            {
                                // Sandstone rises in broader spurs, without concrete.
                                float cut=Mathf.SmoothStep(0,1,(ledge+.23f*fracture-.48f)*3.9f);
                                face=.042f+.14f*fracture+.46f*cut;
                                inset=Mathf.Min(inset*.92f,.84f-face);
                            }
                            // Extend outwards only along the boundary axis. Reversing
                            // the full corner normal would also invade the next tile.
                            var point=p+inside*(face+inset)+Vector3.up*rise;
                            if(p.x==0) point.x=-.28f;
                            if(p.x==2*w) point.x=2*w+.28f;
                            if(p.z==0) point.z=.28f;
                            if(p.z==-2*h) point.z=-2*h-.28f;
                            return point;
                        }
                        if(snow)
                        {
                            float drift=Mathf.PerlinNoise(p.x*.62f+5,p.z*.62f+11);
                            float chip=Mathf.PerlinNoise(p.x*1.83f+13,p.z*1.83f+11)-.5f;
                            rise=layer switch {0=>-1.6f,1=>.16f,2=>.48f+drift*.51f,3=>z-.28f+chip*.19f,_=>z};
                            inset=layer switch {0=>-.07f,1=>-.06f,2=>.13f+drift*.14f,3=>.08f+chip*.21f,_=>.16f};
                            face+=.053f*chip;
                            // Continue the bevel through the rock face and cap.
                            var bevel=j switch {0=>startBevel,1=>startBevel*.28f,3=>endBevel*.28f,4=>endBevel,_=>Vector3.zero};
                            return p+inside*(face+inset)+bevel*CornerHeightWeight(layer)+Vector3.up*rise;
                        }
                        return p+inside*(face+inset)+Vector3.up*rise;
                    }
                    // Wide mitres can overtake a half-metre sample. Interpolate
                    // between the actual corners, retaining the sampled elevation.
                    if(rim)
                    for(int layer=exposed?0:4;layer<=4;layer++)
                    {
                        start[layer]=Profile(0,layer);
                        end[layer]=Profile(4,layer);
                    }
                    Vector3 Edge(int j,int layer)
                    {
                        if(!rim) return Profile(j,layer);
                        if(j==0) return start[layer];
                        if(j==4) return end[layer];
                        var pt=Profile(j,layer);
                        var pos=Vector3.Lerp(start[layer],end[layer],j*.25f);
                        pos.y=pt.y;
                        return pos;
                    }
                    int prev=-1;
                    for(int j=0;j<=4;j++)
                    {
                        int cur=Add(Edge(j,4));
                        if(j>0)
                        {
                            indices.Add(top);indices.Add(cur);indices.Add(prev);
                            if(exposed)
                            for(int band=0;band<4;band++)
                            {
                                int a=Add(Edge(j-1,band)),b=Add(Edge(j,band));
                                int c=Add(Edge(j-1,band+1)),d=Add(Edge(j,band+1));
                                indices.Add(a);indices.Add(c);indices.Add(b);
                                indices.Add(b);indices.Add(c);indices.Add(d);
                            }
                        }
                        prev=cur;
                    }
                }
            }
            return indices;
        }

        const float CityShelf = 10.4f;

        // The canal network in L18 has 17% open water, against 35% on L17.
        // Count cells two or more tiles from a bank, without changing the map.
        static bool NarrowCanals(ZMapData map)
        {
            int open=0, wet=0, w=map.width, h=map.height;
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                if(!Water(map,y*w+x)) continue;
                wet++;
                if(x<2 || y<2 || x>=w-2 || y>=h-2) continue;
                bool clear=true;
                for(int j=y-2;j<=y+2 && clear;j++)
                for(int i=x-2;i<=x+2;i++)
                    if(!Water(map,j*w+i)) {clear=false;break;}
                if(clear) open++;
            }
            return wet>0 && open*4<wet;
        }

        // A closed ring outside the gameplay grid. Shared stations keep the bedding
        // continuous around corners, while ledges protrude on different strata.
        void LayeredRim(ZMapData map,Material rock,bool city)
        {
            var vertices=new List<Vector3>();
            var uv=new List<Vector2>();
            var tris=new List<int>();
            float w=map.width*2,h=map.height*2;
            var corners=new[]{Vector3.zero,Vector3.right*w,new Vector3(w,0,-h),Vector3.back*h};
            float[] rise={-2,1.8f,2.1f,4.6f,4.98f,7.3f,7.7f,9.3f,9.6f,10f};
            float[] offset={0,.09f,.42f,.6f,1.3f,1.37f,1.8f,1.89f,2.5f,20};
            int levels=rise.Length+(city ? 1 : 0);
            for(int side=0;side<4;side++)
            {
                var a=corners[side]; var b=corners[(side+1)%4];
                int count=Mathf.RoundToInt((b-a).magnitude/1.35f);
                for(int j=0;j<count;j++)
                {
                    var p=Vector3.Lerp(a,b,(float)j/count);
                    var n=Vector3.Cross((b-a).normalized,Vector3.up);
                    if(j==0) n+=Vector3.Cross((a-corners[(side+3)%4]).normalized,Vector3.up);
                    float high=Mathf.PerlinNoise(p.x*.081f+13,p.z*.086f+3);
                    float split=Mathf.PerlinNoise(p.x*.29f+7,p.z*.31f+11);
                    float face=.25f+4.3f*high*high+2.25f*split;
                    float fold=Mathf.PerlinNoise(p.x*.095f+41,p.z*.10f+29);
                    float spur=Mathf.SmoothStep(0,1,(fold+.14f*split-.31f)*1.95f);
                    float shelf=Mathf.Floor(Mathf.PerlinNoise(p.x*.11f+91,p.z*.12f+11)*5)*.51f;
                    for(int t=0;t<levels;t++)
                    {
                        float seam=Mathf.PerlinNoise(p.x*.19f+t*.28f,p.z*.16f+7);
                        if(city && t==10)
                        {
                            var outer=p+n*Apron+Vector3.up*CityShelf;
                            vertices.Add(outer);
                            uv.Add(new Vector2(outer.x,outer.z)*.12f);
                            continue;
                        }
                        float height=rise[t]*(.64f+.78f*high)+.73f*seam;
                        if(t==9) height=Mathf.Lerp(height,10.6f,.87f);
                        if(city)
                        {
                            float crest=CityShelf-1.6f*Mathf.SmoothStep(0,1,(fold+.18f*split-.37f)*2.8f);
                            height=t>8 ? CityShelf : t==8 ? crest : Mathf.Min(height,crest-(8-t)*.31f);
                        }
                        float radius=face+offset[t]+.73f*seam+shelf*Mathf.Clamp01((t-1)*.38f);
                        if(city)
                        {
                            // Finish on a level, straight shelf. Each column fans out by
                            // the same amount at its far end, including the corner joins.
                            radius=t==9 ? 7.5f : (offset[t]+.11f*seam)*(1+high*.41f)
                                + .94f*spur*Mathf.Clamp01((t-3)*.33f);
                            if(t==8) height=Mathf.Lerp(height,CityShelf,.46f);
                        }
                        else if(t<9)
                        {
                            radius=offset[t]+.14f*seam+(.28f+2.2f*spur)*Mathf.Clamp01((t-1)*.43f);
                            // Vary the outer crest too, so isolated open slivers
                            // behind the last wall do not reveal a horizontal rail.
                            float block=Mathf.SmoothStep(0,1,(fold+.32f*split-.51f)*6);
                            float mesa=11.2f+3.05f*block+1.42f*high;
                            height=rise[t]*(mesa/9.6f)+.48f*seam;
                        }
                        else
                        {
                            radius=Apron;
                            height=12.4f+1.9f*high;
                        }
                        var pt=p+n*radius+Vector3.up*height;
                        vertices.Add(pt);
                        uv.Add(new Vector2(pt.x+pt.z,height)*.12f);
                    }
                }
            }
            for(int a=0;a<vertices.Count;a+=levels)
            for(int t=0;t<levels-1;t++)
            {
                int i=a+t, j=(i+levels)%vertices.Count;
                tris.AddRange(new[]{i,i+1,j,j,i+1,j+1});
            }
            var m=NewMesh("Layered rim",vertices);
            m.SetUVs(0,uv); m.SetTriangles(tris,0); m.RecalculateNormals();
            if(city)
            {
                // A vertical change on a single station must not cast a long
                // interpolated band of shade across the flat skyline.
                var normals=m.normals;
                for(int i=0;i<normals.Length;i+=levels)
                    normals[i+9]=normals[i+10]=Vector3.up;
                m.normals=normals;
            }
            var obj=new GameObject("Exterior strata",typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(transform,false);
            obj.GetComponent<MeshFilter>().sharedMesh=m;
            obj.GetComponent<MeshRenderer>().sharedMaterial=rock;
            Debug.Log($"[V7 rim] {mapId}: {vertices.Count/levels} sections");
        }

        // L17/L18 continue the paved surface over a rounded shoulder. Shape the render
        // vertices shared by the bank and the submerged face, without adding a kerb.
        static void CanalBanks(ZMapData map,List<Vector3> surface,OzAiTerrainV4.Bridge[] bridges, bool[] underDeck)
        {
            int w=map.width,h=map.height;
            // Continue the native canal under the deck. The wider clearance used to
            // remove rail cliffs must not cut a recess into either paved bank.
            bool IsWet(int x,int y) => x>=0 && y>=0 && x<w && y<h && (Water(map,y*w+x) || underDeck[y*w+x]);
            int count=0;
            for(int i=0;i<surface.Count;i++)
            {
                var p=surface[i];
                if(p.y>.26f || p.x<1 || p.z>-1 || p.x>=w*2-1 || -p.z>=h*2-1) continue;
                int x=Mathf.FloorToInt(p.x*.5f),y=Mathf.FloorToInt(-p.z*.5f);
                int left=Mathf.FloorToInt((p.x-.1f)*.5f),top=Mathf.FloorToInt((-p.z-.1f)*.5f);
                int a=IsWet(left,top)?1:0,b=IsWet(x,top)?1:0,c=IsWet(left,y)?1:0,d=IsWet(x,y)?1:0;
                int wet=a+b+c+d;
                if(wet==0 || wet==4)
                {
                    if(wet==0 && p.y<-.01f)
                    {
                        foreach(var bridge in bridges)
                        {
                            if(bridge.ShoulderClearance(p.x,-p.z)<=0) continue;
                            p.y=-.01f;
                            surface[i]=p;
                            break;
                        }
                    }
                    continue;
                }
                var inland=new Vector3(a+c-b-d,0,c+d-a-b).normalized;
                // Clip projecting corners more than inside corners, as on the original quay.
                p+=inland*(wet==3?.62f:wet==1?.09f:.21f);
                p.y=-.018f-.027f*Mathf.PerlinNoise(p.x*.43f+23,p.z*.39f+4);
                surface[i]=p;
                count++;
            }
            Debug.Log($"[V7 paved banks] {count} shared vertices");
        }

        void QuayPosts(ZMapData map,Material wall,OzAiTerrainV4.Bridge[] bridges,
            System.Func<float,float,float> surfaceHeight)
        {
            var spans=new List<(Vector3 a,Vector3 b,Vector3 inward)>();
            var ends=new Dictionary<Vector3,Vector3>();
            var sides=new[]{Vector3.right,Vector3.left,Vector3.back,Vector3.forward};
            void Join(Vector3 p,Vector3 dir)
            {
                ends.TryGetValue(p,out var sum);
                ends[p]=sum+dir;
            }
            int w=map.width,h=map.height;
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                if(!Water(map,y*w+x)) continue;
                foreach(var n in sides)
                {
                    int i=x-(int)n.x,j=y+(int)n.z;
                    if(i<0 || j<0 || i>=w || j>=h || map.ClassAt(i,j)!=ZClass.Ground) continue;
                    var mid=new Vector3(x*2+1,0,-y*2-1)-n;
                    bool atBridge=false;
                    foreach(var bridge in bridges)
                        if(bridge.DistanceOutsideApproaches(mid.x,-mid.z)<.25f) {atBridge=true;break;}
                    if(atBridge) continue;
                    var along=new Vector3(n.z,0,-n.x);
                    spans.Add((mid-along,mid+along,n));
                    Join(mid-along,n); Join(mid+along,n);
                }
            }
            if(spans.Count==0) return;
            var positions=new List<Vector3>(); var uv=new List<Vector2>(); var indices=new List<int>();
            var colors=new List<Color>();
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint)
            {
                int i=positions.Count;
                positions.Add(a); positions.Add(b); positions.Add(c); positions.Add(d);
                for(int l=i;l<i+4;l++)
                {
                    var p=positions[l];
                    uv.Add(new Vector2(p.x+p.z,p.y)*.25f);
                    colors.Add(tint);
                }
                indices.AddRange(new[]{i,i+1,i+2,i+1,i+3,i+2});
            }
            int bollards=0;
            foreach(var (a,b,n) in spans)
            {
                var mid=(a+b)*.5f;
                if(ends[a]!=2*n || ends[b]!=2*n || Mathf.PerlinNoise(mid.x*1.52f+13,mid.z*1.17f+7)<.64f) continue;
                var origin=mid-n*.57f;
                float elevation=surfaceHeight(origin.x,-origin.z);
                if(elevation<-.13f || elevation>.13f) continue;
                origin.y=elevation;
                // Cast iron mooring post and enamel lip, both part of the one visual mesh.
                for(int k=0;k<8;k++)
                {
                    float angle=k*Mathf.PI/4;
                    var u=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var v=new Vector3(Mathf.Cos(angle+.7853982f),0,Mathf.Sin(angle+.7853982f));
                    var basePoint=origin-Vector3.up*.18f;
                    var top=origin+Vector3.up*.55f;
                    var lid=top+Vector3.up*.085f;
                    Quad(basePoint+v*.134f,basePoint+u*.134f,top+v*.119f,top+u*.119f,new Color(.28f,.38f,.37f));
                    Quad(top+v*.153f,top+u*.153f,lid+v*.153f,lid+u*.153f,new Color(.56f,.76f,.76f));
                    int first=positions.Count;
                    positions.Add(lid+v*.153f); positions.Add(lid+u*.153f); positions.Add(lid);
                    uv.Add(Vector2.up); uv.Add(Vector2.right); uv.Add(Vector2.zero);
                    colors.Add(Color.white); colors.Add(Color.white); colors.Add(Color.white);
                    indices.Add(first); indices.Add(first+1); indices.Add(first+2);
                }
                bollards++;
            }
            if (bollards==0) return;
            var mesh=NewMesh("Mooring posts",positions);
            mesh.SetUVs(0,uv); mesh.SetColors(colors); mesh.SetTriangles(indices,0); mesh.RecalculateNormals();
            var obj=new GameObject("City quay",typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(transform,false);
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            var concrete=TiledRock(wall,true);
            concrete.SetFloat("_TriScale",.24f);
            concrete.SetFloat("_UseVertexColor",1);
            concrete.SetFloat("_VertexColorSRGB",0);
            concrete.SetFloat("_TopBlend",0);
            concrete.SetColor("_BaseColor",new Color(.72f,.81f,.86f));
            obj.GetComponent<MeshRenderer>().sharedMaterial=concrete;
            Debug.Log($"[V7 quays] {mapId}: {spans.Count} bank segments, {bollards} bollards");
        }

        // Dress banks with a separate random stream. Moving a stone must never move a lamp.
        void BankDetails(ZMapData map,OzAiTerrainV4.Bridge[] bridges,bool[] reserved,
            Dictionary<string,OzBiomeV7Assets.Part[]> kit,Transform parent,System.Func<float,float,float> groundY)
        {
            bool port=map.planet=="city";
            int w=map.width,h=map.height;
            var rng=new System.Random(8437+w*17+h);
            float Next()=>(float)rng.NextDouble();
            var vertices=new List<Vector3>();
            var indices=new List<int>();
            var colors=new List<Color>();
            var cargo=new List<Vector3>();
            int stones=0,planks=0;
            void Face(Vector3 a,Vector3 b,Vector3 c,Color tint)
            {
                int start=vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                colors.Add(tint); colors.Add(tint); colors.Add(tint);
                indices.Add(start); indices.Add(start+1); indices.Add(start+2);
            }
            void Plank(Vector3 p,Quaternion rotation,float length,float width,Color tint)
            {
                var u=rotation*Vector3.right*(length*.5f);
                var v=rotation*Vector3.forward*(width*.5f);
                var r=rotation*Vector3.up*.067f;
                var corners=new[]{p-u-v,p-u+v,p+u+v,p+u-v};
                Face(corners[0]+r,corners[1]+r,corners[2]+r,tint);
                Face(corners[0]+r,corners[2]+r,corners[3]+r,tint);
                for(int s=0;s<4;s++)
                {
                    var a=corners[s]; var b=corners[(s+1)%4];
                    Face(a-r,b-r,a+r,tint*.63f); Face(b-r,b+r,a+r,tint*.63f);
                }
                planks++;
            }
            void Pebble(Vector3 center,float radius)
            {
                float phase=Next()*6.28f, aspect=.52f+Next()*.51f;
                var crown=center+new Vector3(.1f,.57f+Next()*.43f,.04f)*radius;
                var tint=Color.Lerp(new Color(.047f,.035f,.032f),new Color(.31f,.26f,.22f),Next());
                Vector3 Point(int i)
                {
                    float a=phase+i*1.256637f;
                    return center+radius*new Vector3(Mathf.Cos(a),.12f+.21f*Next(),Mathf.Sin(a)*aspect)*(.74f+.46f*Next());
                }
                var first=Point(0); var previous=first;
                for(int i=1;i<=5;i++)
                {
                    var p=i==5 ? first : Point(i);
                    Face(previous,crown,p,tint*(.81f+Next()*.32f));
                    Face(previous,p,center-Vector3.up*radius,tint*.71f);
                    previous=p;
                }
                stones++;
            }
            bool Safe(float x,float z,float gap)
            {
                if(x<1 || z<1 || x>=w*2-1 || z>=h*2-1) return false;
                int k=(int)(z*.5f)*w+(int)(x*.5f);
                if(reserved[k] || Road(map,k)) return false;
                foreach(var bridge in bridges)
                    if(bridge.DistanceOutsideApproaches(x,z)<gap) return false;
                return true;
            }
            int count=w*h;
            int shift=rng.Next(count);
            for(int t=0;t<count;t++)
            {
                int k=(shift+t)%count,i=k%w,j=k/w;
                if(i<2 || j<2 || i>=w-2 || j>=h-2 || reserved[k] || !Wet(map,k)) continue;
                int dx=0,dz=0;
                if(!Wet(map,k-1)) dx=-1;
                else if(!Wet(map,k+1)) dx=1;
                else if(!Wet(map,k-w)) dz=-1;
                else if(!Wet(map,k+w)) dz=1;
                else continue;
                float x=i*2+1,z=j*2+1;
                if(!Safe(x,z,port ? 6 : 2)) continue;
                if(!port)
                {
                    if(Next()>.71f || !Lava(map,k)) continue;
                    float rim=1;
                    for(int step=0;step<7;step++)
                    {
                        float s=.25f+.31f*step;
                        if(groundY(x+dx*s,z+dz*s)<-.14f) continue;
                        rim=s; break;
                    }
                    float lateral=Next()*1.5f-.75f;
                    int amount=5+rng.Next(11);
                    for(int a=0;a<amount;a++)
                    {
                        float edge=rim+Next()*Next()*1.4f, side=lateral+Next()*1.75f-.875f;
                        float px=x+edge*dx-side*dz,pz=z+edge*dz+side*dx;
                        if(!Safe(px,pz,1.25f)) continue;
                        float y=groundY(px,pz);
                        if(y<-.26f || y>.72f) continue;
                        float radius=.074f+.34f*Next()*Next();
                        Pebble(new Vector3(px,y-.04f*radius,-pz),radius);
                    }
                    continue;
                }
                if(Next()>.09f || cargo.Count>=Mathf.Clamp(w*h/1440,3,14)) continue;
                var p=new Vector3(x-dx*.74f,WaterLevel,-z+dz*.74f);
                if(cargo.Exists(a=>(a-p).sqrMagnitude<22*22)) continue;
                bool clear=true;
                for(int step=-2;step<=2;step++)
                {
                    float sx=p.x+dz*step, sz=-p.z-dx*step;
                    int cell=(int)(sz*.5f)*w+(int)(sx*.5f);
                    if(!Safe(sx,sz,5) || !Water(map,cell) || groundY(sx,sz)>WaterLevel+.05f) clear=false;
                }
                if(!clear) continue;
                string key=cargo.Count%2==0 ? "L18C_Container_A" : "L18C_Container_B";
                if(!kit.TryGetValue(key,out var container)) continue;
                var part=container[0];
                var size=Vector3.Scale(part.mesh.bounds.size,part.scale);
                var extent=part.rotation*size;
                float run=Mathf.Max(Mathf.Abs(extent.x),Mathf.Abs(extent.z));
                if(run<.01f) continue;
                float scale=(3.25f+Next()*.94f)/run;
                float along=dx==0 ? 0 : 90;
                float angle=along+(Mathf.Abs(extent.x)<Mathf.Abs(extent.z) ? 90 : 0);
                var rotation=Quaternion.Euler(Next()*14-7,angle+Next()*23-11,Next()*18-9);
                var item=new GameObject("Sunken cargo "+cargo.Count,typeof(MeshFilter),typeof(MeshRenderer));
                item.transform.SetParent(parent,false);
                item.transform.localScale=part.scale*scale;
                item.transform.localRotation=rotation*part.rotation;
                item.GetComponent<MeshFilter>().sharedMesh=part.mesh;
                var renderer=item.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=part.material;
                var bounds=renderer.bounds;
                item.transform.position+=p-bounds.center-Vector3.up*(Next()*.25f*bounds.size.y);
                cargo.Add(p);
                for(int s=0;s<6;s++)
                {
                    float offset=Next()*5-2.5f;
                    var q=p-new Vector3(dx,0,-dz)*(1.33f+.85f*Next())+new Vector3(dz,0,dx)*offset;
                    if(!Safe(q.x,-q.z,4) || groundY(q.x,-q.z)>WaterLevel) continue;
                    Plank(q,Quaternion.Euler(0,along+Next()*81-40,0),.46f+.9f*Next(),.11f+.14f*Next(),
                        Color.Lerp(new Color(.13f,.069f,.032f),new Color(.39f,.27f,.15f),Next()));
                }
            }
            if(vertices.Count>0)
            {
                var mat=new Material(Shader.Find("OpenZ/TeamLit")) {name=port ? "Driftwood" : "Lava scree"};
                mat.SetFloat("_TeamMode",0); mat.SetFloat("_UseVertexColor",1); mat.SetFloat("_Smoothness",.13f);
                AddV5SceneryMesh(mat.name,vertices,indices,mat,null,colors);
            }
            Debug.Log($"[V7 banks] {mapId}: {stones} stones, {cargo.Count} containers, {planks} planks");
        }

        void ShadePalms(ZMapData map,OzAiTerrainV4.Bridge[] bridges)
        {
            // L02 has three ornamental palms in 72 x 90 cells. Thin only the baked
            // scenery layer. Simulation objects and their views never enter this list.
            int limit=Mathf.Max(1,Mathf.RoundToInt(map.width*map.height*3f/(72*90)));
            var palms=new List<MeshRenderer>();
            foreach(var root in gameObject.scene.GetRootGameObjects())
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
                if(r.transform.parent && r.transform.parent.name=="Biome scenery" &&
                    r.name.StartsWith("BODY_Palm",System.StringComparison.Ordinal)) palms.Add(r);
            var kept=new List<MeshRenderer>();
            while(kept.Count<limit)
            {
                MeshRenderer best=null;
                float high=float.NegativeInfinity;
                foreach(var candidate in palms)
                {
                    if(kept.Contains(candidate)) continue;
                    var p=candidate.transform.position;
                    float near=10000, water=10000, gap=10000;
                    foreach(var other in kept) near=Mathf.Min(near,Vector3.Distance(p,other.transform.position));
                    if(near<18) continue;
                    foreach(var bridge in bridges) gap=Mathf.Min(gap,bridge.DistanceOutsideApproaches(p.x,-p.z));
                    if(gap<1) continue;
                    int col=(int)(p.x*.5f), row=(int)(-p.z*.5f);
                    for(int j=Mathf.Max(0,row-5);j<=Mathf.Min(map.height-1,row+5);j++)
                    for(int i=Mathf.Max(0,col-5);i<=Mathf.Min(map.width-1,col+5);i++)
                        if(Water(map,j*map.width+i)) water=Mathf.Min(water,(col-i)*(col-i)+(row-j)*(row-j));
                    float score=Mathf.Min(near,75)*.18f-Mathf.Sqrt(water)*2-Mathf.Min(gap,30)*.16f;
                    if(score>high) { high=score; best=candidate; }
                }
                if(!best) break;
                kept.Add(best);
            }
            foreach(var palm in palms) if(!kept.Contains(palm)) palm.forceRenderingOff=true;
            var tinted=new Dictionary<Material,Material>();
            foreach(var r in kept)
            {
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                {
                    var original=mats[i];
                    if(!original || !original.HasProperty("_BaseColor")) continue;
                    if(!tinted.TryGetValue(original,out var mat))
                    {
                        mat=new Material(original);
                        mat.SetColor("_BaseColor",original.GetColor("_BaseColor")*new Color(.74f,.79f,.56f,1));
                        if(mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",.12f);
                        generated.Add(mat);
                        tinted[original]=mat;
                    }
                    mats[i]=mat;
                }
                r.sharedMaterials=mats;
            }
            Debug.Log($"[V7 palms] {mapId}: {kept.Count} of {palms.Count} palms, {tinted.Count} shaded materials");
        }
    }
}
