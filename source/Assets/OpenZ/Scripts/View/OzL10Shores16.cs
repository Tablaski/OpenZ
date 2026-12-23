// OpenZ (GPL-3.0)
// View only: no rule reads this file.
// SHORE CURE, 29 Nov 2026 (the tenth report; proof exe 2 was worse). What the editor showed, switch by switch:
//   - the white stair blocks along every shore: the water shader's "object foam" (white paint on everything shallower than 16 cm that
//     level 2's bed map, which level 10's water still read, does not call the bed), drawn in the 0.25-1 m cells of the shallow stepped
//     meshes (the map ground's sunk border, the river bed's top strip). No mesh stood out of the water as a white block;
//   - the second line parallel to the shore: the water was see-through by REAL depth, so the map ground's sunk part read light and the
//     bed beyond its stepped hole border dark (the first cure sank the ground to -1.55 m: the band only moved);
//   - the white inside of the lakes in proof exe 2 (not in the editor): the first cure handed level 10's own bed map to the water through a
//     property block and kept no reference to the picture; in the built exe the block then read as empty (all 0 = "land everywhere, bed at
//     -1.6 m"), so the water painted its shore foam line over all deep water. No property block and no bed map any more.
// The cure: ONE smooth line from ONE baked picture (Resources/OpenZ/Maps/L10_shore_s16.png), read per pixel by both shaders:
//   OzL10Snow.shader does not draw the map ground beyond the line (unless it lies under ford ice) and tints a narrow wet rim on its land
//   side; OpenZ/WaterV4 (OzL10Shore.hlsl) makes the map's open water opaque from the line outward and takes its colour depth from the same
//   picture, with a narrow pale rim. The river bed is laid 4 cm lower while the water is opaque: its top strip (4,900 points, max y
//   -0.188 m) stands 1.2 cm above the water sheet beyond the line, where the cut ground no longer covers it (no collider; nothing reads it).
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    /// <summary>
    /// Level 10's shores: one clean line. Switches (all read by <see cref="Apply"/>; after a change call
    /// <c>OzL10Shores16.Apply(SceneManager.GetActiveScene())</c> or start the level again):
    /// <list type="bullet">
    /// <item><see cref="On"/>: the snow side. Global <c>_OzL10Shore16</c> = 1 and the baked line <c>_OzL10ShoreS16</c>: the bank follows the
    /// picture; with <see cref="Cut"/> the map ground beyond the line is not drawn and gets its wet rim. Off = the shore as before the kit.</item>
    /// <item><see cref="WaterBed"/> (the name the proof looks use; it no longer hands over a bed map): the water side. Global
    /// <c>_OzL10ShoreWater</c>: level 10's open water is opaque from the line outward and coloured by the picture; the river bed 4 cm
    /// lower. Off = the water as before the kit (see-through by depth, level 2's bed map).</item>
    /// </list>
    /// </summary>
    public static class OzL10Shores16
    {
        public static bool On = true, WaterBed = true;
        /// <summary>The per-pixel cut of the map ground at the line (needs <see cref="On"/>). Off = the bank only follows the picture.</summary>
        public static bool Cut = true;
        /// <summary>Water: the pale rim's width (m) and strength (0..1), and the distance over which the colour runs from shallow to deep (m; the picture reaches 4 m).</summary>
        public static float RimWidth = 0.45f, RimStrength = 0.55f, ShallowReach = 3.2f;
        /// <summary>Water: the rim's albedo (sRGB bytes, as a material shows them).</summary>
        public static Color32 RimColour = new Color32(150, 200, 212, 255);
        /// <summary>Snow: the wet rim on the land side of the line: tint (multiplies the snow) and width (m).</summary>
        public static Color SnowRimTint = new Color(0.80f, 0.90f, 0.95f, 1f); public static float SnowRimWidth = 0.35f;
        /// <summary>The river bed mesh lies this much lower while the water is opaque (its top strip stands 1.2 cm above the water sheet, beyond the line).</summary>
        public static float BedDrop = 0.04f;
        public const string ShoreRes = "OpenZ/Maps/L10_shore_s16", BedName = "TER_RiverBed";
        /// <summary>Proof: the last line written to the log; whether the river bed was found and lowered.</summary>
        public static string Status = "not run"; public static bool BedLowered;
        static readonly int ShoreTexId = Shader.PropertyToID("_OzL10ShoreS16"), ShoreOnId = Shader.PropertyToID("_OzL10Shore16"),
            CutId = Shader.PropertyToID("_OzL10ShoreCut"), SnowRimId = Shader.PropertyToID("_OzL10ShoreRim"),
            WaterId = Shader.PropertyToID("_OzL10ShoreWater"), WaterRimId = Shader.PropertyToID("_OzL10ShoreRimCol");
        static Texture2D shore; static bool hooked;                 // the picture is kept here: a global texture alone does not keep an asset loaded
        static Transform bed; static float bedY;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => { if (s.name == OzWinter.Scene) Apply(s); else if (m == LoadSceneMode.Single) Off(); }; }
            var a = SceneManager.GetActiveScene(); if (a.name == OzWinter.Scene) Apply(a); else Off();
        }

        /// <summary>Every global of the kit to 0: any other scene draws exactly as without the kit.</summary>
        static void Off()
        {
            Shader.SetGlobalFloat(ShoreOnId, 0f); Shader.SetGlobalFloat(CutId, 0f);
            Shader.SetGlobalVector(SnowRimId, Vector4.zero); Shader.SetGlobalVector(WaterId, Vector4.zero); Shader.SetGlobalVector(WaterRimId, Vector4.zero);
            bed = null; BedLowered = false;
        }

        /// <summary>Sets the cure for the level 10 scene (again after a switch or number change).</summary>
        public static void Apply(Scene s)
        {
            if (!shore) shore = Resources.Load<Texture2D>(ShoreRes);
            bool snow = On && shore, water = WaterBed && shore;
            if (shore) Shader.SetGlobalTexture(ShoreTexId, shore);
            Shader.SetGlobalFloat(ShoreOnId, snow ? 1f : 0f);
            Shader.SetGlobalFloat(CutId, snow && Cut ? 1f : 0f);
            Shader.SetGlobalVector(SnowRimId, new Vector4(SnowRimTint.r, SnowRimTint.g, SnowRimTint.b, Mathf.Max(0f, SnowRimWidth)));
            Color rc = ((Color)RimColour).linear;
            Shader.SetGlobalVector(WaterId, new Vector4(water ? 1f : 0f, Mathf.Max(0.01f, RimWidth), Mathf.Clamp(ShallowReach, 0.1f, 4f), Mathf.Clamp01(RimStrength)));
            Shader.SetGlobalVector(WaterRimId, new Vector4(rc.r, rc.g, rc.b, 1f));
            // the river bed: 4 cm lower while the water is opaque (found once per scene load; put back when the water side is off)
            if (!bed && s.IsValid() && s.isLoaded)
                foreach (var go in s.GetRootGameObjects())
                {
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == BedName) { bed = t; bedY = t.position.y; break; }
                    if (bed) break;
                }
            if (bed) { var p = bed.position; p.y = bedY - (water ? Mathf.Max(0f, BedDrop) : 0f); bed.position = p; }
            BedLowered = bed && water && BedDrop > 0f;
            Status = $"[OpenZ] L10 shores16 (kit l10_shores16): shore line {(snow ? (Cut ? "on, ground cut at the line" : "on, no cut") : On ? "MISSING Resources/" + ShoreRes : "off")}, open water by the shore picture {(water ? "on" : WaterBed ? "MISSING Resources/" + ShoreRes : "off")}, river bed {(bed ? (BedLowered ? "lowered " + BedDrop.ToString("0.00") + " m" : "as built") : "NOT FOUND")}";
            Debug.Log(Status);
        }

        /// <summary>The drawn line's signed distance (m, + land) at a place from the baked picture (CPU copy, readable import); NaN when off or
        /// unknown. Penguins (kit l10_polish_life) read the same picture by its Resources path, so neither kit needs the other.</summary>
        public static float LandAt(float x, float z)
        {
            if (!shore || !On || !shore.isReadable) return float.NaN;
            float u = (x + 24f) / 228f, v = (z + 244f) / 268f;
            if (u < 0f || v < 0f || u > 1f || v > 1f) return float.NaN;
            return (shore.GetPixelBilinear(u, v).r - 0.5f) * 8f;
        }
    }
}
