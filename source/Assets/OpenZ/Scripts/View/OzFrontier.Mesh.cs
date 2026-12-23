using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        // Faceted surfaces share one buffer per patch. Soft gradients run up faces while
        // their normals stay separate. No per-stone behaviours, lights or game objects.
        sealed class Batch
        {
            public readonly List<Vector3> v = new List<Vector3>(4096);
            public readonly List<Vector3> n = new List<Vector3>(4096);
            public readonly List<Color32> c = new List<Color32>(4096);
            public readonly List<Vector2> uv = new List<Vector2>(4096);
            public readonly List<int> indices = new List<int>(6144);
            public void Clear() { v.Clear(); n.Clear(); c.Clear(); uv.Clear(); indices.Clear(); }
            public int Push(Vector3 pt, Vector3 normal, Color tint, Vector2 tex)
            {
                v.Add(pt); n.Add(normal); c.Add(tint); uv.Add(tex);
                return v.Count-1;
            }
            public void QuadIds(int a, int b, int d, int e)
            {
                indices.Add(a); indices.Add(b); indices.Add(d);
                indices.Add(d); indices.Add(e); indices.Add(a);
            }
            public void Tri(Vector3 a, Vector3 b, Vector3 d, Color tint) => Tri(a,b,d,tint,tint,tint);
            public void Tri(Vector3 a, Vector3 b, Vector3 d, Color ta, Color tb, Color td)
            {
                Vector3 normal = Vector3.Cross(b-a,d-a).normalized;
                indices.Add(Push(a,normal,ta, Vector2.zero));
                indices.Add(Push(b,normal,tb, Vector2.right));
                indices.Add(Push(d,normal,td, Vector2.up));
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color tint) => Quad(a,b,d,e,tint,tint);
            public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color low, Color high)
            {
                Vector3 normal = Vector3.Cross(d-a, e-b).normalized;
                int start = Push(a,normal,low,Vector2.zero);
                Push(b,normal,high,Vector2.up);
                Push(d,normal,high,Vector2.one);
                Push(e,normal,low,Vector2.right);
                QuadIds(start,start+1,start+2,start+3);
            }
            public void Box(Vector3 o, float x, float y, float z, Color tint) =>
                Box(o, Vector3.right*(.5f*x), Vector3.up*(.5f*y), Vector3.forward*(.5f*z), tint);
            public void Box(Vector3 o, Vector3 x, Vector3 y, Vector3 z, Color tint)
            {
                var a = o-x-y-z; var b = o+x-y-z; var d = o+x-y+z; var e = o-x-y+z;
                var m = a+2*y; var l = b+2*y; var g = d+2*y; var h = e+2*y;
                Quad(a,m,l,b,tint); Quad(b,l,g,d,tint);
                Quad(d,g,h,e,tint); Quad(e,h,m,a,tint);
                Quad(m,h,g,l,tint); Quad(a,b,d,e,tint);
            }
            public void Rail(Vector3 a, Vector3 b, float w, float depth, Color tint)
            {
                var ax=(b-a).normalized;
                var side=Vector3.Cross(ax, Mathf.Abs(ax.y)>.96f ? Vector3.right : Vector3.up).normalized;
                var top=Vector3.Cross(side,ax);
                Box(.5f*(a+b),.5f*(b-a),.5f*depth*top,.5f*w*side,tint);
            }
            public void Stack(Vector3 p, float h, float r0, float r1, int sides, Color tint, bool cap = true, float phase=0)
            {
                var dir = Axis(phase);
                for (int k = 1; k <= sides; ++k)
                {
                    var next = Axis(phase+k*tau/sides);
                    var a = p + dir*r0; var b = p + Up(h)+dir*r1;
                    var d = p + Up(h) + next*r1; var e = p + next*r0;
                    Quad(a,b,d,e,tint);
                    if (cap) Tri(p+Up(h),d,b,tint);
                    dir = next;
                }
            }
        }

        // The large opaque landscape buffers often span all four corners of the level.
        // Group their original triangles by centroid so neither the camera nor any shadow
        // cascade has to submit an entire mountain range to draw its nearest edge.
        // Leave dynamic meshes, colliders and every interactive object unchanged.
        void FlushScenery(Batch source, string name, Material mat, bool shadow=true)
        {
            int count=source.indices.Count/3;
            if(count<56000)
            {
                Flush(source,name,mat,shadow);
                return;
            }

            var heads=new Dictionary<Vector2Int,int>(96);
            var next=new int[count];
            const float scale=1f/(3f*54f);
            var tri=source.indices;
            var point=source.v;
            // Link backwards to retain author order within each patch.
            for(int i=count-1;i>=0;--i)
            {
                int t=3*i;
                var p=point[tri[t]]+point[tri[t+1]]+point[tri[t+2]];
                var key=new Vector2Int(Mathf.FloorToInt(p.x*scale),Mathf.FloorToInt(p.z*scale));
                next[i]=heads.TryGetValue(key,out var prev)?prev:-1;
                heads[key]=i;
            }
            var stamp=new int[point.Count];
            var dest=new int[point.Count];
            var tile=new Batch();
            int id=0;
            foreach(var head in heads)
            {
                ++id;
                for(int i=head.Value;i>=0;i=next[i])
                {
                    int end=i*3+3;
                    for(int t=end-3;t<end;++t)
                    {
                        int index=tri[t];
                        if(stamp[index]!=id)
                        {
                            stamp[index]=id;
                            dest[index]=tile.v.Count;
                            tile.v.Add(point[index]);
                            tile.n.Add(source.n[index]);
                            tile.c.Add(source.c[index]);
                            tile.uv.Add(source.uv[index]);
                        }
                        tile.indices.Add(dest[index]);
                    }
                }
                Flush(tile,name,mat,shadow);
            }
            source.Clear();
        }

        GameObject Flush(Batch mesh, string name, Material mat, bool shadow=true, bool cpu=false, Transform parent=null)
        {
            if (mesh.v.Count == 0) return null;
            var m = Own(new Mesh { name=name, indexFormat=mesh.v.Count>65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
            m.SetVertices(mesh.v); m.SetNormals(mesh.n); m.SetColors(mesh.c); m.SetUVs(0, mesh.uv);
            m.SetTriangles(mesh.indices,0,true);
            if (!cpu&&!Measure) m.UploadMeshData(true);
            VertexCount += mesh.v.Count; Tris += mesh.indices.Count/3; Draws++;
            var go = new GameObject(name) { hideFlags=HideFlags.DontSave };
            go.transform.SetParent(parent ? parent : scenery.transform,false);
            owner?.Include(go);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
#if UNITY_EDITOR
            if(Shore704.Requested)Shore704.Tide(mr,mesh.v,mesh.indices);
#endif
            mesh.Clear();
            return go;
        }
    }
}
