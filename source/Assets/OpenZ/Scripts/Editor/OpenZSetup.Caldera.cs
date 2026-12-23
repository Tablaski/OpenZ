using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenZ.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        static T RequireCaldera<T>(string path) where T : UnityEngine.Object
        {
            var v = AssetDatabase.LoadAssetAtPath<T>($"{Root}/{path}");
            if (!v) throw new InvalidDataException("Missing " + path);
            return v;
        }

        static GameObject CalderaRoot(string lv)
        {
            var root = new GameObject("Environment");
            var world = root.AddComponent<OzCaldera>();
            world.level = lv;
            if(lv=="L08")world.blastFurnace = RequireCaldera<Mesh>("Models/SM_L08_BlastFurnace.asset");
            world.chart = RequireCaldera<TextAsset>($"Resources/OpenZ/Maps/{lv}_grid.json");
            world.plumeShader = RequireCaldera<Shader>("Shaders/CalderaSteam.shader");
            world.terrainShader = RequireCaldera<Shader>("Shaders/Caldera.shader");
            world.skyShader = RequireCaldera<Shader>("Shaders/CalderaSky.shader");
            world.basalt = RequireCaldera<Texture2D>("Textures/L10/Wall/L10_Basalt_albedo.png");
            world.grain = RequireCaldera<Texture2D>("Textures/Detail/oz_ground_detail.png");
            world.ash = RequireCaldera<Texture2D>("Textures/L07_cliff_rock.png");
            var map = ZMapData.FromJson(world.chart.text);
            var col = GameObject.CreatePrimitive(PrimitiveType.Plane);
            col.name = "COL_Terrain";
            col.transform.SetParent(root.transform, false);
            col.transform.position = new Vector3(map.width, 0, -map.height);
            col.transform.localScale = new Vector3(map.width / 5f, 1, map.height / 5f);
            var mr = col.GetComponent<Renderer>();
            mr.enabled = false;
            mr.sharedMaterial = RequireCaldera<Material>("Materials/Env/M_Skirt_Ash.mat");
            void Mark(string name, Vector3 at)
            {
                var t = new GameObject(name).transform;
                t.SetParent(root.transform, false); t.localPosition = at;
            }
            Mark("MRK_tile_1_1", new Vector3(3, 0, -3));
            Mark("MRK_lava_level", new Vector3(0, -.30f, 0));
            return root;
        }

        static void CheckCaldera(string lv, Transform placements, ZGame game, Dictionary<string,int> counts, bool markersOk)
        {
            var map = ZMapData.FromJson(RequireCaldera<TextAsset>($"Resources/OpenZ/Maps/{lv}_grid.json").text);
            if (!markersOk || !map.HasLava || map.zones.Count != (lv == "L05" ? 9 : lv == "L06" ? 12 : 15) ||
                game.level != lv || map.planet != "volcanic") throw new InvalidDataException(lv + " map");
            Debug.Log(OzCampaignMapGuard.VerifyPlacements(lv, placements, map));
            int rocks = 0;
            foreach (var o in map.objects)
            {
                string key = $"{o.Type}_{o.x}_{o.y}";
                var t = placements.Find(key);
                if (!t && o.Category == "robot") t = placements.Find(key + "_0");
                if (!t) throw new InvalidDataException(lv + " failed to place " + key);
                if (o.Type == "rock") rocks++;
            }
            var pillars = placements.GetComponentsInChildren<RockPillar>(true);
            if (pillars.Length != rocks || pillars.Any(p => !p.pillar || !p.chunkMaterial))
                throw new InvalidDataException(lv + " destructible rock kit");
            int underlays = placements.Cast<Transform>().Count(t => t.name.StartsWith("underlay_bridge_",StringComparison.Ordinal));
            int bridges = map.objects.Count(t => t.kind.StartsWith("building:bridge_") && t.health_percent>0);
            if (counts.Values.Sum()+underlays != placements.childCount || underlays != bridges)
                throw new InvalidDataException($"Unexpected spawns in {lv}: {counts.Values.Sum()} actors vs {placements.childCount} placements ({underlays} of {bridges} bridge beds).");
        }

        // Rebuild these three levels only. Do not disturb live editor work or reorder unrelated scenes.
        [MenuItem("OpenZ/Volcanic/Build the three caldera missions")]
        public static void BuildCalderas() => MakeCalderas("568");

        public static string MakeCalderas(string digits)
        {
            var old = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                SceneManager.sceneCount != 1 || old.isDirty || string.IsNullOrEmpty(old.path) ||
                string.IsNullOrEmpty(digits) || digits.Any(c => !"568".Contains(c))) throw new InvalidOperationException("Need one saved scene and only the new missions.");
            string oldPath = old.path, oldSpawn = SpawnLv;
            var oldForts = Forts;
            var state = UnityEngine.Random.state;
            var log = new System.Text.StringBuilder();
            try
            {
                foreach (char c in digits.Distinct())
                {
                    UnityEngine.Random.InitState(11700 + c);
                    log.AppendLine("L0"+c);
                    log.AppendLine(BuildLevel("L0" + c));
                }
            }
            finally
            {
                SpawnLv = oldSpawn; Forts = oldForts;
                UnityEngine.Random.state = state;
                EditorSceneManager.OpenScene(oldPath, OpenSceneMode.Single);
            }
            return log.ToString();
        }
    }
}
