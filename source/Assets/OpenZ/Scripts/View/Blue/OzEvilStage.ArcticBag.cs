// OpenZ, GPL-3.0. Blue victory at Heavy Metal. This uses the outbound
// customs set, but the porter brings the general's own case to inspection.
using System;
using System.Collections.Generic;
using OpenZ.View;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        const float BagBench12=.214f, BagDepth12=1.37f, BagSeat12=2.73f;
        const float BagSnap12=10.36f, BagRaise12=10.54f, BagOpen12=11.43f;
        const float GripWidth12=.202f;
        // Give the general a separate aisle, keeping his original distance
        // to the booth, its glass, and the clerk's eyeline.
        static readonly Vector3 Aisle12=Vector3.left*.487f;
        static readonly Vector3 Rest12=new Vector3(BeltX,BagBench12+.266f*BagDepth12,.478f);
        static readonly Vector3 Porter12=new Vector3(BeltX,0,.187f);
        static readonly Vector3 Beside12=new Vector3(2.211f,0,.574f);
        Transform lock12, package12;
        Light inspection12;
        float prior12=-1f;

        void OpenCounter12()
        {
            if(!scanning || BoardLevel!="L12" || !caseGrip || !luggageLid)
                throw new InvalidOperationException("The inspection needs the L12 outbound hall");
            transform.Find("Baggage scanner").gameObject.SetActive(false);
            terminal.gameObject.SetActive(false);
            var lane=transform.Find("Checkpoint");
            lane.localPosition=new Vector3(.559f,0,-3.79f);
            lane.localScale=new Vector3(1.52f,1,1);
            lane.gameObject.SetActive(true);
            alarmRail=lane.Find("Metal alarm").GetComponent<Renderer>();
            foreach(Transform part in transform.Find("Departure tubes"))
                switch(part.name)
                {
                    case "Booth": case "Counter face": case "Metal edge": case "Counter":
                    case "Apron": case "Card slot": part.localPosition+=Aisle12; break;
                }
            officer.transform.localPosition+=Aisle12;
            // Same inspection bench, at the porter's carrying height. The
            // straps rest on its top, leaving the shell clear of the brass.
            var tray=transform.Find("Security bench");
            tray.localScale=new Vector3(1,BagBench12/Top,tray.localScale.z);
            tray.gameObject.SetActive(true);
            caseGrip.localRotation=Quaternion.Euler(-90,0,0);
            caseGrip.localPosition=Rest12;
            caseGrip.localScale=new Vector3(1.082f,1.10f,BagDepth12);
            MakeLeatherCase12(caseGrip,luggageLid);
            LoadContraband12();
            foreach(Transform tr in caseGrip.GetComponentsInChildren<Transform>(true))
                tr.gameObject.layer=Layer;
            foreach(var rd in caseGrip.GetComponentsInChildren<Renderer>(true))
            {
                rd.renderingLayerMask=LightMask;
                rd.lightProbeUsage=LightProbeUsage.Off;
                rd.receiveShadows=true;
            }
            inspection12=AddLight("Inspection light",LightType.Spot,new Vector3(1.025f,2.13f,1.877f),
                new Vector3(BeltX,.56f,1.018f),new Color(.84f,.92f,1f),0,3.8f,51f);
        }

        // Rounded rectangular lofts. Each loop has a true arc at each
        // corner. The profile continues over the welt and down inside the
        // case, so opening the hinge never exposes the back of a face.
        sealed class Leatherwork12
        {
            readonly List<Vector3> pos=new List<Vector3>(),norm=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>();
            readonly Dictionary<Material,List<int>> sub=new Dictionary<Material,List<int>>();
            readonly Transform parent;
            readonly OzEvilStage stage;
            public Leatherwork12(OzEvilStage s,Transform t){stage=s;parent=t;}
            public void Finish(string label)
            {
                var obj=new GameObject(label){layer=stage.Layer};
                obj.transform.SetParent(parent,false);
                var mesh=new Mesh{name=label};
                if(pos.Count>65534)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(pos);mesh.SetNormals(norm);mesh.SetUVs(0,uv);
                mesh.subMeshCount=sub.Count;
                var mats=new Material[sub.Count];
                int index=0;
                foreach(var part in sub)
                {
                    mats[index]=part.Key;
                    mesh.SetTriangles(part.Value,index++,false);
                }
                mesh.RecalculateBounds();
                stage.kitMeshes.Add(mesh);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                var rd=obj.AddComponent<MeshRenderer>();
                stage.Dress(obj,mats[0],true);
                rd.sharedMaterials=mats;
            }

            // d = inset, z = local height, a = outward normal's elevation.
            public void Form(Material material,Vector3 centre,Quaternion rot,float w,float h,float radius,
                             bool caps,params (float d,float z,float a)[] path)
            {
                if(!sub.TryGetValue(material,out var faces))sub[material]=faces=new List<int>();
                int n=radius>.045f?8:radius>.01f?4:2;
                int stride=4*(n+1)+1;
                float dx=.5f*w-radius,dy=.5f*h-radius;
                int first=pos.Count;
                for(int k=0;k<path.Length;k++)
                {
                    var (d,z,a)=path[k];
                    var slope=a*Mathf.Deg2Rad;
                    float r=Mathf.Max(.0001f,radius-d);
                    bool flat=caps&&(k==0||k==path.Length-1);
                    for(int i=0;i<stride;i++)
                    {
                        int q=i/(n+1),j=i%(n+1);
                        float ang=(q+j/(float)n)*Mathf.PI*.5f;
                        float x=Mathf.Cos(ang),y=Mathf.Sin(ang);
                        var p=new Vector3((q==1||q==2?-dx:dx)+x*r,(q==0||q==1||q==4?dy:-dy)+y*r,z);
                        pos.Add(centre+rot*p);
                        norm.Add(rot*new Vector3(x*Mathf.Cos(slope),y*Mathf.Cos(slope),Mathf.Sin(slope)));
                        float u=ang*radius+2*(dx*((q+1)/2)+dy*(q/2));
                        uv.Add(flat?new Vector2(p.x,p.y)*1.76f:new Vector2(u,z)*1.76f);
                        if(k==0||i==0)continue;
                        int e=pos.Count-1;
                        faces.Add(e-stride-1);faces.Add(e-stride);faces.Add(e);
                        faces.Add(e-stride-1);faces.Add(e);faces.Add(e-1);
                    }
                }
                if(!caps)return;
                int last=pos.Count-stride;
                for(int i=1;i<stride-2;i++)
                {
                    faces.Add(first);faces.Add(first+i+1);faces.Add(first+i);
                    faces.Add(last);faces.Add(last+i);faces.Add(last+i+1);
                }
            }

            public void Pad(Material m,Vector3 at,Quaternion rot,float w,float h,float radius,float thickness)
            {
                float b=Mathf.Min(radius*.74f,thickness*.41f);
                float low=-.5f*thickness,high=-low;
                Form(m,at,rot,w,h,radius,true,(b,low,-90),(0,low+b,0),
                     (0,high-b,0),(.28f*b,high-.28f*b,45),(b,high,90));
            }
        }

        // Periodic dye mottling, pressed grain and fine lighter scuffs.
        // Reuse the same small, mipmapped hide swatch across customs sets.
        static Texture2D hideSwatch12;
        static Texture2D HideSwatch12()
        {
            if(hideSwatch12)return hideSwatch12;
            const int n=256;
            float Grain(int x,int y,int period)
            {
                unchecked
                {
                    uint v=(uint)((x%period)*376127+(y%period)*199801+7111);
                    v=(v^(v>>16))*0x7feb352du;v=(v^(v>>15))*0x846ca68bu;
                    return ((v^(v>>16))&65535u)/65535f;
                }
            }
            float Dye(float u,float v,int f)
            {
                float x=u*f,y=v*f;int i=(int)x,j=(int)y;
                float a=Mathf.SmoothStep(0,1,x-i),b=Mathf.SmoothStep(0,1,y-j);
                return Mathf.Lerp(Mathf.Lerp(Grain(i,j,f),Grain(i+1,j,f),a),
                                  Mathf.Lerp(Grain(i,j+1,f),Grain(i+1,j+1,f),a),b);
            }
            var p=new Color32[n*n];
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                float u=x/(float)n,v=y/(float)n;
                float g=Grain(x,y,n),grain=Dye(u,v,76);
                float rub=Mathf.Max(0,Dye(u,v,14)-.57f);
                float crack=Mathf.Max(0,1-7*Mathf.Abs(grain-.5f));
                float a=142+43*Dye(u,v,5)+29*grain+43*g-31*crack+75*rub;
                byte grey=(byte)Mathf.Min(255,a);
                p[x+y*n]=new Color32(grey,(byte)Mathf.Min(255,a+49*rub),grey,255);
            }
            hideSwatch12=new Texture2D(n,n,TextureFormat.RGBA32,true)
                {name="Oxhide",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat,
                 anisoLevel=4,hideFlags=HideFlags.DontSave};
            hideSwatch12.SetPixels32(p);hideSwatch12.Apply(true,true);
            return hideSwatch12;
        }

        void MakeLeatherCase12(Transform frame,Transform lid)
        {
            foreach(Transform p in frame)if(p!=lid)p.gameObject.SetActive(false);
            foreach(Transform p in lid)p.gameObject.SetActive(false);
            var tray=new Leatherwork12(this,frame);
            var top=new Leatherwork12(this,lid);
            Material Hide(byte r,byte g,byte b,float sheen)
            {
                var m=Lit(new Color32(r,g,b,255),sheen,.035f);
                m.SetTexture("_BaseMap",HideSwatch12());
                return m;
            }
            var red=Hide(243,56,39,.32f);
            var oxblood=Hide(116,40,30,.38f);
            var dark=Hide(61,30,27,.29f);
            var velvet=Hide(35,51,65,.09f);
            var piping=Hide(63,80,89,.18f);
            var gilt=Lit(new Color32(239,169,66,255),.52f,.52f);
            var polish=Lit(new Color32(255,208,122,255),.49f,.31f);
            var bronze=Lit(new Color32(121,66,24,255),.4f,.42f);
            var flax=Lit(new Color32(232,167,92,255),.21f,.01f);
            var flat=Quaternion.identity;
            var front=Quaternion.Euler(90,0,0);
            var edge=Quaternion.Euler(0,90,0);

            void Shell(Leatherwork12 part,Vector3 centre,Quaternion rot,float back,float lip,float inside)
            {
                // Inset the underside and roll the lip over the foam.
                part.Form(red,centre,rot,1.086f,.662f,.091f,true,
                    (.046f,back,-90),(.019f,back+.006f,-53),(.005f,back+.02f,-24),
                    (0,back+.042f,0),(0,lip-.012f,0),(.004f,lip-.004f,45),
                    (.014f,lip,90),(.037f,lip,90),(.045f,lip-.007f,144),
                    (.048f,lip-.014f,180),(.048f,inside+.01f,180),(.058f,inside,90));
                // Two leather welts and a narrow rolled brass rim.
                void Welt(Material m,float at,float half,float width)
                {
                    part.Form(m,centre,rot,1.086f,.662f,.091f,false,
                        (.001f,at-half,-65),(-width,at-half*.57f,-24),(-width,at+half*.57f,24),(.001f,at+half,65));
                }
                Welt(oxblood,back+.043f,.025f,.004f);
                Welt(gilt,back+.043f,.004f,.007f);
                Welt(dark,lip-.018f,.018f,.005f);
                Welt(gilt,lip-.012f,.007f,.009f);
            }
            Shell(tray,new Vector3(0,-.49f,0),flat,-.251f,.025f,-.187f);
            Shell(top,new Vector3(0,-.332f,0),Quaternion.Euler(180,0,0),-.207f,-.001f,-.16f);
            tray.Pad(velvet,new Vector3(0,-.49f,-.174f),flat,.993f,.57f,.061f,.029f);
            top.Pad(velvet,new Vector3(0,-.332f,.148f),flat,.992f,.57f,.054f,.026f);
            for(int i=-6;i<=6;i++)
                top.Pad(piping,new Vector3(i*.072f,-.332f,.134f),flat,.057f,.522f,.027f,.012f);
            foreach(float sign in new[]{-1f,1f})
            {
                tray.Pad(velvet,new Vector3(sign*.469f,-.49f,-.079f),flat,.061f,.529f,.03f,.166f);
                tray.Pad(piping,new Vector3(sign*.471f,-.49f,.003f),flat,.053f,.514f,.025f,.011f);
                float x=.342f*sign;
                // Stitched saddle straps run under the feet and around the lid.
                tray.Pad(dark,new Vector3(x,-.49f,-.256f),flat,.078f,.614f,.03f,.02f);
                tray.Pad(oxblood,new Vector3(x,-.819f,-.117f),front,.082f,.247f,.019f,.031f);
                top.Pad(oxblood,new Vector3(x,-.659f,.096f),front,.082f,.187f,.018f,.031f);
                top.Pad(dark,new Vector3(x,-.332f,.21f),flat,.081f,.641f,.027f,.019f);
                top.Pad(oxblood,new Vector3(x,-.332f,.217f),flat,.069f,.622f,.025f,.01f);
                for(int j=0;j<21;j++)
                {
                    float d=-.613f+.028f*j;
                    foreach(float bias in new[]{-.027f,.027f})
                        top.Pad(flax,new Vector3(x+bias,d,.2224f),flat,.0033f,.016f,.0015f,.002f);
                }
                // Rolled hasps, matching sockets and a dark recessed keyway.
                tray.Pad(bronze,new Vector3(x,-.835f,-.029f),front,.14f,.104f,.019f,.023f);
                tray.Pad(gilt,new Vector3(x,-.845f,-.028f),front,.13f,.094f,.018f,.014f);
                top.Pad(bronze,new Vector3(x,-.675f,.055f),front,.143f,.104f,.022f,.023f);
                top.Pad(gilt,new Vector3(x,-.685f,.055f),front,.134f,.095f,.019f,.016f);
                top.Pad(polish,new Vector3(x,-.695f,.059f),front,.104f,.053f,.019f,.015f);
                top.Pad(bronze,new Vector3(x,-.702f,.057f),front,.077f,.03f,.012f,.009f);
                tray.Pad(polish,new Vector3(x,-.852f,-.026f),front,.069f,.069f,.034f,.015f);
                tray.Pad(ink,new Vector3(x,-.86f,-.019f),front,.024f,.024f,.0119f,.004f);
                tray.Pad(ink,new Vector3(x,-.86f,-.036f),front,.011f,.023f,.004f,.005f);
                foreach(float bias in new[]{-.048f,.048f})
                    tray.Pad(polish,new Vector3(x+bias,-.853f,-.03f),front,.012f,.012f,.0059f,.006f);

                // Cast shoulder plates and riveted brass protectors around
                // the rounded end of each strap.
                foreach(float flank in new[]{-1f,1f})
                {
                    float y=flank*.235f;
                    tray.Pad(gilt,new Vector3(.54f*sign,-.49f+y,-.177f),edge,.103f,.072f,.026f,.017f);
                    top.Pad(gilt,new Vector3(.54f*sign,-.332f+y,.136f),edge,.091f,.072f,.026f,.017f);
                    top.Pad(polish,new Vector3(.55f*sign,-.332f+y,.13f),edge,.021f,.021f,.01f,.009f);
                    tray.Pad(polish,new Vector3(.55f*sign,-.49f+y,-.174f),edge,.021f,.021f,.01f,.009f);
                }
                tray.Pad(gilt,new Vector3(.315f*sign,-.09f,-.03f),flat,.048f,.21f,.023f,.054f);
                tray.Pad(bronze,new Vector3(.315f*sign,-.15f,-.033f),front,.083f,.102f,.021f,.036f);
                tray.Pad(gilt,new Vector3(.317f*sign,-.156f,.02f),edge,.053f,.053f,.026f,.147f);
            }
            tray.Pad(oxblood,new Vector3(0,0,-.025f),flat,.669f,.072f,.035f,.071f);
            tray.Pad(red,new Vector3(0,0,-.025f),flat,.566f,.076f,.035f,.076f);
            // Engraved oval-ended plaque. The lettering remains legible
            // from the queue even when the case is open.
            tray.Pad(bronze,new Vector3(0,-.823f,-.094f),front,.551f,.151f,.041f,.022f);
            tray.Pad(polish,new Vector3(0,-.835f,-.094f),front,.534f,.132f,.032f,.012f);
            tray.Pad(gilt,new Vector3(0,-.842f,-.094f),front,.516f,.114f,.029f,.006f);
            foreach(float x in new[]{-.235f,.235f})
                tray.Pad(bronze,new Vector3(x,-.846f,-.094f),front,.017f,.017f,.008f,.006f);
            OzBorderType.Print(frame,"EVILZOD",new Vector3(0,-.8465f,-.094f),.418f,.066f,ink,kitMeshes)
                .localRotation=Quaternion.Euler(-90,180,0);
            // Printed destination ticket, angled as if pasted by hand.
            var ticket=Quaternion.Euler(0,0,-11);
            void Label(Material m,float x,float y,float z,float w,float h)
                =>top.Pad(m,new Vector3(.061f,-.329f,z)+ticket*new Vector3(x,y,0),ticket,w,h,.002f,.003f);
            Label(paper,0,0,.208f,.24f,.188f);
            Label(enamel,0,.052f,.21f,.239f,.045f);
            for(int j=0;j<16;j++)Label(ink,-.094f+j*.0125f,-.029f,.21f,j%3==0?.009f:.004f,j%5==0?.073f:.057f);
            // Independently moving spring catch, seated on the stationary half.
            tray.Pad(bronze,new Vector3(.544f,-.32f,-.039f),edge,.119f,.15f,.021f,.022f);
            tray.Pad(gilt,new Vector3(.554f,-.32f,-.039f),edge,.11f,.141f,.017f,.018f);
            lock12=new GameObject("Spring catch").transform;
            lock12.SetParent(frame,false);
            lock12.localPosition=new Vector3(.574f,-.32f,-.038f);
            var button=new Leatherwork12(this,lock12);
            button.Pad(oxblood,Vector3.zero,edge,.077f,.108f,.015f,.034f);
            for(int j=-2;j<=2;j++)button.Pad(polish,new Vector3(.017f,j*.017f,0),edge,.052f,.006f,.0029f,.005f);
            button.Finish("Thumb switch");
            tray.Finish("Suitcase and fitted lining");
            top.Finish("Bound leather lid");
        }

        // Use the shipped cutscene hull, its painted fins, and the warning
        // disc baked on those exact hull triangles. All dimensions below are
        // in the leather case's own coordinates, before its hinge rotates.
        void LoadContraband12()
        {
            var source=Resources.Load<GameObject>("OpenZ/FX/legacy_nuke");
            var skin=Resources.Load<Texture2D>(NukeFinsRes);
            var src=source?source.GetComponentInChildren<MeshFilter>(true):null;
            if(!src || !src.sharedMesh || !skin || !src.TryGetComponent(out MeshRenderer original))
                throw new InvalidOperationException("Missing OpenZ inspection payload");
            var b=src.sharedMesh.bounds;
            Vector3 Vec(float[] a,int i=0)=>new Vector3(a[i],a[i+1],a[i+2]);
            if(Vector3.Distance(b.min,Vec(OzL10NukeDecal.BoundsMin))>.003f ||
               Vector3.Distance(b.max,Vec(OzL10NukeDecal.BoundsMax))>.003f)
                throw new InvalidOperationException("Inspection hull does not fit the painted warning");
            var payload=new GameObject("Contraband");
            package12=payload.transform;
            package12.SetParent(caseGrip,false);
            // Hull Z along the long edge. Its painted -Y face points out of
            // the fitted foam, towards the inspection close-up.
            package12.localRotation=Quaternion.LookRotation(Vector3.left,Vector3.back);
            package12.localScale=new Vector3(.508f/b.size.x,.303f/b.size.y,.863f/b.size.z);
            package12.localPosition=new Vector3(0,-.49f,-.1595f+.303f*.5f)
                -package12.localRotation*Vector3.Scale(b.center,package12.localScale);
            payload.AddComponent<MeshFilter>().sharedMesh=src.sharedMesh;
            var mats=original.sharedMaterials;
            for(int i=0;i<mats.Length;i++)
            {
                var m=new Material(mats[i]){hideFlags=HideFlags.DontSave};
                if(m.HasProperty("baseColorTexture"))m.SetTexture("baseColorTexture",skin);
                madeMats.Add(m);mats[i]=m;
            }
            payload.AddComponent<MeshRenderer>().sharedMaterials=mats;
            var p=OzL10NukeDecal.V;
            var vertices=new Vector3[p.Length/3];
            var normals=new Vector3[vertices.Length];
            var texcoords=new Vector2[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            {
                normals[i]=Vec(OzL10NukeDecal.N,3*i);
                vertices[i]=Vec(p,3*i)+normals[i]*.004f;
                texcoords[i]=new Vector2(OzL10NukeDecal.UV[i*2],OzL10NukeDecal.UV[i*2+1]);
            }
            var stamp=new Mesh{name="Customs hull paint",vertices=vertices,normals=normals,
                uv=texcoords,triangles=OzL10NukeDecal.T};
            stamp.RecalculateBounds();kitMeshes.Add(stamp);
            var patch=new GameObject("Painted warning");
            patch.transform.SetParent(package12,false);
            patch.AddComponent<MeshFilter>().sharedMesh=stamp;
            patch.AddComponent<MeshRenderer>();
            var paint=Glow(new Color32(255,255,255,255),Color.white,.29f);
            var tex=NukeDecalTexture();
            paint.SetTexture("_BaseMap",tex);paint.SetTexture("_EmissionMap",tex);
            paint.SetFloat("_Smoothness",.19f);
            Dress(patch,paint,false);
        }

        // Constant travel through the lane, with the last stride easing
        // into the mark. Distance advances each actor's own authored walk.
        static float Travel12(float t,float span,float length)
        {
            float u=Mathf.Clamp01(t/span);
            float brake=Mathf.Max(0,u-.77f);
            return length*(u-brake*brake/.46f)/.885f;
        }

        void Passenger12(float t,float dt)
        {
            var r=ez.Rig;
            float travelled=Travel12(t,2.052f,2.96f);
            float turn=Rise34(t,1.52f,2.4f);
            if(t<2.052f)
            {
                ez.Root.localPosition=GeneralSpot+Aisle12+new Vector3(0,-.135f*r.Scale-.002f,travelled-2.96f);
                ezYaw=ezYawGoal=-44f*turn;
                ApplyYaw(ez,ezYaw);
                r.TickWalk(Mathf.Max(0,travelled-walked)/Mathf.Max(.72f,r.WalkSpeed));
                walked=travelled;
                PlantPassengerBoots(NorthGate);
                r.Lean(4.2f,0,-3f*turn);
                r.LookAt(Vector3.Lerp(r.Local(0,2.04f,1.94f),ClerkEyes,turn),1,33,16,.34f);
                r.HeadAdd(-2.2f,1.6f,0);
                TickJawAndEyes(dt);
                r.FinishWalkBlend();
                return;
            }
            if(r.Walking)r.StopWalk(.25f);
            r.TickWalk(dt);
            // Look at the latch during its insert. His near pauldron
            // otherwise crosses the desk camera at both ends of this turn.
            float regard=Beat34(t,9.46f,10.18f,11.91f,12.52f);
            float denial=Beat34(t,6.14f,6.49f,6.98f,7.39f);
            float shock=Beat34(t,14.61f,15.26f,15.56f,16.14f);
            float appeal=Beat34(t,15.49f,15.97f,16.76f,17.4f);
            float drop=Rise34(t,20.87f,21.5f);
            float point=Beat34(t,16.33f,16.81f,17.29f,17.86f);
            float lookBack=Rise34(t,20.73f,21.36f);
            // Settle into a split stance before the cut. In the two-shot the
            // boots stay planted while his shoulders follow the glance.
            float stance=Rise34(t,19.9f,20.55f);
            float swivel=stance*Mathf.Lerp(-27f,29f,lookBack);
            Vector3 look=Vector3.Lerp(ClerkEyes,package12.position,regard);
            // Blend the limited neck angles, never the two world points.
            // Their chord passes behind his head at the end of the scene.
            if(lookBack>=1f)look=sk.Rig.Head.position;
            else if(lookBack>0f)
            {
                var origin=r.Head.position;
                float Slope(Vector3 target)
                {
                    var v=target-origin;
                    return Mathf.Clamp(v.y/Mathf.Max(.01f,Vector3.ProjectOnPlane(v,Vector3.up).magnitude),-.286745f,.286745f);
                }
                // His feet already face -8 degrees. Both destinations are
                // beyond the 24-degree neck stops in General34.
                var arc=Quaternion.AngleAxis(Mathf.Lerp(-24f,24f,lookBack),Vector3.up)*r.Fwd;
                float slope=Mathf.Lerp(Slope(look),Slope(sk.Rig.Head.position),lookBack);
                look=origin+3f*(arc+Vector3.up*slope);
            }
            ez.Root.localPosition=GeneralSpot+Aisle12-Vector3.up*((.135f*r.Scale+.002f)*r.WalkWeight);
            General34(t,dt,-44f*turn+68f*regard+36f*stance+22f*point,
                3+7f*regard-4f*denial-11*shock+8*appeal+9*drop,2*shock-4f*point,
                -5*appeal+9*point+swivel,2+6*denial+9*shock-5*drop,.019f+.087f*regard+.074f*drop,look,
                -5f*denial+7*regard-8*shock+6*drop,3f*denial-4.1f*appeal);
            // LookAt clamps its yaw against the root. Carry that existing
            // head target and the resting gloves with the turned torso.
            if(stance>0)r.HeadAdd(0,0,swivel);
            Vector3 RestHand(float x,float y,float z)
            {
                var p=r.Local(x,y,z);
                return stance>0?ez.Root.position+Quaternion.AngleAxis(swivel,Vector3.up)*(p-ez.Root.position):p;
            }
            // The lid swings back towards him. Keep the low hand on his
            // trouser seam and point over the raised rim.
            var right=Vector3.Lerp(RestHand(.601f,1.216f,-.076f),r.Local(.637f,1.68f,.421f),appeal);
            right=Vector3.Lerp(right,r.Local(.743f,1.683f,.42f),point);
            Hand34(true,right,.129f+.81f*appeal,point,package12.position);
            var left=Vector3.Lerp(RestHand(-.536f,1.25f,.082f),r.Local(-.512f,1.639f,.348f),shock+.74f*appeal);
            Hand34(false,left,.19f+.71f*(shock+appeal));
            r.PalmTo(false,Vector3.up,appeal*.84f);
            r.FinishWalkBlend();
        }

        // The helper changes sides before reaching the spring catch. Place
        // the next foot first and settle the weight over the planted pair.
        static Vector3 PorterMark12(float u)
        {
            return new Vector3(Mathf.Lerp(Porter12.x,Beside12.x,Mathf.Clamp01(u/.76f)),0,
                Mathf.Lerp(Porter12.z,Beside12.z,Rise34(u,.72f,1)));
        }
        static float PorterYaw12(float u)=>-41*Rise34(u,.52f,1);
        void SideSteps12(float travel)
        {
            if(travel<=0||travel>=1)return;
            var a=sk.Rig;
            float step=travel*10;
            float crouch=Rise34(travel,0,.08f)*(1-Rise34(travel,.92f,1));
            a.Hips.position-=Vector3.up*((.035f+.012f*Mathf.Cos(step*Mathf.PI*2))*crouch);
            void Boot(Transform upper,Transform knee,Transform foot,bool right)
            {
                float sweep=Mathf.Floor((step-(right?0:1))*.5f)*2+(right?0:1);
                float phase=Mathf.Clamp01(step-sweep);
                float shift=Mathf.SmoothStep(0,1,phase);
                float start=Mathf.Clamp01((sweep-1)*.1f),stop=sweep>=8?1f:Mathf.Clamp01((sweep+1)*.1f);
                float u=Mathf.Lerp(start,stop,shift);
                Vector3 center=transform.TransformPoint(PorterMark12(u));
                var rotate=Quaternion.AngleAxis(PorterYaw12(u)-skYaw,Vector3.up);
                var pitch=rotate*foot.rotation;
                var p=center+rotate*(foot.position-sk.Root.position)+Vector3.up*(.05f*Mathf.Sin(phase*Mathf.PI)+(.035f+.012f*Mathf.Cos(step*Mathf.PI*2))*crouch);
                a.IkChain(upper,knee,foot,p,a.Fwd+(right?.17f:-.17f)*a.Right);
                foot.rotation=pitch;
            }
            Boot(a.UpLegR,a.LegR,a.FootR,true);
            Boot(a.UpLegL,a.LegL,a.FootL,false);
        }

        // Solve to the mitten sockets, preserving the glove's bind axes.
        // The exact same grip and hinge move through every camera cut.
        void PorterHands12(float t)
        {
            var a=sk.Rig;
            float release=Rise34(t,BagSeat12+.07f,BagSeat12+.52f);
            float press=Beat34(t,9.74f,BagSnap12-.04f,BagSnap12+.04f,BagRaise12+.14f);
            float recoil=Beat34(t,BagRaise12+.07f,BagRaise12+.35f,11.38f,12.12f);
            float shrug=Beat34(t,21.19f,21.54f,21.88f,22.26f);
            for(int side=-1;side<=1;side+=2)
            {
                bool right=side>0;
                var wrist=right?a.HandR:a.HandL;
                var grip=caseGrip.TransformPoint(new Vector3(side*GripWidth12,0,-.025f));
                var free=right?a.Local(.33f+.063f*shrug,.418f+.31f*recoil+.23f*shrug,.09f+.082f*shrug)
                    :a.Local(-.308f-.034f*shrug,.418f+.197f*recoil+.23f*shrug,-.119f);
                var forward=-caseGrip.up;
                var bind=right?passBindR:passBindL;
                var hold=Quaternion.LookRotation(forward-.28f*side*caseGrip.right,caseGrip.forward)*bind;
                var offset=Quaternion.Inverse(wrist.rotation)*(a.HandPoint(right)-wrist.position);
                var goal=Vector3.Lerp(grip-hold*offset,free,release);
                var pressRot=Quaternion.LookRotation(-transform.right+.21f*transform.forward,Vector3.up)*bind;
                if(right)
                {
                    var lockPoint=lock12.TransformPoint(new Vector3(.019f,0,.009f));
                    goal=Vector3.Lerp(goal,lockPoint-pressRot*offset,press);
                }
                a.IkArmHinge(right,goal,a.Right*side*.84f-Vector3.up*.63f-a.Fwd*.37f);
                var pose=Quaternion.Slerp(hold,wrist.rotation,release);
                if(right)pose=Quaternion.Slerp(pose,pressRot,press);
                a.TwistSpread(right,pose,.86f);
            }
        }

        void PorterFrame12(float t,float dt)
        {
            var a=sk.Rig;
            float run=Travel12(t,2.391f,3.44f);
            float sideways=Rise34(t,3.43f,6.19f);
            float heave=Beat34(t,1.84f,2.18f,2.36f,BagSeat12);
            float load=1-Rise34(t,2.28f,BagSeat12);
            float blink=Beat34(t,2.51f,2.62f,2.68f,2.765f)+Beat34(t,10.52f,10.59f,10.71f,10.843f)
                +Beat34(t,21.03f,21.12f,21.19f,21.27f);
            sk.Root.localPosition=PorterMark12(sideways)+Vector3.forward*(run-3.44f);
            float wave=0;
            if(t<2.391f)
            {
                skYaw=skYawGoal=0;
                ApplyYaw(sk,0);
                a.TickWalk(Mathf.Max(0,run-followed)/Mathf.Max(.35f,a.WalkSpeed));
                followed=run;
                wave=Mathf.Sin(4*Mathf.PI*a.WalkPhase);
                a.Lean(-5.3f-5.8f*heave,1.5f*wave,0);
                a.LookAt(Vector3.Lerp(a.Local(0,1.34f,1.71f),a.Local(0,.61f,.71f),heave),1,29,25,.31f);
                skMood=SkMood.Worried;
                if(eyeL!=null&&eyeR!=null){ApplyEye(eyeL,dt,blink);ApplyEye(eyeR,dt,blink);}
                a.FinishWalkBlend();
            }
            else
            {
                if(a.Walking)a.StopWalk(.196f);
                a.TickWalk(dt);
                float set=Beat34(t,2.39f,2.756f,2.97f,3.42f);
                float watch=Beat34(t,8.91f,9.77f,12.06f,12.88f);
                float pull=Beat34(t,9.58f,10.273f,10.4f,10.79f);
                float scare=Beat34(t,10.485f,10.86f,11.07f,11.96f);
                float sorry=Rise34(t,21.02f,21.57f);
                float listen=Beat34(t,6.94f,7.72f,8.96f,9.61f)+Beat34(t,17.14f,17.68f,20.96f,21.38f);
                var look=Vector3.Lerp(ez.Rig.Head.position,ClerkEyes,listen);
                look=Vector3.Lerp(look,package12.position,Mathf.Max(watch,1-Rise34(t,2.8f,3.42f)));
                look=Vector3.Lerp(look,lock12.position,pull);
                Corporal34(t,dt,PorterYaw12(sideways)+9*sorry,3+12*set+14*pull-12*scare+7*sorry,
                    4*set-8*scare-7*sorry,5*watch+6*sorry,0,look,
                    scare>.35f?SkMood.Scared:t>10.33f?SkMood.Worried:t>6.49f?SkMood.Confused:SkMood.Suspicious,blink);
                a.FinishWalkBlend();
                SideSteps12(sideways);
            }
            float carry=.139f*load+.036f*heave+.009f*wave*load;
            caseGrip.localPosition=Rest12+new Vector3(0,carry,run-3.44f);
            caseGrip.localRotation=Quaternion.Euler(0,0,.976f*wave*load)*Quaternion.Euler(-90,0,0);
            var push=Beat34(t,BagSnap12-.065f,BagSnap12,BagSnap12+.062f,BagSnap12+.16f);
            lock12.localPosition=new Vector3(.574f-.011f*push,-.32f,-.038f);
            var open=Rise34(t,BagRaise12,BagOpen12);
            float settle=Beat34(t,BagOpen12-.114f,BagOpen12,BagOpen12+.022f,BagOpen12+.222f);
            luggageLid.localRotation=Quaternion.Euler(-86.7f*open-2.6f*settle,0,0);
            inspection12.intensity=1.02f*Rise34(t,BagRaise12+.22f,BagOpen12);
            PorterHands12(t);
        }

        void BagLens12(float t)
        {
            void Take(string name,float a,float b,Vector3 from,Vector3 to,Vector3 aim,float angle)
            {
                var offset=name=="passport_desk"||name=="Protest"||name=="Nothing to declare"?Aisle12:Vector3.zero;
                BorderLens(name,offset+Vector3.Lerp(from,to,Glide34(t,a,b)),offset+aim,angle);
            }
            void Booth(float a,float b,float trim)
                =>Take("passport_desk",a,b,new Vector3(-.016f,1.871f,.546f),
                    new Vector3(-.204f,1.948f,.394f),AlertOfficer+Vector3.up*.045f,43.2f+trim);
            var center=Rest12+new Vector3(0,0,.54f);
            if(t<1.73f)
            {
                var k=Glide34(t,0,1.73f);
                var origin=Vector3.Lerp(new Vector3(1.79f,1.821f,.509f),new Vector3(1.951f,1.665f,2.748f),k);
                var near=(ez.Root.localPosition+sk.Root.localPosition)*.5f;
                BorderLens("Arrivals",origin,new Vector3(.687f,1.16f,near.z+.254f),49.7f);
            }
            else if(t<3.04f)
                Take("Heavy luggage",1.73f,3.04f,new Vector3(3.658f,1.312f,1.026f),
                    new Vector3(3.281f,1.263f,1.069f),new Vector3(1.347f,.772f,.497f),44.3f);
            else if(t<5.55f)Booth(3.04f,5.55f,1.4f);
            else if(t<7.68f)
                Take("Nothing to declare",5.55f,7.68f,new Vector3(-.866f,1.763f,1.434f),
                    new Vector3(-.749f,1.869f,1.127f),GeneralSpot+new Vector3(-.055f,1.947f,.036f),36.8f);
            else if(t<9.44f)Booth(7.68f,9.44f,-3.1f);
            else if(t<10.89f)
                Take("Thumb catch",9.44f,10.89f,new Vector3(2.453f,1.321f,2.48f),
                    new Vector3(2.522f,1.171f,2.208f),new Vector3(2.03f,.792f,.718f),40.2f);
            else if(t<12.62f)
                Take("Confiscated",10.89f,12.62f,new Vector3(1.516f,2.061f,2.313f),
                    new Vector3(1.336f,1.963f,1.895f),center+Vector3.up*.048f,35.8f);
            else if(t<15.32f)Booth(12.62f,15.32f,-2.36f);
            else if(t<17.26f)
                Take("Protest",15.32f,17.26f,new Vector3(-.768f,1.742f,1.999f),
                    new Vector3(-.689f,1.797f,1.532f),GeneralSpot+new Vector3(-.027f,1.912f,.038f),41.8f);
            else if(t<20.59f)
                Take("passport_desk",17.26f,20.59f,new Vector3(-.101f,1.937f,.523f),
                    new Vector3(-.236f,1.898f,.317f),AlertOfficer+Vector3.up*.094f,38.2f);
            else
                Take("Two inches",20.59f,22.2f,new Vector3(.723f,1.545f,4.346f),
                    new Vector3(.817f,1.506f,4.093f),new Vector3(1.032f,1.234f,.309f),44.8f);
        }

        internal void ArcticBagFrame(float t,float dt,string role,float jaw)
        {
            t=Mathf.Max(0,t);
            if(!package12)OpenCounter12();
            if(prior12<0 || t<prior12)
            {
                walked=followed=0;
                ez.Rig.StopWalk();sk.Rig.StopWalk();
                ez.Rig.StartWalkCut();sk.Rig.StartWalkCut();
            }
            prior12=t;
            clock=t+.07f;
            ezMouth=ezMouthSmooth=role=="EvilZod"?jaw:0;
            OzPassportClerk.Pose(officer,clock,role=="Clerk"?jaw:0,0);
            float question=Beat34(t,3.22f,4.27f,5.23f,5.78f);
            float down=Beat34(t,8.59f,9.1f,12.86f,13.72f)+Beat34(t,17.49f,17.81f,18.12f,18.66f);
            float nod=Beat34(t,19.26f,19.62f,19.74f,20.24f);
            if(clerkHead)clerkHead.localRotation*=Quaternion.Euler(-4+4.8f*question+14*down+4.3f*nod,4-11*down,2.2f);
            alarmRail.sharedMaterial=t<BagOpen12?signalGreen:signalAmber;
            Passenger12(t,dt);
            PorterFrame12(t,dt);
            PlaceFloorShadows();
            BagLens12(t);
        }
    }
}
