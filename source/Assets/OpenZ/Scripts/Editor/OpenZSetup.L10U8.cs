                                                                                                                                              
                                                                                                                                     
                                                                                                                                              
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        const string L10U8Sfx = Root + "/Resources/OpenZ/Audio/Sfx/L10", L10Critters = Root + "/Resources/OpenZ/Critters", L10MapsRes = Root + "/Resources/OpenZ/Maps";
        static string L10U8Kit => Path.Combine(OpenZPaths.RepoRoot, "work", "staging", "v1_6", "kits", "l10_u7u8");
        public static readonly string[] L10U8Sounds =
        {
            "sd_l10_penguin_look_a", "sd_l10_penguin_look_b", "sd_l10_penguin_die_a", "sd_l10_penguin_slide_a", "sd_l10_penguin_splash_a", "sd_l10_penguin_flap_a",
            "sd_l10_penguin_dizzy_a", "sd_l10_tern_a", "sd_l10_tern_b", "sd_l10_step_snow_01", "sd_l10_step_snow_02", "sd_l10_step_snow_03", "sd_l10_step_snow_04",
            "sd_l10_pine_snow_puff_a", "sd_l10_pine_snow_puff_b", "sd_l10_pine_crown_land_a", "sd_l10_igloo_break_a", "sd_l10_ice_far_creak_a",
        };
        /// <summary>Outer pieces: the far copies past these distances outside the map (m): LOD1 for full pieces, LOD2 for LOD1 pieces.</summary>
        public static float L10PieceLod1Out = 40f, L10PieceLod2Out = 110f;

        [MenuItem("OpenZ/L10 The Wall/10 U7-U8: pines, igloos, sounds, penguin far copy, ice mask, far pieces")]
        public static string L10PlaceU8()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(L10U8Files());
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.name != OzWinter.Scene) { sb.AppendLine("scene: open " + OzWinter.Scene + " for the placement (open: " + sc.name + ")"); Debug.LogWarning(sb.ToString()); return sb.ToString(); }
            var zo = GameObject.Find("ZodObjects");
            if (!zo) return "[OpenZ] L10 U8: no ZodObjects";
            var grid = JsonUtility.FromJson<L10U8Grid>(File.ReadAllText(Path.Combine(Application.dataPath, "OpenZ/Resources/OpenZ/Maps/L10_grid.json")));
            int pines = 0, igloos = 0, gone = 0;
            // 1. the 26 pines on Zod's map objects 2 (big) and 3 (small)
            var big = new[] { "WIN_pine_big_a", "WIN_pine_big_b" };
            var rng = new System.Random(1010);
            foreach (var o in grid.objects)
            {
                if (o.kind != "map_item:map_object2" && o.kind != "map_item:map_object3") continue;
                string type = o.kind.Substring(9), name = $"{type}_{o.x}_{o.y}";
                var old = zo.transform.Find(name); if (old) Object.DestroyImmediate(old.gameObject);
                bool isBig = type == "map_object2";
                string model = isBig ? big[(o.x + o.y) % 2] : "WIN_pine_small";
                var root = new GameObject(name); root.transform.SetParent(zo.transform, false);
                root.transform.position = new Vector3(o.x * 2 + 1, 0f, -(o.y * 2 + 1));
                root.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                float sc0 = isBig ? 0.84f + 0.16f * (float)rng.NextDouble() : 0.88f + 0.17f * (float)rng.NextDouble();
                var lg = root.AddComponent<LODGroup>(); var lods = new List<LOD>();
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{L10Mats}/M_{model}.mat");
                for (int l = 0; l < 2; l++)
                {
                    var mesh = L10MeshIn($"{L10MeshyModels}/{model}{(l == 0 ? "" : "_LOD1")}.fbx");
                    if (!mesh || !mat) { sb.AppendLine($"missing {model} LOD{l} mesh or material"); continue; }
                    var g = new GameObject("Pine_LOD" + l); g.transform.SetParent(root.transform, false); g.transform.localScale = Vector3.one * sc0;
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
                    lods.Add(new LOD(l == 0 ? 0.07f : 0.0005f, new Renderer[] { r }));
                }
                lg.SetLODs(lods.ToArray()); lg.RecalculateBounds();
                var (lo, hi) = FootprintGroundAt(root.transform.position, 0.6f);
                root.transform.position = new Vector3(root.transform.position.x, lo - 0.06f, root.transform.position.z);
                pines++;
            }
            // 2. the 8 huts are igloos (the desert hut and the base installation it carried go)
            var igMesh = L10MeshIn($"{L10MeshyModels}/WIN_igloo.fbx"); var igMat = AssetDatabase.LoadAssetAtPath<Material>($"{L10Mats}/M_WIN_igloo.mat");
            foreach (Transform hut in zo.transform)
            {
                if (!hut.name.StartsWith("hut_")) continue;
                for (int i = hut.childCount - 1; i >= 0; i--) { Object.DestroyImmediate(hut.GetChild(i).gameObject); gone++; }
                foreach (var c in hut.GetComponents<Component>()) if (!(c is Transform) && c.GetType().Name.StartsWith("BaseProp")) Object.DestroyImmediate(c);
                var p = hut.name.Split('_'); int hx = int.Parse(p[1]), hy = int.Parse(p[2]);
                hut.localScale = Vector3.one; hut.rotation = Quaternion.identity; hut.position = new Vector3(hx * 2 + 1, 0f, -(hy * 2 + 1));
                if (!igMesh || !igMat) { sb.AppendLine("missing igloo mesh or material"); continue; }
                var g = new GameObject("Igloo"); g.transform.SetParent(hut, false); g.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); g.transform.localScale = Vector3.one * 0.8f;
                g.AddComponent<MeshFilter>().sharedMesh = igMesh;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = igMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                var (lo, hi) = FootprintGroundAt(hut.position, 1.2f);
                hut.position = new Vector3(hut.position.x, lo - 0.04f, hut.position.z);
                igloos++;
            }
            sb.AppendLine($"pines {pines} placed (LOD0 + LOD1), igloos {igloos} (old hut parts removed: {gone})");
            // 3. the outer pieces: far copies past 40 m / 110 m outside the map (frame rate at 280 units)
            sb.AppendLine(L10PieceLods());
            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); AssetDatabase.SaveAssets();
            string rep = "[OpenZ] L10 U7-U8:\n" + sb; Debug.Log(rep); return rep;
        }

        [System.Serializable] class L10U8Obj { public int x, y; public string kind; }
        [System.Serializable] class L10U8Grid { public int width, height; public L10U8Obj[] objects; }

        /// <summary>The lowest ground under a disc (the scene's ground colliders), as FootprintGround for a placed object.</summary>
        static (float lo, float hi) FootprintGroundAt(Vector3 c, float r)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (int k = 0; k < 9; k++)
            {
                var q = k == 0 ? c : c + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * r;
                foreach (var h in Physics.RaycastAll(new Vector3(q.x, 200f, q.z), Vector3.down, 400f))
                {
                    var n = h.collider.name; if (!(n.StartsWith("COL_Terrain") || n.StartsWith("TER_") || n.Contains("Ground"))) continue;   // the game's own ground collider
                    lo = Mathf.Min(lo, h.point.y); hi = Mathf.Max(hi, h.point.y);
                }
            }
            if (lo == float.MaxValue) { lo = hi = 0f; }
            return (lo, hi);
        }

        static string L10PieceLods()
        {
            var pieces = GameObject.Find("L10_Outer/Pieces"); if (!pieces) return "pieces: none (run menu 4)";
            long before = 0, after = 0; int to1 = 0, to2 = 0; var cache = new Dictionary<string, Mesh>();
            Mesh Get(string n) { if (!cache.TryGetValue(n, out var m)) cache[n] = m = L10MeshIn($"{L10MeshyModels}/{n}.fbx"); return m; }
            foreach (Transform t in pieces.transform)
            {
                var mf = t.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                before += mf.sharedMesh.triangles.Length / 3;
                var p = t.position; float ox = Mathf.Max(0f, Mathf.Max(-p.x, p.x - 180f)), oz = Mathf.Max(0f, Mathf.Max(p.z, -220f - p.z)), outM = Mathf.Sqrt(ox * ox + oz * oz);
                string n = mf.sharedMesh.name, baseName = n.Replace("_LOD1", "").Replace("_LOD2", "");
                if (!n.Contains("_LOD") && outM > L10PieceLod1Out && Get(baseName + "_LOD1")) { mf.sharedMesh = Get(baseName + "_LOD1"); to1++; n = baseName + "_LOD1"; }
                if (n.EndsWith("_LOD1") && outM > L10PieceLod2Out && Get(baseName + "_LOD2")) { mf.sharedMesh = Get(baseName + "_LOD2"); to2++; }
                after += mf.sharedMesh.triangles.Length / 3;
            }
            return $"outer pieces: {to1} to LOD1 (over {L10PieceLod1Out} m out), {to2} to LOD2 (over {L10PieceLod2Out} m out); triangles {before:N0} -> {after:N0}";
        }

        /// <summary>Copies the kit's sounds, the penguin's far copy and the ice mask table into the project (only what differs).</summary>
        static string L10U8Files()
        {
            Directory.CreateDirectory(L10U8Sfx);
            var sib = (AudioImporter)AssetImporter.GetAtPath($"{Root}/Resources/OpenZ/Audio/Sfx/sd_splash_enter_a.wav");
            int snd = 0, miss = 0;
            foreach (var f in L10U8Sounds)
            {
                string dst = $"{L10U8Sfx}/{f}.wav", r = L10U4Copy(Path.Combine(L10U8Kit, "sounds", f + ".wav"), dst);
                if (r == "copied") snd++; else if (r.StartsWith("MISSING")) miss++;
                var ai = (AudioImporter)AssetImporter.GetAtPath(dst);
                if (ai != null && sib != null && r == "copied") { ai.forceToMono = sib.forceToMono; ai.loadInBackground = sib.loadInBackground; ai.defaultSampleSettings = sib.defaultSampleSettings; ai.SaveAndReimport(); }
            }
            string lodDst = $"{L10Critters}/Penguin_LOD1.fbx", lr = L10U4Copy(Path.Combine(L10U8Kit, "models", "Penguin_LOD1.fbx"), lodDst);
            var src = (ModelImporter)AssetImporter.GetAtPath($"{L10Critters}/Penguin.fbx"); var mi = (ModelImporter)AssetImporter.GetAtPath(lodDst);
            if (src != null && mi != null && lr == "copied")
            {
                mi.globalScale = src.globalScale; mi.useFileScale = src.useFileScale; mi.animationType = src.animationType; mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importBlendShapes = false; mi.importCameras = false; mi.importLights = false;
                mi.optimizeGameObjects = false; mi.isReadable = false; mi.SaveAndReimport();
            }
            // the ice mask per 2 m tile (R = ice thickness; open water under 0.15): Resources/OpenZ/Maps/L10_icemask.bytes
            string ice = "ice mask: ";
            var png = Path.Combine(Application.dataPath, "OpenZ/Textures/L10/L10_ice_mask.png");
            if (File.Exists(png))
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); tex.LoadImage(File.ReadAllBytes(png));
                int w = 90, h = 110; var bytes = new byte[4 + w * h]; bytes[0] = (byte)w; bytes[1] = 0; bytes[2] = (byte)h; bytes[3] = 0; int open = 0;
                for (int ty = 0; ty < h; ty++)
                    for (int tx = 0; tx < w; tx++)
                    {
                        float x = tx * 2f + 1f, z = -(ty * 2f + 1f);
                        float r = tex.GetPixelBilinear((x + 24f) / 228f, (z + 244f) / 268f).r;
                        bytes[4 + ty * w + tx] = (byte)Mathf.RoundToInt(r * 255f); if (r < 0.15f) open++;
                    }
                Object.DestroyImmediate(tex);
                string dst = $"{L10MapsRes}/L10_icemask.bytes";
                bool changed = !File.Exists(dst) || !File.ReadAllBytes(dst).SequenceEqual(bytes);
                if (changed) { File.WriteAllBytes(dst, bytes); AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate); }
                ice += (changed ? "written" : "same") + $" ({w} x {h} tiles, {open} under 0.15)";
            }
            else ice += "MISSING " + png;
            return $"sounds copied {snd} of {L10U8Sounds.Length} (missing {miss}); penguin far copy {lr}; {ice}";
        }

        // ---------------------------------------------------------------------------------------------------------------- the stand-in check
        /// <summary>Every stand-in named in the U1, U2 and U3 notes, checked in the open scene and the project: PASS = gone.</summary>
        [MenuItem("OpenZ/L10 The Wall/Checks/U8 every stand-in of U1-U3 gone (open scene, no Play)")]
        public static string L10CheckStandIns()
        {
            var sb = new System.Text.StringBuilder(); int pass = 0, fail = 0;
            void Line(bool ok, string what) { sb.AppendLine((ok ? "PASS " : "FAIL ") + what); if (ok) pass++; else fail++; }
            var zo = GameObject.Find("ZodObjects"); var env = GameObject.Find("Environment");
            var kids = zo ? zo.transform.Cast<Transform>().ToList() : new List<Transform>();
            // U1: 255 wall rocks were desert rock prefabs (brown, 1.75 m)
            var rocks = kids.Where(t => t.name.StartsWith("rock_")).ToList();
            int desertRock = rocks.Count(t => t.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Any(m => m && !m.name.StartsWith("M_RockZ_Winter"))));
            float minH = rocks.Count > 0 ? rocks.Min(t => { var rs = t.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray(); return rs.Length == 0 ? 0f : rs.Max(r => r.bounds.max.y) - t.position.y; }) : 0f;
            Line(rocks.Count == 255 && desertRock == 0 && minH > 3f, $"U1 wall rocks: {rocks.Count} rock objects, {desertRock} with a non-winter material, lowest {minH:F2} m (desert rock 1.75 m)");
            // U1: 8 desert huts -> igloos; desert base props (BP2_L02) on level 10
            var huts = kids.Where(t => t.name.StartsWith("hut_")).ToList();
            int igl = huts.Count(t => t.Find("Igloo")); int bp = huts.Sum(t => t.GetComponentsInChildren<Transform>(true).Count(c => c.name.StartsWith("BP2_") || c.name.Contains("Saloon")));
            Line(huts.Count == 8 && igl == 8 && bp == 0, $"U1 huts: {huts.Count} huts, {igl} igloos, {bp} desert hut / base-prop parts left");
            Line(BasePropHutsSkipsWinter(), "U1 base props: level 10 gets no BP2 installation at load (BasePropHuts skips the winter level; the BP2_L10_Supply warning gone)");
            // U1: 26 pine spots empty
            var pinesIn = kids.Where(t => t.name.StartsWith("map_object2_") || t.name.StartsWith("map_object3_")).ToList();
            Line(pinesIn.Count == 26 && pinesIn.All(t => t.GetComponent<LODGroup>() && t.GetComponentInChildren<Renderer>()), $"U1 pines: {pinesIn.Count} of 26 spots carry a snowy pine (17 big, 9 small)");
            // U1: river water turquoise -> the level's ice water
            var wat = env ? env.transform.Find("WAT_Water") : null; var wm = wat ? wat.GetComponent<Renderer>().sharedMaterial : null;
            Line(wm && wm.name == "M_L10_IceWater" && wm.IsKeywordEnabled("_WATER_L10_ICE"), $"U1 water: {(wm ? wm.name : "none")} ice keyword {(wm && wm.IsKeywordEnabled("_WATER_L10_ICE"))}");
            var edge = GameObject.Find("Environment/L10_IceEdge"); Line(edge && edge.activeInHierarchy, "U3/U6 ice edge with thickness placed");
            // U1: ground plain URP Lit -> the snow shader
            var ter = env ? env.transform.Find("TER_Ground") : null; var tm = ter ? ter.GetComponent<Renderer>().sharedMaterial : null;
            Line(tm && tm.shader && tm.shader.name == "OpenZ/L10Snow", $"U1 ground: {(tm ? tm.name + " / " + tm.shader.name : "none")}");
            // U1: border rock placeholder TER_Cliffs / TER_Apron
            var ap = env ? env.transform.Find("TER_Apron") : null; var cl = env ? env.transform.Find("TER_Cliffs") : null;
            Line((!ap || !ap.gameObject.activeSelf) && (!cl || !cl.gameObject.activeSelf), "U1 border rock placeholder (TER_Apron, TER_Cliffs) off");
            // U1: grey sky past the map edge -> rim and outer land
            var outer = GameObject.Find("L10_Outer"); int outerR = outer ? outer.GetComponentsInChildren<Renderer>().Length : 0;
            Line(outerR > 2000, $"U1 map edge: rim + outer land + pieces in ({outerR} renderers)");
            // U3: penguins on level 7 steps, look / die silent
            var ev = File.ReadAllText(Path.Combine(Application.dataPath, "OpenZ/Resources/OpenZ/Audio/openz_sound_events.json"));
            string[] evs = { "critter_l10_penguin_look", "critter_l10_penguin_die", "critter_l10_penguin_step", "critter_l10_penguin_slide", "critter_l10_penguin_splash", "critter_l10_penguin_flap", "critter_l10_penguin_dizzy", "critter_l10_tern", "rob_step_snow", "l10_pine_snow_puff", "l10_pine_crack", "l10_pine_creak", "l10_pine_land", "l10_igloo_break", "l10_ice_far" };
            var noEv = evs.Where(e => !ev.Contains("\"id\": \"" + e + "\"")).ToList();
            Line(noEv.Count == 0, "U3 penguin sounds + U7/U8 level sounds: events " + (noEv.Count == 0 ? "all " + evs.Length + " in" : "missing " + string.Join(", ", noEv)));
            var noClip = L10U8Sounds.Where(f => !File.Exists(Path.Combine(Application.dataPath, "OpenZ/Resources/OpenZ/Audio/Sfx/L10", f + ".wav"))).ToList();
            Line(noClip.Count == 0, "sound clips in Resources/OpenZ/Audio/Sfx/L10: " + (noClip.Count == 0 ? L10U8Sounds.Length + " of " + L10U8Sounds.Length : "missing " + string.Join(", ", noClip)));
            Line(File.Exists(Path.Combine(Application.dataPath, "OpenZ/Resources/OpenZ/Critters/Penguin_LOD1.fbx")), "penguin far copy Resources/OpenZ/Critters/Penguin_LOD1.fbx");
            Line(File.Exists(Path.Combine(Application.dataPath, "OpenZ/Resources/OpenZ/Maps/L10_icemask.bytes")), "ice mask table Resources/OpenZ/Maps/L10_icemask.bytes (open water for dives, terns, ice voices)");
            // perf: far pieces
            var pieces = GameObject.Find("L10_Outer/Pieces"); int fullFar = 0;
            if (pieces) foreach (Transform t in pieces.transform)
                {
                    var mf = t.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh || mf.sharedMesh.name.Contains("_LOD")) continue;
                    var p = t.position; float ox = Mathf.Max(0f, Mathf.Max(-p.x, p.x - 180f)), oz = Mathf.Max(0f, Mathf.Max(p.z, -220f - p.z));
                    if (ox * ox + oz * oz > L10PieceLod1Out * L10PieceLod1Out && File.Exists(Path.Combine(Application.dataPath, "OpenZ/Models/L10/Meshy/" + mf.sharedMesh.name + "_LOD1.fbx"))) fullFar++;
                }
            Line(fullFar == 0, $"far pieces: {fullFar} full-detail pieces left over {L10PieceLod1Out} m outside the map");
            string r = $"[OpenZ] L10 U8 stand-in check: {pass} PASS, {fail} FAIL\n" + sb; Debug.Log(r); return r;
        }

        static bool BasePropHutsSkipsWinter() => File.ReadAllText(Path.Combine(Application.dataPath, "OpenZ/Scripts/View/BasePropHuts.cs")).Contains("OzWinter.Is(level)");
    }
}
