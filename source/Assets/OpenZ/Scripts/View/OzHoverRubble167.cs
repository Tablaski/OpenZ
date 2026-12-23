using System.Collections.Generic;
using System.Runtime.CompilerServices;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    // The broken city deck has no walk collider. Its loose beams and skewed
    // plates can still meet the skirt above the rendered river. This only
    // supplies a lower bound to the existing hover suspension.
    internal static class OzHoverRubble167
    {
        const float Cell=.25f;
        const float Radius=6.1f; // max skirt diagonal 2.56 + 0.30 corner allowance + 3.0 falloff
        static readonly ConditionalWeakTable<ZGame,Cache> maps=new ConditionalWeakTable<ZGame,Cache>();
        static readonly ConditionalWeakTable<ZGame,Cache>.CreateValueCallback create=Build;
        static Cache Build(ZGame game)=>new Cache(game);

        internal static float Clearance(ZGame game,Vector3 p,Vector3 forward,Vector3 right,
            float floor,float lift,float bank,float pitch)
        {
            if(game.level!=OzCity.Finale || game.World==null)return floor;
            var cache=maps.GetValue(game,create);
            if(!ReferenceEquals(cache.world,game.World))
            {
                maps.Remove(game);
                cache=maps.GetValue(game,create);
            }
            float top=floor;
            foreach(var s in cache.spans)
            {
                if(!s.bridge.Destroyed || Mathf.Abs(p.x-s.mid.x)>s.rx || Mathf.Abs(p.z-s.mid.z)>s.rz)continue;
                if(!s.art)
                {
                    if(!game.StaticViews.TryGetValue(s.bridge.Id,out var anchor) || !anchor)continue;
                    var t=anchor.transform;
                    s.art=s.bridge.Source.health_percent<=0?t:(t.parent?t.parent.Find(anchor.name+"_destroyed"):null);
                    s.samples=null;
                }
                if(!s.art || !s.art.gameObject.activeInHierarchy)continue;
                if(s.samples==null)s.samples=cache.Place(s);
                // The skirt can strafe while facing another direction. Work
                // in the actual yaw frame, allow for sway and sprung lean.
                float pad=.024f+lift*(.12f+.036f*Mathf.Abs(pitch)+.0271f*Mathf.Abs(bank));
                float shoulder=.18f+.12f*lift;
                const float lead=3f;
                float reach=lead+shoulder,reach2=reach*reach;
                var roof=s.samples;
                for(int i=0;i<roof.Length;i++)
                {
                    float y=roof[i].y+pad;
                    if(y<=top)continue;
                    float x=roof[i].x-p.x,z=roof[i].z-p.z;
                    float dx=Mathf.Abs(x*right.x+z*right.z)-OzHovercraftView.HalfWidth;
                    if(dx>=reach)continue;
                    float dz=Mathf.Abs(x*forward.x+z*forward.z)-OzHovercraftView.HalfLength;
                    if(dz>=reach)continue;
                    dx=Mathf.Max(0,dx);dz=Mathf.Max(0,dz);
                    float d2=dx*dx+dz*dz;
                    if(d2>=reach2)continue;
                    if(d2<=shoulder*shoulder){top=y;continue;}
                    float gap=Mathf.Sqrt(d2)-shoulder;
                    float u=1f-gap/lead;
                    float blend=u*u*(3f-2f*u);
                    if(lift<1f)
                    {
                        // Crossfade the two supports as the fan winds down.
                        // Shrinking one radius snaps at a tall, narrow post.
                        float v=Mathf.Clamp01(1f-gap/.22f);
                        blend=Mathf.LerpUnclamped(v*v*(3f-2f*v),blend,lift);
                    }
                    top=Mathf.Max(top,floor+(y-floor)*blend);
                }
            }
            return top;
        }

        sealed class Span
        {
            internal ZObject bridge;
            internal Vector3 mid;
            internal float rx,rz;
            internal Transform art;
            internal Vector3[] samples;
        }

        // Per-match, lazily read each of the two immutable destroyed prefab
        // families once. No material changes, mesh instances or scene probes.
        sealed class Cache
        {
            internal readonly ZWorld world;
            internal readonly List<Span> spans=new List<Span>(8);
            Vector3[] shortRoof,longRoof;

            internal Cache(ZGame game)
            {
                world=game.World;
                foreach(var b in world.Objects)
                {
                    if(!b.IsBridge || b.Source==null)continue;
                    spans.Add(new Span {bridge=b,mid=game.CenterWorld(b,false),
                        rx=Radius+1f+b.WidthPix/16f,rz=Radius+1f+b.HeightPix/16f});
                }
            }

            internal Vector3[] Place(Span s)
            {
                bool full=OzBridgeKit.Long(OzCity.Finale,OzBridgeKit.Tiles(s.bridge));
                var src=full?longRoof:shortRoof;
                if(src==null)
                {
                    src=Roof(s.art);
                    if(full)longRoof=src;else shortRoof=src;
                }
                var placed=new Vector3[src.Length];
                var matrix=s.art.localToWorldMatrix;
                for(int i=0;i<src.Length;i++)placed[i]=matrix.MultiplyPoint3x4(src[i]);
                return placed;
            }
        }

        static Vector3[] Roof(Transform root)
        {
            // Local space of the authored 12/24 m deck. The quarter-metre
            // cells include triangle interiors, even broad flat plates with
            // no vertices near their centre. The upper bound is conservative.
            const int nx=40,nz=104;
            var field=new float[nx*nz];
            for(int i=0;i<field.Length;i++)field[i]=float.NegativeInfinity;
            var vertices=new List<Vector3>();
            var indices=new List<int>();
            foreach(var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var m=mf.sharedMesh;
                // A fog or foreground fade must not poison the shared template.
                if(!m || !m.isReadable || !mf.name.StartsWith("BRGZ_city_",System.StringComparison.Ordinal))continue;
                var M=root.worldToLocalMatrix*mf.transform.localToWorldMatrix;
                m.GetVertices(vertices);
                for(int i=0;i<vertices.Count;i++)vertices[i]=M.MultiplyPoint3x4(vertices[i]);
                for(int sub=0;sub<m.subMeshCount;sub++)
                {
                    if(m.GetTopology(sub)!=MeshTopology.Triangles)continue;
                    m.GetTriangles(indices,sub);
                    for(int i=0;i+2<indices.Count;i+=3)
                    {
                        var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
                        var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
                        int x0=Mathf.Max(0,nx/2+Mathf.FloorToInt(lo.x/Cell));
                        int z0=Mathf.Max(0,nz/2+Mathf.FloorToInt(lo.z/Cell));
                        int x1=Mathf.Min(nx-1,nx/2+Mathf.FloorToInt(hi.x/Cell));
                        int z1=Mathf.Min(nz-1,nz/2+Mathf.FloorToInt(hi.z/Cell));
                        for(int z=z0;z<=z1;z++)
                        for(int x=x0;x<=x1;x++)
                            if(hi.y>field[z*nx+x])field[z*nx+x]=hi.y;
                    }
                }
            }
            int count=0;
            foreach(float y in field)if(!float.IsNegativeInfinity(y))count++;
            var samples=new Vector3[count];
            count=0;
            for(int z=0;z<nz;z++)
            for(int x=0;x<nx;x++)
            {
                float y=field[z*nx+x];
                if(!float.IsNegativeInfinity(y))
                    samples[count++]=new Vector3((x+.5f-nx/2)*Cell,y,(z+.5f-nz/2)*Cell);
            }
            return samples;
        }
    }
}
