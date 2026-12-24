using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// OPTIONS > GAME > TERRITORY BORDERS: OFF (default), OPENZ DOTS or VK DOTS, saved in
    /// oz_vk_territory_border_mode, live in both menus. VIEW ONLY: no Sim file reads it, the rules never see it.
    ///  * OFF (default, 0): nothing is built or drawn.
    ///  * OPENZ DOTS (1): the OpenZ 1.6 zone dots. Z puts one small marker on every passable border tile of every zone (zmap.cpp
    ///    SetupAllZoneInfo / DoZoneEffects), so two neighbouring zones show two dotted rows side by side, each inside its own zone, in its
    ///    owner's colour (grey: nobody's). Round dots sit DotInset metres inside each zone edge, spaced DotStep metres apart.
    ///  * VK DOTS (3): the fork's pre-rebase x2 dots, with a single outlined row along each shared edge.
    /// The OpenZ 1.6 modes use one mesh draped over every tile that touches a zone edge, sampled every 0.5 m from
    /// the same ground height the capture wash uses (min(GroundY, TerrainY + 0.3), so never on a bridge deck or a cliff overhang). Vertices
    /// fade to nothing over impassable tiles (cliffs, rock walls), deep water and anything above the play floor (FloorMax) or on a steep
    /// step (StepMax); on shallow water the mesh lies on the water surface, a little fainter (WaterK). Rocks, buildings and bridges hide it
    /// by the depth test (it writes no depth and never draws through them). The shader (Shaders/OzTerritoryBorders.shader) finds the
    /// borders itself from a tiny zone-index texture (one texel per tile) and per-zone colour and owner weights, and is lit like
    /// the ground (sun or moon, sky light, lamps, shadows, cloud shadows, fog), so it never glows at night.
    /// Cost: the selected renderer builds its meshes once on demand, spread over frames (BuildMsPerFrame). In the OpenZ 1.6 modes a capture
    /// changes the colours and owner weights during a FadeTime fade.
    /// Test (never in the release exe): -ozborders off|dotted|vkdots|stroke (session only, nothing saved),
    /// -ozbordersold (the kit off: no row, nothing drawn). Checks: TestMode, TestOwners, Report().
    /// </summary>
    public sealed partial class OzTerritoryBorders : MonoBehaviour
    {
        // ------------------------------------------------------------------ the OPTIONS row
        public const string Label = "TERRITORY BORDERS", Pref = "oz_vk_territory_border_mode";
        internal const string LegacyPref = "oz_territory_borders";
        public const string Tip = "TERRITORY BORDERS|OFF hides borders. OPENZ DOTS marks the inside of each zone. VK DOTS outlines the edges. STROKE draws a soft band in the owner's colour.|";
        public const string SizeLabel = "BORDER SIZE", SizePref = "oz_vk_border_size";
        public const string SizeTip = "BORDER SIZE|Scale OPENZ DOTS or VK DOTS. OFF and STROKE keep your choice for next time.|";
        public const string NoneName = "OFF", DottedName = "OPENZ DOTS", VkDotsName = "VK DOTS", StrokeName = "STROKE";
        // Keep 2 reserved for legacy VK dots. The shader treats values above 1.5 as stroke.
        public const int None = 0, Dotted = 1, VkDots = 3, Stroke = 4;
        public static bool UsesDots => Mode is Dotted or VkDots;
        static int sizeIndex = -1;
        public static int SizeIndex
        {
            get
            {
                if (sizeIndex < 0) sizeIndex = Mathf.Clamp(PlayerPrefs.GetInt(SizePref, 0), 0, 4);
                return sizeIndex;
            }
            set
            {
                if (!UsesDots) return;
                sizeIndex = Mathf.Clamp(value, 0, 4);
                PlayerPrefs.SetInt(SizePref, sizeIndex);
                PlayerPrefs.Save();
                Retune();
            }
        }
        public static float DotScale => 1f + SizeIndex * .25f;

        /// <summary>Kit switch: false = no row, no host, nothing drawn (the 1.5 game exactly).</summary>
        public static bool Row = true;
        /// <summary>The row is built (Row, and not the test argument -ozbordersold).</summary>
        public static bool RowShown => Row && !ArgOld;

        static int cached = -1;
        /// <summary>The saved choice: 0 OFF (default), 1 OPENZ DOTS, 2 retired, 3 VK DOTS, 4 STROKE.</summary>
        public static int Saved
        {
            get
            {
                if (cached < 0)
                {
                    if (PlayerPrefs.HasKey(Pref)) cached = Normalize(PlayerPrefs.GetInt(Pref));
                    else
                    {
                        int legacy = PlayerPrefs.GetInt(LegacyPref, 0);
                        cached = legacy is 1 or 2 or 4 ? VkDots : None;
                        if (PlayerPrefs.HasKey(LegacyPref))
                        {
                            PlayerPrefs.SetInt(Pref, cached);
                            PlayerPrefs.Save();
                        }
                    }
                }
                return cached;
            }
            set
            {
                cached = Normalize(value); PlayerPrefs.SetInt(Pref, cached); PlayerPrefs.Save();
                Debug.Log($"[OpenZ Options] territory borders: {NameOf(cached)} ({Pref} {cached}, saved, live)");
            }
        }
        static int Normalize(int mode) => mode == 2 ? VkDots : mode is Dotted or VkDots or Stroke ? mode : None;
        /// <summary>Session-only override for checks and the test argument (-1 = none; never saved).</summary>
        public static int TestMode = -1;
        /// <summary>The mode in force now.</summary>
        public static int Mode => !RowShown ? None : TestMode >= 0 ? Normalize(TestMode) : ArgMode >= 0 ? ArgMode : Saved;
        public static string NameOf(int mode) => mode switch
        {
            Dotted => DottedName,
            VkDots => VkDotsName,
            Stroke => StrokeName,
            _ => NoneName,
        };
        /// <summary>The checks' hook: forget the cached value.</summary>
        public static void Reload() => cached = sizeIndex = -1;

        // ------------------------------------------------------------------ look (all view-only tunables; Retune() after a change in Play)
        public static float DotStep = 1.0f, DotInset = 0.5f, DotWidth = 0.28f, DotLength = 0.28f, DotAlpha = 0.85f, DotNeutralK = 0.7f;   // proof rounds 1-2: round dots (were 0.2 x 0.36 = dashes), neutral 0.6 -> 0.7
        public static float BandAlpha = 0.42f, BandWidth = 1.9f, BandPower = 0.6f, BandNeutralK = 0.45f;   // proof rounds 1-2: was 0.38 / 1.6 / 1.4 / 0.5 (barely seen by day)
        /// <summary>The ink for ground nobody holds: a light cool grey (the units' warm grey 122,116,106 vanished on sand). null = TeamColors.Neutral.</summary>
        public static Color? NeutralInk = new Color32(168, 168, 164, 255);   // round 2: 196 read as white paint on asphalt / volcanic rock
        /// <summary>The lit ink's colour at full night (x NightGrade): 0.5 = half as bright, so a light grey dot never shines like a lamp on dark
        /// ground under the moon (round 2; 1 = lit exactly like the ground's own albedo would be).</summary>
        public static float NightInk = 0.5f;
        /// <summary>Round 3 (critic 27 Nov: red and blue could not be seen at night on L07 / L17 / L18 / L16): the red and blue inks at full
        /// night (the grey keeps NightInk 0.5).</summary>
        public static float NightInkTeam = 0.75f;
        /// <summary>Round 3: the night floor. At night an ink is never darker than NightFloor x the brightness of the ground right under it
        /// (read from the picture behind it), and it is only raised up to that, never more, so a line stays readable and never glows.
        /// 0 = off (round 2).</summary>
        public static float NightFloor = 1.4f;
        public static float BandFeather = 0.3f;
        /// <summary>Round 3: dot width per level (busy ground: volcanic L07, the city L17); a level not listed = DotWidth.</summary>
        public static readonly Dictionary<string, float> LevelDotWidth = new Dictionary<string, float> { ["L07"] = 0.34f, ["L17"] = 0.40f, ["L18"] = 0.40f };   // round 4: L18 0.40 (critic); final batch: L17 0.40 too (critic 28 Nov)
        public static bool PerLevelNight = true;
        /// <summary>Round 4: the strength at full night (both looks); a level not listed = its day strength.</summary>
        public static readonly Dictionary<string, float> LevelNightStrength = new Dictionary<string, float> { ["L07"] = 1.6f, ["L17"] = 1.6f, ["L18"] = 1.6f };
        /// <summary>Round 4: the night floor per level (x the ground's brightness behind, capped at that: never glows).</summary>
        public static readonly Dictionary<string, float> LevelNightFloorDots = new Dictionary<string, float> { ["L07"] = 1.9f, ["L17"] = 2.2f, ["L18"] = 1.9f };   // final batch: L17 2.2 (critic 28 Nov: L17 night dots faint), still capped at the ground
        /// <summary>Round 3: the neutral ink per level (snow: a light grey vanished, so a dark neutral grey); a level not listed = NeutralInk.</summary>
        public static readonly Dictionary<string, Color> LevelNeutralInk = new Dictionary<string, Color> { ["L10"] = new Color32(80, 80, 84, 255) };
        /// <summary>Round 3: levels whose red and blue are drawn at full saturation (snow).</summary>
        public static readonly HashSet<string> LevelFullSaturation = new HashSet<string> { "L10" };
        /// <summary>Draw the outer rim of the play area (a zone edge toward land that belongs to no zone).</summary>
        public static bool RimEdges = true;
        public static float WaterK = 0.6f, Lift = 0.07f, FloorMax = 1.5f, StepMax = 0.6f, NightK = 0.8f, Smooth = 0.08f;
        public static float FadeTime = 1.0f, ShowTime = 0.35f, BuildMsPerFrame = 2f;
        /// <summary>Strength per level (ground brightness differs per biome); a level not listed = 1.</summary>
        public static readonly Dictionary<string, float> LevelStrength = new Dictionary<string, float>
        { ["L02"] = 1f, ["L07"] = 1.4f, ["L16"] = 1.1f, ["L17"] = 1.4f, ["L18"] = 1.5f, ["L10"] = 1.5f };   // round 3 (critic): was L07 1.1, L17 1, L18 1, L10 0.9; round 4: L18 1.5 (DOTTED by day)
        /// <summary>Only if the integrator sees the borders mirrored north-south: the zone texture's rows are read the other way.</summary>
        public static bool FlipRows = false;
        static bool retune;
        /// <summary>Push the look values again (after changing a tunable in Play).</summary>
        public static void Retune() => retune = true;

        /// <summary>Check hook (view only, session only): zone index -> the owner DRAWN for it; the sim's owner is never touched.</summary>
        public static readonly Dictionary<int, Team> TestOwners = new Dictionary<int, Team>();

        // ------------------------------------------------------------------ test arguments (never in the release exe)
        static int argMode = -2; static bool argOld, argRead;
        static int ArgMode { get { ReadArgs(); return argMode; } }
        static bool ArgOld { get { ReadArgs(); return argOld; } }
        static void ReadArgs()
        {
            if (argRead) return; argRead = true; argMode = -1;
            if (OzRelease.IsRelease) return;
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i].Equals("-ozbordersold", System.StringComparison.OrdinalIgnoreCase)) argOld = true;
                if (a[i].Equals("-ozborders", System.StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length)
                {
                    var v = a[i + 1].ToLowerInvariant();
                    argMode = v switch
                    {
                        "dotted" => Dotted,
                        "stroke" => Stroke,
                        "vkdots" => VkDots,
                        "off" or "none" => None,
                        _ => -1,
                    };
                }
            }
        }

        // ------------------------------------------------------------------ the view
        public const int MaxZones = 64;
        static readonly int IdZoneTex = Shader.PropertyToID("_OzTbZoneTex"), IdMap = Shader.PropertyToID("_OzTbMap"),
            IdLook = Shader.PropertyToID("_OzTbLook"), IdDot = Shader.PropertyToID("_OzTbDot"), IdDot2 = Shader.PropertyToID("_OzTbDot2"),
            IdBand = Shader.PropertyToID("_OzTbBand"), IdNeutral = Shader.PropertyToID("_OzTbNeutral"), IdCol = Shader.PropertyToID("_OzTbCol"),
            IdNight = Shader.PropertyToID("_OzTbNight");
        static readonly int[] IdOwn = { Shader.PropertyToID("_OzTbOwn"), Shader.PropertyToID("_OzTbOwn2"), Shader.PropertyToID("_OzTbOwn3") };

        static OzTerritoryBorders I;
        ZGame game; ZWorld world; ZMapData map;
        List<ZZone> previewZones;
        List<ZZone> Zones => previewZones ?? world.Zones;
        System.Func<float, float, float> previewHeight;

        // The preview has its own terrain and camera. It never registers as the live match instance.
        internal void ConfigurePreview(ZMapData grid, System.Func<float, float, float> height)
        {
            enabled = false;
            map = grid;
            previewHeight = height;
            previewZones = new List<ZZone>();
            if (grid.zones == null) return;
            foreach (var area in grid.zones)
            {
                var zone = new ZZone { Id = previewZones.Count, X = area.x * 16, Y = area.y * 16,
                    W = area.w * 16, H = area.h * 16 };
                foreach (var site in OzPortfolioMinimap.Sites(grid))
                {
                    if (site.Kind != OzPortfolioMinimap.Marker.Flag && site.Kind != OzPortfolioMinimap.Marker.Fort) continue;
                    if (!zone.Contains((int)(site.X * 16), (int)(site.Y * 16))) continue;
                    var item = site.Item;
                    if (System.Enum.TryParse(item.owner, true, out Team owner)) zone.Owner = owner;
                    break;
                }
                previewZones.Add(zone);
            }
        }

        internal bool PreparePreview(int mode)
        {
            mode = Normalize(mode);
            if (mr) mr.enabled = false;
            if (mode == VkDots)
            {
                UpdateVkDots();
                return vkFailed || vkZonesBuilt >= Zones.Count;
            }
            HideVkDots();
            if (mode == None || failed) return true;
            if (!built) BuildStep();
            if (!built) return failed;
            PushLook(mode, 1f);
            mr.enabled = true;
            return true;
        }
        int W, H, nz;
        int[] zoneOf;
        readonly List<int> borderTiles = new List<int>();
        readonly List<Vector2Int> pts = new List<Vector2Int>();
        readonly Dictionary<int, int> ptIndex = new Dictionary<int, int>();
        float[] hy, ha;
        int stage, filled, buildFrames;
        float buildMs;
        bool built, failed;
        Mesh mesh; MeshRenderer mr; Material mat; Texture2D tex;
        float waterY = float.NegativeInfinity;

        readonly Team[] shown = new Team[MaxZones], painted = new Team[MaxZones];
        readonly bool[] seen = new bool[MaxZones], fading = new bool[MaxZones];
        readonly float[] t0 = new float[MaxZones];
        readonly Vector4[] col = new Vector4[MaxZones], c0 = new Vector4[MaxZones], c1 = new Vector4[MaxZones];
        readonly Vector4[][] own = NewWeights(), w0 = NewWeights(), w1 = NewWeights();
        static Vector4[][] NewWeights() => new[] { new Vector4[MaxZones], new Vector4[MaxZones], new Vector4[MaxZones] };
        bool anyFade, lookDirty = true;
        int shownMode = -1; float showAt;
        int fades, pushes;

        void Start()
        {
            I = this;
            TestOwners.Clear();
            game = ZGame.I;
            if (game == null || game.World == null || game.World.Map == null || !RowShown || OzUeHooks.Active)
            {
                Debug.Log($"[OpenZ Borders] off here ({(game == null || game.World == null ? "no match" : !RowShown ? "switched off" : "unit editor")})");
                enabled = false; return;
            }
            world = game.World; map = world.Map;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.name.StartsWith("WAT_") && r.gameObject.activeInHierarchy) waterY = Mathf.Max(waterY, r.bounds.min.y + 0.02f);   // as ZoneMarkers: the flat water surface
            Debug.Log($"[OpenZ Borders] level {game.level}: {world.Zones.Count} zones, mode {NameOf(Mode)}, rim edges {(RimEdges ? "on" : "off")}");
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (mesh) Destroy(mesh); if (mat) Destroy(mat); if (tex) Destroy(tex);
            DestroyVkDots();
        }

        void Update()
        {
            int m = Mode;
            if (m == None || m == VkDots)
            {
                if (mr && mr.enabled) mr.enabled = false;
                shownMode = None;
                if (m == VkDots) UpdateVkDots();
                else HideVkDots();
                return;
            }
            HideVkDots();
            if (!built) { if (!failed) BuildStep(); return; }
            float now = Time.unscaledTime;
            if (m != shownMode)
            {
                if (shownMode <= None) showAt = now;                                                        // from nothing: a short fade in
                shownMode = m; mr.enabled = true; lookDirty = true;
                Debug.Log($"[OpenZ Borders] shown: {NameOf(m)}");
            }
            PollOwners(now);
            float show = ShowTime > 0f ? Mathf.Clamp01((now - showAt) / ShowTime) : 1f;
            if (lookDirty || retune || show < 1f) { PushLook(m, show); lookDirty = show < 1f; retune = false; }
            if (anyFade) StepFades(now);
        }

        // ------------------------------------------------------------------ owners and the capture fade
        static string LevelId => ZGame.I != null ? ZGame.I.level ?? "" : "";
        static Vector4 ColourOf(Team t)
        {
            string lv = LevelId;
            var c = t == Team.Neutral && LevelNeutralInk.TryGetValue(lv, out var ln) ? ln
                  : t == Team.Neutral && NeutralInk.HasValue ? NeutralInk.Value : TeamColors.Of(t);                                                                       // the colour drawn (YOUR TEAM COLOUR swap included)
            if (t != Team.Neutral && LevelFullSaturation.Contains(lv))
            {   // round 3: snow takes the team colour at full saturation (same hue and brightness)
                Color.RGBToHSV(c, out float h, out _, out float v); var a0 = c.a; c = Color.HSVToRGB(h, 1f, v); c.a = a0;
            }
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
            return new Vector4(c.r, c.g, c.b, t == Team.Neutral ? 0f : 1f);                              // a: 0 neutral (fainter), 1 a team
        }
        void SetOwnerWeights(int zone, Team owner, bool snap)
        {
            int team = (uint)owner <= (uint)Team.Black ? (int)owner : (int)Team.Neutral;
            for (int group = 0; group < own.Length; group++)
            {
                var weight = Vector4.zero;
                if (team / 4 == group) weight[team % 4] = 1f;
                w0[group][zone] = own[group][zone];
                w1[group][zone] = weight;
                if (snap) own[group][zone] = weight;
            }
        }

        void PollOwners(float now)
        {
            var zs = Zones;
            bool snap = false;
            for (int i = 0; i < nz; i++)
            {
                var o = previewZones == null && TestOwners.TryGetValue(i, out var t) ? t : zs[i].Owner;
                var paint = TeamColors.Shown(o);
                if (seen[i] && o == shown[i] && paint == painted[i]) continue;
                painted[i] = paint;
                if (!seen[i])
                {   // the first look: no fade
                    seen[i] = true; shown[i] = o; col[i] = c1[i] = ColourOf(o);
                    SetOwnerWeights(i, o, true);
                    snap = true;
                    continue;
                }
                c0[i] = col[i]; c1[i] = ColourOf(o);
                SetOwnerWeights(i, o, false);
                shown[i] = o; t0[i] = now;
                fading[i] = true; anyFade = true; fades++;
                Debug.Log($"[OpenZ Borders] zone {i} now {TeamColors.Name(o)}: {FadeTime:F1} s fade");
            }
            if (snap) PushArrays();
        }

        void StepFades(float now)
        {
            anyFade = false;
            for (int i = 0; i < nz; i++)
            {
                if (!fading[i]) continue;
                float k = FadeTime > 0f ? Mathf.SmoothStep(0f, 1f, (now - t0[i]) / FadeTime) : 1f;
                col[i] = Vector4.Lerp(c0[i], c1[i], k);
                for (int group = 0; group < own.Length; group++)
                    own[group][i] = Vector4.Lerp(w0[group][i], w1[group][i], k);
                if (k >= 1f) fading[i] = false; else anyFade = true;
            }
            PushArrays();
        }

        void PushArrays()
        {
            if (!mat) return;
            mat.SetVectorArray(IdCol, col);
            for (int group = 0; group < own.Length; group++)
                mat.SetVectorArray(IdOwn[group], own[group]);
            pushes++;
        }

        void PushLook(int m, float show)
        {
            if (!mat) return;
            string lv = game?.level ?? "";
            float s = LevelStrength.TryGetValue(lv, out var k) ? k : 1f;
            float sN = 0f, floor = NightFloor, feather = BandFeather;                                                    // sN 0 = the night uses the day strength (round 3)
            if (PerLevelNight)
            {
                if (LevelNightStrength.TryGetValue(lv, out var ns)) sN = ns;
                if (LevelNightFloorDots.TryGetValue(lv, out var nf)) floor = nf;
            }
            mat.SetVector(IdMap, new Vector4(W, H, FlipRows ? 1f : 0f, 0f));
            mat.SetVector(IdLook, new Vector4(m, 0f, s, show));
            float dw = LevelDotWidth.TryGetValue(lv, out var lw) ? lw : DotWidth;                                   // round 3: wider dots on busy ground
            mat.SetVector(IdDot, new Vector4(Mathf.Max(0.1f, DotStep), DotInset, dw * DotScale * 0.5f, Mathf.Max(dw, DotLength) * DotScale * 0.5f));
            mat.SetVector(IdDot2, new Vector4(DotAlpha, Smooth, 0f, 0f));
            mat.SetVector(IdBand, new Vector4(BandAlpha, Mathf.Max(0.1f, Mathf.Min(BandWidth, 1.95f)), BandPower, RimEdges ? 1f : 0f));   // the mesh reaches 2 m (one tile) from an edge
            mat.SetVector(IdNeutral, new Vector4(DotNeutralK, BandNeutralK, Mathf.Max(0f, feather), Mathf.Max(0f, sN)));   // round 4: w = the night strength (0 = the day's)
            mat.SetVector(IdNight, new Vector4(NightK, NightInk, NightInkTeam, Mathf.Max(0f, floor)));               // round 3: team ink at night + the night floor (round 4: per level)
        }

        // ------------------------------------------------------------------ the build (once; over several frames)
        void BuildStep()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            buildFrames++;
            if (stage == 0) { Prepare(); stage = 1; }
            else if (stage == 1)
            {
                while (filled < pts.Count && sw.Elapsed.TotalMilliseconds < BuildMsPerFrame) { Sample(filled); filled++; }
                if (filled >= pts.Count) stage = 2;
            }
            else if (stage == 2) { Finish(); }
            buildMs += (float)sw.Elapsed.TotalMilliseconds;
        }

        void Prepare()
        {
            W = map.width; H = map.height; zoneOf = new int[W * H];
            for (int i = 0; i < zoneOf.Length; i++) zoneOf[i] = -1;
            var zs = Zones; nz = Mathf.Min(zs.Count, MaxZones);
            if (zs.Count > MaxZones) Debug.LogWarning($"[OpenZ Borders] {zs.Count} zones: only the first {MaxZones} are drawn");
            for (int i = 0; i < nz; i++)
            {
                var z = zs[i];
                int x0 = z.X >> 4, y0 = z.Y >> 4, x1 = (z.X + z.W) >> 4, y1 = (z.Y + z.H) >> 4;                  // tiles [x0, x1) x [y0, y1) (ZWorld.Rules: X = tile x * 16)
                for (int ty = Mathf.Max(0, y0); ty < Mathf.Min(H, y1); ty++)
                    for (int tx = Mathf.Max(0, x0); tx < Mathf.Min(W, x1); tx++)
                        if (zoneOf[ty * W + tx] < 0) zoneOf[ty * W + tx] = i;
            }
            for (int ty = 0; ty < H; ty++)
                for (int tx = 0; tx < W; tx++)
                {
                    int a = zoneOf[ty * W + tx]; if (a < 0) continue;
                    bool edge = false;
                    for (int dy = -1; dy <= 1 && !edge; dy++)
                        for (int dx = -1; dx <= 1 && !edge; dx++)
                        {
                            int nx = tx + dx, ny = ty + dy;
                            if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= W || ny >= H) continue;   // the map's own edge is no border
                            int b = zoneOf[ny * W + nx];
                            if (b != a && (b >= 0 || RimEdges)) edge = true;
                        }
                    if (!edge) continue;
                    borderTiles.Add(ty * W + tx);
                    for (int j = 0; j <= 4; j++)
                        for (int i = 0; i <= 4; i++)
                        {
                            int gx = tx * 4 + i, gy = ty * 4 + j, key = gy * (W * 4 + 1) + gx;
                            if (ptIndex.ContainsKey(key)) continue;
                            ptIndex[key] = pts.Count; pts.Add(new Vector2Int(gx, gy));
                        }
                }
            hy = new float[pts.Count]; ha = new float[pts.Count];
        }

        /// <summary>One grid point (0.5 m grid; x = gx / 2, z = -gy / 2): its ground height and its strength (0 over cliffs, rock walls, deep
        /// water and above the play floor; WaterK on shallow water, where it lies on the water surface).</summary>
        void Sample(int i)
        {
            var g = pts[i]; float x = g.x * 0.5f, z = -g.y * 0.5f;
            bool block = false, water = false;
            int txLo = (g.x & 3) == 0 ? (g.x >> 2) - 1 : g.x >> 2, tyLo = (g.y & 3) == 0 ? (g.y >> 2) - 1 : g.y >> 2;
            for (int ty = tyLo; ty <= g.y >> 2; ty++)
                for (int tx = txLo; tx <= g.x >> 2; tx++)
                {
                    if (tx < 0 || ty < 0 || tx >= W || ty >= H) continue;
                    var cls = map.ClassAt(tx, ty);
                    if (cls == ZClass.Impassable || cls == ZClass.DeepWater) block = true;
                    else if (cls == ZClass.Water) water = true;
                }
            float y = previewHeight != null ? previewHeight(x, z) : Mathf.Min(game.GroundY(x, z), game.TerrainY(x, z) + 0.3f);                            // as the capture wash (FlagView): never on a deck or an overhang
            if (water && previewHeight == null) { float wq = OzWaterLevel.At(game.level, x, z, waterY); if (wq > y) y = wq; }       // each pool at its own height
            float a = block ? 0f : water ? WaterK : 1f;
            if (y > FloorMax) a = 0f;                                                                       // a cliff top or rock wall above the play floor
            hy[i] = y; ha[i] = a;
        }

        int At(int gx, int gy) => gx < 0 || gy < 0 ? -1 : ptIndex.TryGetValue(gy * (W * 4 + 1) + gx, out var k) ? k : -1;

        void Finish()
        {
            int n = pts.Count;
            var v = new List<Vector3>(n); var nr = new List<Vector3>(n); var c = new List<Color>(n);
            for (int i = 0; i < n; i++)
            {
                var g = pts[i];
                int l = At(g.x - 1, g.y), r = At(g.x + 1, g.y), u = At(g.x, g.y - 1), d = At(g.x, g.y + 1);
                float a = ha[i];
                if ((l >= 0 && Mathf.Abs(hy[l] - hy[i]) > StepMax) || (r >= 0 && Mathf.Abs(hy[r] - hy[i]) > StepMax) ||
                    (u >= 0 && Mathf.Abs(hy[u] - hy[i]) > StepMax) || (d >= 0 && Mathf.Abs(hy[d] - hy[i]) > StepMax)) a = 0f;   // a steep step: no line down a wall
                float hl = l >= 0 ? hy[l] : hy[i], hr = r >= 0 ? hy[r] : hy[i], hn = u >= 0 ? hy[u] : hy[i], hs = d >= 0 ? hy[d] : hy[i];
                float sx = (l >= 0 ? 0.5f : 0f) + (r >= 0 ? 0.5f : 0f), sz = (u >= 0 ? 0.5f : 0f) + (d >= 0 ? 0.5f : 0f);
                float dhdx = sx > 0f ? (hr - hl) / sx : 0f, dhdz = sz > 0f ? (hn - hs) / sz : 0f;              // north (gy - 1) is +z
                v.Add(new Vector3(g.x * 0.5f, hy[i] + Lift, -g.y * 0.5f));
                nr.Add(new Vector3(-dhdx, 1f, -dhdz).normalized);
                c.Add(new Color(1f, 1f, 1f, a));
            }
            var t = new List<int>(borderTiles.Count * 96);
            foreach (int tile in borderTiles)
            {
                int tx = tile % W, ty = tile / W;
                for (int j = 0; j < 4; j++)
                    for (int i = 0; i < 4; i++)
                    {
                        int gx = tx * 4 + i, gy = ty * 4 + j;
                        int p00 = At(gx, gy), p10 = At(gx + 1, gy), p01 = At(gx, gy + 1), p11 = At(gx + 1, gy + 1);
                        if (p00 < 0 || p10 < 0 || p01 < 0 || p11 < 0) continue;
                        if (c[p00].a + c[p10].a + c[p01].a + c[p11].a <= 0f) continue;
                        t.Add(p00); t.Add(p10); t.Add(p11); t.Add(p00); t.Add(p11); t.Add(p01);                 // clockwise seen from above
                    }
            }
            var sh = Shader.Find("OpenZ/TerritoryBorders");
            if (!sh) { failed = true; Debug.LogWarning("[OpenZ Borders] shader OpenZ/TerritoryBorders not found: nothing drawn"); return; }
            mesh = new Mesh { name = "OzTerritoryBorders", indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetNormals(nr); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
            var bytes = new byte[W * H];
            for (int ty = 0; ty < H; ty++)
                for (int tx = 0; tx < W; tx++) bytes[ty * W + tx] = (byte)(zoneOf[ty * W + tx] + 1);           // 0 = no zone, else zone index + 1
            tex = new Texture2D(W, H, TextureFormat.R8, false, true) { name = "OzTerritoryZones", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixelData(bytes, 0); tex.Apply(false, true);
            mat = new Material(sh) { name = "OzTerritoryBorders" };
            mat.SetTexture(IdZoneTex, tex);
            var go = new GameObject("OzTerritoryBordersMesh"); go.transform.SetParent(transform, false);
            if (previewZones == null)
            {
                transform.position = Vector3.zero; transform.rotation = Quaternion.identity; transform.localScale = Vector3.one;
            }
            else go.layer = gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mr.enabled = false;
            built = true; stage = 3;
            for (int i = 0; i < nz; i++) seen[i] = false;
            PollOwners(Time.unscaledTime); PushArrays();
            Debug.Log($"[OpenZ Borders] built: {borderTiles.Count} border tiles, {n} points, {t.Count / 3} triangles, 1 renderer, {buildMs:F1} ms over {buildFrames} frames");
            pts.Clear(); ptIndex.Clear(); hy = ha = null;                                                   // nothing kept but the mesh
        }

        /// <summary>One line for checks: built, mode, mesh size, build time, captures faded, array pushes.</summary>
        public static string Report()
        {
            var b = I;
            if (!b) return $"[OpenZ Borders] no host (mode {NameOf(Mode)})";
            return $"[OpenZ Borders] mode {NameOf(Mode)} built {b.built} failed {b.failed} renderer {(b.mr && b.mr.enabled ? "on" : "off")} " +
                   $"tiles {b.borderTiles.Count} verts {(b.mesh ? b.mesh.vertexCount : 0)} tris {(b.mesh ? b.mesh.triangles.Length / 3 : 0)} " +
                   $"build {b.buildMs:F1} ms / {b.buildFrames} frames, zones {b.nz}, fades {b.fades}, array pushes {b.pushes}";
        }
    }
}
