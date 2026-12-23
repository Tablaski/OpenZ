#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using static UnityEngine.Mathf;

namespace OpenZ
{
    // Baked into the scene beside the exterior refit. Only supply new
    // render meshes. Leave prop IDs, colliders and break scripts intact.
    static class OzSaguaro
    {
        public static void Settle(Scene scene)
        {
            var cache=new Dictionary<(Mesh,int,bool),Mesh>();
            var batch=new List<MeshFilter>();
            foreach(var root in scene.GetRootGameObjects())
            {
                if(root.name!="ZodObjects" && root.name!="Environment" && root.name!="L01_AirService")continue;
                root.GetComponentsInChildren<MeshFilter>(true,batch);
                foreach(var f in batch)
                {
                    bool margin=f.name.StartsWith("Saguaro_",System.StringComparison.Ordinal);
                    if(!margin && !f.name.Contains("Cactus_group_"))continue;
                    var m=f.sharedMesh;
                    if(!m || m.name.EndsWith("_Ribbed",System.StringComparison.Ordinal) ||
                       !f.TryGetComponent<MeshRenderer>(out var r) || !r.sharedMaterial ||
                       !r.sharedMaterial.name.StartsWith("DV3_BatchedPalette",System.StringComparison.Ordinal))continue;
                    Vector3 up=f.transform.InverseTransformDirection(Vector3.up);
                    if(Abs(up.z)<.999f || m.bounds.size.z<.65f)continue;
                    Vector3 p=f.transform.position;
                    int seed=Abs(RoundToInt(p.x*7+p.z*31))%4;
                    var key=(m,seed,margin);
                    if(!cache.TryGetValue(key,out var fresh))
                    {
                        fresh=new Column(seed,margin).Finish(m,up.z<0f);
                        cache[key]=fresh;
                    }
                    f.sharedMesh=fresh;
                }
            }
        }

        sealed class Column
        {
            const int Sides=16;
            readonly List<Vector3> pos=new List<Vector3>(640);
            readonly List<Color32> tint=new List<Color32>(640);
            readonly List<int> tri=new List<int>(2600);
            readonly int seed;
            readonly float sun;
            public Column(int seed,bool margin)
            {this.seed=seed;sun=margin?.91f:.865f;}

