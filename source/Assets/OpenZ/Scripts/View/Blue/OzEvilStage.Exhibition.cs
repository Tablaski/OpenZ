// OpenZ, GPL-3.0
// The unveiling uses the original blue model, a newly dressed dais and one continuous
// pleated drape. Everything belongs to this HQ instance on the comms camera layer.
using OpenZ.View;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        const int FoldsAround = 72, FoldsDown = 34;
        const float TopOfDais = .429f, ExhibitZ = -.086f;
        static readonly Vector3 GeneralAtShow = new Vector3(-1.78f,0f,.059f);
        static readonly Vector3 AideAtShow = new Vector3(1.356f,0f,.275f);
        Robot[] audience;
        Transform presentation;
        Mesh velvet;
        Vector3[] velvetNodes;
        float showRadius, exhibitTop;

        void PrepareShow()
        {
            presentation = Station("Unveiling",new Vector3(0,0,ExhibitZ));
            var coal = Lit(new Color32(25,31,43,255),.54f,.56f);
            var brassEdge = Lit(new Color32(213,150,60,255),.43f,.57f);
            var navy = Lit(new Color32(24,59,126,255),.31f,.42f);
            var rimLight = Glow(new Color32(106,202,255,255),new Color(.14f,.58f,1f),1.72f);
            var ivory = Glow(new Color32(241,206,132,255),new Color(.95f,.6f,.2f),.61f);
            void Ring(string title,float y,float width,float height,Material m)
            {
                Shape34(title,PrimitiveType.Cylinder,presentation,new Vector3(0,y,0),
                    new Vector3(width,height*.5f,width),m);
            }
            Ring("Foot",.062f,1.71f,.124f,coal);
            Ring("Plinth",.246f,1.568f,.277f,navy);
            Ring("Foot moulding",.121f,1.687f,.043f,brassEdge);
            Ring("Crown",.381f,1.662f,.072f,coal);
            Ring("Aisle lights",.346f,1.60f,.024f,rimLight);
            Ring("Rim",.422f,1.662f,.014f,brassEdge);
            for (int j=0;j<20;j++)
            {
                var a=18f*j*Mathf.Deg2Rad;
                Shape34("Head",PrimitiveType.Sphere,presentation,
                    new Vector3(.784f*Mathf.Cos(a),.248f,.784f*Mathf.Sin(a)),Vector3.one*.041f,brassEdge,false);
            }
            var badge=Station("Exhibition plate",Vector3.zero,180f);
            badge.SetParent(presentation,false);
            badge.localPosition=new Vector3(0,.248f,.80f);
            Panel("Cast brass",badge,0,0,0,.648f,.165f,.04f,brassEdge);
            Panel("Engraving",badge,0,0,-.021f,.614f,.135f,.008f,coal);
            OzBorderType.Print(badge,"MK II",new Vector3(0,0,-.029f),.411f,.085f,ivory,kitMeshes);
            // Set the painted side toward the camera. Use the actual geometry's
            // vertical limits so its bottom edge rests on the gilt platform.
            bomb.SetParent(presentation,false);
            bomb.localScale*=.6667f;
            bomb.localRotation=Quaternion.Euler(0,79f,0)*Quaternion.Euler(-90f,0,0);
            bomb.localPosition=Vector3.zero;
            var parts=bomb.GetComponentsInChildren<Renderer>(true);
            var box=parts[0].bounds;
            for(int i=1;i<parts.Length;i++) box.Encapsulate(parts[i].bounds);
            bomb.position+=presentation.TransformPoint(0,TopOfDais+box.extents.y,0)-box.center;
            exhibitTop=TopOfDais+box.size.y;
            showRadius=Mathf.Max(.56f,Mathf.Sqrt(box.extents.x*box.extents.x+box.extents.z*box.extents.z)+.019f);
            bombCradle.gameObject.SetActive(false);
            bomb.gameObject.SetActive(true);
            AddLight("Exhibition key",LightType.Spot,new Vector3(.88f,3.98f,1.81f),
                new Vector3(.093f,1.07f,-.19f),new Color(1f,.88f,.72f),7.3f,5.6f,43f);
            AddLight("Wing blue",LightType.Point,new Vector3(.17f,1.89f,-1.34f),Vector3.zero,
                new Color(.32f,.58f,1f),2.14f,3.4f);
            ForgeDrape(brassEdge);
            AddLight("Gallery bounce",LightType.Point,new Vector3(-2.01f,2.025f,-.89f),Vector3.zero,
                new Color(.8f,.86f,1f),1.42f,2.01f);
            audience=new Robot[4];
            var pupils=Resources.Load<Material>(Folder+"M_Sidekick_Pupil");
            for(int i=0;i<audience.Length;i++)
            {
                var soldier=LoadRobot("Sidekick","Sidekick_Body","M_Sidekick_Body",.82f+.056f*(i%3));
                audience[i]=soldier;
                if(!soldier.Ok) continue;
                soldier.Go.name="Blue R&D "+(i+1);
                int side=i<2 ? 1 : -1;
                float z=i%2==0 ? -1.66f : -1.97f;
                float x=(i%2==0 ? 1.48f : 2.53f)*side;
                float platform=i%2==0?.635f:.826f;
                soldier.Root.localPosition=new Vector3(x,platform+.005f,z);
                ApplyYaw(soldier,-33f*side);
                foreach(var rd in soldier.Go.GetComponentsInChildren<Renderer>(true))
                {
                    if(rd.name.EndsWith("_Glow") && skEyeMat) rd.sharedMaterial=skEyeMat;
                    else if(rd.name.EndsWith("_Pupil") && pupils) rd.sharedMaterial=pupils;
                    else if(rd.name.Contains("_Lid") && soldier.BodyMat) rd.sharedMaterial=soldier.BodyMat;
                    if(rd.name.StartsWith("Eye_")) rd.shadowCastingMode=ShadowCastingMode.Off;
                }
                soldier.SetActive(true);
                Box("Review stand",new Vector3(x,.5f*platform,z),new Vector3(1.05f,platform,1.11f),coal);
                Box("Front rail",new Vector3(x,platform-.054f,z+.56f),new Vector3(1.05f,.038f,.034f),brassEdge);
            }
            foreach(var tr in GetComponentsInChildren<Transform>(true)) tr.gameObject.layer=Layer;
        }

        void Applause(float t)
        {
            for(int i=0;i<audience.Length;i++)
            {
                var soldier=audience[i];
                if(soldier==null || !soldier.Ok) continue;
                var r=soldier.Rig;
                float first=2.78f+(i==0 ? 0f : i==1 ? .079f : i==2 ? .114f : .27f);
                float rate=.329f+.025f*i;
                float phase=2f*Mathf.PI*(t-first)/rate;
                float active=Beat34(t,first-.37f,first-.08f,Mathf.Min(4.86f,first+rate*6),5.31f);
                float pause=Rise34(t,17.29f,17.73f);
                float separate=Mathf.Clamp01((.89f-Mathf.Cos(phase))*.529f);
                float bob=Mathf.Sin(t*2.7f+i);
                r.ResetToRest();
                r.Lean(1.5f+2.55f*bob+2f*active*separate-6f*pause,1.2f*bob,0);
                r.LookAt(transform.TransformPoint(Vector3.Lerp(new Vector3(0,1.8f,0),
                    GeneralAtShow+Vector3.up*2.14f,Rise34(t,5.12f,5.83f))),.73f,44f,27f);
                for (int s=-1;s<=1;s+=2)
                {
                    bool right=s>0;
                    var down=r.Local(s*.327f*r.Scale,.588f*r.Scale,.095f*r.Scale);
                    var up=r.Local(s*(.0825f+.206f*separate)*r.Scale,
                        (.66f+.011f*bob)*r.Scale,.25f*r.Scale);
                    r.IkArm(right,Vector3.Lerp(down,up,active),r.Right*s*.79f-Vector3.up*.523f-r.Fwd*.44f);
                    if(active<=0) continue;
                    // The audience uses Sidekick's closed glove mesh and hand bind, without palm markers.
                    // Aim the fingers up and forward so both thumbs clear the breastplate.
                    var hand=right ? r.HandR : r.HandL;
                    var contact=Quaternion.AngleAxis(45f,r.Right)
                        * Quaternion.AngleAxis(-s*21f,r.Up)
                        * Quaternion.AngleAxis(s*11.5f,r.Fwd)
                        * Quaternion.LookRotation(r.Up,s*r.Right) * (right ? passBindR : passBindL);
                    r.TwistSpread(right,Quaternion.Slerp(hand.rotation,contact,active),.58f);
                }
            }
        }

        void ForgeDrape(Material trim)
        {
            int across=FoldsAround, down=FoldsDown;
            velvetNodes=new Vector3[1+across*down];
            var surface=new List<int>();
            var piping=new List<int>();
            for(int i=0;i<down;i++)
            for(int j=0;j<across;j++)
            {
                int a=1+i*across+j, b=a-j+(j+1)%across;
                if (i==0) { surface.Add(0);surface.Add(b);surface.Add(a);continue; }
                var band=i==down-2||i==down-4 ? piping:surface;
                band.Add(a-across);band.Add(b);band.Add(a);
                band.Add(a-across);band.Add(b-across);band.Add(b);
            }
            var silk=Lit(new Color32(33,63,164,255),.376f,.09f);
            silk.SetFloat("_Cull",0f);
            var thread=new Material(trim){hideFlags=HideFlags.DontSave};
            thread.SetFloat("_Cull",0f);
            madeMats.Add(thread);
            var cover=new GameObject("Ceremonial velvet");
            cover.transform.SetParent(presentation,false);
            velvet=new Mesh{name="Pleats",hideFlags=HideFlags.DontSave};
            kitMeshes.Add(velvet);
            velvet.MarkDynamic();velvet.vertices=velvetNodes;velvet.subMeshCount=2;
            velvet.SetTriangles(surface,0);velvet.SetTriangles(piping,1);
            cover.AddComponent<MeshFilter>().sharedMesh=velvet;
            cover.AddComponent<MeshRenderer>();
            Dress(cover,null,true).sharedMaterials=new[]{silk,thread};
        }

        // A falling hem leads the crown. Each ring opens toward the audience
        // before travelling to the aide. Successive folds settle at different
        // times, with the held corner pinned to the live hand through release.
        void Drape(float t)
        {
            if(t>2.91f && previous34>2.91f) return;
            Vector3 wrist=presentation.InverseTransformPoint(sk.Rig.HandL.position);
            var grip=wrist+new Vector3(-.052f,-.023f,.019f);
            float drag=1f-Rise34(t,1.59f,1.92f);
            float crown=exhibitTop+.092f;
            for(int i=0;i<=FoldsDown;i++)
            {
                float v=i/(float)FoldsDown;
                float cap=Mathf.Clamp01(v/.265f);
                float panel=Mathf.Clamp01((v-.265f)/.735f);
                float radius=showRadius*Mathf.Sin(cap*1.57f)+panel*.066f;
                float height=crown-(1f-Mathf.Cos(cap*1.57f))*.262f-panel*(crown-.262f-.426f);
                int count=i==0 ? 1 : FoldsAround;
                for(int j=0;j<count;j++)
                {
                    float a=2f*Mathf.PI*j/FoldsAround;
                    float x=Mathf.Cos(a),z=Mathf.Sin(a);
                    float wave=Mathf.Sin(11f*a+.45f*panel+.091f*Mathf.Sin(t*2.35f+4f*a))+
                        .34f*Mathf.Sin(17f*a+.63f*panel);
                    float fluting=cap*(.016f+.039f*panel)*wave;
                    float lead=.183f*(1f-x)+.132f*(1f-v);
                    float q=t-lead;
                    float billow=Beat34(q,.636f,.939f,1.041f,1.722f);
                    float pull=Rise34(q,.729f,1.68f);
                    float fall=Rise34(q,1.267f,1.992f);
                    float open=Rise34(q,.706f,1.325f);
                    float squeeze=Rise34(q,1.02f,1.818f);
                    float wind=Mathf.Sin((q-1f)*12f+4.4f*v+2f*a);
                    float radial=radius+fluting+billow*(.091f+.035f*wind);
                    var p=new Vector3(x*radial,height+.018f*panel*wave,z*radial);
                    // The rear is drawn up over the crown before it comes
                    // forward; the front and sides slide down in deep folds.
                    float rear=Mathf.Clamp01(.1f-1.42f*z);
                    p.y+=billow*(.107f+.051f*wind)+rear*open*(1f-pull)*(crown-height);
                    p.z+=open*(.81f-z*radial*.69f)+.21f*pull;
                    p.x+=pull*(1.16f+.15f*wind)-squeeze*x*radial*.52f;
                    p.y-=pull*(height-.43f)*.59f;
                    float oscillation=.035f*Mathf.Sin(27f*q+8f*v)*Mathf.Exp(-10f*Mathf.Max(q-2f,0f));
                    var pile=new Vector3(1.049f+x*(.18f+.241f*v)-.096f*wave,
                        .094f+.028f*wave+.066f*(1f-v)+oscillation,1.027f+z*(.091f+.122f*v)+.074f*wave);
                    p=Vector3.Lerp(p,pile,fall);
                    float dist=7f*(1f-x)+25f*(v-.7647f)*(v-.7647f);
                    p=Vector3.Lerp(p,grip,drag*Mathf.Exp(-dist*2.65f));
                    velvetNodes[i==0?0:1+(i-1)*FoldsAround+j]=p;
                }
            }
            velvet.vertices=velvetNodes;
            velvet.RecalculateBounds();
            velvet.RecalculateNormals();
        }
    }
}
