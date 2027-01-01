using System.Collections.Generic;
using OpenZ.Sim;
using OpenZ.Experimental;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ
{
    /// <summary>
    /// Live minimap from the Zod tile grid (zmini_map.cpp) in the kit's tactical-map frame (guide 9.5, Minimap/mm_frame:
    /// header band, amber tab, compass ticks, RED / BLUE zone legend, recessed 300 x 300 well with the screen overlay).
    /// Terrain classes are coloured like Z's own level palettes, every zone tinted with its owner's colour (Zod: team colour x 0.4)
    /// with a border line. On top, crisp kit markers: buildings (owner colour), flags,
    /// every robot / vehicle / cannon (team colour, INK ring on selected own units), the camera frustum (Zod's yellow outline,
    /// now a 1.5 u amber polyline), rally routes of your factories and pings (under attack, new unit, orders).
    /// Left click / drag = fly the camera there; right click = order the selected units to that point with no target
    /// (zplayer.cpp:2752-2780: attack-move unless near hostiles, Ctrl / Alt / Shift / Z like the map), or set rally points
    /// when a production window is open. With the rally tool armed, a left click also sets a rally point.
    /// 1.4 rally_minimap (UI/OzRallyMinimap.cs): with the rally tool armed (SET RALLY: the menu closes) a left click, or a right click with nothing
    /// selected, sets the rally point as on the map (Shift = a route); the armed factory's route is drawn in full, with a ghost mark under the pointer.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class OpenZMinimap : MonoBehaviour
    {
        [Tooltip("Largest map image edge in HUD canvas units (the kit well is 300 x 300)")] public float maxSide = 300f;
        [Tooltip("Object layer refreshes per second")] public float refreshHz = 10f;
        [Tooltip("Zone tint strength (Zod fills zones with team colour x 0.4)")] [Range(0, 1)] public float zoneTint = 0.3f;

        public Vector2 PanelSize { get; private set; }
        public RectTransform MapRect { get; private set; }
        public RectTransform Panel => panel;
        /// <summary>Left drag is flying the camera (tooltips stay away, guide 9.11).</summary>
        public bool Dragging => dragFly;
        public bool PointerOverMap => hud != null && MapRect && hud.hudVisible && OpenZHud.Contains(MapRect, hud.Pointer) && !hud.Modal;   // 1.5 N16: not while hidden

        OpenZHud hud; ZGame game; ZWorld W;
        RectTransform panel, markers, radarLayer; RawImage img; Texture2D tex;
        Color32[] terrain, baseBuf, prevBase, buf;
        int k, tw, th, mw, mh;
        int k0 = 4, ek = 1;                                                                       // ui_quality_v1: the look's reference density, edge width in texels
        int[] tileZone; Team[] shownOwners;
        List<int>[] zoneTiles;
        (Team owner, Color tint, Color edge, float strength)[] zonePaint;
        readonly List<int> fadingZones = new();
        bool textureReady;
        float uploadedBlend;
        enum StampKind { Bridge, BrokenBridge, Grenades, Rock }
        readonly List<(StampKind kind, int x, int y, int w, int h)> stamps = new();
        int stampCount;
        bool stampsChanged;
        /// <summary>NB41 view rule (DV-view, parity report): enemy unit dots only while the player owns an intact radar.
        /// PlayerPrefs oz_radar_dots 0 = always show them (the old minimap).</summary>
        public static bool RadarRule { get { if (radarRule < 0) radarRule = PlayerPrefs.GetInt("oz_radar_dots", 1); return radarRule == 1; } set => radarRule = value ? 1 : 0; }
        static int radarRule = -1;
        public static bool HasRadar { get; private set; }
        float nextRefresh, zoneBlendAt = -10f;
        readonly Image[] frustum = new Image[4], frustumShade = new Image[4];
        readonly List<Image> linePool = new List<Image>(); int lineUsed;
        readonly List<Image> markPool = new List<Image>(); int markUsed;
        readonly List<Image> unitPool = new List<Image>(); int unitUsed;
        readonly List<Image> bldPool = new List<Image>(); int bldUsed;
        sealed class RadarMarker
        {
            public Image Ring, Sweep, Building;
            public ZObject Radar;
            public Color BuildingColor;
            public float Diameter;
        }
        readonly List<RadarMarker> radarMarkers = new List<RadarMarker>();
        readonly List<ZObject> sweepingRadars = new List<ZObject>();
        internal IReadOnlyList<ZObject> SweepingRadars => sweepingRadars;
        int radarUsed;
        float radarSweepInterval;
        double radarSweepStarted, nextRadarSweep;
        sealed class Ping { public Image img; public float t0, delay, r0, r1, dur; public Color c; public Vector2 at; }
        readonly List<Ping> pings = new List<Ping>();
        bool dragFly, rallyPress; Vector2 lastFly;
        /// <summary>1.4 rally_minimap, for the checks: the ghost mark under the pointer was drawn this frame (the rally tool armed, the pointer
        /// over the map picture); the rally marks drawn this frame, the ghost mark not counted.</summary>
        public bool RallyGhostShown { get; private set; }
        public int RallyMarksDrawn => markUsed - (RallyGhostShown ? 1 : 0);

        // ------------------------------------------------------------------ build
        public void Build(OpenZHud h)
        {
            hud = h; game = h.game; W = game.World; mw = W.Map.width; mh = W.Map.height;
            k0 = Mathf.Clamp(Mathf.CeilToInt(360f / Mathf.Max(mw, mh)), 2, 5);                     // reference texels per tile: L02 (72x90) 4, L17 (110x128) 3
            // were magnified 1.7-2x (soft zone borders and cliff lines). Now at least one texel per screen pixel (L02 7-8, L17 5-6 at
            // 1600p); stripes, plate seams and outlines keep their reference proportions (ek texels = one reference texel).
            float mapPx = Mathf.Min(OzLayout.MinimapWell.w, maxSide) * OzPx.K;
            k = Mathf.Clamp(Mathf.CeilToInt(mapPx / Mathf.Max(mw, mh)), k0, 8);
            ek = Mathf.Max(1, Mathf.RoundToInt(k / (float)k0));
            tw = mw * k; th = mh * k;
            var fr = OzHudLayout.At(OzPanel.Minimap, OzLayout.Minimap);
            PanelSize = fr.Size;
            panel = Hud.Node("Minimap", h.Root).Place(fr);
            h.AddBlocker(panel);
            if (OzKit.GetSprite("Minimap/mm_frame") != null)
            {
                Hud.Shadow(panel, "Minimap/mm_frame_mask");
                Hud.Kit(panel, "Frame", "Minimap/mm_frame", new OzRect(0, 0, fr.w, fr.h), null, Image.Type.Simple);
            }
            else Hud.Plate(panel, "lg", 28f, OzUi.Amber);
            panel.gameObject.AddComponent<Canvas>();                                                   // nested canvas: per-frame frustum updates rebuild only this panel
            string lvl = OzAiMapCatalog.Find(game.level) is OzAiMap converted ? converted.Title : game.level == "L17" ? "L17 · CAR PARK" : OzCity.IsBridgeGame(game.level) ? OzCity.BridgeGameLabel : game.level == "L16" ? "L16 · JUNGLE" : game.level == "L02" ? "L02 · DESERT" : OzVolcanic.Is(game.level) ? OzVolcanic.OperationLabel : game.level;
            if (OzWinter.Is(game.level)) lvl = OzWinter.OperationLabel;
            Hud.Label(panel, "Level", lvl, 10, OzUi.Muted, 0.16f, OzStyle.Plain).At(OzLayout.MinimapTitleX, OzLayout.MinimapLevelY, OzH.L, false, 200);

            // well: the map fitted keeping its aspect (zmini_map.cpp:24-59), letterbox bands hatched with coordinate ticks
            var well = OzLayout.MinimapWell;
            var wr = Hud.Node("Well", panel).Place(well);
            if (!OzKit.Available) Hud.Img(wr, "Bed", OzUi.A(OzUi.GM950, 0.92f)).rectTransform.Fill();
            float s = Mathf.Min(well.w, maxSide) / Mathf.Max(mw, mh);
            var size = new Vector2(mw * s, mh * s);
            var mr = new OzRect((well.w - size.x) * 0.5f, (well.h - size.y) * 0.5f, size.x, size.y);
            if (mr.x > 0.5f)                                                                              // side bands (L02 240 x 300, L17 258 x 300)
            {
                Hud.Tiled(wr, "BandL", "Textures/tex_hatch", new OzRect(0, 0, mr.x, well.h), OzUi.A(OzUi.Khaki, 0.04f));
                Hud.Tiled(wr, "BandR", "Textures/tex_hatch", new OzRect(mr.x + mr.w, 0, well.w - mr.x - mr.w, well.h), OzUi.A(OzUi.Khaki, 0.04f));
                for (int ty = 0; ty <= mh; ty += 10)                                                      // coordinate ticks every 10 tiles on both inner edges
                {
                    float y = mr.y + ty * s;
                    Hud.Img(wr, "TickL" + ty, OzUi.A(OzUi.Khaki, 0.3f)).rectTransform.Place(new OzRect(mr.x - 5, y - 1, 4, 2));
                    Hud.Img(wr, "TickR" + ty, OzUi.A(OzUi.Khaki, 0.3f)).rectTransform.Place(new OzRect(mr.x + mr.w + 1, y - 1, 4, 2));
                }
            }
            MapRect = Hud.Node("Map", wr).Place(mr);
            MapRect.gameObject.AddComponent<RectMask2D>();
            var ir = Hud.Node("Image", MapRect); ir.Fill();
            img = ir.gameObject.AddComponent<RawImage>(); img.raycastTarget = false;
            tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "OpenZ_Minimap" };
            img.texture = tex;
            markers = Hud.Node("Markers", MapRect); markers.Fill(); markers.pivot = Vector2.zero;
            radarLayer = Hud.Node("RadarMarkers", markers); radarLayer.Fill();
            for (int i = 0; i < 4; i++)
            {
                frustumShade[i] = Hud.Img(MapRect, "FrustumShade" + i, OzUi.A(Color.black, 0.6f)); frustumShade[i].rectTransform.anchorMin = frustumShade[i].rectTransform.anchorMax = Vector2.zero;
            }
            for (int i = 0; i < 4; i++) { frustum[i] = Hud.Img(MapRect, "Frustum" + i, OzUi.Amber); frustum[i].rectTransform.anchorMin = frustum[i].rectTransform.anchorMax = Vector2.zero; }
            var ov = Hud.Kit(wr, "ScreenOverlay", "Minimap/mm_screen_overlay", new OzRect(0, 0, well.w, well.h), null, Image.Type.Simple);  // scanlines, vignette, glass, viewfinder
            ov.enabled = OzKit.Available;
            BakeTerrain();
            buf = new Color32[terrain.Length]; baseBuf = new Color32[terrain.Length]; prevBase = new Color32[terrain.Length];
            tileZone = new int[mw * mh];
            for (int ty = 0; ty < mh; ty++) for (int tx = 0; tx < mw; tx++) tileZone[ty * mw + tx] = W.GetZoneIndex(tx * 16 + 8, ty * 16 + 8);
            shownOwners = new Team[W.Zones.Count];
            zoneTiles = new List<int>[shownOwners.Length];
            zonePaint = new (Team, Color, Color, float)[shownOwners.Length];
            for (int z = 0; z < zoneTiles.Length; z++) zoneTiles[z] = new List<int>();
            for (int tile = 0; tile < tileZone.Length; tile++)
                if (tileZone[tile] >= 0) zoneTiles[tileZone[tile]].Add(tile);
            textureReady = false;
            stamps.Clear();
            fadingZones.Clear();
            System.Array.Copy(terrain, baseBuf, terrain.Length);
            RebuildZones();
            fadingZones.Clear();
            System.Array.Copy(baseBuf, prevBase, baseBuf.Length);
            RefreshObjects();
        }

        // ------------------------------------------------------------------ terrain (once)
        struct Pal { public Color32 ground, road, water, deep, cliff, cliffDark; public bool plates; }
        /// <summary>fixes_r5 (A1): level 18's water on the minimap, MEASURED on a game frame of its river (owner_frames/level18/water_moving.mp4 at 2 s:
        /// the median of three water patches, kits/fixes_r5/proof/minimap_l18_water_measure.txt); deep = 0.8 of it. Level 17 keeps its olive.</summary>
        public static readonly Color32 L18Water = new Color32(47, 46, 47, 255), L18Deep = new Color32(38, 37, 38, 255);
        Pal Palette()
        {
            if (OzWinter.Is(game.level))
                return new Pal { ground = OzWinter.MiniGround, road = OzWinter.MiniRoad, water = OzWinter.MiniWater,
                    deep = OzWinter.MiniDeep, cliff = OzWinter.MiniCliff, cliffDark = OzWinter.MiniCliffDark };
            if (OzCity.IsBridgeGame(game.level))                                                              // fixes_r5 (A1): level 18 = level 17's city colours with its own water
                return new Pal { ground = new Color32(86, 86, 84, 255), road = new Color32(118, 116, 110, 255), water = L18Water, deep = L18Deep,
                                 cliff = new Color32(172, 168, 158, 255), cliffDark = new Color32(138, 134, 126, 255), plates = true };
            if (W.Map.planet == "arctic") return new Pal { ground=new Color32(226,237,242,255), road=new Color32(167,202,221,255), water=new Color32(52,134,194,255), deep=new Color32(28,75,132,255), cliff=new Color32(177,207,226,255), cliffDark=new Color32(112,150,180,255) };
            if (W.Map.planet == "city")                                                                        // Z level 17 (refs/zod_maps/L17_z1996.png)
                return new Pal { ground = new Color32(86, 86, 84, 255), road = new Color32(118, 116, 110, 255), water = new Color32(92, 104, 58, 255),
                                 deep = new Color32(70, 82, 44, 255), cliff = new Color32(172, 168, 158, 255), cliffDark = new Color32(138, 134, 126, 255), plates = true };
            if (W.Map.planet == "jungle")
                return new Pal { ground = new Color32(104, 122, 54, 255), road = new Color32(124, 122, 116, 255), water = new Color32(110, 96, 50, 255),
                                 deep = new Color32(86, 74, 38, 255), cliff = new Color32(132, 104, 70, 255), cliffDark = new Color32(104, 80, 52, 255), plates = false };
            if (W.Map.planet == "volcanic")                                                                    // level 7: ash and grey rock; lava tiles in lava orange (BakeTerrain)
                return new Pal { ground = OzVolcanic.MiniGround, road = OzVolcanic.MiniRoad, water = new Color32(78, 168, 160, 255),
                                 deep = new Color32(56, 128, 128, 255), cliff = OzVolcanic.MiniCliff, cliffDark = OzVolcanic.MiniCliffDark, plates = false };
            return new Pal { ground = new Color32(158, 120, 80, 255), road = new Color32(126, 124, 118, 255), water = new Color32(78, 168, 160, 255),   // Z level 2; turquoise water like the 3D river
                             deep = new Color32(56, 128, 128, 255), cliff = new Color32(190, 136, 86, 255), cliffDark = new Color32(158, 106, 64, 255), plates = false };
        }

        static float Hash(int x, int y) { unchecked { int h = x * 374761393 + y * 668265263; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 1023) / 1023f; } }

        void BakeTerrain()
        {
            var p = Palette();
            var relief = OzTerrainV8.For(W.Map.planet)?.Relief();
            terrain = new Color32[tw * th];
            for (int ty = 0; ty < mh; ty++)
                for (int tx = 0; tx < mw; tx++)
                {
                    var cls = W.Map.ClassAt(tx, ty);
                    bool solid = cls == ZClass.Impassable;
                    bool lava = W.Map.LavaAt(tx, ty);
                    Color32 c = lava ? OzVolcanic.MiniLava(W.Map.LavaKind(tx, ty)) : cls == ZClass.Road ? p.road : cls == ZClass.Water ? p.water : cls == ZClass.DeepWater ? p.deep : solid ? p.cliff : p.ground;
                    float n = 0.95f + 0.1f * Hash(tx, ty);
                    bool eN = solid && !IsSolid(tx, ty - 1), eS = solid && !IsSolid(tx, ty + 1), eW = solid && !IsSolid(tx - 1, ty), eE = solid && !IsSolid(tx + 1, ty);
                    for (int sy = 0; sy < k; sy++)
                        for (int sx = 0; sx < k; sx++)
                        {
                            Color32 q = c;
                            if (solid && !lava && !p.plates && (((ty * k + sy) * k0 / k) % 3 == 0)) q = p.cliffDark;       // striated sandstone (reference rows)
                            if (p.plates && (sx < ek || sy < ek) && cls == ZClass.Ground) q = Mul(q, 0.9f);        // riveted concrete plates
                            float f = n + OzTerrainV8.Profile.Shade(relief,tx*k+sx,ty*k+sy,k) / 255f;
                            if ((eN && sy < ek) || (eS && sy >= k - ek) || (eW && sx < ek) || (eE && sx >= k - ek)) f *= 0.62f;   // crisp cliff outline
                            q = Mul(q, f);
                            terrain[Idx(tx * k + sx, ty * k + sy)] = q;
                        }
                }
        }

        bool IsSolid(int tx, int ty) => tx < 0 || ty < 0 || tx >= mw || ty >= mh || W.Map.ClassAt(tx, ty) == ZClass.Impassable;
        /// <summary>Texel index from top-down texel coordinates (Zod y grows south; texture rows grow north).</summary>
        int Idx(int x, int yTop) => (th - 1 - yTop) * tw + x;
        static Color32 Mul(Color32 c, float f) => new Color32((byte)Mathf.Clamp(c.r * f, 0, 255), (byte)Mathf.Clamp(c.g * f, 0, 255), (byte)Mathf.Clamp(c.b * f, 0, 255), 255);
        static Color32 Mix(Color32 a, Color c, float t) => new Color32((byte)Mathf.Lerp(a.r, c.r * 255f, t), (byte)Mathf.Lerp(a.g, c.g * 255f, t), (byte)Mathf.Lerp(a.b, c.b * 255f, t), 255);

        // ------------------------------------------------------------------ zones (when an owner changes; cross-fade 300 ms, guide 7.3)
        void RebuildZones()
        {
            for (int i = 0; i < W.Zones.Count; i++) shownOwners[i] = OzRadarLoss.ZoneOwner(W.Zones[i]);
            for (int z = 0; z < zoneTiles.Length; z++)
            {
                var owner = W.Zones[z].Owner;
                bool neutral = owner == Team.Neutral;
                Color tc = neutral ? default : TeamColors.Of(owner);
                Color edge = neutral ? default : OzUi.Mark(owner);
                var paint = (owner, tc, edge, zoneTint);
                if (textureReady && zonePaint[z].Equals(paint)) continue;
                zonePaint[z] = paint;
                if (!fadingZones.Contains(z)) fadingZones.Add(z);
                foreach (int tile in zoneTiles[z])
                {
                    int tx = tile % mw, ty = tile / mw;
                    bool eN = ZoneAt(tx, ty - 1) != z, eS = ZoneAt(tx, ty + 1) != z, eW = ZoneAt(tx - 1, ty) != z, eE = ZoneAt(tx + 1, ty) != z;
                    for (int sy = 0; sy < k; sy++)
                        for (int sx = 0; sx < k; sx++)
                        {
                            int i = Idx(tx * k + sx, ty * k + sy);
                            bool border = (eN && sy < ek) || (eS && sy >= k - ek) || (eW && sx < ek) || (eE && sx >= k - ek);
                            baseBuf[i] = neutral ? terrain[i] : border ? Mix(terrain[i], edge, 0.85f) : Mix(terrain[i], tc, zoneTint);
                        }
                }
            }
        }

        void BlendZones(Color32[] destination, float blend)
        {
            foreach (int z in fadingZones)
                foreach (int tile in zoneTiles[z])
                {
                    int x = tile % mw * k, y = tile / mw * k;
                    for (int sy = 0; sy < k; sy++)
                    {
                        int first = Idx(x, y + sy);
                        for (int i = first; i < first + k; i++)
                            destination[i] = Color32.Lerp(prevBase[i], baseBuf[i], blend);
                    }
                }
        }
        int ZoneAt(int tx, int ty) => tx < 0 || ty < 0 || tx >= mw || ty >= mh ? -1 : tileZone[ty * mw + tx];

        /// <summary>A zone changed owner: refresh now (the cross-fade runs over the next refreshes).</summary>
        public void FlashZones() => nextRefresh = 0f;

        // ------------------------------------------------------------------ objects (refreshHz)
        void RefreshObjects()
        {
            bool zonesChanged = false;
            for (int i = 0; i < W.Zones.Count; i++) if (OzRadarLoss.ZoneOwner(W.Zones[i]) != shownOwners[i]) { zonesChanged = true; break; }
            if (zonesChanged)
            {
                float kb = Mathf.Clamp01((OzMotion.Now - zoneBlendAt) / 0.3f);                              // freeze the current blend as the start
                // A second capture can interrupt an earlier fade. Keep both zones active.
                if (kb < 1f) BlendZones(prevBase, kb);
                else
                {
                    System.Array.Copy(baseBuf, prevBase, baseBuf.Length);
                    fadingZones.Clear();
                }
                RebuildZones(); zoneBlendAt = OzMotion.Now;
            }
            float blend = OzMotion.Reduced ? 1f : Mathf.Clamp01((OzMotion.Now - zoneBlendAt) / 0.3f);
            stampCount = 0;
            stampsChanged = false;
            var sel = hud.input.DisplaySelection;
            var seat = W.UnitTesting != null && W.GhillieEnabled && hud.input.GhillieObserver != Team.Neutral
                ? hud.input.GhillieObserver : hud.DisplayPlayer;
            // texture layer: bridges, rocks, grenade crates (buildings, flags and units are crisp markers on top)
            foreach (var o in W.Objects)
            {
                if (o.Kind == ZKind.Building)
                {
                    if (o.IsBridge && !o.Destroyed && !OzFogOfWar.Covers(o))
                        Stamp(StampKind.Bridge, o.LocX, o.LocY, o.WidthPix, o.HeightPix);
                    continue;
                }
                if (o.Kind != ZKind.MapItem || o.Destroyed || o.KillAt >= 0) continue;
                bool grenades = o.Type == "grenades";
                if ((grenades || o.IsDestroyableImpass) && !OzFogOfWar.Covers(o))
                    Stamp(grenades ? StampKind.Grenades : StampKind.Rock, o.LocX, o.LocY, o.WidthPix, o.HeightPix);
            }
            var loss = OzRadarLoss.I;
            if (loss && loss.ShowsMemory)
                foreach (var pair in loss.Contacts)
                {
                    var contact = pair.Value;
                    if (W.Get(pair.Key)?.GhillieHiddenFrom(seat) == true) continue;
                    if (!contact.Fixed || !loss.ShowContact(pair.Key, contact)) continue;
                    if (contact.Type == "bridge_vert" || contact.Type == "bridge_horz")
                        Stamp(contact.Destroyed ? StampKind.BrokenBridge : StampKind.Bridge, contact.Left, contact.Top, contact.Width, contact.Height);
                    else if (!contact.Destroyed && contact.Type == "grenades")
                        Stamp(StampKind.Grenades, contact.Left, contact.Top, contact.Width, contact.Height);
                    else if (!contact.Destroyed && contact.Kind == ZKind.MapItem)
                        Stamp(StampKind.Rock, contact.Left, contact.Top, contact.Width, contact.Height);
                }
            if (stampCount < stamps.Count)
            {
                stamps.RemoveRange(stampCount, stamps.Count - stampCount);
                stampsChanged = true;
            }
            if (!textureReady || stampsChanged || zonesChanged || uploadedBlend != blend)
            {
                System.Array.Copy(baseBuf, buf, buf.Length);
                if (blend < 1f) BlendZones(buf, blend);
                var rock = Mul(Palette().ground, .72f);
                foreach (var (kind, x, y, w, h) in stamps)
                {
                    if (kind == StampKind.Rock) Rect(x, y, w, h, rock, .9f, 0);
                    else if (kind == StampKind.Grenades) Rect(x, y, w, h, OzUi.AmberHi, .7f, 1, OzUi.GM950);
                    else Rect(x, y, w, h, kind == StampKind.BrokenBridge ? new Color32(76, 68, 56, 255) : new Color32(132, 118, 96, 255), 1f, 0);
                }
                tex.SetPixels32(buf); tex.Apply(false);
                uploadedBlend = blend;
                textureReady = true;
            }

            // marker layer (guide 9.5): buildings in the owner colour, flags, then every unit (Zod draws every object)
            bldUsed = unitUsed = radarUsed = 0;
            bool highlightRadars = OzMapReadabilityOptions.Radars;
            foreach (var live in W.Objects)
            {
                var o = live.Type == "flag" ? OzRadarLoss.Presented(live) : live;
                if (o.Kind == ZKind.Building && !o.IsBridge && !OzFogOfWar.Covers(o))
                {
                    var im = NextPooled(bldPool, ref bldUsed, "Building", "Minimap/mm_building", Image.Type.Sliced);
                    var c = o.Destroyed ? new Color32(58, 56, 52, 255) : (Color32)(o.Owner == Team.Neutral ? (Color)OzUi.Neutral : OzUi.Mark(o.Owner));
                    if (im.color != (Color)c) im.color = c;
                    var a = PxToLocal(o.LocX + o.WidthPix * 0.1f, o.LocY + o.HeightPix * 0.1f); var b = PxToLocal(o.LocX + o.WidthPix * 0.9f, o.LocY + o.HeightPix * 0.9f);
                    im.rectTransform.anchoredPosition = new Vector2(a.x, b.y); im.rectTransform.sizeDelta = new Vector2(Mathf.Max(4f, b.x - a.x), Mathf.Max(4f, a.y - b.y));
                    if (highlightRadars && o.Type == "radar" && !o.Destroyed && o.KillAt < 0 && (IsFriendlyRadar(o) || !OzFogOfWar.Covers(o)))
                        MarkRadar(o, im);
                }
                else if (o.Kind == ZKind.MapItem && o.Type == "flag" && !o.Destroyed)
                {
                    var im = NextPooled(bldPool, ref bldUsed, "Flag", "Minimap/mm_flag", Image.Type.Simple);
                    var c = o.Owner == Team.Neutral ? (Color)OzUi.Ink2 : OzUi.Mark(o.Owner);
                    if (im.color != c) im.color = c;
                    var p = PxToLocal(o.CenterX, o.CenterY);
                    im.rectTransform.anchoredPosition = p + new Vector2(-2f, 0f); im.rectTransform.sizeDelta = new Vector2(8, 9);
                }
            }
            // Zod the radar has no effect, bradar.cpp: a view-only rule, listed in the parity report). Buildings, flags and zones
            // stay (map knowledge); enemy robots, vehicles and cannons need an intact radar of ours.
            if (hud.IsGhostViewer && hud.GhostView == null) seat = Multiplayer.DuelRuntime.GhostVisionTeam;
            bool radar = !RadarRule || loss && loss.Fog || hud.IsGhostViewer && seat == Team.Neutral;
            if (!radar) foreach (var b in W.Objects) if (b.ProvidesRadarTo(seat)) { radar = true; break; }
            HasRadar = radar;
            foreach (var o in W.UnitObjects)
            {
                if (o.Destroyed || o.KillAt >= 0) continue;
                if (o.GhillieHiddenFrom(seat)) continue;
                if (!radar && !W.AreAllied(seat, o.Owner) && o.Owner != Team.Neutral) continue;
                if (OzFogOfWar.Covers(o)) continue;   // 1.4 fog_hover_leak (View/OzFogOfWar.cs Covers): no dot for a unit the fog hides (the soft cover let it show through)
                bool selected = o.Owner == seat && (o.GhillieHidden || sel.Contains(o.Leader ?? o));
                string rel = o.Kind == ZKind.Robot ? "Minimap/mm_unit" : o.Kind == ZKind.Vehicle ? "Minimap/mm_vehicle" : "Minimap/mm_cannon";
                float sz = o.Kind == ZKind.Robot ? 5f : o.Kind == ZKind.Vehicle ? 6f : 5f;
                var p = PxToLocal((float)o.PosX + o.WidthPix * 0.5f, (float)o.PosY + o.HeightPix * 0.5f);
                if (selected)
                {
                    var ring = NextPooled(unitPool, ref unitUsed, "Select", "Minimap/mm_select", Image.Type.Simple);
                    ring.color = OzUi.Ink; ring.rectTransform.anchoredPosition = p; ring.rectTransform.sizeDelta = new Vector2(9, 9);
                }
                var im = NextPooled(unitPool, ref unitUsed, "Unit", rel, Image.Type.Simple);
                var c = OzUi.Mark(o.Owner); if (im.color != c) im.color = c;
                im.rectTransform.anchoredPosition = p; im.rectTransform.sizeDelta = new Vector2(sz, sz);
            }
            if (loss && loss.ShowsMemory)
                foreach (var pair in loss.Contacts)
                {
                    var contact = pair.Value;
                    if (!loss.ShowContact(pair.Key, contact)) continue;
                    if (contact.Fixed && contact.Kind == ZKind.Building && contact.Type != "bridge_vert" && contact.Type != "bridge_horz")
                    {
                        var im = NextPooled(bldPool, ref bldUsed, "Last known building", "Minimap/mm_building", Image.Type.Sliced);
                        im.color = contact.Destroyed ? new Color32(58, 56, 52, 255) : OzUi.Mark(contact.Team);
                        var a = PxToLocal(contact.Left + contact.Width * .1f, contact.Top + contact.Height * .1f);
                        var b = PxToLocal(contact.Left + contact.Width * .9f, contact.Top + contact.Height * .9f);
                        im.rectTransform.anchoredPosition = new Vector2(a.x, b.y);
                        im.rectTransform.sizeDelta = new Vector2(Mathf.Max(4, b.x - a.x), Mathf.Max(4, a.y - b.y));
                    }
                    else if (!contact.Fixed)
                    {
                        string marker = contact.Kind == ZKind.Robot ? "Minimap/mm_unit" : contact.Kind == ZKind.Vehicle ? "Minimap/mm_vehicle" : "Minimap/mm_cannon";
                        var im = NextPooled(unitPool, ref unitUsed, "Last known contact", marker, Image.Type.Simple);
                        im.color = contact.MapFeature ? OzUi.Mark(contact.Team) : OzUi.A(OzUi.Mark(contact.Team), .66f);
                        im.rectTransform.anchoredPosition = PxToLocal(contact.X, contact.Y);
                        im.rectTransform.sizeDelta = contact.MapFeature ? new Vector2(6, 6) : new Vector2(5, 5);
                    }
                }
            for (int i = bldUsed; i < bldPool.Count; i++) bldPool[i].gameObject.SetActiveFast(false);
            for (int i = unitUsed; i < unitPool.Count; i++) unitPool[i].gameObject.SetActiveFast(false);
            for (int i = radarUsed; i < radarMarkers.Count; i++) radarMarkers[i].Ring.transform.parent.gameObject.SetActiveFast(false);
            if (radarUsed > 0 && radarLayer.GetSiblingIndex() != markers.childCount - 1) radarLayer.SetAsLastSibling();
        }

        Image RadarRing(RectTransform parent, string name, Color color)
        {
            var ring = Hud.Kit(parent, name, "Bits/ring", new OzRect(0, 0, 0, 0), color, Image.Type.Simple);
            ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = Vector2.zero;
            ring.rectTransform.pivot = new Vector2(.5f, .5f);
            ring.raycastTarget = false;
            return ring;
        }

        void MarkRadar(ZObject radar, Image building)
        {
            if (radarUsed == radarMarkers.Count)
            {
                var root = Hud.Node("Radar", radarLayer); root.Fill();
                var sweep = RadarRing(root, "Sweep", Color.white);
                var ring = RadarRing(root, "Marker", OzUi.Ink);
                foreach (var image in new[] { sweep, ring })
                {
                    var outline = image.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(0f, 0f, 0f, .8f);
                    outline.effectDistance = Vector2.one;
                }
                radarMarkers.Add(new RadarMarker { Ring = ring, Sweep = sweep });
            }
            var mark = radarMarkers[radarUsed++];
            mark.Radar = radar;
            mark.Building = building;
            mark.BuildingColor = building.color;
            Vector2 buildingSize = building.rectTransform.sizeDelta;
            mark.Diameter = Mathf.Max(12f, Mathf.Max(buildingSize.x, buildingSize.y) * 1.42f + 2f);
            mark.Ring.transform.parent.gameObject.SetActiveFast(true);
            var center = PxToLocal(radar.CenterX, radar.CenterY);
            mark.Ring.rectTransform.anchoredPosition = mark.Sweep.rectTransform.anchoredPosition = center;
            mark.Ring.rectTransform.sizeDelta = Vector2.one * mark.Diameter;
        }

        void DrawRadarSweeps()
        {
            const float sweepTime = .9f;
            sweepingRadars.Clear();
            bool hasActiveRadar = false;
            for (int i = 0; i < radarUsed; i++)
                if (IsFriendlyRadar(radarMarkers[i].Radar)) { hasActiveRadar = true; break; }

            double now = Time.unscaledTimeAsDouble;
            float interval = OzMapReadabilityOptions.RadarSweepSeconds;
            if (!hasActiveRadar || !OzMapReadabilityOptions.Radars || OzMotion.Reduced)
                radarSweepInterval = 0;
            else if (radarSweepInterval != interval)
            {
                radarSweepInterval = interval;
                radarSweepStarted = now;
                nextRadarSweep = now + interval;
            }
            else if (now >= nextRadarSweep)
            {
                radarSweepStarted = now;
                nextRadarSweep += interval * (1 + System.Math.Floor((now - nextRadarSweep) / interval));
            }

            float progress = (float)((now - radarSweepStarted) / sweepTime);
            bool sweeping = radarSweepInterval > 0 && progress < 1f;
            for (int i = 0; i < radarUsed; i++)
            {
                var mark = radarMarkers[i];
                bool visible = sweeping && IsFriendlyRadar(mark.Radar);
                mark.Sweep.gameObject.SetActiveFast(visible);
                var color = visible ? Color.white : mark.BuildingColor;
                if (mark.Building.color != color) mark.Building.color = color;
                if (!visible) continue;
                sweepingRadars.Add(mark.Radar);
                mark.Sweep.rectTransform.sizeDelta = Vector2.one * (mark.Diameter + 4f + 36f * progress);
                mark.Sweep.color = OzUi.A(OzUi.Mark(mark.Radar.Owner), 1f - progress);
            }
        }

        bool IsFriendlyRadar(ZObject radar) => radar.ProvidesRadarTo(hud.DisplayPlayer);

        /// <summary>Pooled marker: the pool entry's sprite follows `rel` (buildings and flags share one pool).</summary>
        Image NextPooled(List<Image> pool, ref int used, string name, string rel, Image.Type type)
        {
            if (used >= pool.Count)
            {
                var im = Hud.Img(markers, name, Color.white);
                im.rectTransform.anchorMin = im.rectTransform.anchorMax = Vector2.zero; im.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                pool.Add(im);
            }
            var r = pool[used++];
            var s = OzKit.GetSprite(rel);
            if (r.sprite != s) { r.sprite = s; r.type = s != null && s.border != Vector4.zero ? type : Image.Type.Simple; }
            bool bld = rel.EndsWith("mm_building", System.StringComparison.Ordinal);
            if (bld || rel.EndsWith("mm_flag", System.StringComparison.Ordinal)) r.rectTransform.pivot = bld ? new Vector2(0, 0) : new Vector2(0.5f, 0.5f);
            r.gameObject.SetActiveFast(true);
            return r;
        }

        // Compare the ordered, visibility-filtered draw list, including remembered contacts.
        void Stamp(StampKind kind, int x, int y, int w, int h)
        {
            var value = (kind, x, y, w, h);
            int index = stampCount++;
            if (index == stamps.Count) stamps.Add(value);
            else if (stamps[index] == value) return;
            else stamps[index] = value;
            stampsChanged = true;
        }

        /// <summary>Zod px rectangle scaled by `shrink` around its centre (Zod draws 80 %), filled, with an optional outline.</summary>
        void Rect(int px, int py, int w, int h, Color fill, float shrink, int outline, Color edge = default, int minPx = 1)
        {
            outline *= ek; minPx *= ek;                                                                  // ui_quality_v1: reference proportions
            float cx = (px + w * 0.5f) * k / 16f, cy = (py + h * 0.5f) * k / 16f;
            float hw = Mathf.Max(minPx * 0.5f, w * shrink * k / 32f), hh = Mathf.Max(minPx * 0.5f, h * shrink * k / 32f);
            int x0 = Mathf.RoundToInt(cx - hw), x1 = Mathf.RoundToInt(cx + hw) - 1, y0 = Mathf.RoundToInt(cy - hh), y1 = Mathf.RoundToInt(cy + hh) - 1;
            Color32 f = fill, e = edge;
            for (int y = y0 - outline; y <= y1 + outline; y++)
            {
                if (y < 0 || y >= th) continue;
                for (int x = x0 - outline; x <= x1 + outline; x++)
                {
                    if (x < 0 || x >= tw) continue;
                    bool inside = x >= x0 && x <= x1 && y >= y0 && y <= y1;
                    if (!inside && outline == 0) continue;
                    buf[Idx(x, y)] = inside ? f : e;
                }
            }
        }

        // ------------------------------------------------------------------ coordinates
        /// <summary>Screen pixel over the map image to Zod pixels.</summary>
        public bool ScreenToPx(Vector2 screen, out Vector2Int px)
        {
            px = default;
            if (!OpenZHud.Contains(MapRect, screen)) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(MapRect, screen, null, out var lp);
            var r = MapRect.rect;
            float u = (lp.x - r.xMin) / r.width, v = (lp.y - r.yMin) / r.height;
            px = new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(u * W.Map.WidthPix), 0, W.Map.WidthPix - 1), Mathf.Clamp(Mathf.RoundToInt((1 - v) * W.Map.HeightPix), 0, W.Map.HeightPix - 1));
            return true;
        }

        /// <summary>Zod pixels to the map image's local position (origin bottom-left).</summary>
        public Vector2 PxToLocal(float px, float py)
        {
            var r = MapRect.rect;
            return new Vector2(px / W.Map.WidthPix * r.width, (1 - py / W.Map.HeightPix) * r.height);
        }

        Vector3 PxToGround(Vector2Int px) { var p = ZGame.PxToWorld(px.x, px.y); p.y = game.GroundY(p.x, p.z); return p; }

        // ------------------------------------------------------------------ frame
        static readonly int NightId = Shader.PropertyToID("_OZNight");
        void Update()
        {
            if (img) { float n = Mathf.Clamp01(Shader.GetGlobalFloat(NightId)); float k = Mathf.Lerp(1f, 0.62f, n); img.color = new Color(k, k, k * 1.04f, 1f); }
            if (hud == null || W == null || !MapRect) return;
            if (Time.unscaledTime >= nextRefresh || (OzMotion.Now - zoneBlendAt < 0.35f)) { nextRefresh = Time.unscaledTime + 1f / Mathf.Max(1f, refreshHz); RefreshObjects(); }
            DrawRadarSweeps();
            if (hud.IsReplayViewer)
            {
                DrawFrustum();
                var mouse = Mouse.current;
                var menus = OpenZ.Multiplayer.DuelRuntime.I?.Menus;
                if (mouse != null && hud.hudVisible && hud.game.Replay.Perspective == null && menus && menus.ReplayAllowsCameraInput &&
                    UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() != true)
                {
                    var pointer = mouse.position.ReadValue();
                    if (mouse.leftButton.wasPressedThisFrame) dragFly = OpenZHud.Contains(MapRect, pointer);
                    if (dragFly && mouse.leftButton.isPressed && OpenZHud.Contains(MapRect, pointer)) FlyTo(pointer);
                }
                if (mouse == null || !mouse.leftButton.isPressed) dragFly = false;
                return;
            }
            var m = Mouse.current; var kb = Keyboard.current; if (m == null) return;
            Vector2 mp = hud.Pointer;
            bool modal = hud.Modal;
            bool over = !modal && hud.hudVisible && OpenZHud.Contains(MapRect, mp);                     // 1.5 N16: the hidden map takes no press (the testing overlay over it, UI/OzCheatSpawner.HudHide.cs)
            bool shift = kb != null && kb.shiftKey.isPressed;

            // left: fly (Zod: press flies, drag follows, zplayer_events.cpp:149-162, 255-257) or the armed rally tool
            if (m.leftButton.wasPressedThisFrame && over && hud.PressCapture == OpenZHud.Capture.Ui && hud.HotButton == null)
            {
                if (OzRallyMinimap.LeftPress(hud.Rally && hud.Rally.Armed) == OzRallyMinimap.Press.Rally) rallyPress = true;   // 1.4 rally_minimap: the same rule, counted (Editor/OzV14RallyMinimapCount.cs)
                else { dragFly = true; FlyTo(mp); }
            }
            if (dragFly) { if (m.leftButton.isPressed && !modal) { if ((mp - lastFly).sqrMagnitude > 1f && over) FlyTo(mp); } else dragFly = false; }
            if (rallyPress && m.leftButton.wasReleasedThisFrame)
            {
                rallyPress = false;
                if (OzRallyMinimap.LeftRelease(true, hud.Rally && hud.Rally.Armed, modal) && ScreenToPx(mp, out var rp)) { hud.Rally.AddPoint(rp.x, rp.y, shift); PingOrder(rp); }   // 1.4 rally_minimap: only while the tool is still armed (as the map's tool)
            }
            // right release: orders with no target, or rally points
            if (OzRightDrag.Click(m, OzRightDrag.SiteMinimap) && hud.hudVisible && !modal && ScreenToPx(mp, out var px))   // 1.4 RIGHT-DRAG SCROLL: a drag that ends here gives no order
            {
                // The production menu or armed rally tool takes precedence over unit orders.
                var act = OzSelect16.MenuOwnsRight(hud) ? OzRallyMinimap.RightAct.Rally :
                    OzRallyMinimap.RightClick(hud.input.Selection.Count, false);
                if (act == OzRallyMinimap.RightAct.Order) { Order(px, kb, mp); PingOrder(px); }
                else if (act == OzRallyMinimap.RightAct.Rally) { hud.Rally.AddPoint(px.x, px.y, shift); PingOrder(px); }
            }

            DrawFrustum();
            DrawRally();
            DrawPings();
        }

        void FlyTo(Vector2 mp)
        {
            lastFly = mp;
            if (!hud.rts || !ScreenToPx(mp, out var px)) return;
            hud.rts.FlyTo(ZGame.PxToWorld(px.x, px.y));
        }

        /// <summary>zplayer.cpp:2746-2780 over the minimap: MOVE to the point, no hovered object, attack_to unless the unit is
        /// already near hostiles, Ctrl forces attack-move, Alt plain move; added to PlayerInput's own pending lists so Shift
        /// chains and Z-nearest work across map and minimap clicks.</summary>
        void Order(Vector2Int px, Keyboard kb, Vector2 mp)
        {
            bool ctrl = kb != null && kb.ctrlKey.isPressed, alt = kb != null && kb.altKey.isPressed, shift = kb != null && kb.shiftKey.isPressed, z = kb != null && OzBindings.Held(OzAction.NearestOnly);   /* menu_exe_v1: bound key (Z) */
            var br = hud.Bridge; var pend = br?.Pending; var sel = hud.input.Selection;
            if (pend != null) OzShuttleQueueInput.Click(pend.Count == 0, shift);                           // 1.2 item 9 (DV135): a Shift click here is a Shift click of the queue, as on the map (the units' current order, a flying shuttle's route go in front)
            foreach (var u in sel)
            {
                var wp = ZWaypoint.Move(px.x, px.y, !(br?.NearHostiles(u) ?? false));
                if (W.IceLive || W.ColdSwimLive) OzIceObeyNote.Mark(W, ref wp);
                if (ctrl) wp.attackTo = true;
                if (alt) wp.attackTo = false;
                if (pend != null) { if (!pend.TryGetValue(u, out var l)) pend[u] = l = new List<ZWaypoint>(); l.Add(wp); }
                else W.SendWaypoints(hud.Player, u, new[] { wp });
            }
            br?.SetMarker(PxToGround(px));
            if (pend != null && !shift && !br.Flush(z, mp))
            {
                foreach (var kv in pend) W.SendWaypoints(hud.Player, kv.Key, kv.Value);
                pend.Clear();
            }
        }

        // ------------------------------------------------------------------ pings (guide 7.3)
        Ping NextPing()
        {
            foreach (var p in pings) if (!p.img.gameObject.activeSelf) return p;
            var im = Hud.Kit(MapRect, "Ping", "Bits/ring", new OzRect(0, 0, 10, 10), Color.white, Image.Type.Simple);
            im.rectTransform.anchorMin = im.rectTransform.anchorMax = Vector2.zero; im.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var n = new Ping { img = im }; pings.Add(n); return n;
        }

        void AddPing(Vector2 at, Color c, float r0, float r1, float dur, float delay)
        {
            var p = NextPing(); p.at = at; p.c = c; p.r0 = r0; p.r1 = r1; p.dur = dur; p.delay = delay; p.t0 = OzMotion.Now;
            p.img.rectTransform.anchoredPosition = at; p.img.rectTransform.sizeDelta = Vector2.one * r0 * 2f; p.img.color = new Color(c.r, c.g, c.b, 0f);
            p.img.gameObject.SetActive(true); p.img.rectTransform.SetAsLastSibling();
        }

        /// <summary>Under attack / territory lost: three ALERT rings 6 -> 34 u, 700 ms, 150 ms apart.</summary>
        public void PingAlert(int px, int py) { var at = PxToLocal(px, py); for (int i = 0; i < 3; i++) AddPing(at, OzUi.Alert, 6, 34, 0.7f, i * 0.15f); }
        /// <summary>New unit: one small INK ring 4 -> 16 u, 400 ms.</summary>
        public void PingNew(int px, int py) => AddPing(PxToLocal(px, py), OzUi.Ink, 4, 16, 0.4f, 0f);
        void PingOrder(Vector2Int px) => AddPing(PxToLocal(px.x, px.y), OzUi.Ink, 13, 3, 0.6f, 0f);

        void DrawPings()
        {
            float now = OzMotion.Now;
            foreach (var p in pings)
            {
                if (!p.img.gameObject.activeSelf) continue;
                float k = (now - p.t0 - p.delay) / Mathf.Max(0.01f, p.dur);
                if (k >= 1f || OzMotion.Reduced && k > 0.3f) { p.img.gameObject.SetActive(false); continue; }
                if (k < 0f) { p.img.color = new Color(p.c.r, p.c.g, p.c.b, 0f); continue; }
                float r = Mathf.Lerp(p.r0, p.r1, OzEase.OutCubic(k));
                p.img.rectTransform.sizeDelta = Vector2.one * r * 2f;
                p.img.color = new Color(p.c.r, p.c.g, p.c.b, 1f - k);
            }
        }

        // ------------------------------------------------------------------ camera frustum (Zod: yellow view rectangle; guide: 1.5 u AMBER polyline)
        static readonly Vector2[] Corners = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        readonly Vector2[] fr = new Vector2[4];
        /// <summary>The view frame as drawn: its four corners in the map picture's units (the screen's lower-left, lower-right,
        /// upper-right, upper-left corner on the ground).</summary>
        public Vector2[] Frame => fr;
        const float FrameReach = 3000f;                                                                   // free look: a corner ray is followed this far at most (m)
        void DrawFrustum()
        {
            var cam = hud.rts ? hud.rts.GetComponent<Camera>() : Camera.main; if (!cam) return;
            bool free = hud.rts && hud.rts.FreeLook;                                                    // free look (testing mode): the four corner rays meet the flat ground plane (y 0): a steady trapezoid at any heading and tilt
            for (int i = 0; i < 4; i++)
            {
                var ray = cam.ViewportPointToRay(new Vector3(Corners[i].x, Corners[i].y, 0));
                Vector3 g;
                if (free) g = ray.GetPoint(ray.direction.y < -1e-4f ? Mathf.Min(-ray.origin.y / ray.direction.y, FrameReach) : FrameReach);
                else if (!game.GroundPoint(ray, out g)) g = ray.GetPoint(300);
                var px = ZGame.WorldToPx(g);
                fr[i] = PxToLocal(px.x, px.y);
            }
            float w = OzPx.Line(1.5f), ws = OzPx.Line(3f);
            if (!free) OzCamEdge.KeepFrameBottom(fr, ws * 0.5f);                                                    // the camera may look past the lower map edge: the frame's lower line stays on the map's lower border (OzCamEdge.cs)
            for (int i = 0; i < 4; i++) { Line(frustumShade[i], fr[i], fr[(i + 1) % 4], ws); Line(frustum[i], fr[i], fr[(i + 1) % 4], w); }
        }

        static void Line(Image im, Vector2 a, Vector2 b, float w)
        {
            var d = b - a; var rt = im.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.sizeDelta = new Vector2(d.magnitude + w, w);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        // ------------------------------------------------------------------ rally routes on the map (amber diamonds, dotted green line)
        Image NextLine()
        {
            if (lineUsed >= linePool.Count) { var im = Hud.Img(MapRect, "RallyDot", OzUi.Go); im.rectTransform.anchorMin = im.rectTransform.anchorMax = Vector2.zero; im.rectTransform.pivot = new Vector2(0.5f, 0.5f); linePool.Add(im); }
            var r = linePool[lineUsed++]; r.gameObject.SetActiveFast(true); return r;
        }
        Image NextMark()
        {
            if (markUsed >= markPool.Count) { var im = Hud.Kit(MapRect, "RallyMark", "Minimap/mm_rally", new OzRect(0, 0, 8, 8), OzUi.Amber, Image.Type.Simple); im.rectTransform.anchorMin = im.rectTransform.anchorMax = Vector2.zero; im.rectTransform.pivot = new Vector2(0.5f, 0.5f); markPool.Add(im); }
            var r = markPool[markUsed++]; r.gameObject.SetActiveFast(true); return r;
        }

        readonly List<Vector2> pts = new List<Vector2>();
        void DrawRally()
        {
            lineUsed = markUsed = 0;
            var open = OzRallyMinimap.Factory(hud);                                                        // 1.4 rally_minimap: the armed rally tool's factory too (its menu is closed while it is armed)
            foreach (var b in W.Objects)
            {
                if (!b.IsProducer || b.Owner != hud.Player) continue;
                bool isOpen = b == open;
                var list = isOpen && hud.Rally && hud.Rally.PendingFor(b) is IReadOnlyList<ZWaypoint> pend && pend.Count > 0 ? pend : (IReadOnlyList<ZWaypoint>)b.RallyPoints;
                if (list.Count == 0) continue;
                float alpha = isOpen ? 1f : 0.5f;
                pts.Clear();
                if (b.GetCreationMovePoint(out int ex, out int ey)) pts.Add(PxToLocal(ex, ey));
                for (int wi = 0; wi < list.Count; wi++) { var w = list[wi]; pts.Add(PxToLocal(w.x, w.y)); }     // index loop: no boxed enumerator per frame
                for (int i = 1; i < pts.Count; i++)
                {
                    var a = pts[i - 1]; var c = pts[i]; float len = Vector2.Distance(a, c);
                    for (float s = 2f; s < len - 2f; s += 4f)
                    {
                        var d = NextLine(); d.color = OzUi.A(OzUi.Go, 0.5f * alpha);
                        d.rectTransform.anchoredPosition = Vector2.Lerp(a, c, s / len); d.rectTransform.sizeDelta = new Vector2(1.2f, 1.2f);
                    }
                }
                for (int i = 1; i < pts.Count; i++)
                {
                    var mk = NextMark(); mk.color = OzUi.A(OzUi.Amber, alpha);
                    mk.rectTransform.anchoredPosition = pts[i]; float s = i == pts.Count - 1 ? 8f : 6f; mk.rectTransform.sizeDelta = new Vector2(s, s);
                }
            }
            // 1.4 rally_minimap: the rally tool armed and the pointer over the map picture: a ghost mark there and the dotted line to it from the
            // route's end (or the door), as the map's ghost flag.
            Vector2Int gp = default;
            bool ghost = OzRallyMinimap.Ghost(hud.Rally && hud.Rally.Armed, PointerOverMap) && open != null && ScreenToPx(hud.Pointer, out gp);
            RallyGhostShown = ghost;
            if (ghost)
            {
                var groute = hud.Rally.PendingFor(open) ?? (IReadOnlyList<ZWaypoint>)open.RallyPoints;
                var gat = PxToLocal(gp.x, gp.y);
                Vector2 gtail = groute.Count > 0 ? PxToLocal(groute[groute.Count - 1].x, groute[groute.Count - 1].y) : open.GetCreationMovePoint(out int gx, out int gy) ? PxToLocal(gx, gy) : gat;
                float glen = Vector2.Distance(gtail, gat);
                for (float s = 2f; s < glen - 2f; s += 4f)
                {
                    var d = NextLine(); d.color = OzUi.A(OzUi.Go, 0.3f);
                    d.rectTransform.anchoredPosition = Vector2.Lerp(gtail, gat, s / glen); d.rectTransform.sizeDelta = new Vector2(1.2f, 1.2f);
                }
                var gm = NextMark(); gm.color = OzUi.A(OzUi.Amber, 0.5f);
                gm.rectTransform.anchoredPosition = gat; gm.rectTransform.sizeDelta = new Vector2(8f, 8f);
            }
            for (int i = lineUsed; i < linePool.Count; i++) linePool[i].gameObject.SetActiveFast(false);
            for (int i = markUsed; i < markPool.Count; i++) markPool[i].gameObject.SetActiveFast(false);
        }

        void OnDestroy() { if (tex) Destroy(tex); }
    }
}
