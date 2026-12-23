// Retain WaterV4's shader identity for OzWaterMirror.Scan, all original textures,
// keywords, queues, depth tests, contacts, wake fields and day/night behaviour.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    public static class DesertWaterV2
    {
        const string River = "OpenZ/WaterV4";
        const string Bank = "OpenZ/WaterV4Wet";
        const string Suffix = " [DesertWaterV2]";

        public static void Apply()
        {
            if (!Application.isPlaying) return;
            var copies = new Dictionary<(int, Material), Material>();
            var slots = new List<Material>();
            int rivers = 0, banks = 0;
            var falls = Resources.Load<Shader>("DesertCascadeV2");
            if (!falls || !falls.isSupported) throw new System.InvalidOperationException("Missing DesertCascadeV2 shader");
            int cascades = 0;
            float wind = WindAngle();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var scene = r.gameObject.scene;
                if(!OzDesertStyle.InScene(r))continue;
                if (r.enabled && r.gameObject.activeInHierarchy && r.name.StartsWith("WATER_")
                    && r.GetComponentInParent<WaterfallFx>() && ApplyFall(r,scene,falls))
                {
                    cascades++;
                    continue;
                }
                r.GetSharedMaterials(slots);
                bool changed = false;
                for (int i = 0; i < slots.Count; ++i)
                {
                    var src = slots[i];
                    if (!src || !src.shader) continue;
                    string kind = src.shader.name;
                    if (kind != River && kind != Bank) continue;
                    if (src.name.EndsWith(Suffix, System.StringComparison.Ordinal)) continue;
                    if (!copies.TryGetValue((scene.handle, src), out var clone))
                    {
                        clone = new Material(src) { name = src.name + Suffix, hideFlags = HideFlags.DontSave };
                        if (kind == River)
                        {
                            Silt(clone, wind);
                            // The baked channel at the first spring has a level
                            // shallow shelf along its northern lip.
                            if (scene.name.StartsWith("L01_", System.StringComparison.Ordinal))
                                clone.SetVector("_SpringSwash", new Vector4(111.87f, -16f, .57f, 2.7f));
                        }
                        else
                        {
                            clone.SetColor("_WetColor", new Color(.921f, .898f, .879f));
                            clone.SetFloat("_WetWidth", .5f);
                        }
                        copies.Add((scene.handle, src), clone);
                        OzDesertStyle.Own(clone);
                    }
                    slots[i] = clone;
                    changed = true;
                    if (kind == River) ++rivers; else ++banks;
                }
                if (changed) OzDesertStyle.Slots(r,slots.ToArray());
            }
            Debug.Log($"[DesertWaterV2] cascade pieces={cascades}, river slots={rivers}, wet banks={banks}, material copies={copies.Count}, wind={wind:F1}");
        }

        // Keep the baked flow path, all FX sockets, scene lights and audio.
        // The extra spray is just one small unlit mesh driven by the flow shader.
        static Material Cascade(Scene owner, Shader shader, int role)
        {
            var m = new Material(shader) {
                name = "Sandstone spring " + role + Suffix, hideFlags = HideFlags.DontSave,
                renderQueue = role==2 ? 3001 : role==4 ? 3004 : role==1 ? 3003 : 3002
            };
            m.SetFloat("_FlowKind", role);
            OzDesertStyle.Own(m);
            return m;
        }

        static bool ApplyFall(MeshRenderer r, Scene owner, Shader shader)
        {
            int role = r.name.StartsWith("WATER_Upper_Sheet") ? 0
                : r.name.StartsWith("WATER_Stream_Ring") ? 2 : r.name.StartsWith("WATER_Pond") ? 3 : -1;
            if (role < 0 || !r.sharedMaterial || r.sharedMaterial.shader==shader) return false;
            OzDesertStyle.Slots(r,new[]{Cascade(owner, shader, role)});
            // The compressed shelf is only three metres tall. Land at
            // the foot of the cliff in the existing river, before the bar.
            bool spring=owner.name.StartsWith("L01") && r.name.EndsWith("_D01");
            var shift=spring ? new Vector3(.84f,0f,.11f) : Vector3.zero;
            if (role==2 && spring)
            {
                OzDesertStyle.Move(r.transform,shift,1.11f);
            }
            if (role!=0) return true;
            var source = r.GetComponent<MeshFilter>();
            if (!source || !source.sharedMesh) return true;

            // A second sparse, offset curtain peels off the lip. It inherits the
            // mesh's exact bends, clearance and plunge instead of drawing a quad.
            var stream = new GameObject("Spring threads") {layer=r.gameObject.layer};
            OzDesertStyle.Add(stream);
            stream.transform.SetParent(r.transform,false);
            stream.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var fibres = stream.AddComponent<MeshRenderer>();
            fibres.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fibres.sharedMaterial = Cascade(owner, shader, 1);

            var host = r.GetComponentInParent<WaterfallFx>();
            if (owner.name.StartsWith("L02") && r.name.EndsWith("_D01"))
            {
                var off=new Vector4(0,0,1,0);
                r.sharedMaterial.SetVector("_SpringAimV2",off);
                fibres.sharedMaterial.SetVector("_SpringAimV2",off);
            }
            if (spring)
            {
                var off=new Vector4(shift.x,shift.z,0,0);
                r.sharedMaterial.SetVector("_SpringAimV2",off);
                fibres.sharedMaterial.SetVector("_SpringAimV2",off);
                Bounds bound=r.localBounds;
                Vector3 delta=r.transform.InverseTransformVector(shift);
                bound.Encapsulate(bound.min+delta);
                bound.Encapsulate(bound.max+delta);
                bound.Expand(1.7f);
                OzDesertStyle.BoundsSwap(r,bound);
                fibres.localBounds=bound;
                foreach(var t in host.GetComponentsInChildren<Transform>(false))
                    if(t.name.StartsWith("FX_Foam_") || t.name.StartsWith("FX_Mist_") ||
                       t.name.StartsWith("LIGHT_Waterfall_") || t.name.StartsWith("FX_Spray_D"))
                        OzDesertStyle.Move(t,shift);
            }
            var drops = new GameObject("Spring droplets and mist") {layer=r.gameObject.layer};
            OzDesertStyle.Add(drops);
            drops.transform.SetParent(host.transform,false);
            var positions = new List<Vector3>(640);
            var colors = new List<Color>(640);
            var uv = new List<Vector2>(640);
            var ids = new List<int>(960);
            var random = new System.Random(934);
            float Sample() => (float)random.NextDouble();
            foreach(var t in host.GetComponentsInChildren<Transform>(false))
            {
                bool crest = t.name.StartsWith("FX_Spray_Top");
                if(!crest && !t.name.StartsWith("FX_Foam")) continue;
                int count = crest ? 38 : 154;
                for(int k=0;k<count;k++)
                {
                    int i=positions.Count;
                    Vector3 centre=drops.transform.InverseTransformPoint(t.position);
                    // r = life offset, g = direction, b = variation, a = type.
                    var data=new Color(Sample(),Sample(),Sample(),crest ? .0f : k<39 ? 1f : .5f);
                    for(int j=0;j<4;j++) {positions.Add(centre);colors.Add(data);}
                    uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.one);uv.Add(Vector2.up);
                    ids.Add(i);ids.Add(i+1);ids.Add(i+2);ids.Add(i+2);ids.Add(i+3);ids.Add(i);
                }
            }
            if (positions.Count==0) { Object.Destroy(drops); return true; }
            var shape = new Mesh {name="Spring spray seeds",hideFlags=HideFlags.DontSave};
            shape.SetVertices(positions);shape.SetUVs(0,uv);shape.SetColors(colors);
            shape.SetTriangles(ids,0);
            Bounds b = shape.bounds;b.Expand(7f);shape.bounds=b;shape.UploadMeshData(true);
            drops.AddComponent<MeshFilter>().sharedMesh=shape;
            var spray=drops.AddComponent<MeshRenderer>();
            spray.sharedMaterial=Cascade(owner,shader,4);
            spray.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            OzDesertStyle.Own(shape);
            return true;
        }

        static float WindAngle()
        {
            Light sun = RenderSettings.sun;
            if (!sun || !sun.isActiveAndEnabled || sun.type != LightType.Directional)
            {
                sun = null;
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (!sun || l.intensity > sun.intensity))
                        sun = l;
            }
            if (!sun) return 35f;
            Vector3 L = -sun.transform.forward;
            return Mathf.Repeat(Mathf.Atan2(L.z, L.x) * Mathf.Rad2Deg + 17f, 360f);
        }

        static void Silt(Material m, float wind)
        {
            // Warm transmission above wet ochre sand, then cool, suspended silt.
            // These are sRGB material colours. Absorption is linear per metre.
            m.SetColor("_ShallowColor", new Color(.657f, .523f, .397f));
            m.SetColor("_MidColor", new Color(.557f, .456f, .338f));
            m.SetColor("_DeepColor", new Color(.474f, .391f, .297f));
            m.SetColor("_DeepPatchColor", new Color(.340f, .320f, .293f));
            m.SetColor("_BedTintShallow", new Color(.993f, .964f, .926f));
            m.SetColor("_BedTint", new Color(.934f, .886f, .810f));
            m.SetColor("_BedSiltColor", new Color(.720f, .674f, .628f));
            m.SetVector("_Absorption", new Vector4(.89f, 1.24f, 1.62f, 0f));
            m.SetFloat("_MidDepth", .345f);
            m.SetFloat("_DeepDepth", 1.29f);
            m.SetFloat("_ShelfWidth", 1.12f);
            m.SetFloat("_ShelfScale", .37f);
            m.SetFloat("_Clarity", .221f);
            m.SetFloat("_OpacityMax", .984f);
            m.SetFloat("_DeepPatch", .59f);
            m.SetFloat("_DeepPatchScale", 3.8f);
            m.SetFloat("_SurfaceNoise", .091f);
            m.SetFloat("_SurfaceNoiseScale", 4.7f);
            m.SetFloat("_LightNeutral", .74f);
            m.SetFloat("_ShadowStrength", .89f);
            m.SetFloat("_CausticsStrength", .055f);
            m.SetFloat("_CausticsFadeOut", .46f);
            m.SetFloat("_TerraceLip", .023f);
            m.SetFloat("_TerraceRelief", .31f);
            m.SetFloat("_Refraction", .096f);

            // Long, intermittent sun catches. Use the existing two-phase river
            // flow to carry the highlights. A separate layer handles low sun.
            m.SetColor("_SkyColor", new Color(.888f, .928f, .984f));
            m.SetFloat("_ReflectionF0", .084f);
            m.SetFloat("_ReflectionStrength", .396f);
            m.SetFloat("_RippleScaleA", 4.1f);
            m.SetFloat("_RippleScaleB", 1.63f);
            m.SetFloat("_RippleStrengthA", .37f);
            m.SetFloat("_RippleStrengthB", .263f);
            m.SetFloat("_SheenWindAngle", wind);
            m.SetFloat("_SheenScale", 2.13f);
            m.SetFloat("_SheenBlur", .52f);
            m.SetFloat("_SheenThreshold", .33f);
            m.SetFloat("_SheenSoftness", .083f);
            m.SetFloat("_SheenPatchScale", 4.12f);
            m.SetFloat("_SheenPatchCover", .204f);
            m.SetFloat("_SheenIntensity", 1.14f);
            m.SetFloat("_SunLane", .074f);
            m.SetFloat("_SunLanePower", 152f);

            // Broken traces of froth, avoiding a continuous white waterline.
            m.SetColor("_FoamColor", new Color(.939f, .905f, .837f, .66f));
            m.SetFloat("_FoamScale", 1.28f);
            m.SetFloat("_FoamLineM", .081f);
            m.SetFloat("_FoamLineGaps", .64f);
            m.SetFloat("_FoamLace", .70f);
            m.SetFloat("_BandOpacity", .24f);
            m.SetFloat("_BandReach", .53f);
            m.SetFloat("_BandBreakup", .71f);
            m.SetFloat("_BandWidthM", .067f);
        }
    }
}