            int Ring(Vector3 center,float radius,float lean,float light,float phase)
            {
                int start=pos.Count;
                var side=new Vector3(Cos(lean),-Sin(lean),0);
                for(int i=0;i<Sides;i++)
                {
                    float a=2*PI*i/Sides+phase;
                    bool rib=(i&1)==0;
                    var dir=side*Cos(a)+Vector3.forward*Sin(a);
                    pos.Add(center+dir*(radius*(rib?1f:.905f)));
                    float value=sun*light*(rib?1.06f:.84f)*(1f+.064f*Sin(a*3+seed));
                    var c=Color.Lerp(new Color(.49f,.455f,.29f),new Color(.392f+seed*.018f,.614f,.385f),Clamp01(center.y*5f));
                    c=Color.Lerp(c,new Color(.67f,.715f,.394f),Clamp01((light-1f)*2f));
                    c*=value;c.a=1;tint.Add(c);
                }
                return start;
            }
            void Link(int from,int to)
            {
                for(int i=0;i<Sides;i++)
                {
                    int j=(i+1)%Sides;
                    tri.Add(from+i);tri.Add(to+i);tri.Add(from+j);
                    tri.Add(from+j);tri.Add(to+i);tri.Add(to+j);
                }
            }
            // Only enough detail to read on the close pass. Model the
            // areoles on the bright ribs so they follow the bent stem.
            void Pip(Vector3 c,Vector3 u,Vector3 v,Vector3 h,Color32 low,Color32 high)
            {
                int s=pos.Count;
                pos.Add(c-u);pos.Add(c+v);pos.Add(c+u);pos.Add(c-v);
                pos.Add(c+h);pos.Add(c-h*.76f);
                tint.Add(low);tint.Add(high);tint.Add(low);tint.Add(low);tint.Add(high);tint.Add(low);
                for(int j=0;j<4;j++)
                {
                    int a=s+j,b=s+(j+1)%4;
                    tri.Add(a);tri.Add(s+4);tri.Add(b);
                    tri.Add(b);tri.Add(s+5);tri.Add(a);
                }
            }
            void Touches(int start,int end,float size)
            {
                for(int j=0;j<Sides;j+=2)
                {
                    var p=pos[start+j];var q=pos[end+j];
                    int count=FloorToInt((q-p).magnitude/(size*1.04f));
                    if(count<1)continue;
                    var tangent=(pos[start+(j+1)%Sides]-pos[start+(j+Sides-1)%Sides]).normalized;
                    var along=(q-p).normalized;var normal=Vector3.Cross(along,tangent);
                    for(int i=0;i<count;i++)
                    {
                        float t=(i+(((j&2)==2)?.36f:.68f))/count;
                        float r=size*(.091f+.024f*Sin((j+seed)*7.82f+i));
                        Pip(Vector3.Lerp(p,q,t),along*(r*1.5f),tangent*r,normal*r,
                            new Color32(101,90,54,255),new Color32(190,179,114,255));
                    }
                }
            }
            void Skin(Vector3 origin,float size, float top,float bend,float direction,float phase)
            {
                int last=-1;
                void Row(float x,float y,float a,float k,float brightness)
                {
                    Vector3 c=origin+new Vector3(x*direction,y,0);
                    int next=Ring(c,k*size,a*direction,brightness,phase+.1f*y);
                    if(last>=0)
                    {
                        Link(last,next);
                        if(k>.80f && brightness>.84f && (direction==0 || direction>0))Touches(last,next,size);
                    }
                    last=next;
                }
                if(direction!=0)
                {
                    Row(0,0,PI*.5f,.77f,.73f);
                    Row(.51f*bend,.025f*bend,1.36f,.91f,.86f);
                    Row(.78f*bend,.18f*bend,.92f,.98f,.94f);
                    Row(.95f*bend,.42f*bend,.34f,1f,.96f);
                    Row(bend,.71f*bend,.02f,1f,.97f);
                }
                else
                {
                    Row(0,-.05f,0,.98f,.59f);
                    Row(0,.082f,0,1.03f,.79f);
                    Row(0,.31f,0,.98f,.91f);
                    Row(.007f,.63f,0,1.04f,.97f);
                }
                Row(bend,top-1.6f*size,0,.93f,1f);
                Row(bend,top-.69f*size,0,.89f,1.04f);
                Row(bend,top-.22f*size,0,.64f,1.1f);
                Row(bend,top,0,.23f,1.15f);
                if(seed==2 && direction!=0 || seed==0 && direction==0)
                {
                    for(int i=0;i<3;i++)
                    {
                        float a=i*PI*.667f+.2f;
                        Vector3 rad=new Vector3(Cos(a),0,Sin(a)),tangent=new Vector3(-rad.z,0,rad.x);
                        var stem=origin+new Vector3(bend*direction,top,0)+rad*(.45f*size);
                        Pip(stem,tangent*(.218f*size),Vector3.up*(.421f*size),-rad*(size*.23f),
                            new Color32(129,58,27,255),new Color32(231,118,48,255));
                        Pip(stem+Vector3.up*(size*.36f),tangent*(.257f*size),Vector3.up*(.191f*size),-rad*(size*.234f),
                            new Color32(221,117,43,255),new Color32(255,215,119,255));
                    }
                }
                for(int i=1;i<Sides-1;i++){tri.Add(last);tri.Add(last+i+1);tri.Add(last+i);}
            }
            public Mesh Finish(Mesh src,bool reverse)
            {
                var bounds=src.bounds;Vector3 sz=bounds.size;
                float r=Clamp(.29f*Min(sz.x,sz.y)/sz.z,.047f,.082f);
                float span=Clamp(Max(sz.x,sz.y)/sz.z,.32f,.74f);
                float direction=seed%2==0?1f:-1f;
                Skin(Vector3.zero,r,1f,0,0,.1f*seed);
                Skin(Vector3.up*(.405f+.026f*seed),r*.74f,.43f,.43f*span,direction,.37f);
                if(seed!=3 && span>.39f)Skin(Vector3.up*(.29f+.024f*seed),r*.67f,.33f,.395f*span,-direction,.12f);
                // Map the upright stem to the original FBX's vertical axis
                // and rotate the branches onto the longer axis of the base.
                var rot=Quaternion.AngleAxis(reverse?-90f:90f,Vector3.right)
                    *Quaternion.Euler(0, (sz.y>sz.x?90:0)+(seed-1.5f)*5,0);
                var center=bounds.center+Vector3.forward*(reverse?.5f:-.5f)*sz.z;
                for(int i=0;i<pos.Count;i++)pos[i]=center+rot*(pos[i]*sz.z);
                var mesh=new Mesh{name=src.name+"_Ribbed"};
                mesh.SetVertices(pos);mesh.SetColors(tint);mesh.SetTriangles(tri,0);
                mesh.RecalculateNormals();mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
#endif
