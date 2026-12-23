using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        [MenuItem("OpenZ/1.7/Build L01 Virgin Soldiers")]
        public static void BuildL01() => BuildCampaignScene("L01");
        [MenuItem("OpenZ/1.7/Build L20 Z")]
        public static void BuildL20() => BuildCampaignScene("L20");

        public static string BuildCampaignScene(string lv)
        {
            if (lv != "L01" && !OzDesert.IsNew(lv) && lv != "L20") throw new ArgumentOutOfRangeException(nameof(lv));
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Save open scenes and stop play before building a campaign scene.");
            return BuildLevel(lv);
        }

        [MenuItem("OpenZ/1.7/Build L03 Death Valley")]
        public static void BuildL03() => BuildCampaignScene("L03");
        [MenuItem("OpenZ/1.7/Build L04 Desert Islands")]
        public static void BuildL04() => BuildCampaignScene("L04");
        [MenuItem("OpenZ/1.7/Build desert pair")]
        public static void BuildDesert34()
        {
            BuildL03();
            BuildL04();
            if (EditorSceneManager.OpenScene("Assets/OpenZ/Scenes/L03_DeathValley.unity").name != "L03_DeathValley")
                throw new InvalidDataException("Could not reopen L03");
            Debug.Log(OpenZPonds.ValidateOpenLevel());
            EditorSceneManager.OpenScene("Assets/OpenZ/Scenes/L04_DesertIslands.unity");
            Debug.Log(OpenZPonds.ValidateOpenLevel());
            Debug.Log("[OpenZ 1.7] Desert pair baked and reopened.");
        }

        static void CheckCampaignScene(string lv, GameObject env, Transform root, ZGame g, ZMapJson map,
            Atmosphere atmo, bool matched, StringBuilder report)
        {
            void Check(bool ok, string error) { if (!ok) throw new InvalidDataException(lv + ": " + error); }
            bool first = lv == "L01", river = OzDesert.IsNew(lv), desert = river || first;
            var expectedMap = lv == "L03" ? (76, 98, 260) : lv == "L04" ? (86, 110, 458) : first ? (64, 86, 237) : (128, 128, 674);
            Check((map.width, map.height, map.objects.Length) == expectedMap, "unexpected map");
            Check(matched, "grid registration over tolerance");
            var markers = env.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("MRK_tile_")).ToArray();
            var corners = new[] { "0_0", $"0_{map.height-1}", $"{map.width-1}_0", $"{map.width-1}_{map.height-1}" };
            foreach (string k in corners.Concat(map.objects.Where(o => o.kind.StartsWith("building:fort")).Select(o => $"{o.x}_{o.y}")))
                Check(markers.Count(t => t.name == "MRK_tile_" + k) == 1, "missing or duplicated marker " + k);
            var col = env.GetComponentsInChildren<MeshCollider>().Where(m => m.name.StartsWith("COL_") && m.enabled && m.sharedMesh).ToArray();
            Check(col.Length > 0 && col.All(m => !m.GetComponent<Renderer>() || !m.GetComponent<Renderer>().enabled), "collision surface");
            var renderers = env.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            var mats = renderers.SelectMany(r => r.sharedMaterials).Distinct().ToArray();
            foreach (var m in mats)
            {
                Check(m && m.shader && m.shader.name != "Hidden/InternalErrorShader", "missing environment material or shader");
                Check(AssetDatabase.GetAssetPath(m).EndsWith(".mat"), "unmapped material " + m.name);
            }
            var ground = atmo.groundMaterial;
            Check(ground && ground.name == "M_" + lv + "_Ground" && mats.Contains(ground), "ground binding");
            Check(ground.GetTexture("_BaseMap") == AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/{lv}_ground_paint.png") &&
                ground.GetTexture("_GroundSdf") == AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/Ground/{lv}_ground_sdf.png") &&
                ground.GetTexture("_BaseMap") && ground.GetTexture("_GroundSdf"), "paint or SDF binding");
            Check(ground.GetVector("_GroundSize") == new Vector4(map.width * 2 + 48, map.height * 2 + 48, 0, 0), "ground extent");
            Check(mats.Any(m => m.name == (desert ? "M_Water" : "M_Water_Harbour")), "wrong water");
            var byName = root.Cast<Transform>().ToLookup(t => t.name);
            int expected = 0, bridges = 0, destroyed = 0;
            foreach (var o in map.objects)
            {
                string type = o.kind.Split(':')[1];
                bool robot = o.kind.StartsWith("robot:");
                int count = robot ? GroupSize.TryGetValue(type, out int size) ? size : 3 : 1;
                expected += count;
                for (int i = 0; i < count; ++i)
                {
                    string key = $"{type}_{o.x}_{o.y}" + (count > 1 ? "_" + i : "");
                    Check(byName[key].Count() == 1, "missing or duplicate " + key);
                    var t = byName[key].First();
                    var pf = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                    Check(pf && t.gameObject.activeSelf, "missing or inactive prefab " + key);
                    if (robot) Check(pf.name == "Z_bs01_" + type, "obsolete robot " + key);
                    if (!type.StartsWith("bridge_")) continue;
                    bridges++;
                    string state = o.health_percent <= 0 ? "destroyed" : "intact";
                    if (state == "destroyed") destroyed++;
                    int len = 5 + o.extra_links;
                    Check(pf.name == (river ? "Z_bridge_desert_" + state : "Z_" + OzBridgeKit.Key(lv, len, state)), "bridge kit " + key);
                    Check(Mathf.Abs(t.localScale.z * (river ? 20.6f : len >= OzBridgeKit.LongFromTiles ? OzBridgeKit.LongModelLength : OzBridgeKit.CityModelLength) - 2*len) < .001f, "bridge extent " + key);
                }
            }
            Check(bridges == (first ? 0 : river ? 2 : 8) && destroyed == (desert ? 0 : 4), "initial crossings");
            if (!desert) foreach (string state in new[] {"intact","damaged","destroyed","chunks"})
                Check(g.unitPrefabs.Any(p => p && p.name == "Z_bridge_city_long_" + state), "missing bridge family " + state);
            // The four intact city decks also carry a separate backing mesh. RulesView
            // hides the matching sibling on destruction. Never count them as map objects.
            var backing = root.Cast<Transform>().Where(t => t.name.StartsWith("underlay_bridge_")).ToArray();
            Check(backing.Length == bridges - destroyed, "incorrect bridge backing count");
            foreach (var t in backing)
            {
                var bridge = root.Find(t.name.Substring("underlay_".Length));
                Check(bridge && PrefabUtility.GetCorrespondingObjectFromSource(bridge.gameObject).name.EndsWith("_intact")
                    && t.GetComponent<Renderer>().sharedMaterial && !t.GetComponent<Collider>(), "unexpected deck backing " + t.name);
            }
            Check(root.childCount == expected + backing.Length, "unexpected extra map objects");
            var props = env.transform.Cast<Transform>().Where(t => t.name.StartsWith("DEC_")).ToArray();
            int visible = props.Count(t => t.gameObject.activeSelf);
            Check(visible >= (desert ? 40 : 80), "missing biome dressing " + visible);
            report.AppendLine($"Environment props active {visible}/{props.Length}, backing meshes {backing.Length}.");
            // Validate every original prefab above, then replace only rock markers before the scene is saved.
            report.AppendLine(OpenZRocks.BuildPillars(lv, root, col.Single(m => m.name == "COL_Terrain")));
            if (desert) report.AppendLine(OpenZPonds.Build(env, level:lv));
            else report.AppendLine(OzCity20Water.Prepare(g));
            if (river) report.AppendLine(OzDesert34Dress.Build(lv, col.Single(m => m.name == "COL_Terrain")));
            foreach (var r in g.gameObject.scene.GetRootGameObjects())
                foreach (var tr in r.GetComponentsInChildren<Transform>(true))
                    Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject) == 0, "missing script on " + tr.name);
            report.AppendLine($"[OpenZ 1.7] {lv} PASSED. {markers.Length} markers, {col.Length} collision meshes, {mats.Length} materials, {expected} objects, {bridges} bridges ({destroyed} destroyed).");
        }
    }
}
