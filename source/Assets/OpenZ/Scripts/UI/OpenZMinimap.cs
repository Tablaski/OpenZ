using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ
{
                 
                                                                                                                         
                                                                                                                        
                                                                                                                                
                                                                                                                               
                                                                                                                               
                                                                                                               
                                                                                                                     
                                                                                                                           
                                                                                                                               
                                                                                                                                                    
                                                                                                                                                        
                  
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
        RectTransform panel, markers; RawImage img; Texture2D tex;
        Color32[] terrain, baseBuf, prevBase, buf;
        int k, tw, th, mw, mh;
        int k0 = 4, ek = 1;                                                                                                                                           
        int[] tileZone; Team[] shownOwners;
        bool[] tinting;
        // Indices of the bottom-left texel of each tile which is changing hands.
        readonly List<int> tintTiles = new List<int>();
        // Unit, flag and structure markers are separate UI sprites. The terrain
        // image only needs a new upload when these decorations or its tint change.
        struct Stamp
        {
            public int kind, x, y, w, h;
            public bool Same(Stamp b) => kind == b.kind && x == b.x && y == b.y && w == b.w && h == b.h;
        }
        readonly List<Stamp> decoration = new List<Stamp>();
        float renderedBlend = -1;
        /// <summary>NB41 view rule (DV-view, parity report): enemy unit dots only while the player owns an intact radar.
        /// PlayerPrefs oz_radar_dots 0 = always show them (the old minimap).</summary>
        public static bool RadarRule { get { if (radarRule < 0) radarRule = PlayerPrefs.GetInt("oz_radar_dots", 1); return radarRule == 1; } set => radarRule = value ? 1 : 0; }
        static int radarRule = -1;
        public static bool HasRadar { get; private set; }
        float nextRefresh, zoneBlendAt = -10f;
        Canvas mapCanvas;
        bool deferredMap, deferredObjects;
        readonly Image[] frustum = new Image[4], frustumShade = new Image[4];
        readonly List<Image> linePool = new List<Image>(); int lineUsed;
        readonly List<Image> markPool = new List<Image>(); int markUsed;
                                                                              
                                                                                
        sealed class MapMarker
        {
            public Image image;
            public string rel;
            public Vector2 position, size;
        }
        readonly List<MapMarker> unitPool = new List<MapMarker>(); int unitUsed;
        readonly List<MapMarker> bldPool = new List<MapMarker>(); int bldUsed;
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
            k0 = Mathf.Clamp(Mathf.CeilToInt(360f / Mathf.Max(mw, mh)), 2, 5);                                                                                 
                                                                                                                                          
                                                                                                                                      
                                                                                                                            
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
            mapCanvas = panel.gameObject.AddComponent<Canvas>();                                                   // nested canvas: per-frame frustum updates rebuild only this panel
                                                                                                                         
            string lvl = OzFrontier.Added(game.level) ? OzFrontier.Tag(game.level) : OzDesert.IsNew(game.level) ? OzDesert.Label(game.level) : game.level == "L01" ? "L01 · VIRGIN SOLDIERS" : game.level == OzCity.Finale ? "L20 · Z" : game.level == "L17" ? "L17 · CAR PARK" : OzCity.IsBridgeGame(game.level) ? OzCity.BridgeGameLabel : game.level == "L16" ? "L16 · JUNGLE" : game.level == "L02" ? "L02 · PSYCHOS" : OzVolcanic.Is(game.level) ? OzVolcanic.Label(game.level) : OzWinter.Is(game.level) ? OzWinter.OperationLabel : game.level;
            // mm_frame has a baked 8-unit north marker at the centre of its top band.
            // Keep the full cap height where possible, first reducing tracking on long names.
            float titleWidth = fr.w * .5f - OzLayout.MinimapTitleX - 11f;
            var levelTitle = Hud.Label(panel, "Level", lvl, 10, OzUi.Muted, .16f, OzStyle.Plain);
            if (levelTitle.WidthAt(lvl) > titleWidth) levelTitle.Tracking = .055f;
            levelTitle.At(OzLayout.MinimapTitleX, OzLayout.MinimapLevelY, OzH.L, false, titleWidth);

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
            tinting = new bool[W.Zones.Count];
            tintTiles.Clear(); decoration.Clear(); renderedBlend = -1; zoneBlendAt = -10f;
            RebuildZones(true, false);
            System.Array.Copy(baseBuf, prevBase, baseBuf.Length);
            RefreshObjects();
        }

        // ------------------------------------------------------------------ terrain (once)
        struct Pal { public Color32 ground, road, water, deep, cliff, cliffDark; public bool plates; }
                                                                                                                                                         
                                                                                                                                                        
        public static readonly Color32 L18Water = new Color32(47, 46, 47, 255), L18Deep = new Color32(38, 37, 38, 255);
        Pal Palette()
        {
            if (OzCity.IsBridgeGame(game.level))                                                              // fixes_r5 (A1): level 18 = level 17's city colours with its own water
                return new Pal { ground = new Color32(86, 86, 84, 255), road = new Color32(118, 116, 110, 255), water = L18Water, deep = L18Deep,
                                 cliff = new Color32(172, 168, 158, 255), cliffDark = new Color32(138, 134, 126, 255), plates = true };
            if (OzCity.Is(game.level))                                                                                                                   
                return new Pal { ground = new Color32(86, 86, 84, 255), road = new Color32(118, 116, 110, 255), water = new Color32(92, 104, 58, 255),
                                 deep = new Color32(70, 82, 44, 255), cliff = new Color32(172, 168, 158, 255), cliffDark = new Color32(138, 134, 126, 255), plates = true };
            if (game.level == "L16" || OzFrontier.Grove(game.level))
                return new Pal { ground = new Color32(104, 122, 54, 255), road = new Color32(124, 122, 116, 255), water = new Color32(110, 96, 50, 255),
                                 deep = new Color32(86, 74, 38, 255), cliff = new Color32(132, 104, 70, 255), cliffDark = new Color32(104, 80, 52, 255), plates = false };
            if (OzVolcanic.Is(game.level))                                                                    // level 7: ash and grey rock; lava tiles in lava orange (BakeTerrain)
                return new Pal { ground = OzVolcanic.MiniGround, road = OzVolcanic.MiniRoad, water = new Color32(78, 168, 160, 255),
                                 deep = new Color32(56, 128, 128, 255), cliff = OzVolcanic.MiniCliff, cliffDark = OzVolcanic.MiniCliffDark, plates = false };
            if (OzWinter.Is(game.level) || OzFrontier.Polar(game.level))   // 1.6 kit l10_route (level 10 The Wall): snow, packed-snow roads, ice blue water, grey rock
                return new Pal { ground = OzWinter.MiniGround, road = OzWinter.MiniRoad, water = OzWinter.MiniWater, deep = OzWinter.MiniDeep, cliff = OzWinter.MiniCliff, cliffDark = OzWinter.MiniCliffDark, plates = false };
            return new Pal { ground = new Color32(158, 120, 80, 255), road = new Color32(126, 124, 118, 255), water = new Color32(78, 168, 160, 255),   // Z level 2; turquoise water like the 3D river
                             deep = new Color32(56, 128, 128, 255), cliff = new Color32(190, 136, 86, 255), cliffDark = new Color32(158, 106, 64, 255), plates = false };
        }

        static float Hash(int x, int y) { unchecked { int h = x * 374761393 + y * 668265263; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 1023) / 1023f; } }

        void BakeTerrain()
        {
            var p = Palette();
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
                            if (solid && !lava && !p.plates && (((ty * k + sy) * k0 / k) % 3 == 0)) q = p.cliffDark;                                             
                            if (p.plates && (sx < ek || sy < ek) && cls == ZClass.Ground) q = Mul(q, 0.9f);        // riveted concrete plates
                            float f = n;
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

                                                                                                                                         
        void RebuildZones(bool initial, bool interrupted)
        {
            for (int i = 0; i < W.Zones.Count; i++)
            {
                var owner = W.Zones[i].Owner;
                tinting[i] = !initial && ((interrupted && tinting[i]) || owner != shownOwners[i]);
                shownOwners[i] = owner;
            }
            tintTiles.Clear();
            if (initial) System.Array.Copy(terrain, baseBuf, terrain.Length);
            for (int ty = 0; ty < mh; ty++)
                for (int tx = 0; tx < mw; tx++)
                {
                    int z = tileZone[ty * mw + tx]; if (z < 0) continue;
                    if (!initial)
                    {
                        if (!tinting[z]) continue;
                        tintTiles.Add(Idx(tx * k, ty * k + k - 1));
                    }
                    var owner = shownOwners[z];
                    if (owner == Team.Neutral)
                    {
                        if (!initial) for (int row = 0; row < k; row++)
                        {
                            int start = Idx(tx * k, ty * k + row);
                            System.Array.Copy(terrain, start, baseBuf, start, k);
                        }
                        continue;
                    }
                    var tc = TeamColors.Of(owner); var edge = OzUi.Mark(owner);
                    bool eN = ZoneAt(tx, ty - 1) != z, eS = ZoneAt(tx, ty + 1) != z, eW = ZoneAt(tx - 1, ty) != z, eE = ZoneAt(tx + 1, ty) != z;
                    for (int sy = 0; sy < k; sy++)
                        for (int sx = 0; sx < k; sx++)
                        {
                            int i = Idx(tx * k + sx, ty * k + sy);
                            bool border = (eN && sy < ek) || (eS && sy >= k - ek) || (eW && sx < ek) || (eE && sx >= k - ek);
                            baseBuf[i] = border ? Mix(terrain[i], edge, 0.85f) : Mix(terrain[i], tc, zoneTint);
                        }
                }
        }
        int ZoneAt(int tx, int ty) => tx < 0 || ty < 0 || tx >= mw || ty >= mh ? -1 : tileZone[ty * mw + tx];

                                                                                                               
        public void FlashZones() => nextRefresh = 0f;

        // ------------------------------------------------------------------ objects (refreshHz)
        void BlendTiles(Color32[] result, float fraction)
        {
            foreach (int start in tintTiles)
                for (int r = start; r < start + k * tw; r += tw)
                    for (int i = r; i < r + k; i++)
                        result[i] = Color32.Lerp(prevBase[i], baseBuf[i], fraction);
        }

        bool ReadDecorations()
        {
            bool changed = false;
            int n = 0;
            foreach (var o in W.Objects)
            {
                int kind;
                if (o.Kind == ZKind.Building)
                {
                    if (!o.IsBridge || o.Destroyed) continue;
                    kind = 1;
                }
                else
                {
                    if (o.Kind != ZKind.MapItem || o.Destroyed || o.KillAt >= 0) continue;
                    if (o.Type == "grenades") kind = 2;
                    else if (o.IsDestroyableImpass) kind = 3;
                    else continue;
                }
                var item = new Stamp { kind = kind, x = o.LocX, y = o.LocY, w = o.WidthPix, h = o.HeightPix };
                if (n == decoration.Count) { changed = true; decoration.Add(item); }
                else if (!item.Same(decoration[n])) { changed = true; decoration[n] = item; }
                n++;
            }
            if (n < decoration.Count) { changed = true; decoration.RemoveRange(n, decoration.Count - n); }
            return changed;
        }

        // Keep ownership transitions on their original clock even when no
        // minimap pixels are being displayed. This includes interrupted blends.
        bool AdvanceOwners()
        {
            bool zonesChanged = false;
            for (int i = 0; i < W.Zones.Count; i++) if (W.Zones[i].Owner != shownOwners[i]) { zonesChanged = true; break; }
            if (zonesChanged)
            {
                float kb = Mathf.Clamp01((OzMotion.Now - zoneBlendAt) / 0.3f);
                // Interrupted captures restart at the exact in-between colours,
                // including tiles belonging to a different recent capture.
                if (kb < 1f) BlendTiles(prevBase, kb);
                else System.Array.Copy(baseBuf, prevBase, baseBuf.Length);
                RebuildZones(false, kb < 1f);
                zoneBlendAt = OzMotion.Now;
            }
            return zonesChanged;
        }

        void RefreshGround() => PaintGround(AdvanceOwners());

        void PaintGround(bool zonesChanged)
        {
            float blend = OzMotion.Reduced ? 1f : Mathf.Clamp01((OzMotion.Now - zoneBlendAt) / 0.3f);
            if (!ReadDecorations() && !zonesChanged && renderedBlend == blend) return;
            System.Array.Copy(baseBuf, buf, buf.Length);
            if (blend < 1f) BlendTiles(buf, blend);
            var stone = Mul(Palette().ground, 0.72f);
            foreach (var d in decoration)
            {
                if (d.kind == 1) Rect(d.x, d.y, d.w, d.h, new Color32(132, 118, 96, 255), 1f, 0);
                else if (d.kind == 2) Rect(d.x, d.y, d.w, d.h, OzUi.AmberHi, 0.7f, 1, OzUi.GM950);
                else Rect(d.x, d.y, d.w, d.h, stone, 0.9f, 0);
            }
            tex.SetPixelData(buf, 0);
            tex.Apply(false);
            renderedBlend = blend;
        }

        void RefreshObjects()
        {
            RefreshGround();
            PaintMarkers(true);
        }

        void PaintMarkers(bool refreshRadar)
        {
            var sel = hud.input.Selection;

                                                                                                                       
            int prevBuildings = bldUsed, prevUnits = unitUsed;
            bldUsed = unitUsed = 0;
            bool radar = refreshRadar ? !RadarRule : HasRadar;
            var bounds = MapRect.rect;
            foreach (var o in W.Objects)
            {
                if (refreshRadar && !radar && o.Kind == ZKind.Building && o.Type == "radar" && !o.Destroyed && o.Owner == hud.Player) radar = true;
                if (o.Kind == ZKind.Building && !o.IsBridge)
                {
                    var c = o.Destroyed ? new Color32(58, 56, 52, 255) : (Color32)(o.Owner == Team.Neutral ? (Color)OzUi.Neutral : OzUi.Mark(o.Owner));
                    var a = PxInRect(o.LocX + o.WidthPix * 0.1f, o.LocY + o.HeightPix * 0.1f, bounds);
                    var b = PxInRect(o.LocX + o.WidthPix * 0.9f, o.LocY + o.HeightPix * 0.9f, bounds);
                    PlaceMarker(bldPool, bldUsed++, prevBuildings, "Building", "Minimap/mm_building", c,
                        new Vector2(a.x, b.y), new Vector2(Mathf.Max(4f, b.x - a.x), Mathf.Max(4f, a.y - b.y)));
                }
                else if (o.Kind == ZKind.MapItem && o.Type == "flag" && !o.Destroyed)
                {
                    var c = o.Owner == Team.Neutral ? (Color)OzUi.Ink2 : OzUi.Mark(o.Owner);
                    var p = PxInRect(o.CenterX, o.CenterY, bounds);
                    PlaceMarker(bldPool, bldUsed++, prevBuildings, "Flag", "Minimap/mm_flag", c,
                        p + new Vector2(-2f, 0f), new Vector2(8, 9));
                }
            }
                                                                                                                               
            // Zod the radar has no effect, bradar.cpp: a view-only rule, listed in the parity report). Buildings, flags and zones
            // stay (map knowledge); enemy robots, vehicles and cannons need an intact radar of ours.
#if UNITY_EDITOR // Probe701
            if(!Probe701Fixture)
#endif // Probe701
            HasRadar = radar;
            foreach (var o in OzViewLoops.MinimapUnits ? W.UnitObjects : W.Objects)   // 1.6 kit perf16_viewloops: the units of Objects in the same order (Sim/ZWorld.PerfRules.cs); off = every object
            {
                if (!o.IsUnit || o.Destroyed || o.KillAt >= 0) continue;
                if (!radar && o.Owner != hud.Player && o.Owner != Team.Neutral) continue;
                if (OzFogOfWar.Covers(o)) continue;   // 1.4 fog_hover_leak (View/OzFogOfWar.cs Covers): no dot for a unit the fog hides (the soft cover let it show through)
                bool selected = o.Owner == hud.Player && sel.Contains(o.Leader ?? o);
                string rel = o.Kind == ZKind.Robot ? "Minimap/mm_unit" : o.Kind == ZKind.Vehicle ? "Minimap/mm_vehicle" : "Minimap/mm_cannon";
                float sz = o.Kind == ZKind.Robot ? 5f : o.Kind == ZKind.Vehicle ? 6f : 5f;
                var p = PxInRect((float)o.PosX + o.WidthPix * 0.5f, (float)o.PosY + o.HeightPix * 0.5f, bounds);
                if (selected) PlaceMarker(unitPool, unitUsed++, prevUnits, "Select", "Minimap/mm_select", OzUi.Ink, p, new Vector2(9, 9));
                PlaceMarker(unitPool, unitUsed++, prevUnits, "Unit", rel, OzUi.Mark(o.Owner), p, new Vector2(sz, sz));
            }
            // Only the slots leaving the visible prefix need deactivation.
            for (int i = bldUsed; i < prevBuildings; i++) bldPool[i].image.gameObject.SetActiveFast(false);
            for (int i = unitUsed; i < prevUnits; i++) unitPool[i].image.gameObject.SetActiveFast(false);
        }

        void PlaceMarker(List<MapMarker> pool, int index, int previous, string name, string rel,
                         Color color, Vector2 position, Vector2 size)
        {
            if (index >= pool.Count)
            {
                var im = Hud.Img(markers, name, Color.white);
                im.rectTransform.anchorMin = im.rectTransform.anchorMax = Vector2.zero;
                pool.Add(new MapMarker { image = im });
            }
            var marker = pool[index];
            var r = marker.image;
            bool newRole = marker.rel != rel;
            if (newRole)
            {
                // OzKit holds one cached sprite per path. The same slot can
                // become a building or a flag, a selection ring or a unit dot.
                marker.rel = rel;
                var sprite = OzKit.GetSprite(rel);
                bool building = rel == "Minimap/mm_building";
                if (r.sprite != sprite)
                {
                    r.sprite = sprite;
                    r.type = building && sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                }
                r.rectTransform.pivot = building ? Vector2.zero : new Vector2(0.5f, 0.5f);
            }
            if (index >= previous) r.gameObject.SetActiveFast(true);
            if (r.color != color) r.color = color;
            if (newRole || !marker.position.Equals(position))
            {
                marker.position = position;
                r.rectTransform.anchoredPosition = position;
            }
            if (newRole || !marker.size.Equals(size))
            {
                marker.size = size;
                r.rectTransform.sizeDelta = size;
            }
        }

        /// <summary>Zod px rectangle scaled by `shrink` around its centre (Zod draws 80 %), filled, with an optional outline.</summary>
        void Rect(int px, int py, int w, int h, Color fill, float shrink, int outline, Color edge = default, int minPx = 1)
        {
            outline *= ek; minPx *= ek;                                                                                                         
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
        public Vector2 PxToLocal(float px, float py) => PxInRect(px, py, MapRect.rect);

        Vector2 PxInRect(float px, float py, UnityEngine.Rect r)
            => new Vector2(px / W.Map.WidthPix * r.width, (1 - py / W.Map.HeightPix) * r.height);

        Vector3 PxToGround(Vector2Int px) { var p = ZGame.PxToWorld(px.x, px.y); p.y = game.GroundY(p.x, p.z); return p; }

        // ------------------------------------------------------------------ frame
        static readonly int NightId = Shader.PropertyToID("_OZNight");
        void Update()
        {
                                                                                                                           
            if (img) { float n = Mathf.Clamp01(Shader.GetGlobalFloat(NightId)); float k = Mathf.Lerp(1f, 0.62f, n); img.color = new Color(k, k, k * 1.04f, 1f); }
            if (hud == null || W == null || !MapRect) return;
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
                // 1.4 rally_minimap: selected units take their order first (as on the map); else the rally tool's factory (OpenZRallyPoints.Building:
                // armed, the one it was armed for, the menu closed; else the open menu's) gets the point, Shift = one more point of a route
                if (OzSelect16.RightForMenu(hud.input.Selection.Count)) { hud.Rally.AddPoint(px.x, px.y, shift); PingOrder(px); }   // 1.6 kit select16_building: the open menu owns the right-click (View/OzSelect16.cs)
                else {
                var act = OzRallyMinimap.RightClick(hud.input.Selection.Count, hud.Rally && hud.Rally.Building != null);
                if (act == OzRallyMinimap.RightAct.Order) { Order(px, kb, mp); PingOrder(px); }
                else if (act == OzRallyMinimap.RightAct.Rally) { hud.Rally.AddPoint(px.x, px.y, shift); PingOrder(px); }
                }
            }

#if UNITY_EDITOR // Probe701
            Probe701Tick(false,false);
        }
        internal bool Probe701Fixture;
        internal void Probe701Release(){ if(tex){Destroy(tex);tex=null;} }
        internal string Probe701Test()
        {
            DrawMap(true);
            if(!Probe701Fixture || unitUsed<1 || bldUsed<1 || !mapCanvas || !mapCanvas.isActiveAndEnabled ||
               mapCanvas.rootCanvas!=hud.Canvas || hud==OpenZHud.I || game!=ZGame.I || !game || game.paused)
                throw new System.InvalidOperationException("Map fixture not representative");
            int actors=unitUsed,places=bldUsed;
            var mark=unitPool[0];
            var expected=mark.position;
            int frame=Time.frameCount;
            for(int i=0;i<3;i++)
            {
                hud.SetVisible(false);
                var stale=new Vector2(-72,-102);
                mark.image.rectTransform.anchoredPosition=mark.position=stale;
                renderedBlend=drawnWidth=-1;
                nextRefresh=0;
                Probe701Tick(true,false);
                if(!deferredMap || !deferredObjects || renderedBlend>=0 || drawnWidth>=0 || !mark.position.Equals(stale))
                    throw new System.InvalidOperationException($"Hidden map missed deferral root={mapCanvas.rootCanvas==hud.Canvas} active={mapCanvas.isActiveAndEnabled}");
                if(i==0)hud.SetVisible(true);
                else Probe701Tick(i==1,i==1); // glide out, then abrupt view exit
                if(Time.frameCount!=frame || deferredMap || deferredObjects || renderedBlend<0 || drawnWidth<=0 ||
                   actors!=unitUsed || places!=bldUsed || !expected.Equals(mark.position) ||
                   mark.image.rectTransform.anchoredPosition!=expected || !mark.image.gameObject.activeSelf)
                    throw new System.InvalidOperationException("Late or incomplete minimap return "+i);
                if(i!=0)hud.SetVisible(true);
            }
            return $"frame={frame} returns=3 actors={actors} places={places} frustum={drawnWidth}";
        }
        void Probe701Tick(bool active,bool glide)
        {
#endif // Probe701
            bool due = Time.unscaledTime >= nextRefresh || OzMotion.Now - zoneBlendAt < 0.35f;
            if (due) nextRefresh = Time.unscaledTime + 1f / Mathf.Max(1f, refreshHz);
#if UNITY_EDITOR // Probe701
            if (!hud.hudVisible && hud.Canvas && !hud.Canvas.enabled &&
                (Probe701Fixture ? active : OzFpsView.On) && !(Probe701Fixture ? glide : OzFpsFeel.Gliding) &&
#else // Probe701
            if (!hud.hudVisible && hud.Canvas && !hud.Canvas.enabled && OzFpsView.On && !OzFpsFeel.Gliding &&
#endif // Probe701
                !OzUeHooks.Active && game && !game.paused && mapCanvas && !mapCanvas.overrideSorting &&
                (mapCanvas.rootCanvas == hud.Canvas || !mapCanvas.isActiveAndEnabled))
            {
                deferredMap = true;
                if (due)
                {
                    if (AdvanceOwners()) renderedBlend = -1f;
                    bool radar = !RadarRule;
                    if (!radar)
                        foreach (var o in W.Objects)
                            if (o.Kind == ZKind.Building && o.Type == "radar" && !o.Destroyed && o.Owner == hud.Player)
                            { radar = true; break; }
#if UNITY_EDITOR // Probe701
            if(!Probe701Fixture)
#endif // Probe701
                    HasRadar = radar;
                    deferredObjects = true;
                }
            }
            else DrawMap(due);
            DrawPings();
        }

        void DrawMap(bool due)
        {
            if (due) RefreshObjects();
            else if (deferredObjects) { PaintGround(false); PaintMarkers(false); }
            deferredObjects = deferredMap = false;
            DrawFrustum();
            DrawRally();
        }

        // A direct return, F10 or pause exit can enable the canvas after Update.
        // Recreate any skipped presentation before the newly visible frame draws.
        internal void RestoreHiddenMap()
        {
            if (deferredMap && hud && MapRect && W != null && game) DrawMap(false);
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
                var wp = ZWaypoint.Move(px.x, px.y, !(br?.NearHostiles(u) ?? false)); OzIceObeyNote.Mark(W, ref wp); /* 1.6 kit l10_ice_orders (N36): Sim/ZWorld.IceObey.cs */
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
        readonly Vector2[] drawnFrame = new Vector2[4];
        float drawnWidth = -1, drawnShade = -1;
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
            bool changed = w != drawnWidth || ws != drawnShade;
            for (int i = 0; i < 4; ++i) changed |= !fr[i].Equals(drawnFrame[i]);
            if (!changed) return;
            drawnWidth = w; drawnShade = ws;
            for (int i = 0; i < 4; ++i) drawnFrame[i] = fr[i];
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

        // ------------------------------------------------------------------ rally routes on the map (AMBER diamonds, dotted INK line)
        Image NextLine()
        {
            if (lineUsed >= linePool.Count) { var im = Hud.Img(MapRect, "RallyDot", OzUi.Ink); im.rectTransform.anchorMin = im.rectTransform.anchorMax = Vector2.zero; im.rectTransform.pivot = new Vector2(0.5f, 0.5f); linePool.Add(im); }
            var r = linePool[lineUsed++]; r.gameObject.SetActiveFast(true); return r;
        }
        Image NextMark()
        {
            if (markUsed >= markPool.Count) { var im = Hud.Kit(MapRect, "RallyMark", "Minimap/mm_rally", new OzRect(0, 0, 8, 8), OzUi.Amber, Image.Type.Simple); im.rectTransform.anchorMin = im.rectTransform.anchorMax = Vector2.zero; im.rectTransform.pivot = new Vector2(0.5f, 0.5f); markPool.Add(im); }
            var r = markPool[markUsed++]; r.gameObject.SetActiveFast(true); return r;
        }

        // Cache the inputs to the pooled route drawing. Actual positions are compared,
        // including the producer exit and uncommitted points. Mutating a route in place,
        // changing selection or resizing the map must still repaint immediately.
        struct Route
        {
            internal int start, end;
            internal bool selected;
        }
        readonly List<Route> routes = new List<Route>(16);
        readonly List<Vector2> pts = new List<Vector2>(64);
        int pointCount, routeCount;
        bool routeChanged;

        void RoutePoint(int x, int y)
        {
            Vector2 value = PxToLocal(x, y);
            if (pointCount >= pts.Count) { pts.Add(value); routeChanged = true; }
            else if (!pts[pointCount].Equals(value)) { pts[pointCount] = value; routeChanged = true; }
            pointCount++;
        }

        void DrawRally()
        {
            int oldPoints = pointCount, oldRoutes = routeCount;
            routeChanged = false;
            pointCount = routeCount = 0;
            var open = OzRallyMinimap.Factory(hud);                                                        // 1.4 rally_minimap: the armed rally tool's factory too (its menu is closed while it is armed)
            foreach (var b in W.Objects)
            {
                if (!b.IsProducer || b.Owner != hud.Player) continue;
                bool isOpen = b == open;
                var list = isOpen && hud.Rally && hud.Rally.PendingFor(b) is IReadOnlyList<ZWaypoint> pend && pend.Count > 0 ? pend : (IReadOnlyList<ZWaypoint>)b.RallyPoints;
                if (list.Count == 0) continue;
                var route = new Route { start = pointCount, selected = isOpen };
                if (b.GetCreationMovePoint(out int ex, out int ey)) RoutePoint(ex, ey);
                for (int wi = 0; wi < list.Count; wi++) { var w = list[wi]; RoutePoint(w.x, w.y); }
                route.end = pointCount;
                if (routeCount == routes.Count) { routes.Add(route); routeChanged = true; }
                else
                {
                    var prev = routes[routeCount];
                    if (prev.selected != isOpen || prev.start != route.start || prev.end != pointCount)
                    { routes[routeCount] = route; routeChanged = true; }
                }
                routeCount++;
            }
            Vector2Int gp = default;
            bool ghost = OzRallyMinimap.Ghost(hud.Rally && hud.Rally.Armed, PointerOverMap) && open != null && ScreenToPx(hud.Pointer, out gp);
            if (!ghost && !RallyGhostShown && !routeChanged && oldPoints == pointCount && oldRoutes == routeCount) return;

            lineUsed = markUsed = 0;
            for (int ri = 0; ri < routeCount; ri++)
            {
                var route = routes[ri];
                float alpha = route.selected ? 1f : 0.5f;
                for (int i = route.start + 1; i < route.end; i++)                                                        // 1 u dotted INK 50 % line
                {
                    var a = pts[i - 1]; var c = pts[i]; float len = Vector2.Distance(a, c);
                    for (float s = 2f; s < len - 2f; s += 4f)
                    {
                        var d = NextLine(); d.color = OzUi.A(OzUi.Ink, 0.5f * alpha);
                        d.rectTransform.anchoredPosition = Vector2.Lerp(a, c, s / len); d.rectTransform.sizeDelta = new Vector2(1.2f, 1.2f);
                    }
                }
                for (int i = route.start + 1; i < route.end; i++)
                {
                    var mk = NextMark(); mk.color = OzUi.A(OzUi.Amber, alpha);
                    mk.rectTransform.anchoredPosition = pts[i]; float s = i == route.end - 1 ? 8f : 6f; mk.rectTransform.sizeDelta = new Vector2(s, s);
                }
            }
            // 1.4 rally_minimap: the rally tool armed and the pointer over the map picture: a ghost mark there and the dotted line to it from the
            // route's end (or the door), as the map's ghost flag; amber 50 %, the line INK 30 %
            RallyGhostShown = ghost;
            if (ghost)
            {
                var groute = hud.Rally.PendingFor(open) ?? (IReadOnlyList<ZWaypoint>)open.RallyPoints;
                var gat = PxToLocal(gp.x, gp.y);
                Vector2 gtail = groute.Count > 0 ? PxToLocal(groute[groute.Count - 1].x, groute[groute.Count - 1].y) : open.GetCreationMovePoint(out int gx, out int gy) ? PxToLocal(gx, gy) : gat;
                float glen = Vector2.Distance(gtail, gat);
                for (float s = 2f; s < glen - 2f; s += 4f)
                {
                    var d = NextLine(); d.color = OzUi.A(OzUi.Ink, 0.3f);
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
