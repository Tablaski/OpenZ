

// OpenZ (GPL-3.0)
// the level 10 snow ground, both sent to Shaders/OzL10Snow.shader as globals (unset = 0 = the shader exactly as before; every other level
// never sets them):
//    Measured on the kit's mesh data (kit tools\make_landcut.py, batch_1_6\proof5_runs\tools\ground_border.py): the map ground has holes
//    on land under the rim's rock tiles, cut along its 0.25-1 m cells: 642 m of that stepped border are in sight, drawn 2-6 cm over the
//    outer ground beside them (0.1-0.5 m in band-off pockets). The round 4 band lays the ground to its soft height whatever the mesh
//    says, so only a per-pixel line can cure it: Resources/OpenZ/Maps/L10_landcut (R = 0.5 + d / 8 m): the map ground dips Dip metres
//    towards the line over Reach metres (it passes under the outer ground) and is not drawn beyond it.
//    ToShore false = the cut keeps 0.8 m off the drawn shore line (125 m of stepped border left, all at the water); true = the second
//    picture L10_landcut_shore, up to 0.15 m from the shore line (35 m left): to be judged by eye at the rock feet standing at the water.
//    share taken off the snow's albedo at full day; it fades out with the night grade (gone from dusk on) and with the storm, so night,
//    dusk and storm snow are unchanged. Bloom, exposure and every light are untouched (the shuttle ring, flames, blasts keep theirs).
// View only: no rule, no collider, no unit height, no saved setting.
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    public sealed class OzL10LandCut : MonoBehaviour
    {
        /// <summary>The land cut. LIVE (read every frame). NIGHT 2 Dec: OFF (editor look d1: stairs at his 67,2 N place and the east
        /// staircase 79,10 unchanged, only west 10,42 softer, and a new small dark speck under the 67,2 crag tip; not taken).</summary>
        public static bool On = false;
        /// <summary>False = the careful picture (0.8 m off the shore line); true = the picture that runs up to the shore line. LIVE.</summary>
        public static bool ToShore = false;
        /// <summary>The dip of the map ground at the cut line (m) and how far inside the line it starts (m). LIVE.</summary>
        public static float Dip = 0.15f, Reach = 1.5f;
        /// <summary>The day snow tone. LIVE.</summary>
        public static bool SnowDayOn = true;
        /// <summary>The share taken off the snow's albedo at full day in clear weather (0.06 = 6 %). LIVE.</summary>
        public static float SnowDayDim = 0.04f;                                                     // NIGHT 2 Dec: look d2 showed the shore wash does not come from the snow albedo (0.06 moved snow ~1 of 255, wash not lower)
        /// <summary>
        /// (kit _work_stairs_2dec\tools\stairs_model.py: every snow surface's drawn height + the normal SSAO is given): two causes, both
        /// tile-stepped. (a) SSAO (renderer source DepthNormals, radius 0.3 m) got the RAW mesh normal of the map ground / outer ground /
        /// floor patch, while the colour pass draws them flattened by the round 4 band: the raw facets (the outer ground's 0.5 m shelf, the
        /// map's terrace ledges) printed as shade lines that no height cure and no shadow switch could move. (b) The band lays the outer ground
        /// and the floor patch 4 cm under the map ground, so the map ground's tile-cut hole border stood as a 4 cm ledge.
        /// On: DepthNormals gets the drawn normal (shader global _OzL10StairsFix 1); the map ground dips RimDip at its land-hole border and is
        /// back within RimReach (picture L10_landcut_rim R, the line 0.1 m inside the holes: no drawn pixel is cut); the band weight is raised
        /// round and inside those holes (picture G, global _OzL10RimBandTex) so band-off pockets lie at the soft height too; the floor patch
        /// goes 2 cm deeper than the outer ground (no z-fight of the two). Takes the land-cut picture slot (On / ToShore unused while this is
        /// on). false = exactly as before. LIVE.</summary>
        public static bool StairsFixOn = true;
        public static float RimDip = 0.05f, RimReach = 0.75f;
        /// <summary>STAIRS round 3 (2 Dec): the thin stepped lines in the snow at the rim are the map ground's tile-cut BORDER EDGE lying as
        /// a 0-3 cm lip over the outer ground / floor patch (same tone; the hard crease draws the line). With StairsFixOn: the map ground is
        /// not drawn beyond a SMOOTH line 0.5-1.5 m inside its stepped border wherever outer ground or floor patch lies under it (picture
        /// L10_landcut_rim2, kit _work_stairs_2dec\tools\make_bordercut.py; 0.8 m off the drawn shore line, never where nothing lies within
        /// 0.3 m under) and dips BorderDip towards it over BorderReach, so the two surfaces cross at a shallow angle. false = round 1's rim
        /// line exactly. LIVE.</summary>
        public static bool BorderCutOn = true;
        public static float BorderDip = 0.07f, BorderReach = 1.5f;
        /// <summary>STAIRS round 4 (2 Dec): with BorderCutOn, picture L10_landcut_rim3 (make_round4.py): the border cut also where the ground
        /// under the map ground lies 6-40 cm lower, because the outer ground / floor patch are raised there (picture B, x 0.5 m, easing over
        /// 3 m); and inside the map the outer ground / floor patch follow the map ground's bank over the last 0.4 m before the baked shore
        /// line and are not drawn beyond it (shader global _OzL10Round4): the water shelves' right-angled outlines become the shore's own
        /// smooth line. false = round 3 exactly. LIVE.</summary>
        public static bool Round4On = true;
        /// <summary>STAIRS round 4 fix-up: the shore part of Round4On (outer ground / floor patch on the bank profile and not drawn beyond the
        /// baked shore line). FALSE: in the editor it opened new water inlets with stepped edges (E79,10 low, right of 67,2 N), because the
        /// baked line says water under land the outer ground draws there. LIVE.</summary>
        public static bool Round4ShoreOn = false;
        /// <summary>What the shader got this frame (for the look hook's `get`).</summary>
        public static float DimNow { get; private set; }
        /// <summary>
        /// below the snow edge is the shore water's SHALLOW colour stop (OzL10Shores16.ShallowReach 3.2 m: shallow -> deep), not the snow,
        /// the bloom or the mist (editor A/B at noon: shallow stop off halves the wash; bloom off -3, mist off and rim off about 0).
        /// By day in clear weather the stop runs over ShoreDayReach metres instead (1.6 m: the wash 38 -> 28 of 255 at his kind of
        /// shore, the water 3 m out unchanged); it fades back to ShallowReach with the night grade and the storm, so night, dusk and storm
        /// are as before. false = OzL10Shores16's value every frame (as before). LIVE.</summary>
        public static bool ShoreWashOn = true;
        public static float ShoreDayReach = 1.6f;
        /// <summary>The shallow reach the water shader got this frame (m).</summary>
        public static float ShoreReachNow { get; private set; }

        const string Res = "OpenZ/Maps/L10_landcut", ResShore = "OpenZ/Maps/L10_landcut_shore", ResRim = "OpenZ/Maps/L10_landcut_rim", ResRim2 = "OpenZ/Maps/L10_landcut_rim2", ResRim3 = "OpenZ/Maps/L10_landcut_rim3";
        static readonly int TexId = Shader.PropertyToID("_OzL10LandCutTex"), VecId = Shader.PropertyToID("_OzL10LandCut"), DimId = Shader.PropertyToID("_OzL10SnowDayDim"),
            ShoreId = Shader.PropertyToID("_OzL10ShoreWater"), RimTexId = Shader.PropertyToID("_OzL10RimBandTex"), FixId = Shader.PropertyToID("_OzL10StairsFix"), R4Id = Shader.PropertyToID("_OzL10Round4"), R4ShoreId = Shader.PropertyToID("_OzL10Round4Shore");
        static OzL10LandCut I; static bool hooked;
        Texture2D tex, texShore, texRim, texRim2, texRim3; int lastPick = -1; bool bound;
        /// <summary>What the shader got this frame: 1 = the stairs cure is live.</summary>
        public static float StairsFixNow { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => { if (s.name == OzWinter.Scene) Ensure(); else if (m == LoadSceneMode.Single) Off(); }; }
            if (SceneManager.GetActiveScene().name == OzWinter.Scene) Ensure(); else Off();
        }

        static void Ensure()
        {
            if (I) return;
            var go = new GameObject("OZ_L10LandCut"); I = go.AddComponent<OzL10LandCut>();
        }

        static void Off()
        {
            Shader.SetGlobalVector(VecId, Vector4.zero); Shader.SetGlobalFloat(DimId, 0f); DimNow = 0f; Shader.SetGlobalFloat(FixId, 0f); StairsFixNow = 0f; Shader.SetGlobalFloat(R4Id, 0f);
            if (I) { Destroy(I.gameObject); I = null; }
        }

        void Update()
        {
            if (SceneManager.GetActiveScene().name != OzWinter.Scene) { Off(); return; }
            // 1 the land cut slot: the stairs cure's rim line (STAIRS lane 2 Dec) or the old land cut
            if (StairsFixOn || On)
            {
                int pick = StairsFixOn ? (BorderCutOn ? (Round4On ? 4 : 3) : 2) : ToShore ? 1 : 0;
                if (!bound || lastPick != pick)
                {
                    var t = pick == 4 ? (texRim3 ? texRim3 : texRim3 = Resources.Load<Texture2D>(ResRim3))
                          : pick == 3 ? (texRim2 ? texRim2 : texRim2 = Resources.Load<Texture2D>(ResRim2))
                          : pick == 2 ? (texRim ? texRim : texRim = Resources.Load<Texture2D>(ResRim))
                          : pick == 1 ? (texShore ? texShore : texShore = Resources.Load<Texture2D>(ResShore)) : (tex ? tex : tex = Resources.Load<Texture2D>(Res));
                    if (t) { Shader.SetGlobalTexture(TexId, t); if (pick >= 2) Shader.SetGlobalTexture(RimTexId, t); bound = true; lastPick = pick; }
                    else bound = false;
                }
                bool rim = bound && pick >= 2;
                Shader.SetGlobalVector(VecId, bound ? (pick >= 3 ? new Vector4(1f, Mathf.Clamp(BorderDip, 0f, 0.2f), Mathf.Max(0.05f, BorderReach), 0f)
                                                    : rim ? new Vector4(1f, Mathf.Clamp(RimDip, 0f, 0.2f), Mathf.Max(0.05f, RimReach), 0f)
                                                           : new Vector4(1f, Mathf.Max(0f, Dip), Mathf.Max(0.05f, Reach), 0f)) : Vector4.zero);
                StairsFixNow = rim ? 1f : 0f;
            }
            else { Shader.SetGlobalVector(VecId, Vector4.zero); StairsFixNow = 0f; }
            Shader.SetGlobalFloat(FixId, StairsFixNow);
            Shader.SetGlobalFloat(R4Id, StairsFixNow > 0.5f && lastPick == 4 ? 1f : 0f);   // STAIRS round 4
            Shader.SetGlobalFloat(R4ShoreId, StairsFixNow > 0.5f && lastPick == 4 && Round4ShoreOn ? 1f : 0f);
            // 2 the day snow tone: full by day, gone from dusk on (the night grade's weight) and in a storm
            float day = Mathf.Clamp01(1f - NightGrade.NightK * 3f);
            float clear = Mathf.Clamp01(1f - OzL10Weather.WCalm * 1.5f);
            DimNow = SnowDayOn ? Mathf.Clamp(SnowDayDim, 0f, 0.5f) * day * clear : 0f;
            Shader.SetGlobalFloat(DimId, DimNow);
            // 3 the shore wash (NIGHT 2 Dec round 2): only while OzL10Shores16 has the shore water on (x = 1); x, y, w stay its own
            Vector4 sw = Shader.GetGlobalVector(ShoreId);
            if (sw.x > 0.5f)
            {
                float baseReach = Mathf.Clamp(OzL10Shores16.ShallowReach, 0.1f, 4f);
                ShoreReachNow = ShoreWashOn ? Mathf.Lerp(baseReach, Mathf.Clamp(Mathf.Min(baseReach, ShoreDayReach), 0.1f, 4f), day * clear) : baseReach;
                Shader.SetGlobalVector(ShoreId, new Vector4(sw.x, sw.y, ShoreReachNow, sw.w));
            }
        }

        void OnDestroy()
        {
            Shader.SetGlobalVector(VecId, Vector4.zero); Shader.SetGlobalFloat(DimId, 0f); DimNow = 0f; Shader.SetGlobalFloat(FixId, 0f); StairsFixNow = 0f; Shader.SetGlobalFloat(R4Id, 0f);
            if (I == this) I = null;
        }
    }
}
