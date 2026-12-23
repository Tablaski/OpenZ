// OpenZ 1.7. The imported city kit stays on Harbour. Only the L20 scene
// uses the later Bridge Game river preset, including the offshore sea and skirt.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ.EditorTools
{
    public static class OzCity20Water
    {
        const string Path = "Assets/OpenZ/Scenes/L20_Z.unity";
        const string Label = "Apply L20 river water";

        static void Check(bool ok, string error)
        {
            if (!ok) throw new InvalidDataException("L20 water: " + error);
        }

        public static string Build() => Build(true);
        public static string Build(bool save) => Apply(SceneManager.GetActiveScene(), save, false);

        // A new campaign scene has no path until the builder's first save.
        internal static string Prepare(ZGame game)
        {
            Check(game && game.level == OzCity.Finale, "expected the finale");
            return Apply(game.gameObject.scene, false, true);
        }

        static string Apply(Scene scene, bool save, bool creating)
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                  scene.IsValid() && scene.isLoaded && scene == SceneManager.GetActiveScene() &&
                  (creating ? string.IsNullOrEmpty(scene.path) : scene.path == Path), "open L20_Z in Edit Mode");
            Check(!save || !scene.isDirty, "save pending edits first or use Build(false)");
            var roots = scene.GetRootGameObjects();
            var game = roots.SelectMany(g => g.GetComponentsInChildren<ZGame>(true)).Single();
            Check(game && game.level == OzCity.Finale, "expected the finale");
            var env = roots.Single(g => g.name == "Environment");
            var old = AssetDatabase.LoadAssetAtPath<Material>(OzL18SurroundingsLook.HarbourMat);
            var river = AssetDatabase.LoadAssetAtPath<Material>(OzL18SurroundingsLook.WaterMat);
            Check(old && river && old != river && river.shader && old.shader == river.shader &&
                  river.shader.name == "OpenZ/WaterStylized", "invalid city water materials");

                                                                                                
                                                                                               
            var surfaces = roots.SelectMany(o => o.GetComponentsInChildren<MeshRenderer>(true))
                .Where(r => r && r.sharedMaterials.Any(m => m && m.shader == river.shader)).ToArray();
            string[] names = { "WAT_Water", "OUT3_SeaWater", "SKIRT" };
            Check(surfaces.Length == names.Length, "unexpected water surface count " + surfaces.Length);
            foreach (var name in names)
            {
                var r = surfaces.SingleOrDefault(x => x.name == name);
                Check(r && r.enabled && r.gameObject.activeInHierarchy && r.gameObject.scene == scene &&
                      (name == "SKIRT" ? !r.transform.parent : r.transform.IsChildOf(env.transform)), "missing " + name);
                Check(r.sharedMaterials.Length == 1 && (r.sharedMaterial == old || r.sharedMaterial == river),
                      "unexpected material on " + name);
            }

            var changes = surfaces.Where(r => r.sharedMaterial == old).ToArray();
            const string result = "L20 river, open sea and skirt on M_Water_L18.";
            if (changes.Length == 0) return result + " Already present.";

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                Undo.SetCurrentGroupName(Label);
                Undo.RegisterCompleteObjectUndo(changes, Label);
                foreach (var r in changes)
                {
                    r.sharedMaterial = river;
                    if (PrefabUtility.IsPartOfPrefabInstance(r))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                    EditorUtility.SetDirty(r);
                }
                Check(surfaces.All(r => r.sharedMaterial == river), "water assignment failed");
                EditorSceneManager.MarkSceneDirty(scene);
                if (save) Check(EditorSceneManager.SaveScene(scene), "could not save L20_Z");
                Undo.CollapseUndoOperations(group);
                return result + " Changed " + changes.Length + (save ? " and saved." : " pending save.");
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }
    }
}
