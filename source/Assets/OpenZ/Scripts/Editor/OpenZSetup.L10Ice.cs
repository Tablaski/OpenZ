// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall", kit l10_ice (Unity step U6): menu OpenZ/L10 The Wall/8 copies the effects kit's
// crack stamps (T_IceCrack_Set{A,B,C}_Stage3, data: not sRGB) and the three modelled break slab sets (L10_IceSlab_Set{A,B,C}.fbx) into
// Resources/OpenZ/FX/Winter/Ice, and the kit's ice sounds into Resources/OpenZ/Audio/Sfx (imported as their siblings). View/OzL10IceView.cs
// loads them when level 10 starts. Safe to run twice (copies only what differs). No scene change.
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        const string L10IceRes = Root + "/Resources/OpenZ/FX/Winter/Ice", L10IceSfx = Root + "/Resources/OpenZ/Audio/Sfx";
        static string L10IceKit => Path.Combine(OpenZPaths.RepoRoot, "work", "staging", "v1_6", "kits", "l10_ice");

        public static readonly string[] L10IceSounds =
        {
            "sd_l10_ice_creak_a", "sd_l10_ice_creak_b", "sd_l10_ice_creak_c", "sd_l10_ice_crack_a", "sd_l10_ice_crack_b", "sd_l10_ice_groan_loop",
            "sd_l10_ice_bang_a", "sd_l10_ice_bang_b", "sd_l10_ice_sink_a", "sd_l10_ice_sink_b", "sd_l10_ice_bubbles_a", "sd_l10_ice_clink_a",
            "sd_l10_ice_clink_b", "sd_l10_ice_clink_c", "sd_l10_ice_ping_a", "sd_l10_ice_ping_b", "sd_l10_ice_ping_c", "sd_l10_ice_lamp_click",
        };

        [MenuItem("OpenZ/L10 The Wall/8 U6: ice crossings (crack stamps, break slabs, sounds)")]
        public static string L10ImportIce()
        {
            Directory.CreateDirectory(L10IceRes); Directory.CreateDirectory(L10IceRes + "/Slabs");
            string rep = "";
            foreach (var s in new[] { "A", "B", "C" })
            {
                string dst = $"{L10IceRes}/T_IceCrack_Set{s}_Stage3.png";
                rep += s + " " + L10U4Copy(Path.Combine(L10FxKit, "ice", $"T_IceCrack_Set{s}_Stage3.png"), dst) + " ";
                var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
                if (ti != null)
                {
                    ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false;
                    ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 4;
                    ti.textureCompression = TextureImporterCompression.Uncompressed; ti.maxTextureSize = 1024; ti.SaveAndReimport();
                }
                string fbx = $"{L10IceRes}/Slabs/L10_IceSlab_Set{s}.fbx";
                rep += L10U4Copy(Path.Combine(L10FxKit, "ice_slabs", $"L10_IceSlab_Set{s}.fbx"), fbx) + "; ";
                var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                if (mi != null) { mi.importAnimation = false; mi.importCameras = false; mi.importLights = false; mi.isReadable = false; mi.addCollider = false; mi.SaveAndReimport(); }
            }
            var sib = (AudioImporter)AssetImporter.GetAtPath($"{L10IceSfx}/sd_splash_enter_a.wav");
            int snd = 0;
            foreach (var f in L10IceSounds)
            {
                string dst = $"{L10IceSfx}/{f}.wav";
                if (L10U4Copy(Path.Combine(L10IceKit, "sounds", f + ".wav"), dst) == "copied") snd++;
                var ai = (AudioImporter)AssetImporter.GetAtPath(dst);
                if (ai != null && sib != null) { ai.forceToMono = sib.forceToMono; ai.loadInBackground = sib.loadInBackground; ai.defaultSampleSettings = sib.defaultSampleSettings; ai.SaveAndReimport(); }
            }
            AssetDatabase.SaveAssets();
            string r = $"[OpenZ] L10 U6 ice: stamps + slabs {rep}; sounds copied {snd} of {L10IceSounds.Length}";
            Debug.Log(r);
            return r;
        }
    }
}
