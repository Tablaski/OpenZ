using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace OpenZ
{
    // One imported item can own drawn geometry in several batches (e.g. the hut,
    // a separate lamp, a fire quad and a footprint). Only the rules may retire
    // such an item. Incidental bank foliage has no path tile or hit points.
    public sealed partial class OzFrontier
    {
        sealed class Site
        {
            public Vector3 foot;
            public string kind;
            public LooseCrown crown;
            public float radius,height;
            public bool gone;
            public readonly List<(Mesh mesh,int start,int count)> cuts=new List<(Mesh,int,int)>(2);
            public List<GameObject> pieces;
            public void Include(GameObject go)
            {
                if(pieces==null)pieces=new List<GameObject>(2);
                pieces.Add(go);
            }
        }
        sealed class Cluster
        {
            public readonly List<CombineInstance> draws=new List<CombineInstance>(12);
            public readonly List<(Site site,int start,int n)> spans=new List<(Site,int,int)>();
            public int nextIndex;
        }

        // Stable key from the imported chart, not object order or scene names.
        readonly Dictionary<(int x,int y,int oid),Site> sites=new Dictionary<(int,int,int),Site>();
        readonly Dictionary<(int x,int z),List<Site>> undergrowth=new Dictionary<(int,int),List<Site>>();
        readonly Dictionary<int,Site> lightOwners=new Dictionary<int,Site>();
        readonly Dictionary<int,Site> shadowOwners=new Dictionary<int,Site>();
        readonly Dictionary<int,Site> smokeOwners=new Dictionary<int,Site>();
        Site owner;
        Texture2D groundLight;
        byte[] baked;
        bool lightsDirty;
        double nextContact;
        int fromLamp,fromShade,fromSmoke;
        int[] empty32;
        ushort[] empty16;
        public int LiveSites {get;private set;}
        public int FallenBrush {get;private set;}

        // Roosts and burrows must be on dry, navigable ground OUTSIDE the
        // actual walls, including the tunnel on a rotated igloo.
        readonly Dictionary<(int,int),List<Site>> roostBounds=new Dictionary<(int,int),List<Site>>();
        void MarkShelter(Site site)
        {
            var c=GroveKey(site.foot);
            for(int dx=-1;dx<=1;dx++)for(int dz=-1;dz<=1;dz++)
            {
                var cell=(c.Item1+dx,c.Item2+dz);
                if(!roostBounds.TryGetValue(cell,out var group))roostBounds.Add(cell,group=new List<Site>());
                group.Add(site);
            }
        }
        internal static bool ShelterAt(float x,float z)
        {
            var f=Active;
            if(!f || f.roostBounds.Count==0 || !f.roostBounds.TryGetValue(GroveKey(P(x,0,z)),out var group))return false;
            foreach(var site in group)
            {
                var a=site.foot;
                if(!site.gone && (x-a.x)*(x-a.x)+(z-a.z)*(z-a.z)<(f.winter?7.84f:6.25f))return true;
            }
            return false;
        }
        internal static bool RestingPlace(ZGame g, Vector3 from, out Vector3 spot)
        {
            spot=from;
            var f=Active;
            if(!f || !f.Ready || f.level!=g.level)return false;
            float phase=(from.x*13f+from.z*7f)*.187f;
            for(int k=0;k<48;k++)
            {
                var a=from+Axis(phase+k*2.399963f)*(3.17f+k*.082f);
                if(a.x<=1f||a.x>=f.W-1||a.z>=-1||a.z<=-f.H+1 || ShelterAt(a.x,a.z))continue;
                int x=FloorToInt(a.x*.5f),y=FloorToInt(-a.z*.5f);
                if(!g.World.Path.TilePassable(x,y,true) || !f.Dry(a.x,a.z,.46f) ||
                   f.ReserveSpan(a.x,a.z,1.12f) || f.Road(a.x,a.z))continue;
                a.y=g.GroundY(a.x,a.z);
                if(a.y<-.31f||a.y>1.92f)continue;
                spot=a;
                return true;
            }
            return false;
        }

        void BeginSite(Site item)
        {
            owner=item;
            fromLamp=flares.Count; fromShade=shadeAnchors.Count; fromSmoke=particles.Count;
        }
        void EndSite()
        {
            if(owner==null)return;
            for(int i=fromLamp;i<flares.Count;i++)lightOwners[i]=owner;
            for(int i=fromShade;i<shadeAnchors.Count;i++)shadowOwners[i]=owner;
            for(int i=fromSmoke;i<particles.Count;i++)smokeOwners[i]=owner;
            owner=null;
        }
        static (int,int) GroveKey(Vector3 p)=>(FloorToInt(p.x/8f),FloorToInt(-p.z/8f));

        // No ID allocation in the simulation. Keep the existing scattering seed,
        // placement and draw batching. No per-tree behaviour or collider.
        bool BeginBrush(string key, Vector3 p, float extent)
        {
            if(owner!=null || extent<.9f || p.x<0||p.z>0||p.x>=W||-p.z>=H||p.y>2.45f)return false;
            switch(key)
            {
                case "berries": case "bush": case "fan": case "clump": case "banana":
                case "fern": case "tuft": case "pineA": case "pineB": case "small":
                case "mangrove": case "fallen": case "cargoA": case "cargoB":
                case "lantern": case "stake": case "reed": case "reeds": case "boulders": case "drift": break;
                default: return false;
            }
            var item = new Site{foot=p,kind=key,height=extent,radius=Clamp(.18f*extent,.22f,.81f)};
            if(!undergrowth.TryGetValue(GroveKey(p),out var list))undergrowth[GroveKey(p)]=list=new List<Site>();
            list.Add(item);
            BeginSite(item);
            return true;
        }

        // Set only this draw's triangles degenerate. The neighbours, draw count,
        // index offsets and mesh bounds stay intact, even after successive hits.
        void ClearSpan(Mesh mesh,int offset,int count)
        {
            if(!mesh||count<=0)return;
            const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
            const int chunk=4096;
            bool small=mesh.indexFormat==IndexFormat.UInt16;
            if(small)empty16??=new ushort[chunk]; else empty32??=new int[chunk];
            for(int i=0;i<count;i+=chunk)
            {
                int n=Min(chunk,count-i);
                if(small)mesh.SetIndexBufferData(empty16,0,offset+i,n,flags);
                else mesh.SetIndexBufferData(empty32,0,offset+i,n,flags);
            }
        }
        void Hide(Site item)
        {
            if(item.gone)return;
            item.gone=true;
            foreach(var r in item.cuts)ClearSpan(r.mesh,r.start,r.count);
            if(item.pieces!=null)foreach(var go in item.pieces)if(go)go.SetActive(false);
            lightsDirty=true;
        }

        // These are the map's original destroyable items. They already receive a
        // normal death, rubble missile and path release. Never inflict damage here.
        internal static bool Collapse(ZGame game,ZObject o)
        {
            var f=Active;
            if(!f || !game || !f.Ready || game.level!=f.level || o?.Source==null || o.Kind!=ZKind.MapItem)return false;
            var m=o.Source;
            if(!f.sites.TryGetValue((m.x,m.y,m.oid),out var item))return false;
            if(item.gone)return true;
            f.Hide(item); f.LiveSites--;
            game.HideStatic(o.Id);
            var p=item.foot;
            var c=p+Up(o.Type=="hut"?.89f:.56f);
            bool timber=f.tropical&&m.oid!=22;
            f.Shatter(item,o.Id,o.Type=="hut",timber,false);
            string sound=timber?"dst_debris_wood":f.port?"dst_debris_metal":"dst_debris_concrete";
            if(AudioDirector.Has(sound))AudioDirector.Fire(sound,c,o.Id,.92f,.97f);
            if(timber && o.Type=="hut")
                L16Pyramid.Named("dst_l16_hut_collapse",(o.Id&1)==0?"OpenZ/Audio/Sfx/L16/sd_hut_collapse_a":"OpenZ/Audio/Sfx/L16/sd_hut_collapse_b",c,.77f);
            if(!f.winter)ScorchDecals.Add(p,1.44f,ScorchKind.Explosion);
            return true;
        }
        internal static bool SiteBox(ZObject o,out Vector3 p,out float rad,out float h)
        {
            var f=Active;
            p=default;rad=h=0;
            if(!f||o?.Source==null||o.Kind!=ZKind.MapItem||!o.IsDestroyableImpass)return false;
            var m=o.Source;
            if(!f.sites.TryGetValue((m.x,m.y,m.oid),out var item)||item.gone)return false;
            p=item.foot;rad=item.radius;h=item.height;return true;
        }

        void BrushAt(Vector3 p,float reach,bool rolling)
        {
            if(undergrowth.Count==0)return;
            float margin=reach+.82f;
            int x0=FloorToInt((p.x-margin)/8),x1=FloorToInt((p.x+margin)/8);
            int y0=FloorToInt((-p.z-margin)/8),y1=FloorToInt((-p.z+margin)/8);
            for(int x=x0;x<=x1;x++)for(int y=y0;y<=y1;y++)
            {
                if(!undergrowth.TryGetValue((x,y),out var list))continue;
                for(int i=list.Count-1;i>=0;i--)
                {
                    var item=list[i];
                    var d=p-item.foot;
                    float r=reach+item.radius;
                    if(d.x*d.x+d.z*d.z>r*r || Abs(d.y)>(rolling?2.4f:3.1f))continue;
                    TipTree(item,p); Hide(item); list.RemoveAt(i);FallenBrush++;
                    Shatter(item,(int)(item.foot.x*31f+item.foot.z*503f),false,item.kind=="fallen"||item.kind=="stake"||item.kind=="lantern"&&!port||item.crown!=null,true);
                    
                }
            }
        }
        void Scatter(Vector3 p,float force)
        {
            if(Ready&&this==Active&&force>0f)BrushAt(p,Clamp(force*1.72f,.55f,7.44f),false);
        }
        internal static void HitBrush(Vector3 p)
        {
            var f=Active;
            if(f&&f.Ready)f.BrushAt(p,.55f,false);
        }
                                                                         
                                                                    
        internal static void AfterContacts(ZGame game)
        {
            var f=Active;
            if(f && f.Ready && f.isActiveAndEnabled && f.level==game.level)f.SiteTick();
        }
        void SiteTick()
        {
            var g=ZGame.I;
            if((undergrowth.Count>0 || chips?.Count>0) && g && !g.paused && g.World!=null && g.level==level && g.World.Time>=nextContact)
            {
                nextContact=g.World.Time+.082;
                foreach(var v in g.World.Objects)
                {
                    if(v.Kind!=ZKind.Vehicle||v.Destroyed||v.KillAt>=0||v.ShuttleAirborne||v.Drivers.Count==0||
                        !ZPathing.Moving(v)||v.RealMoveSpeed<=0||v.PathHeld)continue;
                    var at=ZGame.PxToWorld(v.CenterX,v.CenterY);
                    var radius=(float)ZPathing.VehicleRadiusOf(v.Type);
                    BrushAt(at,Clamp(radius*.095f,.71f,1.72f),true);
                    if(chips?.Count>0)
                        PressDebris(at,new Vector3(v.Dx,0,-v.Dy).normalized,radius*.123f);
                }
            }
            if(falling!=null && falling.Count!=0)FallingTick(g && !g.paused ? Time.deltaTime:0f);
            if(chips!=null && chips.Count>0 && g && !g.paused)
                DebrisTick(Time.deltaTime);
            if(lightsDirty && groundLight)
            {
                lightsDirty=false;
                PaintLamps();
            }
        }
#if UNITY_EDITOR
        public int ActiveParticles => (falling?.Count??0)+(chips?.Count??0);
        public bool FindTestBrush(out Vector3 center,out string type)
        {
            center=Vector3.zero;type="";
            float best=-1f;
            foreach(var group in undergrowth.Values)foreach(var a in group)
            {
                if(a.gone||a.foot.x<6||a.foot.z>-6||a.foot.x>W-6||a.foot.z<-H+6)continue;
                if(a.kind!="lantern" && !Dry(a.foot.x,a.foot.z,.03f))continue;
                Vector3 c=a.foot;
                float gap=9f;
                foreach(var test in undergrowth.Values)foreach(var other in test)
                {
                    if(a==other||other.gone)continue;
                    gap=Min(gap,(other.foot-c).magnitude-other.radius);
                }
                foreach(var t in sites.Values)if(!t.gone)gap=Min(gap,(c-t.foot).magnitude-t.radius);
                if(gap<.78f)continue;
                float open=12;
                for(int k=0;k<8;k++)
                {
                    var q=c+Axis(k*PI*.25f)*3.21f;
                    if(!Dry(q.x,q.z,.01f))open-=.75f;
                    if(Height(q.x,q.z)-c.y>1.3f)open-=1.4f;
                }
                float ease=Min(Field(c.x,c.z,2),Field(c.x,c.z,3));
                float score=2f*Min(6f,a.height)+open+.3f*gap+Min(7f,ease)*4f+(a.crown!=null?42:0)+(a.kind=="lantern"&&port?35:0);
                if(score<=best)continue;
                best=score;center=a.foot;type=$"{a.kind} height={a.height:F2} crown={a.crown!=null} gap={gap:F2}";
            }
            return best>=0;
        }
        public string ProbeHit(Vector3 point)
        {
            int before=FallenBrush,n=LiveSites;
            HitBrush(point);
            if(FallenBrush!=before+1 || n!=LiveSites)throw new System.Exception("Hit did not remove the decorative plant in isolation");
            return $"Direct contact removed {FallenBrush-before}, registered sites unaffected {n}";
        }
        public string SiteAudit(ZGame g)
        {
            int n=0,spent=0,subsets=0,pieces=0,lamps=0;
            foreach(var o in g.World.Objects)
            {
                if(o.Kind!=ZKind.MapItem || o.Destroyed || o.Source==null ||
                    !(o.Type=="hut"||o.Type.StartsWith("map_object",System.StringComparison.Ordinal)) || g.World.IsTreeTile(o))continue;
                if(!sites.TryGetValue((o.Source.x,o.Source.y,o.Source.oid),out var site)||site.gone)
                    throw new System.Exception($"Dangling site {o.Type} {o.Id} at {o.Source.x},{o.Source.y}");
                n++;
            }
            foreach(var site in sites.Values)
            {
                if(site.gone)spent++;
                if(site.cuts.Count==0 && site.pieces==null)throw new System.Exception("Undrawn site "+site.foot);
                if(site.pieces!=null)foreach(var piece in site.pieces)
                {
                    if(!piece||piece.activeInHierarchy==site.gone)throw new System.Exception("Site state "+site.kind+" "+site.foot);
                    pieces++;
                }
                foreach(var span in site.cuts)
                {
                    subsets++;
                    if(!span.mesh.isReadable||span.count<=0)throw new System.Exception("Missing index buffer");
                    using var data=Mesh.AcquireReadOnlyMeshData(span.mesh);
                    bool clear=true;
                    if(span.mesh.indexFormat==IndexFormat.UInt16)
                    {
                        var ix=data[0].GetIndexData<ushort>();
                        for(int i=span.start;i<span.start+span.count;i++)if(ix[i]!=0){clear=false;break;}
                    }
                    else
                    {
                        var ix=data[0].GetIndexData<int>();
                        for(int i=span.start;i<span.start+span.count;i++)if(ix[i]!=0){clear=false;break;}
                    }
                    if(clear!=site.gone)throw new System.Exception("Wrong draw "+site.kind+" "+site.foot);
                }
            }
            foreach(var entry in lightOwners)if(!entry.Value.gone)lamps++;
            if(n!=LiveSites || spent+n!=sites.Count)throw new System.Exception($"Site count {n} live {LiveSites} spent {spent}/{sites.Count}");
            return $"Sites {n} live, {spent} broken. {subsets} index ranges {pieces} pieces, lamps {lamps}/{lightOwners.Count}, brush down {FallenBrush}, active fragments {chips?.Count??0}";
        }
#endif
        void ClearSites()
        {
            FxManager.Exploded-=Scatter;
            owner=null; groundLight=null;baked=null;lightsDirty=false;nextContact=0;
            sites.Clear();undergrowth.Clear();roostBounds.Clear();shadowOwners.Clear();smokeOwners.Clear();lightOwners.Clear();
            LiveSites=FallenBrush=nextChip=0;
            stems=coals=null;stakes.Clear();falling=null;folded.Clear();
            chips=null;chipsDraw=hazeDraw=null;chipMesh=hazeMesh=null;hazeMat=null;
            shadeAnchors.Clear();
        }
    }
}
