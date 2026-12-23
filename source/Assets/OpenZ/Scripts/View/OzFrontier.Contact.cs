using UnityEngine;
using UnityEngine.Rendering;
using OpenZ.Sim;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        // One dynamic mesh at the contact points of the rendered running gear.
        // Broad directional shadows can be up to a texel away on distant snow.
        // A swinging foot, a hidden vehicle and a roofed bay must leave no mark.
        struct Shoe
        {
            public Renderer renderer;
            public bool sole;
        }
        readonly Dictionary<UnitView,List<Shoe>> shoes=new Dictionary<UnitView,List<Shoe>>();
        readonly List<UnitView> expired=new List<UnitView>();
        Batch shoeBatch;
        ZGame contactGame;
        Mesh shoeMesh;
        MeshRenderer shoeDraw;
        // Exact comparison keeps dynamic craters, changing suspension and fog reveals
        // live without uploading the same set of stationary contact marks every frame.
        readonly List<Vector3> printedSoles=new List<Vector3>();
        readonly List<byte> printedOpacity=new List<byte>();
        bool SamePrints(Batch b)
        {
            if(printedSoles.Count!=b.v.Count)return false;
            for(int i=0;i<printedSoles.Count;i++)
                if(!printedSoles[i].Equals(b.v[i]) || printedOpacity[i]!=b.c[i].a)return false;
            return true;
        }
        void ReleaseContact()
        {
            contactGame=null;shoeMesh=null;shoeDraw=null;shoeBatch=null;
            printedSoles.Clear();printedOpacity.Clear();
            shoes.Clear();expired.Clear();canopySites.Clear();driftSites.Clear();
        }
        void LateUpdate()
        {
            if(!Ready||Active!=this||!winter||!scenery||!Application.isPlaying)return;
            if(!contactGame)
            {
                contactGame=FindFirstObjectByType<ZGame>();
                if(!contactGame)return;
            }
            if(!shoeDraw)
            {
                shoeBatch=new Batch();
                var go=new GameObject("Running gear contact"){hideFlags=HideFlags.DontSave};
                go.transform.SetParent(scenery.transform,false);
                shoeMesh=Own(new Mesh{name="Arctic tyre and foot contact"});
                shoeMesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh=shoeMesh;
                shoeDraw=go.AddComponent<MeshRenderer>();
                shoeDraw.shadowCastingMode=ShadowCastingMode.Off;
                shoeDraw.receiveShadows=false;shoeDraw.enabled=false;
                shoeDraw.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                shoeDraw.lightProbeUsage=LightProbeUsage.Off;
                shoeDraw.reflectionProbeUsage=ReflectionProbeUsage.Off;
                var mat=Own(new Material(vapour){ name="Soft contact",renderQueue=2910 });
                mat.SetFloat("_Toe",1);
                shoeDraw.sharedMaterial=mat;
            }
            var b=shoeBatch;b.Clear();
            if((Time.frameCount&127)==0)
            {
                foreach(var k in shoes.Keys)if(!k)expired.Add(k);
                foreach(var k in expired)shoes.Remove(k);
                expired.Clear();
            }
            foreach(var pair in contactGame.Views)
            {
                var view=pair.Value;
                if(!view||OzFarUnits.Unseen(view)||!view.gameObject.activeInHierarchy)continue;
                var o=view.Obj;
                if(o==null||o.Kind!=ZKind.Vehicle||o.Destroyed||o.KillAt>=0||OzFogOfWar.LosHides(o))continue;
                if(!shoes.TryGetValue(view,out var feet))
                {
                    feet=new List<Shoe>(4);
                    foreach(var mr in view.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var nm=mr.name;
                        bool foot=nm=="Mech_footR"||nm=="Mech_footL";
                        if(!foot&&nm!="Wheel_FL"&&nm!="Wheel_FR"&&nm!="Wheel_RL"&&nm!="Wheel_RR")continue;
                        feet.Add(new Shoe{renderer=mr,sole=foot});
                    }
                    shoes.Add(view,feet);
                }
                if(feet.Count==0)continue;
                var right=view.transform.right;right.y=0;right.Normalize();
                var front=Vector3.Cross(right,Vector3.up);
                foreach(var f in feet)
                {
                    var r=f.renderer;
                    if(!r||!r.enabled||r.forceRenderingOff||!r.gameObject.activeInHierarchy)continue;
                    var box=r.bounds;var c=box.center;
                    float h=contactGame.GroundY(c.x,c.z);
                    float gap=box.min.y-h;
                    if(gap>.28f||gap<-.28f)continue;
                    float width=f.sole?.684f:.376f;
                    float length=f.sole?.781f:.456f;
                    float strength=(f.sole?.481f:.574f)*(1-Smooth(.066f,.242f,gap));
                    if(strength<.013f)continue;
                    var u=right*width;var v=front*length;
                    c.y=h+.036f;
                    float du,dv;
                    if(wall)
                    {
                        var up=view.transform.up;
                        du=-Vector3.Dot(u,up)/Max(.62f,up.y);
                        dv=-Vector3.Dot(v,up)/Max(.62f,up.y);
                    }
                    else
                    {
                        du=.5f*(Height(c.x+u.x,c.z+u.z)-Height(c.x-u.x,c.z-u.z));
                        dv=.5f*(Height(c.x+v.x,c.z+v.z)-Height(c.x-v.x,c.z-v.z));
                    }
                    u.y=Clamp(du,-.21f,.21f);v.y=Clamp(dv,-.27f,.27f);
                    b.Quad(c-u-v,c-u+v,c+u+v,c+u-v,new Color(0,0,0,strength));
                }
            }
            bool show=b.v.Count>0;
            if(shoeDraw.enabled!=show)shoeDraw.enabled=show;
            if(!show||SamePrints(b))return;
            printedSoles.Clear();printedSoles.AddRange(b.v);
            printedOpacity.Clear();
            for(int i=0;i<b.c.Count;i++)printedOpacity.Add(b.c[i].a);
            shoeMesh.Clear(false);
            shoeMesh.SetVertices(b.v);shoeMesh.SetNormals(b.n);shoeMesh.SetUVs(0,b.uv);
            shoeMesh.SetColors(b.c);
            shoeMesh.SetTriangles(b.indices,0,true);
        }
    }
}
