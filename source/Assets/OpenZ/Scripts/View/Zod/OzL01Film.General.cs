using System;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzL01Film
    {
        // This is the full-size v3 actor on the desert floor, under the film only.
        // Its local +Z is the front. Alan and Brad use the opposite convention.
        Transform general, generalSkull, gagHand;
        Quaternion campEntryWrist, campDialogueWrist;
        // Leave visible sand between the boot tips and the chair wheels in both wides.
        const float CampMarkDepth = 2.15f;
        Light gagBounce, campKey;
        Transform campProp;
        Vector3 GeneralPosition => general ? general.position : chairs + Vector3.forward * CampMarkDepth;
        Vector3 GeneralHead => generalSkull && general.gameObject.activeInHierarchy
            ? generalSkull.position : GeneralPosition + Vector3.up * 1.97f;

        ZodTalkRig generalFace;
        OzPoseRig campRig;
        Mesh campContact;
        Material campContactMat;
        const float CampScale = 1.14f;

        void BuildGeneral()
        {
            var actor = Instantiate(Need<GameObject>(ZodStage.PrefabPathV3), transform);
            actor.name = "General Zod - camp";
            general = actor.transform;
            general.localScale = Vector3.one * CampScale;
            var mark = chairs + Vector3.forward * CampMarkDepth;
            mark.y = Ground(mark);
            general.SetPositionAndRotation(mark, Quaternion.Euler(0, 180f, 0));
            var anim = actor.GetComponentInChildren<Animator>(true);
            generalFace = actor.GetComponentInChildren<ZodTalkRig>(true);
            foreach (var t in actor.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = 0;
                if (t.name == "mixamorigHead") generalSkull = t;
                if (t.name == "RightHandSocket") gagHand = t;
            }
            if (!anim || !generalFace || !generalFace.HasJaw || !generalSkull)
                throw new InvalidOperationException("Missing L01 General v3 performer, head or jaw");
            // The authored walk, crouch and speeches each have a different foot
            // plant. Start from the v3 skin itself and keep this actor off the
            // global Animator clock. ZodTalkRig still owns the entire face.
            anim.enabled = false;
            anim.runtimeAnimatorController = null;
            anim.applyRootMotion = false;
            SkinnedMeshRenderer body = null;
            foreach (var c in actor.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var r in actor.GetComponentsInChildren<Renderer>(true))
            {
                r.renderingLayerMask = 1u;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                if (r is SkinnedMeshRenderer skin)
                {
                    skin.updateWhenOffscreen = true;
                    if (skin.sharedMesh && skin.sharedMesh.name == "Zod_v3_BodySkin") body = skin;
                }
            }
            // ZodTalkRig owns the jaw sockets, head limits, mouth interior and attached cigar.
            // There is no second voice source. Mouth motion is read directly from the film.
            generalFace.idleChew = 0;
            generalFace.liveFallback = false;
            generalFace.jawGain = 1.46f;
            generalFace.headBob = .55f;
            PlantGeneral(body);
            BuildCampGag();
            actor.SetActive(false);
        }


        // The serialized skin stores its bones parent first in Z-up mesh space.
        // Restore the undeformed pose once. This keeps both rigid boot soles flat
        // and avoids importing a particular retargeted clip's pelvis offset.
        void PlantGeneral(SkinnedMeshRenderer body)
        {
            if (!body) throw new InvalidOperationException("Missing L01 v3 body skin");
            var bones = body.bones;
            var bind = body.sharedMesh.bindposes;
            if (bind.Length != bones.Length || bones.Length == 0)
                throw new InvalidOperationException("Invalid L01 v3 bind pose");
            var toWorld = general.localToWorldMatrix * Matrix4x4.Rotate(Quaternion.Euler(-90f, 0f, 0f));
            for (int i = 0; i < bones.Length; ++i)
            {
                var bone = bones[i];
                if (!bone || bone.name == "Jaw") continue;
                var m = toWorld * bind[i].inverse;
                bone.SetPositionAndRotation(m.MultiplyPoint3x4(Vector3.zero), m.rotation);
            }

            var rig = new OzPoseRig(general);
            if (!rig.Ok || !rig.HasLegs || !rig.Spine || !rig.Spine2)
                throw new InvalidOperationException("Missing L01 v3 skeleton");
            // A slight stagger gives weight to the leading boot. Fit both soles
            // independently to the sand, allowing just enough flex in the knees.
            Vector3 left = BootTarget(rig.FootL, -1f), right = BootTarget(rig.FootR, 1f);
            float floor = Mathf.Min(left.y - rig.FootL.position.y, right.y - rig.FootR.position.y);
            rig.Hips.position += Vector3.up * (floor - CampScale * .018f);
            PlantBoot(rig, rig.UpLegL, rig.LegL, rig.FootL, left, -1f);
            PlantBoot(rig, rig.UpLegR, rig.LegR, rig.FootR, right, 1f);
            // Snapshot the solved, static base, before adding any accessories.
            campRig = new OzPoseRig(general);
            BootContact(left, right);
        }

        Vector3 BootTarget(Transform foot, float side)
        {
            var p = general.TransformPoint(side * .301f, 0f, side * .048f);
            p.y = Ground(p) + foot.position.y - general.position.y;
            return p;
        }

        void PlantBoot(OzPoseRig rig, Transform thigh, Transform shin, Transform ankle, Vector3 target, float side)
        {
            var level = ankle.rotation;
            rig.IkChain(thigh, shin, ankle, target, general.forward + general.right * (side * .23f));
            ankle.rotation = level;
        }

        // Two soft contact patches in one draw. The inset does not always have
        // a directional shadow map at foot level. Sample the sand once on build.
        void BootContact(Vector3 left, Vector3 right)
        {
            const int edges = 16, count = 1 + 2 * edges;
            var points = new Vector3[count * 2];
            var colors = new Color[count * 2];
            var tris = new int[edges * 18];
            int t = 0;
            for (int i = 0; i < 2; ++i)
            {
                float side = i == 0 ? -1f : 1f;
                var along = (general.forward + general.right * (.26f * side)).normalized;
                var across = Vector3.Cross(Vector3.up, along);
                var center = (i == 0 ? left : right) + along * .054f;
                int first = i * count;
                for (int j = 0; j < count; ++j)
                {
                    float a = (j - 1) * (2f * Mathf.PI / edges);
                    float r = j == 0 ? 0f : j <= edges ? .54f : 1f;
                    var p = center + r * (.235f * Mathf.Cos(a) * across + .355f * Mathf.Sin(a) * along);
                    p.y = Ground(p) + .008f;
                    points[first + j] = general.InverseTransformPoint(p);
                    colors[first + j] = new Color(1f, 1f, 1f, j == 0 ? .62f : j <= edges ? .39f : 0f);
                }
                for (int j = 0; j < edges; ++j)
                {
                    int a = first + 1 + j, b = first + 1 + (j + 1) % edges;
                    tris[t++] = first; tris[t++] = b; tris[t++] = a;
                    tris[t++] = a; tris[t++] = b; tris[t++] = b + edges;
                    tris[t++] = a; tris[t++] = b + edges; tris[t++] = a + edges;
                }
            }
            var go = new GameObject("General boot contact");
            go.transform.SetParent(general, false);
            campContact = new Mesh { name = go.name, vertices = points, colors = colors, triangles = tris };
            campContact.RecalculateNormals();
            campContact.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = campContact;
            campContactMat = new Material(Need<Material>(ZodStage.MatPath + "ZodStage_Smoke"));
            campContactMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            campContactMat.SetColor("_BaseColor", new Color(.07f, .033f, .01f, 1f));
            campContactMat.renderQueue = 2990;
            var rd = go.AddComponent<MeshRenderer>();
            rd.sharedMaterial = campContactMat;
            rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rd.receiveShadows = false;
            rd.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        }

        void BuildCampGag()
        {
                                                                                     
                                                                                    
            const string folder = "OpenZ/Blue/Characters/";
            var asset = Need<GameObject>(folder + "EvilZod");
            Transform original = null;
            foreach (var t in asset.GetComponentsInChildren<Transform>(true))
                if (t.name == "Shotgun") { original = t; break; }
            if (!original || !gagHand || gagHand.parent != campRig.HandR)
                throw new InvalidOperationException("L01 missing camp prop or v3 hand socket");
            var finish = Need<Material>(folder + "M_Shotgun");
            var trim = Need<Material>(folder + "M_Shotgun_Rail");
            var gagProp = Instantiate(original.gameObject, gagHand, false).transform;
            gagProp.name = "Camp stage prop";
            campProp = gagProp;
            // Bind once in the v3 fist's frame. The imported socket uses a different
            // basis from the skin and is slightly behind the curled fingers.
            var wrist = campRig.HandR;
            var palm = new Vector3(-.027f, .176f, .047f);
            var mount = Quaternion.LookRotation(new Vector3(.49422f,-.64599f,-.58176f), new Vector3(.86708f,.31810f,.38338f));
            gagProp.localScale = Vector3.one * .714f;
            gagProp.SetPositionAndRotation(wrist.TransformPoint(palm), wrist.rotation * mount);
            // Actor-local key poses. Only the skeleton moves from this point on.
            campEntryWrist = Quaternion.LookRotation(new Vector3(.68171f,-.24132f,-.69068f), new Vector3(.26364f,-.79958f,.53959f));
            campDialogueWrist = Quaternion.LookRotation(new Vector3(.07806f,-.97955f,.18546f), new Vector3(-.03037f,.1836f,.98253f));
            foreach (var c in gagProp.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var r in gagProp.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer = 0;
                r.renderingLayerMask = 1u;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf ? mf.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
                var slots = r.sharedMaterials;
                int small = -1, fewest = int.MaxValue;
                if (mesh && slots.Length > 1)
                    for (int i = 0; i < slots.Length && i < mesh.subMeshCount; ++i)
                    {
                        int n = mesh.GetSubMesh(i).indexCount;
                        if (n < fewest) { small = i; fewest = n; }
                    }
                for (int i = 0; i < slots.Length; ++i) slots[i] = i == small ? trim : finish;
                r.sharedMaterials = slots;
                r.enabled = true;
            }
            gagBounce = FlightLight("Camp sand reflection", new Color(1f, .66f, .31f));
            gagBounce.transform.SetParent(general, false);
            gagBounce.shadows = LightShadows.None;
            gagBounce.range = 3.6f;
            gagBounce.enabled = false;
            campKey = FlightLight("Camp warm glint", new Color(1f, .52f, .20f));
            campKey.transform.SetParent(general, false);
            campKey.range = 2.45f;
            campKey.enabled = false;
        }

                                                                                
                                                                               
        void CampFlash(float beat)
        {
            bool strike = Crossed(Burst);
            float light = beat < 0f || OzMotion.Reduced ? 0f : 1f - Ease(.034f, .153f, beat);
            campKey.enabled = light > 0f;
            if (!strike && !campKey.enabled) return;
            Vector3 at = campProp.TransformPoint(new Vector3(1.035f, 0f, .1975f));
            Vector3 travel = campProp.right;
            if (campKey.enabled)
            {
                campKey.transform.position = at - travel * .17f;
                campKey.intensity = 4.7f * light;
            }
            var fx = OpenZFxPlayer.I;
            if (!strike || !fx) return;
            if (!OzMotion.Reduced)
            {
                // Keep the entire flare clear of the hand. A long stretched
                // gameplay billboard would read as a stripe back down the prop.
                Vector3 point = at + travel * .085f;
                fx.EmitChannel("m12_core", point, travel * .45f, .105f, .59f, new Color(1f, .73f, .31f), 1f);
                fx.EmitChannel("wv2_glow", point, Vector3.zero, .127f, 1.10f, new Color(1f, .38f, .106f), .89f);
                fx.EmitChannel("m12_core", point + travel * .126f, travel * .7f, .087f, .275f,
                    new Color(1f, .51f, .12f), .76f);
                for (int i = 0; i < 7; i++)
                {
                    float angle = 2.4f * i;
                    Vector3 wing = campProp.up * Mathf.Sin(angle) + campProp.forward * Mathf.Cos(angle);
                    fx.EmitChannel("leg_spark_light", point + wing * .042f, travel * (1f + .12f * i)
                        + wing * (.79f + .23f * (i % 3)), .094f + .011f * i, .034f,
                        new Color(1f, .56f, .22f), .90f);
                }
            }
            for (int i = 0; i < 3; i++)
                fx.EmitChannel("m12_smoke", at + travel * (.08f + .07f * i),
                    travel * (.17f + .35f * i) + Vector3.up * .39f, .32f + .09f * i,
                    .14f + .044f * i, new Color(.83f, .74f, .64f), .34f);
        }

        void TickGeneral()
        {
            if (!general) return;
            bool show = now >= Signal && now < PullBack + .1f && set && set.Root.gameObject.activeInHierarchy;
            if (general.gameObject.activeSelf != show) general.gameObject.SetActive(show);
            if (!show) return;

                                                                                  
                                                                                    
                                                                                    
            float beat = now + CampExtra - Burst;
            float accent = Ease(-.08f, .045f, beat) * (1f - Ease(.045f, .32f, beat));
            float recover = Ease(.03f, .65f, beat);
            float scold = Ease(26.04f, 26.48f, now) * (1f - Ease(27.7f, 28.36f, now));
            float order = Ease(Order - .22f, Order + .41f, now) * (1f - Ease(Order + 1.54f, PullBack - .13f, now));
            float breath = Mathf.Sin(beat * 2.03f);
            float lean = 1.8f * (1f - recover) + 1.2f * accent + 2.75f * scold + 1.7f * order + .35f * breath;
            float turn = -2f + 4f * recover - 5f * Ease(24.28f, 24.94f, now)
                + 6f * Ease(26.05f, 26.67f, now) - 7f * order;
            var rig = campRig;
            rig.ResetToRest();
            rig.Spine.rotation = Quaternion.AngleAxis(lean, general.right) * rig.Spine.rotation;
            rig.Spine2.rotation = Quaternion.AngleAxis(turn, Vector3.up) * rig.Spine2.rotation;

            // The entrance and the hand accent run on the uninterrupted film clock.
            // Curve the whole arm outside his jawline, then settle before the reply.
            float fold = Ease(.21f, .62f, beat);
            float arc = 4f * fold * (1f - fold);
            float lift = (1f - Ease(-.49f, -.13f, beat)) * (1f - fold);
            float check = Ease(-.54f, -.44f, beat) * (1f - Ease(-.43f, -.24f, beat));
            float snap = Ease(.019f, .106f, beat) * (1f - Ease(.106f, .29f, beat));
            var hand = Vector3.Lerp(new Vector3(.495f, 1.395f, .365f), new Vector3(.473f, 1.555f, .389f), fold)
                + new Vector3(.095f * arc, .013f * breath + .024f * accent, .035f * arc)
                + new Vector3(-.018f, .075f, -.045f) * lift
                + new Vector3(0f, .032f, -.047f) * check
                + new Vector3(.009f, .058f, -.061f) * snap;
            var pole = Vector3.Lerp(new Vector3(.2f, -1f, .45f), new Vector3(.92f, -1.45f, -.45f), fold);
            rig.IkArm(true, general.TransformPoint(hand), general.TransformDirection(pole));
            rig.HandR.rotation = general.rotation * Quaternion.AngleAxis(8f * arc, Vector3.up)
                * Quaternion.AngleAxis(-5f * (1f - fold) - 21f * lift - 5f * check - 21f * snap, Vector3.right)
                * Quaternion.Slerp(campEntryWrist, campDialogueWrist, fold);
            CampFlash(beat);
            var free = new Vector3(-.434f, 1.19f + .009f * breath, .137f)
                + new Vector3(-.025f, .145f, .148f) * scold
                + new Vector3(-.069f, .345f, .335f) * order;
            rig.IkArm(false, general.TransformPoint(free), general.TransformDirection(-1f, -.72f, -1f));

            float glint = beat < 0f || OzMotion.Reduced ? 0f : 1f - Ease(.025f, .135f, beat);
            gagBounce.enabled = glint > 0f;
            if (gagBounce.enabled)
            {
                gagBounce.transform.position = chairs + Vector3.back * .5f + Vector3.up * .74f;
                gagBounce.intensity = 7.8f * glint;
            }

            // Hold Alan through the grumble, give Brad the dry line, then look
            // up past the pair on the last order. ZodTalkRig moves the jaw.
            float glance = Ease(24.14f, 24.81f, now);
            float level = Ease(Order - .24f, Order + .35f, now);
            float nod = 3.2f * (Ease(23.0f, 23.36f, now) - Ease(23.36f, 23.81f, now))
                      + 2.2f * (Ease(26.36f, 26.52f, now) - Ease(26.52f, 26.84f, now))
                      + 2.6f * (Ease(Order + 1.2f, Order + 1.42f, now) - Ease(Order + 1.42f, Order + 1.76f, now));
            generalFace.gazeYaw = -9f + 21f * recover - 22f * glance + 15f * scold + 12f * level - turn;
            generalFace.gazePitch = 6.5f - 6f * level + nod - lean;
            float smirk=Ease(.14f,.5f,beat)*(1f-Ease(1.34f,1.66f,beat));
            generalFace.gazePitch -= 5.15f*smirk;
            generalFace.gazeYaw -= 6.7f*smirk;
            generalFace.drySmile = smirk;
            generalFace.extraMouth = Speaker == "GENERAL ZOD" ? Mathf.Clamp01(CampMouth) : .22f*smirk;
        }

        void OnDisable()
        {
            if (campContact) Destroy(campContact);
            if (campContactMat) Destroy(campContactMat);
        }
    }
}
