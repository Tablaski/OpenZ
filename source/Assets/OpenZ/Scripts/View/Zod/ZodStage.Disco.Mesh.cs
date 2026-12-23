                 
                                                                                
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        sealed class DiscoMesh
        {
            readonly ZodStage stage;
            readonly List<Vector3> pos = new List<Vector3>();
            readonly List<Vector3> normal = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly Dictionary<Material,List<int>> sub = new Dictionary<Material,List<int>>();
            public DiscoMesh(ZodStage stage) { this.stage=stage; }
            public int Count => pos.Count;
            public Vector3 Vertex(int i) => pos[i];
            public Vector3 origin;
            public Quaternion rotation=Quaternion.identity;
            public float scale=1f;
            public void At(Vector3 p,Quaternion q,float k=1f) { origin=p; rotation=q; scale=k; }
            Vector3 V(Vector3 p) => origin+rotation*(p*scale);
            List<int> Tri(Material m)
            {
                if (!sub.TryGetValue(m,out var list)) sub.Add(m,list=new List<int>());
                return list;
            }
            void Point(Vector3 p, Vector3 n, float u, float v)
            {
                pos.Add(V(p)); normal.Add(rotation*n); uv.Add(new Vector2(u,v));
            }
            static void Plane(List<int> t,int i,int j,int k,int l)
            {
                t.Add(i);t.Add(j);t.Add(k); t.Add(i);t.Add(k);t.Add(l);
            }
            public void Face(Material m,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                var t=Tri(m);
                int i=pos.Count;
                var n=Vector3.Cross(b-a,c-a).normalized;
                Point(a,n,0,0);Point(b,n,1,0);Point(c,n,1,1);Point(d,n,0,1);
                Plane(t,i,i+1,i+2,i+3);
            }
            public void Wedge(Material m, Vector3 a, Vector3 b, Vector3 c, float top=1f)
            {
                var t=Tri(m);
                int i=pos.Count;
                var n=Vector3.Cross(b-a,c-a).normalized;
                Point(a,n,0,0);Point(b,n,1,0);Point(c,n,0,top);
                t.Add(i);t.Add(i+1);t.Add(i+2);
            }
            public void Block(Material m,float x,float y,float z,float w,float h,float depth,float chamfer=0f)
            {
                var mid=new Vector3(x,y,z);
                int n=chamfer>0f?8:4;
                float a=w*.5f,b=h*.5f,d=depth*.5f;
                float r=Mathf.Min(chamfer,.92f*Mathf.Min(a,b));
                float line=Mathf.Min(.4f*d,.28f*r);
                Vector3 Edge(int index,float inset,float zz)
                {
                    int i=index%n;
                    float xx=a-inset, yy=b-inset;
                    if(n==4) return mid+new Vector3(i==0||i==3?-xx:xx,i<2?-yy:yy,zz);
                    float k=r-inset*.51f;
                    return mid+new Vector3(i==0||i==5?-xx+k:i==1||i==4?xx-k:i<4?xx:-xx,
                        i<2?-yy:i==2||i==7?-yy+k:i==3||i==6?yy-k:yy,zz);
                }
                for(int i=0;i<n;i++)
                {
                    var p=Edge(i,0,-d);
                    var q=Edge(i+1,0,-d);
                    var u=Edge(i,0,d-line);
                    var v=Edge(i+1,0,d-line);
                    Face(m,p,q,v,u);
                    var a0=Edge(i,line,d);
                    var b0=Edge(i+1,line,d);
                    if(line>0f) Face(m,u,v,b0,a0);
                    Wedge(m,mid+Vector3.forward*d,a0,b0);
                    Wedge(m,mid-Vector3.forward*d,q,p);
                }
            }

            // Revolve the cabinet lip, rubber roll surround and cone separately.
            // Profile runs from the centre to the outer rim, facing local +Z.
            public void Ring(Material m,Vector3 p,float inner,float z1,float outer,float z2,int count=32)
            {
                var list=Tri(m);
                int start=pos.Count;
                float l=Mathf.Sqrt((outer-inner)*(outer-inner)+(z2-z1)*(z2-z1));
                if(l<1e-6f)return;
                for(int i=0;i<=count;i++)
                {
                    float d=i*Mathf.PI*2/count;
                    var radial=new Vector3(Mathf.Cos(d),Mathf.Sin(d),0f);
                    var n=(radial*(z1-z2)+Vector3.forward*(outer-inner))/l;
                    Point(p+radial*inner+Vector3.forward*z1,n,i/(float)count,0);
                    Point(p+radial*outer+Vector3.forward*z2,n,i/(float)count,1);
                    int k=start+i*2;
                    if(i==0)continue;
                    list.Add(k-2);list.Add(k-1);list.Add(k+1);
                    if(inner>0f) { list.Add(k-2);list.Add(k+1);list.Add(k); }
                }
            }
            public void Dial(Material m,float x,float y,float z,float radius,float thickness,int n=16)
            {
                var p=new Vector3(x,y,z);
                Ring(m,p,0f,thickness,radius*.92f,thickness,n);
                Ring(m,p,radius*.92f,thickness,radius,thickness*.80f,n);
                Ring(m,p,radius,thickness*.80f,radius,0f,n);
            }
            public Transform Finish(Transform parent,string name)
            {
                var at=stage.DiscoNode(parent,name);
                var mesh=new Mesh {name=name,hideFlags=HideFlags.DontSave};
                if (pos.Count>65000) mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(pos);mesh.SetNormals(normal);mesh.SetUVs(0,uv);
                mesh.subMeshCount=sub.Count;
                var slots=new Material[sub.Count];
                int i=0;
                foreach(var kv in sub)
                {
                    slots[i]=kv.Key;
                    mesh.SetTriangles(kv.Value,i++,false);
                }
                mesh.RecalculateBounds();
                var f=at.gameObject.AddComponent<MeshFilter>();
                var rd=at.gameObject.AddComponent<MeshRenderer>();
                f.sharedMesh=mesh;
                rd.sharedMaterials=slots;
                rd.renderingLayerMask=1u<<LightLayerBit;
                rd.shadowCastingMode=ShadowCastingMode.Off;
                rd.receiveShadows=false;
                rd.lightProbeUsage=LightProbeUsage.Off;
                stage.discoOwned.Add(mesh);
                return at;
            }
        }

        Transform DiscoNode(Transform parent,string name)
        {
            var tr=new GameObject(name){layer=Layer}.transform;
            tr.SetParent(parent,false);
            return tr;
        }
    }
}
