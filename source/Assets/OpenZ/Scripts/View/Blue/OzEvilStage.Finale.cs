// OpenZ (GPL-3.0). The stage is the existing Blue HQ with its original cast,
// cloth, shadows, lamps, corner feed and pose rigs. Only the finale owns this pass.
using System;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        const float Top20=1.09f;
        const string Sound20="OpenZ/Audio/Sfx/";
        float map20,mine20,enter20,ask20,spill20,then20,snap20,drop20,end20,prev20;
        Transform lid20,desk20,files20;
        float expansion20,pivot20;
        Transform[] index20;
        Survey20[] pages20;
        bool arrived20,dropped20;
        const int LeafCount20=9;

        static float Ease20(float a,float b,float t)
        {
            float x=Mathf.Clamp01((t-a)/Mathf.Max(.001f,b-a));
            return x*x*(3f-2f*x);
        }
        internal void FinalDesk(OzBlueScene report)
        {
            // The director calls FinalFrame once per transmission frame instead of
            // running both this timeline and the ordinary HQ LateUpdate.
            enabled=false;
            prev20=-report.preroll-.01f;
            float At(string mark,float fallback)
            {
                if(report.beats!=null) foreach(var b in report.beats)
                    if(b!=null && b.beat==mark) return b.t;
                return fallback;
            }
            ask20=report.length; float askEnd=0f;
            then20=report.length;
            foreach(var l in report.lines)
            {
                if(l.who==OzBlueScenes.Sidekick)
                { ask20=Mathf.Min(ask20,l.start);askEnd=Mathf.Max(askEnd,l.end); }
                else if(l.start>=ask20) then20=Mathf.Min(then20,l.start);
            }
            enter20=ask20-.46f;
            map20=At("map",ask20*.30f);
            mine20=At("mine",ask20*.72f);
            spill20=At("spill",Mathf.Lerp(ask20,askEnd,.54f));
            drop20=At("drop",Mathf.Max(then20+.45f,report.length-.48f));
            snap20=At("snap",drop20-.31f);
            expansion20=At("expansion",Mathf.Lerp(then20,snap20,.20f));
            pivot20=At("pivot",Mathf.Lerp(then20,snap20,.71f));
            end20=report.length+report.tail;
            ResetEvilZod(new Vector3(-.40f,0,.02f));
            ResetSidekick(new Vector3(2.40f,0,-.52f),false);
            BuildReport20();
            foreach(var tr in GetComponentsInChildren<Transform>(true))tr.gameObject.layer=Layer;
            foreach(var s in GetComponentsInChildren<SkinnedMeshRenderer>(true))s.updateWhenOffscreen=true;
            Debug.Log($"[OpenZ] L20 blue marks map {map20:F2} mine {mine20:F2} entrance {enter20:F2} ask {ask20:F2} spill {spill20:F2} then {then20:F2} snap {snap20:F2} drop {drop20:F2} end {end20:F2}");
        }

        Material Print20(Texture2D tex)
        {
            var m=Glow(new Color32(163,161,152,255),Color.white,.52f);
            m.SetTexture("_BaseMap",tex);m.SetTexture("_EmissionMap",tex);
            m.SetFloat("_Smoothness",.10f);m.SetFloat("_Cull",0f);
            return m;
        }
        void BuildReport20()
        {
            var plates=gameObject.AddComponent<OzCampaignAtlas>();
            var plan=Print20(plates.Conquest());
            var future=new[]{Print20(plates.RedPlanet(0)),Print20(plates.RedPlanet(1)),Print20(plates.RedPlanet(2))};
            ink=Lit(new Color32(23,28,37,255),.3f,.28f);
            enamel=Lit(new Color32(43,75,87,255),.4f,.35f);
            brass=Lit(new Color32(228,159,62,255),.47f,.4f);
            paper=Lit(new Color32(226,216,185,255),.12f,0f);
            var carbon=Lit(new Color32(49,60,74,255),.29f,.42f);
            var signal=Glow(new Color32(36,135,222,255),new Color(.12f,.58f,1f),.95f);
            desk20=Station("Briefing table | campaign",Vector3.zero);
            Panel("Steel frame",desk20,-.73f,Top20-.105f,1.08f,2.90f,.17f,1.43f,carbon);
            Panel("Writing surface",desk20,-.73f,Top20-.015f,1.08f,2.89f,.03f,1.42f,ink);
            Panel("Bronze lip",desk20,-.73f,Top20-.029f,1.80f,2.91f,.058f,.024f,brass);
            Panel("Inset",desk20,-.73f,.963f,1.797f,2.54f,.055f,.012f,ink);
            Panel("Blue channel",desk20,-.73f,.963f,1.806f,2.45f,.019f,.012f,signal);
            foreach(float x in new[]{-1.95f,.50f})
            {
                Panel("Pedestal",desk20,x,.45f,1.07f,.27f,.90f,1.21f,carbon);
                Panel("Foot",desk20,x,.06f,1.07f,.34f,.12f,1.3f,ink);
                for(int i=0;i<6;i++)Panel("Vent",desk20,x,.26f+.08f*i,1.68f,.19f,.032f,.02f,ink);
            }
            Panel("Chart backing",desk20,-.195f,Top20+.005f,1.115f,1.59f,.01f,1.077f,paper);
            var sheet=Quad("All twenty sectors",new Vector3(-.195f,Top20+.012f,1.115f),
                new Vector2(1.575f,1.057f),plan,0,desk20);
            sheet.transform.localRotation=Quaternion.Euler(90f,180f,0f);
            for(int i=0;i<4;i++)
                Panel("Brass clip",desk20,-.195f+((i&1)==0?.779f:-.779f),Top20+.021f,
                    1.115f+(i<2?.50f:-.50f),.052f,.022f,.028f,brass);
            var pen=Station("Blue grease pencil",new Vector3(-1.26f,Top20+.025f,1.44f),15f);
            Panel("Shaft",pen,0,0,0,.367f,.048f,.047f,enamel);
            Panel("Cap",pen,.15f,0,0,.10f,.054f,.054f,signal);
            Panel("Band",pen,-.12f,0,0,.025f,.051f,.051f,brass);
            Case20();

            files20=Station("Expansion | loose surveys",Vector3.zero);
            files20.SetParent(skBoxHolder,false);
            files20.gameObject.SetActive(false);
            pages20=new Survey20[LeafCount20];
            for(int i=0;i<pages20.Length;i++)
            {
                string title="Survey "+(21+i%3)+" | leaf "+(i+1);
                var go=new GameObject(title);
                go.transform.SetParent(files20,false);
                var mesh=plates.NewSurvey(title);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>();
                Dress(go,future[i%3],true);
                pages20[i]=new Survey20(go.transform,mesh,i);
            }
            index20=new[]{ez.Rig.Find("mixamorigRightHandIndex1"),ez.Rig.Find("mixamorigRightHandIndex2"),ez.Rig.Find("mixamorigRightHandIndex3")};
        }

        // Separate thin sheets, in one fan gripped along the short rear edge.
        // Each bend is evaluated at a common point in the courier's frame so
        // overlapping parts of differently rotated leaves stay in layer order.
        sealed class Survey20
        {
            const int X=16,Y=12,N=(X+1)*(Y+1);
            readonly Mesh mesh;
            readonly Vector3[] held=new Vector3[N], flat=new Vector3[N], shape=new Vector3[N];
            readonly float[] wave=new float[N], gust=new float[N];
            public readonly Transform page;
            public Vector3 start;
            public Quaternion facing;
            bool landed;

            public Survey20(Transform tr,Mesh m,int number)
            {
                page=tr;mesh=m;
                float angle=-18f+4.5f*number;
                var q=Quaternion.Euler(0,angle,0);
                float width=.546f+.012f*Mathf.Sin(2.4f*number);
                float depth=.411f+.008f*Mathf.Cos(1.7f*number);
                var offset=new Vector3(.009f*Mathf.Sin(number*1.6f),0,
                    .5f*(depth*Mathf.Cos(angle*Mathf.Deg2Rad)+width*Mathf.Abs(Mathf.Sin(angle*Mathf.Deg2Rad)))-.175f);
                page.localPosition=offset;page.localRotation=q;
                var uv=new Vector2[N];var tri=new int[X*Y*6];
                for(int y=0,k=0;y<=Y;y++)
                for(int x=0;x<=X;x++)
                {
                    int i=y*(X+1)+x;
                    float u=x/(float)X,v=y/(float)Y;
                    uv[i]=new Vector2(u,v);
                    var p=new Vector3((.5f-u)*width,0,(.5f-v)*depth);
                    Vector3 grip=offset+q*p;
                    float along=grip.z+.175f;
                    float curl=Mathf.Max(0,Mathf.Abs(grip.x)-.17f);
                    float bend=.143f-.25f*along+.0056f*number
                        +(.081f*number-.31f)*along*along+1.15f*curl*curl;
                    // A soft fold on the outside corner, with a matching
                    // small upturn remaining when the page settles.
                    float ear=Mathf.Clamp01(1f-3.5f*(((number&1)==0?u:1f-u)+v));
                    if(number==LeafCount20-1)bend+=.052f*ear*ear;
                    held[i]=p+Vector3.up*bend;
                    flat[i]=p+Vector3.up*(.0024f*Mathf.Abs(2f*u-1f)+.008f*ear*ear);
                    wave[i]=Mathf.Sin(u*5.1f+number*1.3f-v*1.62f);
                    gust[i]=Mathf.Sin(v*5.6f+number*.61f+u*1.1f);
                    if(x==X || y==Y)continue;
                    tri[k++]=i;tri[k++]=i+X+1;tri[k++]=i+1;
                    tri[k++]=i+1;tri[k++]=i+X+1;tri[k++]=i+X+2;
                }
                mesh.vertices=held;mesh.uv=uv;mesh.triangles=tri;mesh.RecalculateNormals();
            }

            public void Release(Transform room)
            {
                if(page.parent==room)return;
                page.SetParent(room,true);start=page.localPosition;facing=page.localRotation;
            }

            public void Bend(float u,float strength)
            {
                if(landed)return;
                float relax=Ease20(0f,.26f,u);
                float a=Mathf.Sin(17f*u)*strength,b=Mathf.Cos(14f*u)*strength;
                for(int i=0;i<N;i++)
                {
                    var p=Vector3.Lerp(held[i],flat[i],relax);
                    p.y+=a*wave[i]+b*gust[i];
                    shape[i]=p;
                }
                mesh.vertices=shape;mesh.RecalculateNormals();mesh.RecalculateBounds();
                landed=u>=1f;
            }
        }

        // Assemble the original L01 baggage, split its shell along the centre
        // seam and pivot the lid, tag, buckles and front hardware as one piece.
        void Case20()
        {
            BuildCase();
            var bag=Station("L01 | original luggage",new Vector3(-1.456f,Top20+.155f,.716f),-7f);
            caseGrip.SetParent(bag,false);
            caseGrip.localPosition=new Vector3(0f,0f,.399f);
            caseGrip.localRotation=Quaternion.Euler(0,180,0)*Quaternion.Euler(-90,0,0);
            lid20=new GameObject("Lid hinge").transform;
            lid20.SetParent(bag,false);lid20.localPosition=new Vector3(0,0,-.237f);
            for(int i=caseGrip.childCount-1;i>=0;i--)
            {
                var part=caseGrip.GetChild(i);
                if(part.name=="Case" || part.name=="Band" || part.name=="Corner" || part.name=="Lid")
                {
                    var size=part.localScale;size.z*=.5f;
                    part.localScale=size;part.localPosition-=Vector3.forward*size.z*.5f;
                    var half=Box("Upper "+part.name,part.localPosition+Vector3.forward*size.z,size,
                        part.GetComponent<Renderer>().sharedMaterial,caseGrip).transform;
                    half.SetParent(lid20,true);
                }
                else if(part.localPosition.z>.10f) part.SetParent(lid20,true);
            }
            Panel("Lining",bag,0,.006f,0,.70f,.012f,.402f,ink);
            Panel("Return papers",bag,.057f,.014f,0,.354f,.004f,.26f,paper);
            Panel("Lid lining",lid20,0,-.005f,.237f,.70f,.009f,.408f,enamel);
            foreach(float x in new[]{-.216f,.216f})
                Panel("Retainer",lid20,x,-.013f,.237f,.045f,.012f,.418f,brass);
        }

        void General20(float t,float dt)
        {
            var rig=ez.Rig;
            float claim=Ease20(mine20-.58f,mine20+.26f,t)*(1f-Ease20(mine20+1.46f,enter20-.11f,t));
            float look=Ease20(map20-.93f,map20-.08f,t)*(1f-Ease20(mine20+.74f,mine20+1.61f,t));
            float pride=Ease20(mine20+.89f,mine20+1.95f,t)*(1f-Ease20(enter20,ask20+.26f,t));
            float attention=Ease20(enter20,ask20+.28f,t)*(1f-Ease20(pivot20-.33f,pivot20+.17f,t));
            // First take: lock on the falling chart, recoil, then hold.
            // Second take: lower the shoulders and lean in to check his ears.
            float glanceDown=Ease20(spill20-.10f,spill20+.39f,t)*(1f-Ease20(then20-.49f,then20-.22f,t));
            float shock=Ease20(then20-.15f,then20+.103f,t)*(1f-Ease20(then20+.22f,expansion20+.08f,t));
            float doubt=Ease20(expansion20-.19f,expansion20+.29f,t)*(1f-Ease20(pivot20-.41f,pivot20+.04f,t));
            float doubleTake=Ease20(expansion20+.45f,expansion20+.68f,t)*(1f-Ease20(expansion20+.72f,expansion20+1.08f,t));
            float shut=Ease20(snap20-.24f,snap20,t);
            float reach=Ease20(snap20-.80f,snap20-.24f,t)*(1f-Ease20(snap20+.15f,snap20+.63f,t));
            float idea=Ease20(pivot20-.26f,pivot20+.10f,t)*(1f-Ease20(snap20-.06f,snap20+.29f,t));
            float smug=Ease20(snap20+.10f,snap20+.74f,t);
            // Follow the falling files, glance back at the Corporal, then let
            // the audience in on the joke in the last close shot.
            float glance=Ease20(drop20+.15f,drop20+.57f,t)*(1f-Ease20(drop20+.75f,drop20+1.18f,t));
            float grin=Ease20(drop20+.87f,drop20+1.40f,t);
            float nod=Ease20(drop20+.89f,drop20+1.10f,t)*(1f-Ease20(drop20+1.10f,drop20+1.41f,t));
            float press=Ease20(snap20-.11f,snap20,t)*(1f-Ease20(snap20+.055f,snap20+.19f,t));
            float inhale=Ease20(-.48f,.22f,t)*(1f-Ease20(.28f,1.15f,t));
            float breath=Mathf.Sin(2.4f*t);
            ezMouthSmooth+=(ezMouth-ezMouthSmooth)*(1f-Mathf.Exp(-dt/(ezMouth>ezMouthSmooth?.026f:.061f)));
            ezYaw=5f+16f*attention-18f*reach+5f*smug+7f*doubt-5f*shock;
            ApplyYaw(ez,ezYaw);
            rig.ResetToRest();
            rig.Crouch(.128f*look+.064f*reach+.013f*press+.052f*doubt,.036f*look+.063f*shock,13f*look+9f*reach+5f*doubt);
            rig.Lean(4f+15f*look-6f*pride+7.5f*reach+.62f*breath-14f*shock+10f*doubt-4f*doubleTake,
                -4f*reach+3f*doubt,3f*attention-4f*reach+4f*claim);
            rig.ChestUp(1f+7f*pride+3f*inhale+2f*smug+6f*shock);
            rig.Shoulders(2f+5f*inhale-4f*look+13f*shock-4f*doubt+4f*doubleTake);
            lid20.localRotation=Quaternion.Euler(-53f*(1f-shut),0,0);
            Vector3 face=transform.TransformPoint(new Vector3(-.25f,2.1f,3.8f));
            face=Vector3.Lerp(face,transform.TransformPoint(new Vector3(-.12f+.25f*claim,Top20+.04f,1.10f-.17f*claim)),look);
            face=Vector3.Lerp(face,transform.TransformPoint(new Vector3(1.36f,1.11f-.43f*glanceDown,.99f+.89f*glanceDown)),attention);
            face=Vector3.Lerp(face,lid20.TransformPoint(new Vector3(.1f,.12f,.28f)),idea);
            face=Vector3.Lerp(face,transform.TransformPoint(new Vector3(.63f,1.91f,2.20f)),smug);
            face=Vector3.Lerp(face,transform.TransformPoint(new Vector3(1.34f,1.04f,1.11f)),glance);
            face=Vector3.Lerp(face,transform.TransformPoint(new Vector3(.20f,2.13f,2.66f)),grin);
            rig.LookAt(face,1,43f,36f,.34f);
            rig.HeadAdd(-6f*pride-4f*smug+3f*inhale-1.6f*ezMouthSmooth+6f*nod,3f*look-6f*smug+2f*breath+6.5f*grin,0);
            rig.HeadAdd(-15f*shock+4f*doubt-6f*doubleTake,6f*shock-11f*doubt+5f*doubleTake,-6f*shock+3f*doubt);
            Vector3 right=Vector3.Lerp(new Vector3(.18f,1.34f,.23f),new Vector3(.29f,1.180f,.529f),look);
            right=Vector3.Lerp(right,new Vector3(.29f,1.88f,.30f),pride);
            Vector3 left=Vector3.Lerp(new Vector3(-.94f,1.37f,.21f),new Vector3(-.94f,1.19f,.521f),look);
            left=Vector3.Lerp(left,new Vector3(-.96f,1.67f,.23f),pride);
            right=Vector3.Lerp(right,new Vector3(.123f,1.283f,.673f),claim);
            right=Vector3.Lerp(right,new Vector3(.46f,1.87f,.21f),shock);
            left=Vector3.Lerp(left,new Vector3(-1.003f,1.86f,.29f),shock);
            right=Vector3.Lerp(right,new Vector3(.531f,1.45f+.12f*doubleTake,.41f),doubt);
            left=Vector3.Lerp(left,new Vector3(-.77f,1.48f+.13f*doubleTake,.564f),doubt);
            // The palm socket follows the metal strap, including during the
            // swing. Move up and over the open lip before making contact.
            float lift=Ease20(snap20-.79f,snap20-.52f,t)*(1f-Ease20(snap20-.52f,snap20-.26f,t));
            var grip=lid20.TransformPoint(new Vector3(.226f,.192f-.011f*shut,.287f));
            grip+=Vector3.up*(.165f*lift-.007f*press);
            left=Vector3.Lerp(left,L(grip),reach);
            Hand(true,right,look,1-pride);
            Hand(false,left,Mathf.Max(look,reach),1f);
            if(claim>0f && index20[0] && index20[1] && index20[2])
            {
                // Use the performer's recorded open index and curled knuckles.
                // Roll the forearm with the wrist to indicate the actual map.
                rig.Fingers(true,"Fist",claim);
                rig.Fingers(true,"HandsOpen",claim);
                var aa=index20[0].localRotation;var bb=index20[1].localRotation;var cc=index20[2].localRotation;
                rig.Fingers(true,"Fist",1f);rig.Fingers(true,"HandsOpen",Mathf.Lerp(.29f,1f,look)*(1f-pride)*(1f-claim));
                index20[0].localRotation=aa;index20[1].localRotation=bb;index20[2].localRotation=cc;
                var dir=index20[2].position-index20[0].position;
                var goal=transform.TransformPoint(new Vector3(.012f,Top20+.018f,.936f))-index20[0].position;
                var rot=Quaternion.FromToRotation(dir,goal);
                rot=Quaternion.RotateTowards(Quaternion.identity,rot,40f);
                rig.TwistSpread(true,Quaternion.Slerp(Quaternion.identity,rot,claim)*rig.HandR.rotation,.57f);
            }
            if(shock+doubt>0f)
            {
                rig.Fingers(true,"HandsOpen",shock+.53f*doubt);
                rig.Fingers(false,"HandsOpen",shock+.42f*doubt);
            }
            TickJawAndEyes(dt);
            if(ezJaw) ezJaw.localPosition+=ezJawDrop*((.22f*smug+.21f*grin+.85f*shock+.26f*doubt)*(1f-ezMouthSmooth));
            void Hand(bool r,Vector3 socket,float contact,float relaxed)
            {
                var wrist=r ? rig.HandR : rig.HandL;
                var elbow=(r ? 1f:-1f)*rig.Right-Vector3.up*.34f-rig.Fwd*.23f;
                Vector3 goal=transform.TransformPoint(socket);
                Vector3 offset=Vector3.down*.068f;
                for(int k=0;k<3;k++)
                {
                    rig.IkArmHinge(r,goal-offset,elbow,1);
                    rig.PalmTo(r,Vector3.down,.66f*contact);
                    offset=rig.HandPoint(r)-wrist.position;
                }
                rig.Fingers(r,"Fist",1f);
                rig.Fingers(r,"HandsOpen",Mathf.Lerp(.29f,1f,contact)*relaxed);
            }
        }

        void Courier20(float t,float dt)
        {
            if(!arrived20 && t>=enter20-.64f)
            {
                arrived20=true;
                var start=new Vector3(2.43f,0f,-.54f);
                var target=new Vector3(1.355f,0,.785f);
                ResetSidekick(start,true);
                Vector3 path=target-start;
                skWalkTo=target;skWalkHasTarget=true;
                skYaw=skYawGoal=Vector3.SignedAngle(Vector3.forward,path,Vector3.up);
                ApplyYaw(sk,skYaw);skAfterWalkYaw=-18f;
                skWalkAt=clock;skWalkFor=1.38f;skWalkDir=path.normalized;
                skWalkRate=Mathf.Clamp(path.magnitude/skWalkFor/Mathf.Max(.20f,sk.Rig.WalkSpeed),.70f,2.4f);
                skCarry=true;skBoxDown=false;SetSkHand(SkHand.Carry,0);
                skMood=SkMood.Worried;skLook=SkLook.Ez;
                files20.gameObject.SetActive(true);
            }
            if(!arrived20)return;
            if(t>ask20-.02f && t<ask20+.65f)skMood=SkMood.Confused;
            if(t>=ask20+.65f && t<drop20)skMood=SkMood.Worried;
            if(t>=drop20 && !dropped20)
            {
                dropped20=true;
                skCarry=false;skMood=SkMood.Scared;
                skStartleAt=clock;SetSkHand(SkHand.Shrug,.72f);
            }
            if(t>=drop20+.50f)skMood=SkMood.Confused;
            skTiltGoal=-6f*Ease20(ask20-.1f,ask20+.57f,t)*(1f-Ease20(spill20,spill20+.3f,t));
            TickSidekick(dt);
            float wobble=Ease20(spill20-.54f,spill20,t)*(1f-Ease20(spill20,spill20+.63f,t));
            float lift=Ease20(ask20-.26f,ask20+.21f,t)*(1f-Ease20(ask20+.26f,ask20+.66f,t));
            files20.localRotation=Quaternion.Euler(6f*wobble,0,-4f*wobble);
            files20.localPosition=Vector3.up*(.024f*lift);
            if(!dropped20)
            {
                // Cup the rear edges of the fan. Keep the rig's own targets
                // current so the release blends away from the contact pose.
                var rig=sk.Rig;
                skRPos=files20.TransformPoint(.321f,.132f,-.132f);
                skLPos=files20.TransformPoint(-.321f,.132f,-.132f);
                skRVel=skLVel=Vector3.zero;
                rig.IkArm(true,skRPos,skPoleR,1f);
                rig.IkArm(false,skLPos,skPoleL,1f);
            }
            // First two maps slide out independently. Preserve the readable
            // face of the first page until after the camera leaves it.
            for(int i=0;i<2;i++)
            {
                float release=spill20+.16f*i;
                if(t<release)continue;
                var leaf=pages20[LeafCount20-1-i];
                leaf.Release(transform);
                float u=Mathf.Clamp01((t-release)/(i==0?1.09f:1.26f));
                float a=Ease20(0,1,u);
                float arc=Mathf.Sin(u*Mathf.PI);
                float flip=Ease20(.045f,.33f,u)*(1f-Ease20(.63f,.945f,u));
                float slide=1f-(1f-u)*(1f-u);
                Vector3 end=i==0 ? new Vector3(.998f,.006f,1.975f) : new Vector3(2.084f,.006f,1.793f);
                var at=Vector3.Lerp(leaf.start,end,slide);
                float slip=.44f*Ease20(0f,.186f,u);
                if(i==0)at.z=Mathf.Lerp(leaf.start.z,end.z,slide+(1f-slide)*slip);
                else at.x=Mathf.Lerp(leaf.start.x,end.x,slide+(1f-slide)*slip);
                at.y=Mathf.Lerp(leaf.start.y,end.y,a)+arc*((i==0?.10f:.19f)+.043f*Mathf.Sin(4f*Mathf.PI*u+i));
                at.x+=arc*((i==1?.076f:-.036f)+.048f*Mathf.Sin(6f*u+i));
                leaf.page.localPosition=at;
                var pose=Quaternion.Euler(56f*flip+7f*arc*Mathf.Sin(14f*u),
                    (i==0?-8f:18f)*a+14f*arc*Mathf.Sin(6f*u),(i==0?-7f:13f)*arc);
                leaf.page.localRotation=Quaternion.Slerp(leaf.facing,pose,Ease20(0,.19f,u));
                leaf.Bend(u,.031f*flip);
            }
            if(!dropped20)return;

            // Loose leaves follow one another out of his hands. Release all
            // before the hop, with progressively longer glides and a curved
            // landing fan. Only the free corners lift in the final settling.
            for(int i=0;i<LeafCount20-2;i++)
            {
                var leaf=pages20[i];leaf.Release(transform);
                float u=Mathf.Clamp01((t-drop20-.026f*i)/(.429f+.029f*i));
                if(u<=0f)continue;
                float air=Ease20(0f,1f,u);
                float sway=Mathf.Sin(Mathf.PI*u);
                float tuck=Ease20(.06f,.46f,u)*(1f-Ease20(.58f,.91f,u));
                float a=i/6f;
                var end=new Vector3(1.026f+1.054f*a,.006f+.0045f*i,
                    1.28f-.091f*a+.084f*Mathf.Sin(3.14f*a));
                var p=Vector3.Lerp(leaf.start,end,air);
                p.x+=.028f*sway*Mathf.Sin(i+5f*u);
                p.z+=.028f*sway*Mathf.Cos(i+6f*u);
                p.y=Mathf.Lerp(leaf.start.y,end.y,air)+.025f*sway;
                leaf.page.localPosition=p;
                leaf.page.localRotation=Quaternion.Slerp(leaf.facing,
                    Quaternion.Euler(0,(-23f+42f*a)+5f*Mathf.Sin(i*2.7f),0),air)*
                    Quaternion.Euler(4f*tuck,0,Mathf.Sin(i*1.1f)*1.9f*tuck);
                leaf.Bend(u,.005f*tuck);
            }
        }

        void Lens20(float t)
        {
            EzPoints(out var top,out var face,out _,out _,out _);
            Vector3 eye,target; float lens;
            if(t<map20-.72f)
            {
                float u=Ease20(-.66f,map20-.78f,t);
                target=face+new Vector3(.015f,-.04f,.02f);
                target.y=Mathf.Max(target.y,top.y-.416f);
                eye=target+new Vector3(.21f-.28f*u,.005f,2.44f-.18f*u);
                lens=29f;
            }
            else if(t<map20+.66f)
            {
                eye=new Vector3(-.02f,2.83f,3.98f);
                target=new Vector3(-.34f,1.56f,.75f);lens=36.7f;
            }
            else if(t<mine20-.60f)
            {
                float u=Ease20(map20+.66f,mine20-.60f,t);
                target=new Vector3(-.20f,Top20,1.15f);
                eye=target+new Vector3(-.080f+.163f*u,2.30f-.10f*u,.67f-.035f*u);
                lens=36f;
            }
            else if(t<enter20)
            {
                // One take from the pointing hand to the eyes. Let the
                // actor raise his gaze before the push leaves the chart.
                float u=Ease20(mine20-.60f,enter20-.04f,t);
                float rise=Ease20(mine20+.82f,mine20+2.36f,t);
                var finish=face+new Vector3(.016f,-.127f,0f);
                finish.y=Mathf.Max(finish.y,top.y-.422f);
                target=Vector3.Lerp(new Vector3(-.25f,1.615f,.626f),finish,rise);
                eye=target+new Vector3(.57f-.30f*u,1.225f-.54f*u-.671f*rise,3.26f-.76f*u-.54f*rise);
                lens=36.7f-4.9f*u;
            }
            else if(t<Mathf.Min(ask20+.36f,spill20-.29f))
            {
                target=new Vector3(.41f,1.40f,.38f);
                eye=new Vector3(-.54f,1.91f,4.69f);lens=34f;
            }
            else if(t<spill20+.07f)
            {
                target=SkPos+new Vector3(-.11f,.774f,.236f);
                eye=target+new Vector3(-.495f,.636f,2.194f);lens=31.25f;
            }
            else if(t<Mathf.Min(then20-.12f,spill20+1.00f))
            {
                var page=pages20[LeafCount20-1].page;
                target=L(page.position)+new Vector3(.059f,.061f,.0f);
                eye=target+new Vector3(-.135f,.72f+Ease20(spill20+.5f,spill20+1.05f,t)*.53f,1.31f);
                lens=28.3f;
            }
            else if(t<expansion20-.045f)
            {
                // Leave room for both hands and hold the camera through
                // the sudden recoil so its full travel reads on screen.
                float u=Ease20(then20-.61f,then20+.18f,t);
                target=new Vector3(-.294f,1.948f,.10f);
                eye=target+new Vector3(.43f-.19f*u,.01f,2.88f-.16f*u);
                lens=36f;
            }
            else if(t<pivot20-.13f)
            {
                float u=Ease20(expansion20-.045f,pivot20-.22f,t);
                target=Vector3.Lerp(new Vector3(-.14f,2.077f,.18f),face,.67f);
                target.y=Mathf.Max(target.y-.112f,top.y-.49f);
                eye=target+new Vector3(1.256f-.09f*u,-.225f+.23f*u,1.962f-.125f*u);
                lens=34.2f;
            }
            else if(t<drop20-.04f)
            {
                float u=Ease20(pivot20-.13f,snap20,t);
                target=new Vector3(-.95f-.04f*u,1.72f,.37f);
                eye=new Vector3(-.86f-.25f*u,2.27f,3.43f);lens=36f;
            }
            else if(t<Mathf.Min(drop20+.83f,end20-.59f))
            {
                target=new Vector3(.69f,1.025f,.88f);
                eye=new Vector3(.29f,2.14f,5.50f);lens=40.5f;
            }
            else
            {
                target=face+new Vector3(.03f,-.03f,.025f);
                target.y=Mathf.Max(target.y,top.y-.40f);
                eye=target+new Vector3(.51f,-.092f,2.32f);lens=28.3f;
            }
            float move=OzMotion.Reduced?.15f:1f;
            float k=1f-Ease20(snap20,snap20+.17f,t);
            eye+=new Vector3(.008f*Mathf.Sin(t*1.35f),.006f*Mathf.Sin(t*1.91f),0)*move;
            if(t>=snap20 && t<drop20)target.y-=.019f*k*Mathf.Sin(56f*(t-snap20))*move;
            cam.transform.localPosition=eye;
            cam.transform.localRotation=Quaternion.LookRotation(target-eye,Vector3.up);
            cam.fieldOfView=lens;
            float distance=Vector3.Distance(eye,target);
            dof.gaussianStart.value=distance+.60f;
            dof.gaussianEnd.value=distance+2.9f;
        }

        internal void FinalFrame(float t,float dt)
        {
            float step=Frozen?0f:dt;
            clock+=step;
            TickSet(step);TickBanners(step);
            General20(t,step);Courier20(t,step);
            Lens20(t);
            PlaceCharacterLights();PlaceFloorShadows();
            if(ezUp)
            {
                ezUp.transform.localPosition=new Vector3(-.20f,1.51f,1.69f);
                ezUp.transform.rotation=Quaternion.LookRotation(ez.Rig.Head.position-ezUp.transform.position);
                ezUp.intensity=2.3f;
            }
            if(Time.unscaledTime>nextCamScan){nextCamScan=Time.unscaledTime+2f;ExcludeFromOtherCameras();}
            void Accent(float when,string path,float db,float pitch,string cue)
            { if(t>=when && prev20<when)Sfx(Sound20+path,db,pitch,cue); }
            Accent(map20+.34f,"SoundV3/s3_ui_chart_draw",-19f,1.12f,"twenty_sectors");
            Accent(spill20,"SoundV3/s3_ui_paper_slide_b",-12f,1.06f,"first_map");
            Accent(spill20+.16f,"SoundV3/s3_ui_paper_slide_a",-14f,.92f,"second_map");
            Accent(snap20,"sd_ui_stamp",-8f,1.13f,"case_lid");
            Accent(snap20+.039f,"DetailsV2/dv2_relay_click_a",-9f,1.14f,"case_latch");
            Accent(drop20+.04f,"SoundV3/s3_ui_paper_back_a",-12f,.90f,"files_slip");
            Accent(drop20+.32f,"sd_seat_thud_a",-12f,1.22f,"files_land");
            Accent(drop20+.38f,"SoundV3/s3_ui_dossier_in_a",-12f,.91f,"files_scatter");
            prev20=t;
        }
    }
}
