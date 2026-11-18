// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall", kit l10_u4 (Unity step U4): menu OpenZ/L10 The Wall/7 copies the weather pictures of
// the effects kit (snowfall, spindrift, northern lights; import as EFFECTS_SPEC section 0) and the kit's wind sounds into the project and
// makes the four weather materials in Resources (View/OzL10Weather.cs loads them when level 10 starts). Safe to run twice (copies only
// what differs). No scene change: the weather is made in Play by ZGame on level 10.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        const string L10WxRes = Root + "/Resources/OpenZ/FX/Winter/Weather", L10WxAudio = Root + "/Resources/OpenZ/Audio/Ambience";
        static string L10U4Kit => Path.Combine(OpenZPaths.RepoRoot, "work", "staging", "v1_6", "kits", "l10_u4");
        static string L10FxKit => Path.Combine(L10Kit, "effects", "effects_kit");

        static string L10U4Copy(string src, string dst)
        {
            if (!File.Exists(src)) return "MISSING " + src;
            bool changed = !File.Exists(dst) || !File.ReadAllBytes(src).SequenceEqual(File.ReadAllBytes(dst));
            if (changed) { File.Copy(src, dst, true); AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate); }
            return changed ? "copied" : "same";
        }

        static Texture2D L10U4Tex(string sub, string name, bool srgb, bool alphaIsTransparency, TextureWrapMode wrapU, TextureWrapMode wrapV, bool mips, bool compressed)
        {
            string dst = $"{L10WxRes}/{name}.png";
            L10U4Copy(Path.Combine(L10FxKit, sub, name + ".png"), dst);
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst); if (ti == null) return null;
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = srgb; ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = alphaIsTransparency; ti.wrapModeU = wrapU; ti.wrapModeV = wrapV; ti.mipmapEnabled = mips;
            ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 2; ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = compressed ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 2048;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        static Material L10U4Mat(string name, string shader)
        {
            string p = $"{L10WxRes}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            var sh = Shader.Find(shader);
            if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } else if (m.shader != sh) m.shader = sh;
            return m;
        }

        [MenuItem("OpenZ/L10 The Wall/7 U4: weather (snowfall, storm, spindrift, sky, northern lights, wind)")]
        public static string L10ImportU4()
        {
            Directory.CreateDirectory(L10WxRes);
            var rep = (TextureWrapMode)TextureWrapMode.Repeat; var clamp = TextureWrapMode.Clamp;
            var flake = L10U4Tex("snowfall", "T_SnowFlake_Atlas", true, true, clamp, clamp, true, true);
            var nearT = L10U4Tex("snowfall", "T_SnowFlake_NearBlur", true, true, clamp, clamp, true, true);
            var streak = L10U4Tex("snowfall", "T_SnowFlake_Streak", true, true, clamp, clamp, true, true);
            var sheet = L10U4Tex("snowfall", "T_Spindrift_Sheet", false, false, rep, rep, true, true);
            var flow = L10U4Tex("snowfall", "T_Spindrift_Flow", false, false, rep, rep, true, true);
            var curt = L10U4Tex("sky", "T_Aurora_Curtains", false, false, rep, clamp, true, true);
            var ramp = L10U4Tex("sky", "T_Aurora_Ramp", true, false, clamp, clamp, false, false);

            var far = L10U4Mat("M_L10SnowFar", "OpenZ/L10Snowfall");
            far.SetTexture("_MainTex", flake); far.SetTexture("_StreakTex", streak);
            far.SetVector("_Grid", new Vector4(4, 2, 4, 1)); far.SetVector("_Box", new Vector4(120, 40, 120, 0));
            // kit l10_u4 round 3: 3-7 px wide white streaks at 22-40 % (a 1/4 s exposure), never 24 px discs (28 Nov Play: 0.12-0.22 m dots did not show at 70 m)
            far.SetVector("_Size", new Vector4(0.3f, 0.5f, 3f, 7f)); far.SetVector("_Alpha", new Vector4(0.22f, 0.4f, 1f, 1f));
            far.SetVector("_Streak", new Vector4(6f, 3f, 0f, 0f));
            far.SetVector("_Speed", new Vector4(0.8f, 1.2f, 0.3f, 0.45f)); EditorUtility.SetDirty(far);
            var near = L10U4Mat("M_L10SnowNear", "OpenZ/L10Snowfall");
            // kit l10_u4 round 3: thin white streaks along the wind, 2-4 px wide, up to 12 widths long, 15-25 % (round 2: 40-130 px soft discs)
            near.SetTexture("_MainTex", flake); near.SetTexture("_StreakTex", streak);
            near.SetVector("_Grid", new Vector4(4, 2, 4, 1)); near.SetVector("_Box", new Vector4(9, 9, 9, 1));
            near.SetVector("_Size", new Vector4(0.006f, 0.012f, 2f, 4f)); near.SetVector("_Alpha", new Vector4(0.15f, 0.25f, 1f, 1f));
            near.SetVector("_Streak", new Vector4(12f, 0f, 0f, 0f));
            near.SetVector("_Speed", new Vector4(0.5f, 0.8f, 0.15f, 0.3f)); EditorUtility.SetDirty(near);
            var dr = L10U4Mat("M_L10Spindrift", "OpenZ/L10Spindrift");
            dr.SetTexture("_Sheet", sheet); dr.SetTexture("_Flow", flow); dr.SetVector("_Box", new Vector4(120, 120, 0, 0)); EditorUtility.SetDirty(dr);
            var sky = L10U4Mat("M_L10Sky", "OpenZ/L10Sky"); EditorUtility.SetDirty(sky);

            string snd = "";
            foreach (var f in new[] { "sd_l10_wind_low_loop", "sd_l10_wind_whistle_loop", "sd_l10_wind_gust_a", "sd_l10_wind_gust_b", "sd_l10_wind_gust_c" })
                snd += f + " " + L10U4Copy(Path.Combine(L10U4Kit, "sounds", f + ".wav"), $"{L10WxAudio}/{f}.wav") + "; ";
            AssetDatabase.SaveAssets();
            string r = $"[OpenZ] L10 U4: 7 pictures, 4 materials in {L10WxRes}; sounds: {snd}";
            Debug.Log(r);
            return r;
        }
    }
}
