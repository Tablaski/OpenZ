// OpenZ, GPL-3.0
// An independent performance over the original headquarters set.
// The voice sample clock drives all motion, including the contact callback.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        bool reportLive, reportWon, reportSetup, reportB;
        float reportContact;
        bool triumphGlow;
        Vector4 savedEyeLight;
        Vector3 reportStandScale, reportButtonScale;
        static readonly Vector3 EZReport = new Vector3(-.595f, 0f, .012f);
        static readonly Vector3 SKReport = new Vector3(.935f, 0f, .485f);
        static readonly Vector3 ReportLens = new Vector3(.241f,2.184f,3.8f);
        const float ReportYaw = 16f;
        const float FistGap = .031f;

        internal void BeginFieldReport(OzBlueScene sc, bool win, bool setup, float contact)
        {
            EndFieldReport();
            enabled = false;  // manual frame, no parallel stock actor tick
            if (sc.id == OzBlueCameo.RevealId) { BeginReveal(sc); return; }
            if (sc.id == OzBlueCameo.GiftId) { BeginGift(sc); return; }
            if (sc.id == OzBlueCameo.DepartureId)
            {
                BeginDeparture(sc);
                return;
            }
            BeginScene(sc, false);
            field34 = false;
            reportLive = true;
            reportWon = win;
            reportSetup = setup;
            reportB = sc.id.StartsWith(win ? "BWB" : "BLB");
            reportContact = contact;
            previous34 = -sc.preroll - .01f;
            pointer34 = new[] { ez.Rig.Find("mixamorigRightHandIndex1"), ez.Rig.Find("mixamorigRightHandIndex2"),
                ez.Rig.Find("mixamorigRightHandIndex3") };
            ResetEvilZod(EZReport);
            ResetSidekick(SKReport, !win || reportB);
            skNextBlink = 99f;
            skMood = win ? SkMood.Neutral : SkMood.Scared;
            if (eyeL != null && eyeR != null)
            {
                eyeL.cur = Preset(skMood, true);
                eyeR.cur = Preset(skMood, false);
            }
            reportStandScale = standRoot.localScale;
            reportButtonScale = buttonRoot.localScale;
            if (sc.id == "BWC2") PrepareRetake();
            if (setup)
            {
                PlaceStand(true);
                standRoot.localScale = new Vector3(1.47f, 2.013f, 1.47f);
                standRoot.localRotation = Quaternion.Euler(0, ReportYaw, 0);
                standRoot.localPosition = EZReport + standRoot.localRotation * new Vector3(.473f, 0, .551f);
                buttonRoot.localScale = Vector3.one * 1.47f;
                ButtonFollow(standHolder);
                TickButton(0);
            }
            else if (sc.id == "BLC") BeginBlueDot(sc);
            else if (!win) BeginDefeatReport();
            else if (reportB) { CalibratePass34(); BuildFlightReport(); }
            else if (ez.BodyMat)
            {
                savedEyeLight = ez.BodyMat.GetVector("_EmissionColor");
                triumphGlow = true;
                PrepareReportLenses();
            }
        }

        internal void EndFieldReport()
        {
            if (!reportLive) return;
            if (triumphGlow && ez.BodyMat) ez.BodyMat.SetVector("_EmissionColor", savedEyeLight);
            triumphGlow = false;
            if (reportLenses) reportLenses.gameObject.SetActive(false);
            if (scene.id != "BLC" && scene.id != OzBlueCameo.DepartureId && ez?.Root) ez.Root.localPosition=EZReport;
            if (scene.id == "BWC2") EndRetake();
            if (scene.id == OzBlueCameo.RevealId) EndReveal();
            else if (scene.id == OzBlueCameo.GiftId) EndGift();
            else if (scene.id == "BLC") EndBlueDot();
            else if (scene.id == OzBlueCameo.DepartureId && ez?.Rig!=null) ez.Rig.StopWalk(.14f);
            else if (!reportWon) EndDefeatReport();
            if (reportSetup)
            {
                OnPress = null;
                ButtonFollow(null);
                ButtonOffstage();
                PlaceStand(false);
                standRoot.localScale = reportStandScale;
                buttonRoot.localScale = reportButtonScale;
            }
            if (pass34) pass34.gameObject.SetActive(false);
            if (sfxA) sfxA.Stop();
            if (sfxB) sfxB.Stop();
            reportLive = false;
            enabled = true;
        }

        internal void FrameFieldReport(float t, bool silent)
        {
            if (!reportLive || !Live || Frozen) return;
            float dt = Mathf.Clamp(t - previous34, 0, .10f);
            clock = t + scene.preroll;
            ezMouthSmooth = ezMouth;
            skMouthSmooth = skMouth;
            if (scene.id == OzBlueCameo.RevealId) FrameReveal(t,dt);
            else if (scene.id == OzBlueCameo.GiftId) FrameGift(t,dt);
            else if (scene.id == OzBlueCameo.DepartureId) FrameDeparture(t, dt, silent);
            else if (scene.id == "BLC") TickBlueDot(t, dt, silent);
            else
            {
                TickSet(dt);
                TickBanners(dt);
                                                                              
                                                                               
                bool soloAide = !reportSetup && (reportWon
                    ? reportB && t < Cue34(1)-.106f
                    : !reportB && t >= Cue34(2)-.12f && t < Cue34(3)-.173f);
                ez.Root.localPosition = soloAide ? EZReport+Vector3.left*.48f : EZReport;
                if (reportSetup) SetupReport(t, dt, silent);
                else if (!reportWon) DefeatReport(t, dt, silent);
                else if (reportB) FlightReport(t, dt, silent);
                else if (scene.id == "BWC2" && t >= Cue34(1)-.127f) RetakeReport(t, dt, silent);
                else GameOverReport(t, dt);
                PlaceCharacterLights();
                if (!reportWon) DefeatBackground(t, dt, silent);
                PlaceFloorShadows();
            }
            if (silent && t > -scene.preroll)
            {
                if (sfxA && sfxA.isPlaying) sfxA.Stop();
                if (sfxB && sfxB.isPlaying) sfxB.Stop();
            }
            if (Time.unscaledTime >= nextCamScan)
            {
                nextCamScan = Time.unscaledTime + 2f;
                ExcludeFromOtherCameras();
            }
            previous34 = t;
        }


        void SetupReport(float t, float dt, bool silent)
        {
            float s = t - reportContact;
            if (!silent && !Pressed && s >= 0f)
                ButtonPress();
            TickButton(dt);
            if(buttonLamp)buttonLamp.intensity *= .57f;
            TickBombLaunch(dt);
            float boast = Beat34(t, .08f, .7f, 1.12f, 1.57f);
            float destiny = Beat34(t, 1.17f, 1.58f, 1.78f, 2.45f);
            float lift = Rise34(s, -.94f, -.26f);
            float drive = Rise34(s, -.211f, -.001f);
            float impact = Beat34(s, -.10f, .073f, .12f, .38f);
            float release = Rise34(s, .37f, .87f);
            float reach = drive * (1f - .54f * release);
            float lookDown = Beat34(s, -.63f, -.21f, .07f, .52f);
            var lens = transform.TransformPoint(ReportLens);
            var look = Vector3.Lerp(lens, ButtonTop, lookDown);
            General34(t, dt, ReportYaw, 1f - 6f*boast + 4f*destiny - 5f*lift + 16f*reach + 3f*impact,
                -1.6f - 4.1f*lift + 8.6f*reach, -6.5f*lift + 13.5f*reach,
                2f + 3f*lift - 3f*drive, .011f + .040f*reach + .05f*impact, look,
                -.4f - 5f*boast + 4.5f*destiny + 5.2f*impact, 2f - 4f*destiny);
            var r = ez.Rig;
            var fist = r.Local(.574f, 1.46f + .34f*boast + .17f*destiny, .198f + .15f*boast);
            fist = Vector3.Lerp(fist, r.Local(.61f, 2.47f, .414f), lift);
            // A three-dimensional arc, with the final approach along the dome normal.
            var target = buttonDome.TransformPoint(.5f*Vector3.up) + Vector3.up*FistGap;
            fist = Vector3.Lerp(fist, target, drive) + r.Fwd * (.11f*4f*drive*(1f-drive));
            fist = Vector3.Lerp(fist, r.Local(.607f,1.746f,.23f), release);
            Hand34(true, fist, .23f*(1f-lift) + .11f*release);
            // The hinge and wrist socket are offset by the hand's own rotation.
            // Close the residual near the dome without rolling a joint or
            // assuming how long a forearm is on a different rig.
            if (s > -.092f && s < .558f)
            {
                var bestArm=r.ArmR.rotation;
                var bestFore=r.ForeArmR.rotation;
                float bestError=(fist-r.HandPoint(true)).sqrMagnitude;
                var pole=r.Right-Vector3.up*.60f-r.Fwd*.24f;
                var adjust=Vector3.zero;
                for (int i=0;i<6 && bestError>.000003f;i++)
                {
                    var delta=fist-r.HandPoint(true);
                    var wanted=r.HandR.position+delta;
                    adjust=Vector3.ClampMagnitude(adjust+delta*.37f,.057f);
                    if (i<4) r.IkArmHinge(true,wanted+adjust,pole);
                    else r.IkArm(true,wanted,pole);
                    float error=(fist-r.HandPoint(true)).sqrMagnitude;
                    if (error>=bestError)continue;
                    bestArm=r.ArmR.rotation;bestFore=r.ForeArmR.rotation;
                    bestError=error;
                }
                r.ArmR.rotation=bestArm;
                r.ForeArmR.rotation=bestFore;
            }
            float expand = reportB ? Beat34(t,.04f,1.29f,1.91f,2.65f) : boast;
            var left = r.Local(-.592f,1.333f+.17f*lift,.212f);
            left = Vector3.Lerp(left,r.Local(reportB?-.943f:-.64f,reportB?1.946f:1.757f,.313f),expand);
            Hand34(false, left, .13f+.81f*expand);
            if (reportB) WitnessReport(t, dt, s, impact);
            SetupReportCamera(t,s);
            if (!silent)
            {
                if (!reportB) Accent34(t,1.322f,"Sfx/sd_turret_spin_whoosh",-20.5f,1.50f,"push");
                Accent34(t,reportContact-.216f,"Sfx/sd_turret_spin_whoosh",-15.8f,1.43f,"downstroke",true);
            }
#if UNITY_EDITOR
            if (s >= 0 && s < .18f)
                Debug.Log($"[BlueReports] {scene.id} fist at {t:F3}, hand error {Vector3.Distance(r.HandPoint(true),target):F4}, dome {cam.WorldToViewportPoint(target):F3}, face {cam.WorldToViewportPoint(r.Head.position):F3}");
#endif
        }

        void WitnessReport(float t, float dt, float s, float impact)
        {
            float recoil = Beat34(s,-.044f,.134f,.29f,.81f);
            float expect = Beat34(s,-1.34f,-.65f,-.32f,-.02f);
            var aim = Vector3.Lerp(ez.Rig.Head.position, ButtonTop, Mathf.Max(expect, recoil));
            Corporal34(t,dt,-31f,3.7f+6f*expect-15f*recoil,-4f+8f*recoil,
                3f*expect-7f*recoil,.054f*impact,aim,recoil>.12f?SkMood.Scared:SkMood.Happy,
                Mathf.Max(Beat34(t,.83f,.89f,.91f,.964f),impact));
            var r = sk.Rig;
            for (int i = -1; i <= 1; i += 2)
                r.IkArm(i>0,r.Local(i*(.29f+.108f*recoil),.481f+.472f*recoil+.09f*expect,.104f+.053f*recoil),
                    r.Right*i-Vector3.up*.83f-r.Fwd*.3f);
        }

        void SetupReportCamera(float t,float s)
        {
            float u = Glide34(t,-scene.preroll,reportContact-.632f);
            if (s < -.632f)
            {
                if (!reportB)
                {
                    float slam = Rise34(t,1.302f,1.541f);
                    if (OzMotion.Reduced) slam = Rise34(t,.45f,1.88f);
                    var focus = EZReport + new Vector3(.176f-.093f*slam,1.788f+.235f*slam+.027f*u,.17f);
                    var eye = focus + new Vector3(1.245f-.454f*u-.257f*slam,.223f-.153f*u-.182f*slam,
                        3.32f-.41f*u-1.026f*slam);
                    Shot34("inevitable",eye,focus,35.8f-5.3f*slam);
                }
                else
                {
                    var eye = new Vector3(.911f-.88f*u,1.673f-.248f*u,4.873f-.232f*u);
                    var focus = new Vector3(.195f-.21f*u,1.235f+.016f*u,.182f);
                    Shot34("domination",eye,focus,36.82f-.39f*u);
                }
                return;
            }
            float a = Glide34(s,-.632f,scene.tail+scene.length-reportContact);
            float jolt = s < 0f || OzMotion.Reduced ? 0f : Mathf.Exp(-8.2f*s);
            var kick = new Vector3(.051f*Mathf.Sin(s*62f),-.094f*Mathf.Cos(s*45f),-.071f)*jolt;
            var at = EZReport + new Vector3(.295f,1.871f-.106f*Rise34(s,-.25f,.07f),.334f);
            var eyeAt = at + new Vector3(reportB?1.899f-.407f*a:-.942f+.354f*a,.545f-.26f*a,2.12f+.17f*a);
            Shot34("contact", eyeAt+kick, at-kick*.42f,36.9f+.65f*a);
        }

        // EvilZod_Body's emissive atlas only covers a fraction of a displayed
        // pixel per diode at the corner size. Reuse the game's lamp halo pass,
        // with two lenses pulled from the actual atlas/skin correspondence.
        // Frames follow the two real head markers, including nod and roll.
        MeshRenderer reportLenses;
        MaterialPropertyBlock reportLensBlock;

        void PrepareReportLenses()
        {
            if (reportLenses || !ez.Rig.HeadFront || !ez.Rig.HatTop) return;
            var glow = Resources.Load<Material>("OpenZ/VehicleLights/M_VehicleGlow");
            if (!glow) return;
            var elements = new System.Collections.Generic.List<VehicleLightMeshes.Elem>(6);
            for (int side=-1;side<=1;side+=2)
            {
                var pos = new Vector3(.04665f*side, 0f, 0f);
                elements.Add(new VehicleLightMeshes.Elem { mode=1, pos=pos, nrm=Vector3.forward,
                    size=.0147f, ch=8, rgb=new Color(4.4f,.12f,.024f) });
                elements.Add(new VehicleLightMeshes.Elem { mode=2, pos=pos, nrm=Vector3.forward,
                    size=.033f, ch=8, rgb=new Color(2.34f,.018f,.006f) });
                elements.Add(new VehicleLightMeshes.Elem { mode=0, pos=pos, nrm=Vector3.forward,
                    size=.086f, ch=8, rgb=new Color(.94f,.003f,.001f) });
            }
            var lamps = new GameObject("HQ last word lenses") { layer=Layer };
            lamps.SetActive(false);
            lamps.transform.SetParent(transform,false);
            lamps.AddComponent<MeshFilter>().sharedMesh = VehicleLightMeshes.GlowMesh("HQ_ZodRed88",elements);
            reportLenses = lamps.AddComponent<MeshRenderer>();
            reportLenses.sharedMaterial = glow;
            reportLenses.renderingLayerMask = LightMask;
            reportLenses.receiveShadows = false;
            reportLenses.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            reportLenses.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            reportLenses.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            reportLensBlock = new MaterialPropertyBlock();
            reportLensBlock.SetFloat("_ZPull",.031f);
            reportLensBlock.SetFloat("_DepthFade",.008f);
            reportLensBlock.SetFloat("_Falloff",4.35f);
        }

        void AimReportLenses(float intensity)
        {
            if (!reportLenses) return;
            var r = ez.Rig;
            bool on = intensity > .001f && r.Head && r.HeadFront && r.HatTop;
            if (reportLenses.gameObject.activeSelf != on) reportLenses.gameObject.SetActive(on);
            if (!on) return;
            var front = (r.HeadFront.position-r.Head.position).normalized;
            var up = Vector3.ProjectOnPlane(r.HatTop.position-r.Head.position,front).normalized;
                                                                           
                                                                              
            var centre = r.HatTop.position + (front*.1357f-up*.2032f)*r.Scale;
            var pair = reportLenses.transform;
            pair.SetPositionAndRotation(centre,Quaternion.LookRotation(front,up));
            pair.localScale = Vector3.one*r.Scale;
            reportLensBlock.SetFloat("_Gain",intensity);
            reportLenses.SetPropertyBlock(reportLensBlock);
        }

        void GameOverReport(float t,float dt)
        {
            // Voice master, seconds. Game over, Zod finishes at 1.48. The
            // silence belongs to the steady approach. I at 3.27. Win at 4.24.
            // The alternate shares this exact voice, hold, and push-in, even
            // though its complete audio track runs beyond the original shot.
            float hold = scene.id == "BWC2" ? End34(0)+.73f : scene.length+scene.tail;
            float progress = Mathf.InverseLerp(-scene.preroll,hold,t);
            float advance = .31f*progress + .69f*Rise34(progress,0f,1f);
            float address = Beat34(t,-.177f,.57f,1.20f,2.13f);
            float zod = Beat34(t,.61f,1.138f,1.31f,2.12f);
            float claim = Rise34(t,2.69f,3.54f);
            float stress = Beat34(t,3.84f,4.478f,4.62f,5.51f);
            float over = Beat34(t,-.14f,.39f,.53f,.93f);
            float closer = Rise34(t,1.31f,hold+.34f);
            var target = EZReport + new Vector3(.078f-.02f*advance,1.784f+.386f*advance+.075f*closer,.151f);
            var eye = target + (1f-.176f*closer)*new Vector3(1.233f-.754f*advance,.136f-.246f*advance,3.192f-1.566f*advance);
            var look = transform.TransformPoint(eye);
            General34(t,dt,ReportYaw,
                1.3f+4.4f*over-4.1f*zod+1.4f*claim+1.7f*stress,1f-3f*zod-claim,
                1f-5f*over+.7f*stress,1.1f+1.9f*claim+1.4f*stress,.009f+.009f*stress,
                look,1.9f*over-3.1f*zod-1.4f*claim+2.5f*stress,-.8f+3.1f*zod+.8f*claim);
            var r = ez.Rig;
            var hand = Vector3.Lerp(r.Local(.556f,1.36f,.198f),r.Local(.314f,1.826f,.704f),address);
            hand = Vector3.Lerp(hand,r.Local(.366f,1.796f+.038f*stress,.369f),claim);
            Hand34(true,hand,.11f*(1f-claim),address,look);
            Hand34(false,r.Local(-.593f,1.337f+.116f*claim,.14f),.1f);
            // Boost only the eye pixels on this stage instance. Keep the
            // camera bloom, the color grade and the rest of the cast intact.
            float ignite = Rise34(t,4.019f,4.48f);
            if (triumphGlow && ignite>0f && ez.BodyMat)
            {
                var old = ez.BodyMat.GetVector("_EmissionColor");
                var lit = new Vector4(25.3f+11.7f*stress,.078f,.033f,old.w);
                ez.BodyMat.SetVector("_EmissionColor",Vector4.Lerp(old,lit,ignite));
            }
            AimReportLenses(ignite*(.95f+.41f*stress));
            Shot34("triumph",eye,target,35.6f-6.98f*advance-1.58f*closer);
        }
    }
}
