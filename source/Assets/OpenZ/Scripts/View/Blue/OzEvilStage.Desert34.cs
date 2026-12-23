// OpenZ, GPL-3.0
// Field report and travel orders. These two sets exist on the comms layer only.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        bool field34;
        bool alternate34;
        float previous34;
        Transform[] pointer34;
        OzFieldArtwork34 art34;
        static readonly Vector3 EZ3 = new Vector3(-.66f, 0f, -.11f);
        static readonly Vector3 SK3 = new Vector3(.84f, 0f, .37f);
        static readonly Vector3 EZ4 = new Vector3(-.55f, 0f, .08f);
        static readonly Vector3 SK4 = new Vector3(1.02f, 0f, .48f);

        internal static OzEvilStage CreateDesert34(Transform owner, string level, OzBlueScene scene)
        {
            var set = new GameObject(level + " | Blue transmission");
            set.transform.SetParent(owner, false);
            set.transform.position = Origin;
            var stage = set.AddComponent<OzEvilStage>();
            // No second live clock in LateUpdate. TickDesert drives all animation.
            stage.enabled = false;
            try
            {
                stage.Layer = ZodStage.ResolveLayer();
                set.layer = stage.Layer;
                stage.scene = scene;
                stage.previous34 = -scene.preroll - .01f;
#if UNITY_EDITOR
                stage.alternate34 = Array.IndexOf(Environment.GetCommandLineArgs(), "-ozBlue34B") >= 0;
#endif
                stage.field34 = level == "L03";
                stage.art34 = set.AddComponent<OzFieldArtwork34>();
                stage.BuildCamera();
                stage.BuildEvilZod();
                stage.BuildSidekick();
                if (!stage.HasEvilZod || !stage.HasSidekick)
                    throw new InvalidOperationException("The Blue briefing needs both characters");
                stage.GunHidden();
                stage.ResetEvilZod(stage.field34 ? EZ3 : EZ4);
                stage.ResetSidekick(stage.field34 ? SK3 : SK4, true);
                stage.sfxA = stage.NewSource(30);
                stage.sfxB = stage.NewSource(31);
                stage.Prepare34(level);
                foreach (var t in set.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = stage.Layer;
                foreach (var r in set.GetComponentsInChildren<Renderer>(true))
                {
                    r.renderingLayerMask = LightMask;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                }
                return stage;
            }
            catch { Destroy(set); throw; }
        }

        void Prepare34(string level)
        {
            pointer34 = new[] { ez.Rig.Find("mixamorigRightHandIndex1"), ez.Rig.Find("mixamorigRightHandIndex2"),
                ez.Rig.Find("mixamorigRightHandIndex3") };
            ink = Lit(new Color32(23,28,37,255), .32f, .26f);
            enamel = Lit(new Color32(32,71,134,255), .40f, .26f);
            brass = Lit(new Color32(228,159,62,255), .47f, .46f);
            paper = Lit(new Color32(232,222,199,255), .14f, 0f);
            alloy = Lit(new Color32(103,119,128,255), .46f, .50f);
            if (vol && vol.sharedProfile)
            {
                if (vol.sharedProfile.TryGet<ColorAdjustments>(out var grade))
                {
                    grade.contrast.Override(field34 ? 7f : 9f);
                    grade.saturation.Override(field34 ? -4f : -1f);
                    grade.postExposure.Override(field34 ? .12f : .45f);
                }
                if (vol.sharedProfile.TryGet<Vignette>(out var shade)) shade.intensity.Override(.23f);
            }
            if (field34)
            {
                BoardLevel = level;
                FieldSet34();
            }
            else
            {
                BuildSet();
                BuildLights();
                SetBoardLevel(level);
                SetWallBeacons(false);
                TravelSet34(scene.id=="L20B");
            }
            skNextBlink = 99f;
            skMood = field34 ? SkMood.Suspicious : SkMood.Neutral;
            if (eyeL != null) eyeL.cur = Preset(skMood, true);
            if (eyeR != null) eyeR.cur = Preset(skMood, false);
        }

        float Cue34(int i) => scene.lines[i].start;
        float End34(int i) => scene.lines[i].end;
        static float Rise34(float t, float begin, float end)
            => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(begin, end, t));
        static float Beat34(float t, float begin, float apex, float leave, float end)
            => Rise34(t, begin, apex) * (1f - Rise34(t, leave, end));
        static float Glide34(float t, float a, float b)
        {
            float u = Mathf.InverseLerp(a, b, t);
            float k = Mathf.Lerp(u, u*u*(3f - 2f*u), .56f);
            return OzMotion.Reduced ? Mathf.Lerp(.25f,.75f,k) : k;
        }

        internal void FrameDesert34(float t, bool silent)
        {
            if (!Live || Frozen) return;
            float dt = Mathf.Clamp(t - previous34, 0f, .1f);
            clock = t + scene.preroll;
            ezMouthSmooth = ezMouth;
            skMouthSmooth = skMouth;
            if (field34)
            {
                FieldAct34(t, dt);
                FieldCamera34(t);
                if (!silent) FieldSound34(t);
            }
            else
            {
                TickBanners(dt);
                if (scene.id == "L20B") Parade20(t,dt,silent);
                else
                {
                    TravelAct34(t, dt);
                    TravelCamera34(t);
                    if (!silent) TravelSound34(t);
                }
                PlaceCharacterLights();
            }
            PlaceFloorShadows();
            if (field34) ProjectShadow34(t);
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

        void Accent34(float t, float time, string path, float db, float pitch, string cue, bool other = false)
        {
            if (previous34 < time && t >= time)
                Sfx("OpenZ/Audio/" + path, db, pitch, cue, other ? sfxB : sfxA);
        }

        void Shot34(string name, Vector3 eye, Vector3 at, float fov, float focus = 0f)
        {
            bool cut = camName != name;
            camName = name;
            cam.transform.localPosition = eye;
            cam.transform.localRotation = Quaternion.LookRotation(at - eye, Vector3.up);
            cam.fieldOfView = fov;
            float distance = focus > 0f ? focus : Vector3.Distance(eye, at);
            dof.gaussianStart.value = distance + .35f;
            dof.gaussianEnd.value = distance + 2.24f;
            dof.gaussianMaxRadius.value = 1.15f;
#if UNITY_EDITOR
            if (cut)
            {
                Vector3 V(Vector3 p) => cam.WorldToViewportPoint(p);
                Debug.Log($"[Blue34] {scene.id} {name} voice={clock-scene.preroll:F3} general={V(ez.Rig.Head.position):F3} corporal={V(SkHeadWorld):F3} hands={V(ez.Rig.HandR.position):F3}/{V(sk.Rig.HandR.position):F3}");
            }
#endif
        }

        // All body motion is based on rest transforms every sample. The foot
        // solve uses the original planted feet, including on the large gestures.
        void General34(float t, float dt, float yaw, float lean, float tilt, float twist,
            float lift, float drop, Vector3 look, float nod, float headTilt)
        {
            var r = ez.Rig;
            ezYaw = ezYawGoal = yaw;
            ApplyYaw(ez, yaw);
            r.ResetToRest();
            r.Crouch(drop, .018f + .30f * drop, 1.25f + 36f*drop);
            r.Lean(lean + .55f*Mathf.Sin(2.42f*t), tilt, twist);
            r.ChestUp(lift + .48f*Mathf.Sin(2.0f*t));
            r.Shoulders(lift*.66f + 1.2f*ezMouthSmooth);
            // The camera must stay under the brim even while he addresses the
            // Corporal below him. Lead with the eyes and turn the shoulders.
            r.LookAt(look, 1f, 24f, field34 ? 14f : 16f, .32f);
            r.HeadAdd(nod - 1.75f*ezMouthSmooth, headTilt, 0f);
            TickJawAndEyes(dt);
        }

        void Hand34(bool right, Vector3 goal, float loosen, float point = 0f, Vector3 toward = default)
        {
            var rig = ez.Rig;
            float side = right ? 1f : -1f;
            Vector3 pole = side * rig.Right - Vector3.up*.60f - rig.Fwd*.24f;
            var wrist = right ? rig.HandR : rig.HandL;
            Vector3 offset = Vector3.down*.068f;
            for (int i=0; i<3; i++)
            {
                rig.IkArmHinge(right, goal-offset, pole);
                offset = rig.HandPoint(right)-wrist.position;
            }
            rig.Fingers(right, "Fist");
            rig.Fingers(right, "HandsOpen", Mathf.Clamp01(loosen));
            if (!right || point <= 0f || !pointer34[0] || !pointer34[1] || !pointer34[2]) return;
            rig.Fingers(true,"HandsOpen",point);
            Quaternion a = pointer34[0].localRotation, b = pointer34[1].localRotation, c = pointer34[2].localRotation;
            rig.Fingers(true,"Fist");
            rig.Fingers(true,"HandsOpen",Mathf.Clamp01(loosen)*(1f-point));
            pointer34[0].localRotation = a; pointer34[1].localRotation = b; pointer34[2].localRotation = c;
            var delta = Quaternion.FromToRotation(pointer34[2].position-pointer34[0].position, toward-pointer34[0].position);
            delta = Quaternion.RotateTowards(Quaternion.identity, delta, 40f);
            rig.TwistSpread(true, Quaternion.Slerp(Quaternion.identity, delta, point)*wrist.rotation, .63f);
        }

        void Corporal34(float t, float dt, float yaw, float lean, float tilt, float nod, float squash,
            Vector3 look, SkMood mood, float blink)
        {
            var r = sk.Rig;
            skMood = mood;
            skYaw = skYawGoal = yaw;
            ApplyYaw(sk, yaw);
            float k = 1f - squash - .022f*skMouthSmooth;
            sk.Root.localScale = new Vector3(1.5f-.5f*k, k, 1.5f-.5f*k)*SkScale;
            r.ResetToRest();
            r.Lean(lean + .77f*Mathf.Sin(2.61f*t) + 1.2f*skMouthSmooth, 0f, 0f);
            r.ChestUp(.8f*Mathf.Sin(3.2f*t));
            r.LookAt(look, 1f, 39f, 39f, .36f);
            r.HeadAdd(nod-2.8f*skMouthSmooth, tilt, 0f);
            float yawDelta = Vector3.SignedAngle(r.Fwd, Vector3.ProjectOnPlane(look-r.Head.position,Vector3.up), Vector3.up);
            skGazeX = Mathf.Clamp(-yawDelta/72f, -.77f, .77f);
            if (eyeL != null && eyeR != null)
            {
                ApplyEye(eyeL, dt, blink);
                ApplyEye(eyeR, dt, blink);
            }
            if (skEyeMat) skEyeMat.SetVector("_EmissionColor",
                (Vector4)(new Color(2.2f,1.1f,.35f)*(.86f+.51f*skMouthSmooth+(skMood==SkMood.Scared?.25f:0f))));
        }

        Transform Shape34(string title, PrimitiveType shape, Transform parent, Vector3 local, Vector3 size,
            Material m, bool casts=true)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = title;
            var collider = go.GetComponent<Collider>();
            if (collider) { collider.enabled = false; Destroy(collider); }
            var tr = go.transform;
            tr.SetParent(parent,false); tr.localPosition = local; tr.localScale = size;
            Dress(go,m,casts);
            return tr;
        }
    }
}
