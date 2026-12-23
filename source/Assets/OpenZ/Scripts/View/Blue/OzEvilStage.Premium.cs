// OpenZ, GPL-3.0
// L16, Blue victory. One continuous performance on the existing HQ stage.
// Time is the voice track's playhead, including the opening silence.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        static readonly Vector3 GeneralHQ = new Vector3(.45f,0,-.52f);
        static readonly Vector3 AideHQ = new Vector3(2.13f,0,-.08f);
        Light premiumBagLight;
        Vector3 premiumLeftGlow, premiumRightGlow;

        internal void SetupPremium()
        {
            // The ending director steps both actors and the lens. Running the HQ
            // LateUpdate too would overwrite the pose with the default scene.
            enabled = false;
            if(!HasEvilZod || !HasSidekick || !boardScreen)
                throw new InvalidOperationException("The Blue victory needs its cast and tactical screen");
            PlaceStand(false);
            ButtonOffstage();
            GunHidden();
            SetWallBeacons(false);
            ResetEvilZod(GeneralHQ);
            ResetSidekick(AideHQ,true);
            if(eyeL!=null && eyeL.glow) premiumLeftGlow=eyeL.glow.localScale;
            if(eyeR!=null && eyeR.glow) premiumRightGlow=eyeR.glow.localScale;
            pointer34 = new[] { ez.Rig.Find("mixamorigRightHandIndex1"), ez.Rig.Find("mixamorigRightHandIndex2"),
                ez.Rig.Find("mixamorigRightHandIndex3") };
            shadePalm34 = Quaternion.Inverse(Quaternion.LookRotation(sk.Rig.Right,Vector3.up))*sk.Rig.HandR.rotation;
            if(vol && vol.sharedProfile)
            {
                if(vol.sharedProfile.TryGet<Vignette>(out var vignette)) vignette.intensity.Override(.219f);
                if(vol.sharedProfile.TryGet<Bloom>(out var bloom)) bloom.intensity.Override(.54f);
            }
            // The smaller banners stand directly in front of the console.
            // Keep each cloth on the rod, clear of the pole behind it even
            // when sway, drift and ripple peak together.
            foreach (string flag in new[]{"BsBannerRed/Cloth","BsBannerBlue/Cloth"})
            {
                var cloth=transform.Find(flag);
                if(!cloth) continue;
                cloth.localPosition=new Vector3(0,0,.026f);
                cloth.localScale=new Vector3(1,1,Mathf.Min(1f,.033f/Mathf.Max(.001f,1.85f*Mathf.Abs(ClothAmp))));
                LinePremiumBanner(cloth,flag=="BsBannerRed/Cloth");
            }
            BuildBlueWorld();
            CarryOnHQ();
            PlaceCharacterLights();
            PremiumLens(0f);
        }

        // The print contains translucent black vertical threads, even in
        // the solid field. Back just the HQ standards with dyed cloth. Share
        // the moving mesh so the lining follows each ripple without a lag.
        void LinePremiumBanner(Transform cloth,bool red)
        {
            var mesh=cloth.GetComponent<MeshFilter>().sharedMesh;
            foreach(var c in cloths)
            {
                if(c.mesh!=mesh || c.rest.Length!=39)continue;
                // The source is 1024 x 2560. The fork at the middle of
                // the hem reaches 230 px above the two lower corners.
                // Keep the vertex above the notch clear of its new edge.
                var uv=mesh.uv;
                void Row(int index,float v)
                {
                    uv[index].y=v;
                    c.rest[index].y=(v-1f)*c.h;
                    c.pos[index]=c.rest[index];
                }
                Row(1,230f/2560f);
                Row(4,.128f);
                mesh.uv=uv;
                mesh.vertices=c.pos;
                mesh.RecalculateNormals();
                var backing=new GameObject("Dyed lining");
                backing.transform.SetParent(cloth,false);
                backing.transform.localPosition=Vector3.back*(.005f/cloth.localScale.z);
                backing.AddComponent<MeshFilter>().sharedMesh=mesh;
                backing.AddComponent<MeshRenderer>();
                var dye=Lit(red ? new Color32(148,23,21,255) : new Color32(27,53,113,255),.17f,0f);
                if(dye.HasProperty("_Cull"))dye.SetFloat("_Cull",0f);
                Dress(backing,dye,false);
                break;
            }
        }

        void CarryOnHQ()
        {
            // Use the L12 case closed, turned to expose its catch and ticket.
            ink = Lit(new Color32(23,28,37,255),.3f,.28f);
            enamel = Lit(new Color32(43,75,87,255),.4f,.35f);
            brass = Lit(new Color32(237,174,54,255),.38f,.37f);
            paper = Lit(new Color32(226,216,185,255),.12f,0f);
            bool before = scanning;
            try { scanning = true; BuildLeatherCase(); }
            finally { scanning = before; }
            caseGrip.localScale = new Vector3(1.082f,1.10f,BagDepth12);
            caseGrip.localRotation = Quaternion.Euler(0,-42f,0);
            MakeLeatherCase12(caseGrip,luggageLid);
            // The closed shell stands on four short brass studs. Its deepest
            // hasp reaches -.8645, leaving 6 mm of actual deck clearance.
            var feet=new Leatherwork12(this,caseGrip);
            foreach(float x in new[]{-.448f,.448f})
                foreach(float z in new[]{-.144f,.137f})
                    feet.Pad(brass,new Vector3(x,-.835f,z),Quaternion.Euler(90,0,0),.074f,.082f,.025f,.07f);
            feet.Finish("Travel feet");
            caseGrip.localPosition = new Vector3(4.024f,.87f*caseGrip.localScale.y,.372f);
            foreach(var tr in caseGrip.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = Layer;
            foreach(var rd in caseGrip.GetComponentsInChildren<Renderer>(true))
            {
                rd.renderingLayerMask = LightMask;
                rd.lightProbeUsage = LightProbeUsage.Off;
            }
            if(EnsureShadowKit())
                SetShadow(ShadowQuadOf("Case contact",blobMat),caseGrip.localPosition,
                    caseGrip.localRotation*Vector3.forward,1.88f,1.12f,.76f);
            premiumBagLight = AddLight("Luggage pin",LightType.Spot,new Vector3(3.43f,2.52f,2.73f),
                caseGrip.localPosition-Vector3.up*.39f,new Color(1f,.823f,.608f),12f,5.3f,57f);
            premiumBagLight.innerSpotAngle = 39f;
            premiumBagLight.enabled = false;
        }

        internal void PremiumFrame(float t,float dt,string role,float jaw)
        {
            if(!Live || Frozen) return;
            clock = t;
            dt = Mathf.Clamp(dt,0f,.10f);
            ezMouth = ezMouthSmooth = string.Equals(role,"EvilZod",StringComparison.OrdinalIgnoreCase) ? Mathf.Clamp01(jaw) : 0f;
            skMouth = skMouthSmooth = string.Equals(role,"Sidekick",StringComparison.OrdinalIgnoreCase) ? Mathf.Clamp01(jaw) : 0f;
            WorldTruth(t);
            TickBanners(dt);
            GeneralPremium(t,dt);
            AidePremium(t,dt);
            PlaceCharacterLights();
            PlaceFloorShadows();
            bool baggage = t>=30.90f && t<33.25f;
            if(premiumBagLight.enabled!=baggage) premiumBagLight.enabled = baggage;
            PremiumLens(t);
            if(Time.unscaledTime>=nextCamScan)
            {
                nextCamScan = Time.unscaledTime+2f;
                ExcludeFromOtherCameras();
            }
        }

        void GeneralPremium(float t,float dt)
        {
            var r = ez.Rig;
            // Put the turns to and from the screen inside its cutaways.
            float admire = 1f-Rise34(t,1.13f,2.23f);
            float proof = Beat34(t,11.91f,13.21f,14.28f,15.88f);
            float board = admire+proof;
            float bask = Beat34(t,2.14f,3.37f,5.67f,6.42f);
            float expand = Beat34(t,2.57f,3.68f,5.24f,6.27f);
            float sigh = Beat34(t,5.81f,6.23f,6.41f,6.87f);
            float relief = Beat34(t,6.58f,7.14f,7.93f,8.94f);
            float listen = Beat34(t,8.06f,8.51f,11.57f,12.37f);
            float recoil = Beat34(t,15.57f,15.91f,16.35f,17.35f);
            float glare = Beat34(t,16.21f,17.21f,17.87f,18.42f);
            float order = Beat34(t,17.86f,18.36f,19.01f,19.56f);
            float privateJet = Beat34(t,19.59f,20.44f,21.64f,22.17f);
            float listenAgain = Beat34(t,22.01f,22.46f,23.89f,24.47f);
            float concede = Beat34(t,24.12f,24.88f,26.67f,27.15f);
            float fine = Beat34(t,24.81f,25.09f,25.24f,25.69f);
            float economy = Beat34(t,25.82f,26.26f,26.42f,26.96f);
            float windUp = Beat34(t,26.74f,27.18f,27.38f,27.91f);
            float premium = Beat34(t,27.31f,27.93f,28.59f,29.3f);
            float stare = Beat34(t,28.67f,29.43f,30.55f,31.61f);
            float inspect = Beat34(t,31.05f,32.13f,33.27f,33.79f);
            float freeze = Rise34(t,33.29f,33.53f);
            float settle = Rise34(t,33.61f,34.38f);

            var aide = transform.TransformPoint(AideHQ+new Vector3(0,1.035f,.055f));
            var horizon = transform.TransformPoint(GeneralHQ+new Vector3(1.93f,2.25f,3.02f));
            var eyes = Vector3.Lerp(horizon,transform.TransformPoint(BoardPoint),board);
            eyes = Vector3.Lerp(eyes,aide,Mathf.Clamp01(listen+glare+order+listenAgain+stare));
            eyes = Vector3.Lerp(eyes,caseGrip.position,inspect);
            eyes = Vector3.Lerp(eyes,transform.TransformPoint(GeneralHQ+new Vector3(2.75f,1.75f,3.59f)),freeze);
            float yaw = 28f+91f*board+6f*(listen+listenAgain+glare)+9f*order-5f*bask-7f*windUp
                +4f*privateJet+3f*inspect-3f*settle;
            float lean = 2.71f-6.57f*bask+5.23f*sigh-3.64f*relief+4.96f*listen-6.85f*recoil+6.85f*glare
                +7.43f*order-4.81f*privateJet+4.16f*concede-4.55f*windUp+8.94f*premium
                +4.32f*inspect-7.03f*freeze+3.06f*settle;
            float twist = -4.58f*bask+6.13f*glare+10.53f*order-6.83f*privateJet-5.62f*windUp+6.11f*premium;
            float chest = 1.99f+4.36f*bask-2.67f*sigh+4.51f*relief+4.15f*recoil+4.05f*privateJet
                -2.72f*concede+4.14f*windUp+4.26f*freeze-5.38f*settle;
            float drop = .021f+.027f*sigh+.025f*listen+.056f*glare+.032f*order+.063f*concede
                +.048f*windUp+.019f*premium+.037f*inspect+.035f*settle;
            float nod = -4.62f*bask+4.84f*sigh-4.24f*relief-3.1f*glare+4.65f*order-4.1f*privateJet
                +5.4f*fine+4.89f*economy-5.28f*windUp+4.36f*premium-4.06f*freeze+3.42f*settle;
            // The general's turn to the aide is in the shoulders, with
            // the heavy boots at one heading during both full-length takes.
            float planted=Beat34(t,7.88f,8.10f,9.52f,9.81f)+Beat34(t,15.46f,15.71f,17.87f,18.16f);
            float standYaw=Mathf.Lerp(yaw,31f,planted);
            twist+=yaw-standYaw;
            General34(t,dt,standYaw,lean,2.1f*listen-2.48f*glare+2.55f*concede,twist,chest,drop,eyes,nod,
                -4.12f*relief+5.1f*listen-4.95f*glare+4.9f*economy-2.92f*privateJet+3.26f*settle);
            if(freeze>0 && ezJaw)
                ezJaw.localPosition = ezJawRestPos+ezJawDrop*(freeze*(1.46f-.28f*settle));

            // Socket goals are in the actor's current heading. Use the actual
            // index chain for the order. The other hand stays below the chin.
            var right = r.Local(.625f,1.13f,.181f);
            var left = r.Local(-.55f,1.221f,.182f);
            right = Vector3.Lerp(right,r.Local(.781f,1.815f,.399f),expand);
            left = Vector3.Lerp(left,r.Local(-.772f,1.775f,.395f),expand);
            right = Vector3.Lerp(right,r.Local(.539f,1.687f,.476f),relief);
            right = Vector3.Lerp(right,r.Local(.671f,1.584f,.682f),order);
            left = Vector3.Lerp(left,r.Local(-.694f,1.495f,.282f),order);
            right = Vector3.Lerp(right,r.Local(.75f,1.968f,.315f),privateJet);
            left = Vector3.Lerp(left,r.Local(-.682f,1.603f,.359f),privateJet);
            right = Vector3.Lerp(right,r.Local(.702f,1.458f,.405f),fine+.8f*economy);
            right = Vector3.Lerp(right,r.Local(.624f,1.613f,.288f),windUp);
            right = Vector3.Lerp(right,r.Local(.691f,2.132f,.334f),premium);
            left = Vector3.Lerp(left,r.Local(-.568f,1.568f,.397f),premium);
            Hand34(true,right,.116f+.814f*expand+.614f*relief+.392f*privateJet+.694f*fine-.11f*premium,order,aide);
            Hand34(false,left,.135f+.762f*expand+.691f*privateJet);
        }

        void AidePremium(float t,float dt)
        {
            var r = sk.Rig;
            float worry = Beat34(t,7.91f,8.41f,11.71f,12.37f);
            float falter = Beat34(t,8.98f,9.21f,9.28f,9.52f);
            float explain = Beat34(t,9.51f,10.43f,11.71f,12.24f);
            float show = Beat34(t,11.89f,12.84f,14.81f,15.69f);
            float regret = Beat34(t,15.13f,15.94f,17.27f,17.79f);
            float flinch = Beat34(t,17.99f,18.18f,18.63f,19.46f)+Beat34(t,27.94f,28.09f,28.51f,29.07f);
            float budget = Beat34(t,22.01f,22.57f,23.76f,24.35f);
            float apology = Beat34(t,23.61f,23.88f,24.05f,24.47f);
            float salute = Beat34(t,29.06f,29.48f,29.85f,30.34f);
            float offer = Beat34(t,30.51f,31.29f,32.92f,33.6f);
            float glance = Beat34(t,30.66f,31.19f,32.03f,32.45f);
            float nod = Beat34(t,29.41f,29.75f,29.82f,30.15f)+Beat34(t,32.34f,32.62f,32.71f,33.14f);
            float blink = Beat34(t,6.72f,6.79f,6.86f,6.96f)+Beat34(t,9.15f,9.225f,9.268f,9.36f)
                +Beat34(t,11.63f,11.71f,11.76f,11.84f)+Beat34(t,16.81f,16.9f,16.96f,17.06f)
                +Beat34(t,22.82f,22.91f,22.97f,23.04f)+Beat34(t,30.12f,30.21f,30.26f,30.36f)
                +Beat34(t,32.07f,32.15f,32.22f,32.31f);
            var mood = t<7.8f ? SkMood.Confused : t<12.2f ? SkMood.Worried :
                t<15.44f ? SkMood.Suspicious : t<18 ? SkMood.Worried :
                t<19.22f ? SkMood.Scared : t<21.95f ? SkMood.Confused :
                t<24.75f ? SkMood.Worried : t<27.8f ? SkMood.Suspicious :
                t<29f ? SkMood.Scared : SkMood.Neutral;
            var target = Vector3.Lerp(ez.Rig.Head.position,transform.TransformPoint(BoardPoint),show);
            target = Vector3.Lerp(target,caseGrip.position,glance);
            // Establish the luggage stance while the boots are off camera.
            // From the cut on, only the upper spine turns toward the case.
            float stance=Beat34(t,30.51f,30.88f,33.26f,33.60f);
            float present=22f*(offer-stance)+8.53f*glance;
            Corporal34(t,dt,-28f-76f*show+22f*stance,
                2.31f+4.2f*worry-4.83f*falter+3.65f*regret-12.14f*flinch+4.61f*budget+3.11f*offer,
                -5.17f*explain+6.45f*regret-4.84f*budget+2.75f*glance,
                3.8f*falter+3.23f*apology+3.1f*nod,.031f*falter+.049f*flinch+.016f*apology,
                target,mood,blink);
            // The speaking squash must not scale the feet sideways.
            var size=sk.Root.localScale;
            size.x=size.z=SkScale;
            sk.Root.localScale=size;
            if(present!=0f)r.Lean(0f,0f,present);
            SeatPremiumEye(eyeL,blink);
            SeatPremiumEye(eyeR,blink);
            if(budget>0) r.HeadAdd(0f,0f,5.2f*budget*Mathf.Sin(7.86f*(t-22.22f)));
            if(r.ShoulderR && salute>0)
                r.ShoulderR.rotation = Quaternion.AngleAxis(26f*salute,r.Fwd)*r.ShoulderR.rotation;
            var right = r.Local(.297f,.436f,.088f);
            var left = r.Local(-.308f,.449f,.083f);
            right = Vector3.Lerp(right,r.Local(.269f,.719f,.232f),worry);
            left = Vector3.Lerp(left,r.Local(-.364f,.606f,.145f),falter);
            left = Vector3.Lerp(left,r.Local(-.421f,.797f,.171f),explain);
            right = Vector3.Lerp(right,r.Local(.34f,.78f,.116f),flinch);
            left = Vector3.Lerp(left,r.Local(-.366f,.826f,.138f),flinch);
            left = Vector3.Lerp(left,r.Local(-.402f,.685f,.169f),budget);
            right = Vector3.Lerp(right,r.Local(.368f,.684f,.169f),budget);
            right = Vector3.Lerp(right,r.Local(.267f,.94f,.172f),salute);
            right += (r.Right*.082f+r.Fwd*.06f)*(4f*salute*(1f-salute));
            right = Vector3.Lerp(right,r.Local(.488f,.728f,.173f),offer);
            if(present!=0f)
            {
                var turn=Quaternion.AngleAxis(present,Vector3.up);
                var pivot=sk.Root.position;
                right=pivot+turn*(right-pivot);
                left=pivot+turn*(left-pivot);
            }
            r.IkArm(true,right,r.Right-r.Fwd*.11f-Vector3.up*(.414f-.319f*salute));
            r.IkArm(false,left,-r.Right-r.Fwd*.17f-Vector3.up*.384f);
            if(salute>.13f)
            {
                var fingers = -r.Right*.86f+Vector3.up*.405f+r.Fwd*.212f;
                var flat = Quaternion.LookRotation(fingers,r.Right*.21f+Vector3.up-r.Fwd*.10f)*shadePalm34;
                r.TwistSpread(true,Quaternion.Slerp(r.HandR.rotation,flat,Rise34(salute,.13f,.98f)),.91f);
            }
        }

        // The BS-01 glow, pupil and two lids are separate planes. At the
        // remote HQ origin the original sub-mm visor gap can vanish when
        // the helmet skin deforms. Seat all four along the actual eye axis
        // after the rig reset, preserving pupil travel and expression.
        void SeatPremiumEye(Eye eye,float blink)
        {
            if(eye==null || !eye.glow) return;
            // A glancing view can see a subpixel sliver between closed
            // shutters. The lamp and pupil extinguish at full closure only.
            // Only the worried lid tilts beyond 15 degrees. Fit the
            // lamp inside its sloped upper edge, from the imported scale
            // every frame so the adjustment cannot accumulate.
            float worry=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(15f,22f,-eye.cur.tilt));
            eye.glow.localScale=(eye.left?premiumLeftGlow:premiumRightGlow)*(1f-.12f*worry);
            bool lit=blink<.94f;
            if(eye.glow.gameObject.activeSelf!=lit)eye.glow.gameObject.SetActive(lit);
            if(eye.pupil && eye.pupil.gameObject.activeSelf!=lit)eye.pupil.gameObject.SetActive(lit);
            Vector3 axis=eye.viewL;
            void Depth(Transform plane,float depth)
            {
                if(!plane) return;
                Vector3 p=plane.localPosition;
                plane.localPosition=p+axis*(depth-Vector3.Dot(p,axis));
            }
            Depth(eye.glow,.003f);
            Depth(eye.pupil,.005f);
            Depth(eye.lidBot,.007f);
            Depth(eye.lidTop,.007f);
            if(blink>0f && eye.lidTop)
            {
                // Both shutters meet squarely, including a worried blink.
                eye.lidTop.localRotation=Quaternion.Slerp(eye.lidTop.localRotation,
                    eye.topRot0,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.08f,.75f,blink)));
                var scale=eye.lidTop.localScale;
                scale[eye.topAxis]*=1f+.075f*blink*blink;
                eye.lidTop.localScale=scale;
            }
        }

        void PremiumLens(float t)
        {
            void Take(string name,float a,float b,Vector3 start,Vector3 end,Vector3 at,float fov)
                => BorderLens(name,Vector3.Lerp(start,end,Glide34(t,a,b)),at,fov);
            void Chart() => BorderLens("Tactical display",new Vector3(2.35f,2.05f,-1.14f),
                new Vector3(2.35f,2.05f,-3.216f),34f);
            void Two(float a,float b)
                => Take("Headquarters",a,b,new Vector3(1.04f,1.61f,3.83f),
                    new Vector3(1.012f,1.56f,3.649f),new Vector3(1.032f,1.21f,-.245f),41.45f);
            // +X reads left on screen. Keep the general on the right, the aide
            // on the left. Do not pan while the display changes at 13.65.
            if(t<1.135f)
                Take("Admiring the map",0,1.135f,new Vector3(.419f,2.113f,1.164f),
                    new Vector3(.489f,2.088f,1.04f),new Vector3(1.73f,2.03f,-2.61f),30f);
            else if(t<2.58f) Chart();
            else if(t<5.692f)
                Take("Total domination",2.58f,5.692f,new Vector3(2.05f,1.68f,1.997f),
                    new Vector3(1.972f,1.58f,1.756f),new Vector3(.598f,1.859f,-.378f),36.84f);
            else if(t<8.112f)
                Take("At last",5.692f,8.112f,new Vector3(1.635f,1.817f,1.653f),
                    new Vector3(1.572f,1.782f,1.579f),new Vector3(.537f,1.959f,-.381f),34.37f);
            else if(t<9.511f) Two(8.112f,9.511f);
            else if(t<12.30f)
                Take("How to tell you",9.511f,12.30f,new Vector3(1.476f,1.382f,1.652f),
                    new Vector3(1.474f,1.329f,1.58f),new Vector3(2.075f,.895f,.027f),31.66f);
            else if(t<15.72f) Chart();
            else if(t<17.857f) Two(15.72f,17.857f);
            else if(t<19.536f)
                Take("Get packing",17.857f,19.536f,new Vector3(2.102f,1.688f,1.979f),
                    new Vector3(2.037f,1.635f,1.843f),new Vector3(.618f,1.861f,-.37f),36.21f);
            else if(t<22.114f)
                Take("Flying private",19.536f,22.114f,new Vector3(1.537f,1.731f,1.603f),
                    new Vector3(1.635f,1.817f,1.653f),new Vector3(.538f,1.956f,-.375f),34.5f);
            else if(t<24.476f)
                Take("The budget",22.114f,24.476f,new Vector3(1.49f,1.379f,1.632f),
                    new Vector3(1.476f,1.382f,1.652f),new Vector3(2.087f,.892f,.034f),31.18f);
            else if(t<28.946f)
            {
                // A short optical push right before the shouted syllable.
                float u = Rise34(t,27.56f,27.967f)*(OzMotion.Reduced?.18f:1f);
                BorderLens("Premium",Vector3.Lerp(new Vector3(1.855f,1.682f,1.926f),
                    new Vector3(1.68f,1.673f,1.558f),u),Vector3.Lerp(new Vector3(.578f,1.865f,-.399f),
                    new Vector3(.622f,1.956f,-.346f),u),Mathf.Lerp(34.2f,35.45f,u));
            }
            else if(t<30.90f)
                Take("Of course",28.946f,30.90f,new Vector3(1.466f,1.38f,1.657f),
                    new Vector3(1.49f,1.379f,1.632f),new Vector3(2.114f,.901f,.049f),31.1f);
            else if(t<33.25f)
                Take("Extra charge",30.90f,33.25f,new Vector3(2.512f,2.068f,3.717f),
                    new Vector3(2.48f,2.012f,3.541f),new Vector3(3.327f,.659f,.126f),33.14f);
            else
                BorderLens("Speechless",new Vector3(1.566f,1.85f,1.681f),
                    new Vector3(.553f,1.97f,-.419f),32.4f);
        }
    }
}
