using System;
using System.Collections.Generic;
using OpenZ.Replay;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpenZ.Multiplayer
{
    [Flags]
    internal enum MapLayer
    {
        Ownership = 1, Numbers = 2, Health = 4, Damaged = 8, Orders = 16, Ranges = 32,
        Idle = 64, IdleTime = 128, Fog = 256, FortHealth = 512, ProductionTime = 1024, Product = 2048,
        FortTurrets = 4096, Guns = 8192, Buildings = 16384, Vehicles = 32768, Robots = 65536,
        Labels = FortTurrets | Guns | Buildings | Vehicles | Robots
    }

    // The recording contains world samples, not the live player's visibility texture.
    internal sealed class AnalysisFog
    {
        internal readonly HashSet<int> Hidden = new();
        readonly HashSet<int> allies = new();
        readonly Dictionary<int, (int x, int y, int radius)> stamps = new();
        OzFowMask mask;
        Texture2D texture;
        byte[] opacity;
        int previous = -1, player;
        bool active;

        internal static bool Available(AnalysisRecording data)
        {
            var rules = data.Info.battle;
            return rules != null && (rules.campaignFog || rules.radarFogActive ||
                Enum.TryParse<RadarLossRule>(rules.radarLoss, out var rule) && ZBattleSight.RadarFog(rule) &&
                (ZBattleSight.MapHasRadar(data.Map) || Array.Exists(data.Frames[0].objects, u => u.type == "radar")));
        }

        internal bool Covers(float x, float y) => active && mask.TargetAtPx((int)x, (int)y) < OzFowMask.Revealed;

        internal void Release()
        {
            if (texture) UnityEngine.Object.Destroy(texture);
            texture = null;
            mask = null;
            opacity = null;
            Hidden.Clear();
            stamps.Clear();
            player = 0;
            previous = -1;
            active = false;
        }

        internal void Sample(AnalysisRecording data, int index, int team)
        {
            if (team == 0)
            {
                if (player != 0) Release();
                return;
            }
            if (previous == index && player == team) return;
            var map = data.Map;
            var rules = data.Info.battle;
            var frame = data.Frames[index];
            if (mask == null)
            {
                mask = new OzFowMask(map.width * 16, map.height * 16);
                opacity = new byte[mask.Target.Length];
                texture = new Texture2D(mask.W, mask.H, TextureFormat.Alpha8, false)
                    { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            }
            if (player != team)
            {
                player = team;
                previous = -1;
                allies.Clear();
                allies.Add(team);
                foreach (var seat in rules.seats ?? Array.Empty<DebugBattleSeat>())
                    if (seat?.team == AnalysisRecording.Side(team) && seat.allies != null)
                        foreach (var name in seat.allies)
                            if (Enum.TryParse<Team>(name, true, out var side) && (int)side is >= 1 and <= 8)
                                allies.Add((int)side);
            }
            Hidden.Clear();
            active = rules.campaignFog || !Array.Exists(frame.objects,
                u => u.type == "radar" && !u.destroyed && allies.Contains(u.owner));
            if (!active) { previous = index; return; }
            if (!rules.campaignFog || index < previous || previous < 0)
            {
                mask.Clear();
                stamps.Clear();
                previous = -1;
            }
            if (!rules.campaignFog)
            {
                for (int i = 0; i < frame.territoryOwners.Length && i < (map.zones?.Count ?? 0); i++)
                {
                    if (!allies.Contains(frame.territoryOwners[i])) continue;
                    var z = map.zones[i];
                    if (z == null) continue;
                    int left = mask.CellX(z.x * 16), right = mask.CellX((z.x + z.w) * 16 - 1);
                    int bottom = mask.CellY((z.y + z.h) * 16 - 1);
                    for (int y = mask.CellY(z.y * 16); y <= bottom; y++)
                        for (int x = left; x <= right; x++) mask.Target[y * mask.W + x] = 255;
                }
            }
            // Campaign exploration accumulates. Rebuild only on rewind or a change of side.
            for (int i = rules.campaignFog ? previous + 1 : index; i <= index; i++)
            foreach (var u in data.Frames[i].objects)
            {
                if (u.destroyed || !allies.Contains(u.owner)) continue;
                int radius;
                if (u.mobile)
                    radius = Math.Max(ZBattleSight.UnitSightMinPx, data.RangeAt(u, data.Frames[i].tick) +
                        (data.Settings?.agro_distance ?? 40) + ZBattleSight.UnitSightPadPx);
                else if (!rules.campaignFog) continue;
                else if (u.type == "flag") radius = ZBattleSight.FlagSightPx;
                else if (u.type == "radar") radius = ZBattleSight.RadarSightPx;
                else if (ZBuildLists.IsProducer(u.type) || u.type is "repair" or "bridge_horz" or "bridge_vert")
                {
                    var (w, h) = ZWorld.BuildingSize(u.type, 0);
                    radius = Math.Max(w, h) * 8 + ZBattleSight.BuildingSightPadPx;
                }
                else continue;
                var stamp = (mask.CellX(u.x), mask.CellY(u.y), radius);
                if (stamps.TryGetValue(u.id, out var last) && last == stamp) continue;
                stamps[u.id] = stamp;
                mask.Stamp(u.x, u.y, Math.Min(radius, 2048));
            }
            previous = index;
            foreach (var u in frame.objects)
                if (!allies.Contains(u.owner) && Covers(u.x, u.y)) Hidden.Add(u.id);
            for (int i = 0; i < opacity.Length; i++) opacity[i] = (byte)(255 - mask.Target[i]);
            texture.LoadRawTextureData(opacity);
            texture.Apply(false);
        }

        internal void Draw(RawImage image, Rect uv)
        {
            if (!image) return;
            image.enabled = active;
            if (!active) return;
            image.texture = texture;
            image.uvRect = new Rect(uv.x, 1 - uv.y, uv.width, -uv.height);
            Color tint = AnalysisMap.Team(player);
            image.color = new Color(tint.r * .36f, tint.g * .36f, tint.b * .36f, .8f);
        }
    }

    internal sealed class AnalysisMap : MaskableGraphic
    {
        // The terrain shader reconstructs contours at display resolution, even at 8x.
        internal static (int width, int height, Color32[] pixels, MapLayer available) Bake(AnalysisRecording data)
        {
            var map = data.Map;
            int w = map.width, h = map.height;
            var pixels = new Color32[w*h];
            int ground = map.planet switch
            {
                "desert" => 0x957958, "arctic" => 0x839ba5, "volcanic" => 0x654b4a,
                "city" => 0x545e68, "jungle" => 0x365948, _ => 0x475e4e
            };
            int[] palette = { ground, 0xc3ac80, 0x286383, 0x212d35, 0x143954, 0xbe5334 };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y*w+x;
                int rgb = palette[map.HasLava && map.lava[i] > 0 ? 5 : Math.Clamp(map.classes[i],0,4)];
                pixels[(h-1-y)*w+x] = new Color32((byte)(rgb >> 16),(byte)(rgb >> 8),(byte)rgb,255);
            }
            MapLayer available = 0;
            if (map.zones?.Count > 0) available |= MapLayer.Ownership | MapLayer.Numbers;
            var classified = new HashSet<int>();
            for (int index = 0; index < data.Frames.Length; index++)
            {
                var frame = data.Frames[index];
                if (frame.production?.Length > 0) available |= MapLayer.ProductionTime | MapLayer.Product;
                foreach (var unit in frame.objects)
                {
                    if (unit.destroyed) continue;
                    if (unit.owner is >= 1 and <= 8 && (unit.mobile || unit.type is "flag" or "fort_front" or "fort_back"))
                        data.Participants.Add(unit.owner);
                    if (classified.Add(unit.id)) available |= LabelKind(unit, frame.objects);
                    if (HasHealth(unit)) available |= Fort(unit) ? MapLayer.FortHealth : MapLayer.Health | MapLayer.Damaged;
                    if (!unit.mobile) continue;
                    available |= MapLayer.Ranges;
                    if (unit.route?.Length >= 2 || !string.IsNullOrEmpty(unit.order)) available |= MapLayer.Orders;
                    if (Idle(unit))
                    {
                        data.IdleHistory.Record(unit, index, frame.gameTime);
                        available |= MapLayer.Idle | MapLayer.IdleTime;
                    }
                }
            }
            if (data.Participants.Count > 0 && AnalysisFog.Available(data)) available |= MapLayer.Fog;
            return (w, h, pixels, available);
        }

        static bool Fort(DebugUnit u) => u.type is "fort_front" or "fort_back";

        static MapLayer LabelKind(DebugUnit u, DebugUnit[] objects)
        {
            if (!u.mobile) return u.type is "robot_factory" or "vehicle_factory" or "radar" or "repair" or "bridge_horz" or "bridge_vert"
                ? MapLayer.Buildings : 0;
            if (!ZBuildLists.IsCannon(u.type)) return ZBuildLists.IsRobot(u.StatsType) ? MapLayer.Robots : MapLayer.Vehicles;
            foreach (var fort in objects)
            {
                if (!Fort(fort)) continue;
                var (w, h) = ZWorld.BuildingSize(fort.type, 0);
                int x = u.x - 16 - (fort.x - w * 8), y = u.y - 16 - (fort.y - h * 8);
                if (ZWorld.IsFortTurretOffset(x, y)) return MapLayer.FortTurrets;
            }
            return MapLayer.Guns;
        }

        static bool HasHealth(DebugUnit unit) => unit.maxHp > 0 && unit.hp > 0 &&
            (unit.mobile || ZBuildLists.IsProducer(unit.type) || unit.type is "radar" or "repair" or "bridge_horz" or "bridge_vert");

        static bool Idle(DebugUnit u) => u.mobile && !u.destroyed && u.owner > 0 && u.order == "None" && !ZBuildLists.IsCannon(u.type);
        static readonly Color32[] Teams =
        {
            new(211,216,209,255), new(255,130,119,255), new(143,186,255,255), new(139,220,143,255),
            new(255,227,121,255), new(217,161,247,255), new(118,222,213,255), new(231,231,231,255), new(142,146,158,255)
        };
        internal static Color32 Team(int owner) => Teams[(uint)owner < Teams.Length ? owner : 0];
        internal static readonly Color32 Disputed = new(255,211,117,255);
        internal static readonly Color32 ArcticBorder = new(255, 215, 0, 255);
        static readonly Color32 Ink = new(9,17,26,255);
        enum Shape { Solid, Robot, Vehicle, Cannon, Building, Fort, Flag, Ring, Turret, Supply, Disc }
        const int Cell = 128;
        internal static Texture2D Symbols()
        {
            var atlas = new Texture2D(Cell * 11, Cell, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear };
            var pixels = new Color32[atlas.width * Cell];
            for (int y = 0; y < Cell; y++)
            for (int x = 0; x < atlas.width; x++)
            {
                float dx = (x % Cell - 63.5f) / 52, dy = (y - 63.5f) / 52;
                float u = Mathf.Abs(dx), v = Mathf.Abs(dy), r = Mathf.Sqrt(u*u + v*v);
                bool inside = (Shape)(x / Cell) switch
                {
                    Shape.Solid => true,
                    Shape.Robot => (dx*dx + (dy+.12f)*(dy+.12f) < .75f*.75f && dy < .58f) ||
                        (dy >= .18f && dy < .95f && u > .34f && u < .83f && dy < 1.22f-u*.55f),
                    Shape.Vehicle => u < .86f && v < .76f && u+v < 1.38f,
                    Shape.Cannon => dx*dx+dy*dy < .68f*.68f || u < .16f && dy > .2f && dy < 1f,
                    Shape.Building => Mathf.Max(u,v) < .9f,
                    Shape.Fort => u < .98f && dy > -.84f && dy < (u > .54f || u < .19f ? .93f : .52f)
                        && !(u < .25f && dy < -.27f + Mathf.Sqrt(.0625f - u*u)),
                    Shape.Flag => dx > -.55f && dy < 1 && (dx < -.36f || Mathf.Abs(dy-.55f) < .45f - .31f*(dx+.4f)),
                    Shape.Ring => r > .84f && r < 1,
                    Shape.Turret => (u < .55f && v < .4f) || (u < .13f && dy >= .2f && dy < 1f),
                    Shape.Supply => u < 1 && v < .55f,
                    _ => r < 1
                };
                pixels[y*atlas.width+x] = new Color32(255,255,255, (byte)(inside ? 255 : 0));
            }
            atlas.SetPixels32(pixels);
            atlas.Apply(true, true);
            return atlas;
        }

        internal Texture2D atlas;
        public override Texture mainTexture => atlas;
        readonly List<(Vector2 point, Vector2 size, Color32 color, Shape shape, float angle)> marks = new();
        readonly List<(RectTransform box, OzText text)> labels = new();
        readonly List<Image> orderIcons = new();
        readonly List<Rect> occupied = new();
        readonly List<(Rect rect,int zone)> badges = new();
        internal readonly int[] Army = new int[Teams.Length], Flags = new int[Teams.Length];

        internal int TerritoryAt(Vector2 uv)
        {
            var point = Vector2.Scale(new Vector2(uv.x,1-uv.y),size);
            foreach (var badge in badges) if (badge.rect.Contains(point)) return badge.zone;
            return -1;
        }

        readonly List<(Vector2 point, int id, bool flag)> targets = new();
        readonly Dictionary<int, Vector2> points = new();
        readonly Dictionary<string, string> names = new();
        int used;
        Vector2 size;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!atlas) return;
            Vector2 origin = rectTransform.rect.min;
            foreach (var m in marks)
            {
                int i = mesh.currentVertCount;
                if (i >= 64996) break;
                Vector2 p = origin + m.point;
                Vector2 axis = new(Mathf.Cos(m.angle), Mathf.Sin(m.angle));
                Vector2 x = axis * (m.size.x / 2), y = new Vector2(-axis.y, axis.x) * (m.size.y / 2);
                // Constant UVs for solid strokes prevent mip bleed into thin territory borders.
                float margin = m.shape == Shape.Solid ? .5f : .04f;
                float left = ((int)m.shape + margin) / 11, right = ((int)m.shape + 1 - margin) / 11;
                mesh.AddVert(p-x-y, m.color, new Vector2(left,margin));
                mesh.AddVert(p-x+y, m.color, new Vector2(left,1-margin));
                mesh.AddVert(p+x+y, m.color, new Vector2(right,1-margin));
                mesh.AddVert(p+x-y, m.color, new Vector2(right,margin));
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
        }

        void Line(Vector2 a, Vector2 b, Color32 color, float width)
        {
            var delta = b-a;
            marks.Add(((a+b)*.5f, new Vector2(delta.magnitude, width), color, Shape.Solid, Mathf.Atan2(delta.y,delta.x)));
        }

        void Symbol(Vector2 p, float diameter, Color32 color, Shape shape, float angle = 0)
            => marks.Add((p, Vector2.one * diameter, color, shape, angle));

        internal int Pick(Vector2 uv, bool includeFlags)
        {
            float best = 14*14;
            int id = -1;
            var p = Vector2.Scale(uv, size);
            foreach (var target in targets)
            {
                if (target.flag && !includeFlags) continue;
                float distance = (target.point-p).sqrMagnitude;
                if (distance > best) continue;
                best = distance;
                id = target.id;
            }
            return id;
        }

        internal void SelectUnits(Rect area, DebugFrame frame, HashSet<int> selected)
        {
            foreach (var target in targets)
                if (!target.flag && area.Contains(new Vector2(target.point.x / size.x, target.point.y / size.y)) &&
                    Array.Exists(frame.objects, unit => unit.id == target.id && unit.mobile && !unit.destroyed))
                    selected.Add(target.id);
        }

        // Keep the text separate from the map texture. Use physical pixels for small labels,
        // with a legibility floor at 720p and less screen coverage on high DPI displays.
        readonly Dictionary<string,float> textWidths = new();
        float fontSize, pixelsPerUnit;
        int labelScreenHeight;
        int usedOrderIcons;
        void OrderIcon(Vector2 point, string order, bool flag)
        {
            string glyph = flag ? "grabbed" : order switch
            {
                "Move" or "ForceMove" or "Dodge" => "placed",
                "Attack" or "Agro" => "attacked",
                "Enter" or "EnterFort" => "entered",
                "CraneRepair" or "UnitRepair" => "repaired",
                "PickupGrenades" => "pickedup",
                _ => null
            };
            if (glyph == null) return;
            var sprite = OzKit.GetSprite("Cursors/mark_" + glyph);
            if (!sprite) return;
            if (usedOrderIcons == orderIcons.Count)
            {
                var image = Hud.Img(transform,"Order",Color.white);
                image.raycastTarget = false;
                image.preserveAspect = true;
                orderIcons.Add(image);
            }
            var icon = orderIcons[usedOrderIcons++];
            icon.sprite = sprite;
            icon.color = Color.white;
            float extent = Mathf.Clamp(Screen.height * (20f / 1080f), 16f, 32f) / pixelsPerUnit;
            icon.rectTransform.TL(Mathf.Clamp(point.x-extent/2,0,Mathf.Max(0,size.x-extent)),
                Mathf.Clamp(size.y-point.y-extent/2,0,Mathf.Max(0,size.y-extent)),extent,extent);
            icon.gameObject.SetActive(true);
        }
        void Tag(Vector2 p, string value, Color32 color, bool priority, int zone = -1, bool unitName = false, float above = 0)
        {
            bool number = zone >= 0;
            if (used == labels.Count)
            {
                var bg = Hud.Img(transform, "Map label", new Color(.025f,.055f,.09f,.84f));
                bg.raycastTarget = false;
                var text = Hud.Label(bg.transform, "Name", "", fontSize, Color.white, 0, OzStyle.Plain).FillParent(OzH.C,2,0,2,0);
                text.FontSize = fontSize;
                if (text.graphic is TMPro.TMP_Text tmp)
                {
                    tmp.richText = false;
                    tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                    tmp.overflowMode = TMPro.TextOverflowModes.Ellipsis;
                }
                else if (text.graphic is Text legacy)
                {
                    legacy.supportRichText = false;
                    legacy.horizontalOverflow = HorizontalWrapMode.Wrap;
                    legacy.verticalOverflow = VerticalWrapMode.Truncate;
                }
                labels.Add((bg.rectTransform, text));
            }
            var item = labels[used];
            if (!textWidths.TryGetValue(value,out float measured))
            {
                measured = item.text.WidthAt(value);
                if (textWidths.Count < 1024) textWidths.Add(value,measured);
            }
            float width = Mathf.Min(size.x,Mathf.Clamp(Mathf.Ceil(measured)+7,number ? 19 : 12,180));
            float height = Mathf.Ceil(fontSize*1.35f);
            float Snap(float v) => Mathf.Round(v*pixelsPerUnit)/pixelsPerUnit;
            float offset = unitName ? 10 : priority ? 19 : 13;
            if (unitName || above > 0)
            {
                if (above > 0) offset = -height - above;
                var rect = new Rect(Mathf.Clamp(Snap(p.x-width/2),0,size.x-width),
                    Mathf.Clamp(Snap(size.y-p.y+offset),0,Mathf.Max(0,size.y-height)),width,height);
                occupied.Add(rect);
                used++;
                item.box.gameObject.SetActive(true);
                item.box.TL(rect.x,rect.y,width,height);
                item.text.color = Color.Lerp(color, Color.white, .4f);
                item.text.Set(value);
                return;
            }
            for (int i = 0; i < (number ? 1 : 4); i++)
            {
                float x = i switch { 2 => p.x+offset, 3 => p.x-width-offset, _ => p.x-width/2 };
                float y = size.y-p.y + (number ? -height/2 : i switch { 0 => offset, 1 => -height-offset, _ => -height/2 });
                var rect = new Rect(Mathf.Clamp(Snap(x),0,size.x-width), Mathf.Clamp(Snap(y),0,Mathf.Max(0,size.y-height)), width,height);
                bool blocked = false;
                foreach (var other in occupied)
                    if (rect.Overlaps(other)) { blocked = true; break; }
                if (blocked && (!priority || i < 3)) continue;
                occupied.Add(rect);
                if (number) badges.Add((rect,zone));
                used++;
                item.box.gameObject.SetActive(true);
                item.box.TL(rect.x,rect.y,width,height);
                item.text.color = number ? color : Color.Lerp(color, Color.white, .4f);
                item.text.Set(value);
                return;
            }
        }

        readonly ZWorld.ForceStats[] forces = new ZWorld.ForceStats[9];
        readonly int[] estimates = new int[9];
        internal int[] MilitaryStatus(AnalysisRecording data, DebugFrame frame)
        {
            if (frame.status != null) return frame.status.scores;
            // Older recordings do not identify squad followers or fort defenders.
            Array.Clear(forces,0,forces.Length);
            ZWorld.ForceStats total = default;
            int players = data.Participants.Count;
            foreach (var u in frame.objects)
            {
                if (u.owner is < 1 or > 8 || !data.Participants.Contains(u.owner)) continue;
                ref var side = ref forces[u.owner];
                bool fort = u.type is "fort_front" or "fort_back";
                if (u.destroyed) { if (fort) side.Out = true; continue; }
                if (u.mobile && u.type != null && u.type != "crane" && !ZBuildLists.IsCannon(u.type))
                    side.Power += Math.Max(0,data.Settings?.Unit(u.StatsType)?.build_time ?? 0);
                else if (ZBuildLists.IsProducer(u.type))
                {
                    side.Sites++;
                    if (fort && u.maxHp > 0) side.FortHealth += (double)u.hp/u.maxHp;
                }
                else if (u.type == "flag") side.Flags++;
            }
            foreach (int t in data.Participants)
            {
                var side = forces[t];
                if (side.Out) { players--; continue; }
                total.Power += side.Power;
                total.Sites += side.Sites;
                total.Flags += side.Flags;
                total.FortHealth += side.FortHealth;
            }
            foreach (int t in data.Participants) estimates[t] = (int)Math.Round(forces[t].Score(total,players));
            return estimates;
        }

        sealed class SelectionRing
        {
            internal float start, dropped = -1;
            internal bool held;
        }

        readonly Dictionary<int, SelectionRing> ringClocks = new();
        readonly List<int> expired = new();
        readonly List<(DebugUnit unit, float radius, float alpha)> rings = new();
        readonly Dictionary<(int owner, string type), int> ringKeys = new();
        readonly OzRingUnion union = new();
        AnalysisMotion motion;
        bool animatingRanges;
        HashSet<int> hiddenUnits;
        int rangeStart;
        Vector2 rangeScale;

        readonly List<(int mark, double since)> idleRings = new();

        bool UpdateIdleRings()
        {
            bool changed = false;
            bool lit = Time.unscaledTime % 1f < .55f;
            foreach (var ring in idleRings)
            {
                var mark = marks[ring.mark];
                byte alpha = lit && motion.Time - ring.since > 10 ? (byte)255 : (byte)0;
                if (mark.color.a == alpha) continue;
                mark.color.a = alpha;
                marks[ring.mark] = mark;
                changed = true;
            }
            return changed;
        }

        internal void AnimateOverlays(AnalysisRecording data, DebugFrame frame, int selected, HashSet<int> selection)
        {
            bool blink = UpdateIdleRings();
            if (!animatingRanges)
            {
                if (blink) SetVerticesDirty();
                return;
            }
            marks.RemoveRange(rangeStart, marks.Count - rangeStart);
            DrawRanges(data, frame, selected, selection, rangeScale);
            SetVerticesDirty();
        }

        void DrawRanges(AnalysisRecording data, DebugFrame frame, int selected, HashSet<int> selection, Vector2 scale)
        {
            const float expand = AttackRangeRings.DefaultExpand, hold = AttackRangeRings.DefaultHold,
                fade = AttackRangeRings.DefaultFade, drop = AttackRangeRings.DefaultDrop;
            float now = Time.unscaledTime;
            bool grouped = OzGroupedRangeOption.On;
            animatingRanges = false;
            rings.Clear();
            expired.Clear();
            foreach (var pair in ringClocks)
            {
                if (pair.Key == selected || selection.Contains(pair.Key)) continue;
                if (pair.Value.dropped < 0) pair.Value.dropped = now;
                if (now - pair.Value.dropped >= drop) expired.Add(pair.Key);
            }
            foreach (int id in expired) ringClocks.Remove(id);
            foreach (var u in frame.objects)
            {
                if (!u.mobile || u.destroyed || u.owner <= 0 || hiddenUnits.Contains(u.id)) continue;
                ringClocks.TryGetValue(u.id, out var clock);
                if (u.id == selected || selection.Contains(u.id))
                {
                    if (clock == null || clock.dropped >= 0)
                        ringClocks[u.id] = clock = new SelectionRing { start = now };
                }
                if (clock == null) continue;
                int radius = data.RangeAt(u, frame.tick);
                if (radius <= 0) continue;
                float age = OzRingHold.Age(ref clock.start, ref clock.held, now, true, expand + hold);
                if (age >= expand + hold + fade) continue;
                var (growth, alpha) = AttackRangeRings.AnimationAt(age, expand, hold, fade);
                if (clock.dropped >= 0) alpha *= Mathf.Clamp01(1 - (now - clock.dropped) / drop);
                animatingRanges |= age < expand || clock.dropped >= 0;
                rings.Add((u, (radius + 3f) * growth, alpha));
            }
            if (rings.Count == 0) return;
            ringKeys.Clear();
            union.Begin(rings.Count);
            for (int i = 0; i < rings.Count; i++)
            {
                var (unit, radius, _) = rings[i];
                var key = (unit.owner, grouped ? "" : unit.type);
                if (!ringKeys.TryGetValue(key, out int group)) ringKeys[key] = group = ringKeys.Count;
                if (grouped && ZBuildLists.IsCannon(unit.type)) group = -1 - i;
                var position = motion.Position(unit);
                union.Set(i, position.x, -position.y, radius, group);
            }
            union.Solve();
            // Keep the overlay below the Canvas vertex limit, including icons and paths.
            int budget = Mathf.Min(8000, 16249 - marks.Count);
            for (int i = 0; i < rings.Count && budget > 0; i++)
            {
                if (union.State(i) == OzRingUnion.Hidden) continue;
                var (unit, radius, alpha) = rings[i];
                var center = points[unit.id];
                var color = Team(unit.owner);
                color.a = (byte)(alpha * 242);
                int dots = Mathf.Clamp(Mathf.CeilToInt(radius * scale.x * .95f), 20, 512);
                for (int j = 0; j < dots && budget > 0; j++)
                {
                    float angle = 2 * Mathf.PI * j / dots;
                    if (!union.Visible(i, angle)) continue;
                    var p = center + radius * new Vector2(scale.x * Mathf.Cos(angle), scale.y * Mathf.Sin(angle));
                    if (p.x < 0 || p.y < 0 || p.x > size.x || p.y > size.y) continue;
                    Symbol(p, 3.6f, color, Shape.Robot);
                    budget--;
                }
            }
        }

        internal void Effects(AnalysisRecording data, AnalysisMap overlay, Rect uv, double time, AnalysisFog fog,
            AnalysisNotes.Comment note, bool miniature)
        {
            marks.Clear();
            var map = data.Map;
            var bounds = rectTransform.rect.size;
            Vector2 Point(float x, float y) => new((x/(map.width*16)-uv.x)*bounds.x/uv.width,
                (1-y/(map.height*16)-uv.y)*bounds.y/uv.height);
            float scale = miniature ? .5f : 1f;
            if (note?.areas != null)
                foreach (var area in note.areas)
                {
                    if (area == null || !area.Within(map.width * 16, map.height * 16)) continue;
                    var a = Point(area.x, area.y);
                    var b = Point(area.x + area.w, area.y + area.h);
                    Vector2 c = new(a.x, b.y), d = new(b.x, a.y);
                    marks.Add(((a+b)/2, new Vector2(b.x-a.x,a.y-b.y), new Color32(255,191,35,48), Shape.Solid,0));
                    for (int pass = 0; pass < 2; pass++)
                    {
                        Color32 color = pass == 0 ? Ink : Disputed;
                        float stroke = (pass == 0 ? 5 : 2.5f) * scale;
                        Line(a,c,color,stroke); Line(c,b,color,stroke); Line(b,d,color,stroke); Line(d,a,color,stroke);
                    }
                }
            if (note?.unitIds != null)
                foreach (int id in note.unitIds)
                {
                    if (fog.Hidden.Contains(id) || !overlay.points.TryGetValue(id, out var p) || overlay.destroyed.Contains(id)) continue;
                    if (miniature)
                    {
                        var world = Rect.NormalizedToPoint(overlay.window, new Vector2(p.x / overlay.size.x, p.y / overlay.size.y));
                        p = Vector2.Scale(world, bounds);
                    }
                    float diameter = miniature ? 20 : 49;
                    Symbol(p, diameter + 3, Ink, Shape.Ring);
                    Symbol(p, diameter, Disputed, Shape.Ring);
                    Symbol(p, diameter - 5, Color.white, Shape.Ring);
                }
            // Combat effects follow replay time even when every unit is stationary.
            int lo = 0, hi = data.Shots.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (data.Shots[mid].time <= time) lo = mid + 1;
                else hi = mid;
            }
            for (int i = lo - 1; i >= 0 && marks.Count < 8000; i--)
            {
                var shot = data.Shots[i];
                float age = (float)(time - shot.time);
                if (age > data.ShotWindow) break;
                if (miniature && !shot.grenade) continue;
                var end = Point(shot.x, shot.y);
                if (shot.grenade && !shot.impact)
                {
                    if (age >= shot.flight) continue;
                    float t = age / shot.flight;
                    var start = Point(shot.fromX, shot.fromY);
                    var ground = Vector2.Lerp(start, end, t);
                    if (fog.Covers(Mathf.Lerp(shot.fromX, shot.x, t), Mathf.Lerp(shot.fromY, shot.y, t))) continue;
                    float arc = Mathf.Clamp(Vector2.Distance(start, end) * .32f, 18, 80) * scale;
                    var air = ground + Vector2.up * (4 * arc * t * (1 - t));
                    Symbol(ground, 9 * scale, new Color32(0, 0, 0, 145), Shape.Disc);
                    var tangent = end - start + Vector2.up * (4 * arc * (1 - 2 * t));
                    Line(air - tangent.normalized * 12 * scale, air, Disputed, 2);
                    Symbol(air, 14 * scale, Ink, Shape.Disc);
                    Symbol(air, 9 * scale, Disputed, Shape.Disc);
                    Symbol(air + new Vector2(2, 2), 4 * scale, Color.white, Shape.Disc);
                }
                else if (shot.grenade)
                {
                    if (age >= .42f || fog.Covers(shot.x, shot.y)) continue;
                    float t = age / .42f;
                    float diameter = Mathf.Clamp(2 * shot.radius * bounds.x / (map.width * 16 * uv.width), 32, 150) * scale;
                    byte alpha = (byte)(255 * (1 - t));
                    Symbol(end, diameter * Mathf.Sqrt(t), new Color32(255, 142, 36, alpha), Shape.Ring);
                    Symbol(end, diameter * .65f * (1 - t), new Color32(255, 100, 19, alpha), Shape.Disc);
                    Symbol(end, diameter * .42f * (1 - t), new Color32(255, 244, 171, alpha), Shape.Disc);
                }
                else if (age <= .25f && !fog.Hidden.Contains(shot.source) && !fog.Covers(shot.x, shot.y))
                {
                    if (!shot.impact && overlay.points.TryGetValue(shot.source, out var from)) Line(from,end,OzUi.Amber,1.6f);
                    Symbol(end,shot.impact ? 19 : 6,OzUi.Amber,Shape.Ring);
                }
            }
            SetVerticesDirty();
        }

        readonly HashSet<int> destroyed = new();
        Rect window;

        internal void Render(AnalysisRecording data, DebugFrame frame, Rect uv, Vector2 bounds, MapLayer layers, int selected, int hovered, int territory, HashSet<int> selection, HashSet<int> models, AnalysisMotion motion, AnalysisFog fog)
        {
            this.motion = motion;
            window = uv;
            destroyed.Clear();
            size = bounds;
            float scale = Mathf.Max(.1f,transform.lossyScale.x);
            if (!Mathf.Approximately(pixelsPerUnit,scale) || labelScreenHeight != Screen.height)
            {
                pixelsPerUnit = scale;
                labelScreenHeight = Screen.height;
                fontSize = Mathf.Round(Mathf.Clamp(Screen.height * (12f / 1080f), 10f, 20f)) / scale;
                textWidths.Clear();
                foreach (var label in labels) label.text.FontSize = fontSize;
            }
            used = 0;
            usedOrderIcons = 0;
            idleRings.Clear();
            marks.Clear(); badges.Clear(); occupied.Clear(); targets.Clear(); points.Clear();
            bool Show(MapLayer layer) => (layers & layer) != 0;
            var map = data.Map;
            Vector2 Point(float x, float y) => new((x/(map.width*16)-uv.x)*bounds.x/uv.width,
                (1-y/(map.height*16)-uv.y)*bounds.y/uv.height);
            bool Visible(Vector2 p) => p.x >= 0 && p.x <= bounds.x && p.y >= 0 && p.y <= bounds.y;
            Array.Clear(Army,0,Army.Length);
            Array.Clear(Flags,0,Flags.Length);
            bool Pinned(int id) => id == selected || id == hovered || selection.Contains(id);
            bool Hidden(DebugUnit unit) => unit.type == ZWorld.DetailPropType || unit.destroyed || fog.Hidden.Contains(unit.id);
            foreach (var u in frame.objects)
            {
                var position = motion.Position(u);
                points[u.id] = Point(position.x, position.y);
                if (u.destroyed) destroyed.Add(u.id);
                if (u.destroyed || (uint)u.owner >= Army.Length) continue;
                if (u.mobile && u.owner > 0) Army[u.owner]++;
                if (u.type == "flag") Flags[u.owner]++;
            }
            var zones = map.zones;
            for (int i = 0; zones != null && i < zones.Count; i++)
            {
                var z = zones[i];
                if (z == null) continue;
                int owner = i < frame.territoryOwners.Length ? frame.territoryOwners[i] : 0;
                var color = Team(owner);
                Vector2 a = Point(z.x*16f,z.y*16f), b = Point((z.x+(float)z.w)*16,(z.y+(float)z.h)*16);
                if (b.x <= 0 || b.y >= bounds.y || a.x >= bounds.x || a.y <= 0) continue;
                a += new Vector2(1,-1); b += new Vector2(-1,1);
                Vector2 c = new(a.x,b.y), d = new(b.x,a.y);
                if (Show(MapLayer.Ownership) && owner != 0)
                {
                    color.a = (byte)(i == territory ? 84 : 44);
                    marks.Add(((a+b)/2, new Vector2(b.x-a.x,a.y-b.y),color,Shape.Solid,0));
                }
                color.a = (byte)(owner == 0 ? 140 : 215);
                if (map.planet == "arctic") color = ArcticBorder;
                else if (i == territory) color = Color.white;
                float stroke = i == territory ? 3 : 1.5f;
                Line(a,c,color,stroke); Line(c,b,color,stroke); Line(b,d,color,stroke); Line(d,a,color,stroke);
                if (Show(MapLayer.Numbers))
                {
                    Vector2 badge = new(Mathf.Max(0,a.x)+14,Mathf.Min(bounds.y,a.y)-12);
                    if (Visible(badge)) Tag(badge,(i+1).ToString(),Team(owner),false,i);
                }
            }
            if (Show(MapLayer.Orders) && selection.Count > 0)
                foreach (var u in frame.objects)
                {
                    if (!selection.Contains(u.id) || !u.mobile || Hidden(u)) continue;
                    int count = u.route?.Length ?? 0;
                    if (count < 2 && (string.IsNullOrEmpty(u.order) || u.order == "None")) continue;
                    var start = points[u.id];
                    for (int i = 1; i < count && marks.Count < 8000; i += 2)
                    {
                        var end = Point(u.route[i-1],u.route[i]);
                        Line(start,end,Team(u.owner),3);
                        Symbol(end,5,Color.white,Shape.Robot);
                        start = end;
                    }
                    // The path can end at firing range, well short of the actual target.
                    bool targeted = u.target >= 0 && points.ContainsKey(u.target);
                    if (targeted && fog.Hidden.Contains(u.target)) continue;
                    if (targeted || count < 2)
                    {
                        var goal = targeted ? points[u.target] : Point(u.goalX, u.goalY);
                        if ((goal-start).sqrMagnitude > 1)
                        {
                            Line(start, goal, Ink, 4);
                            Line(start, goal, Team(u.owner), 2);
                        }
                        start = goal;
                    }
                    if (Visible(start))
                    {
                        bool flag = u.target >= 0 && Array.Exists(frame.objects, target => target.id == u.target && target.type == "flag");
                        OrderIcon(start,u.order,flag);
                    }
                }
            // Paint stationary objects first and reserve label space for the pinned unit.
            for (int pass = 0; pass < 3; pass++)
            foreach (var u in frame.objects)
            {
                bool pinned = Pinned(u.id);
                if (Hidden(u) || (pinned ? 2 : u.mobile ? 1 : 0) != pass) continue;
                Vector2 p = points[u.id];
                if (!Visible(p)) continue;
                string type = u.type ?? "";
                bool prop = type is "rock" or "hut" || type.StartsWith("map_object",StringComparison.Ordinal);
                Shape shape =
                    u.mobile ? ZBuildLists.IsRobot(u.StatsType) ? Shape.Robot : ZBuildLists.IsCannon(type) ? Shape.Cannon : Shape.Vehicle :
                    type == "flag" ? Shape.Flag : type.StartsWith("fort_",StringComparison.Ordinal) ? Shape.Fort :
                    type == "grenades" ? Shape.Supply : Shape.Building;
                float diameter = prop ? 6 : shape switch { Shape.Robot => 16, Shape.Fort => 34, Shape.Flag => 22, _ => 19 };
                float angle = shape == Shape.Vehicle && float.IsFinite(u.heading) ? (90-u.heading)*Mathf.Deg2Rad : 0;
                var color = Team(u.owner);
                if (!prop)
                {
                    targets.Add((p,u.id,type == "flag"));
                    float r = diameter*.5f;
                    occupied.Add(new Rect(p.x-r,size.y-p.y-r,diameter,diameter));
                }
                bool drawIcon = models == null || !models.Contains(u.id);
                if (drawIcon && shape == Shape.Fort)
                {
                    Symbol(p,37,Ink,Shape.Building);
                    Symbol(p,34,color,Shape.Fort);
                    Symbol(p + Vector2.down*6,7,Ink,Shape.Robot);
                }
                else if (drawIcon)
                {
                    Symbol(p,diameter+3,Ink,shape,angle);
                    Symbol(p,diameter,color,shape,angle);
                    if (shape == Shape.Robot)
                    {
                        Symbol(p + new Vector2(-diameter*.2f,0),2.5f,Ink,Shape.Solid);
                        Symbol(p + new Vector2(diameter*.2f,0),2.5f,Ink,Shape.Solid);
                    }
                    else if (shape == Shape.Vehicle)
                        Symbol(p,diameter*.68f,Ink,Shape.Turret,angle);
                }
                if ((Show(MapLayer.Idle) || Show(MapLayer.IdleTime)) && Idle(u))
                {
                    double since = data.IdleHistory.Since(u.id, frame.gameTime);
                    if (Show(MapLayer.Idle))
                    {
                        idleRings.Add((marks.Count, since));
                        Symbol(p, diameter + 10, Color.white, Shape.Ring);
                    }
                    double seconds = motion.Time - since;
                    if (Show(MapLayer.IdleTime) && seconds > 10)
                        Tag(p, $"IDLE {Math.Floor(seconds):0}s", Color.white, true, above: diameter / 2 + (pinned ? 13 : 10));
                }
                if (pinned) Symbol(p,diameter+18,color,Shape.Ring);
                if (Fort(u) && Show(MapLayer.FortHealth) && HasHealth(u))
                {
                    var left = p + new Vector2(-36, 27);
                    occupied.Add(new Rect(left.x - 2, size.y - left.y - 6, 76, 12));
                    Line(left - Vector2.right * 2, left + Vector2.right * 74, Ink, 11);
                    Line(left, left + Vector2.right * Mathf.Clamp(72f * u.hp / u.maxHp, 1, 72), color, 7);
                }
                if (!Fort(u) && HasHealth(u) && (Show(MapLayer.Health) || Show(MapLayer.Damaged) && u.hp < u.maxHp))
                {
                    var left = p + new Vector2(-11,diameter/2+5);
                    occupied.Add(new Rect(left.x,size.y-left.y-3,22,6));
                    float hp = (float)u.hp/u.maxHp;
                    Line(left, left+Vector2.right*22,Ink,5);
                    var tint = hp <= .25f ? new Color32(255,75,68,255) :
                        hp <= .5f ? new Color32(255,219,61,255) : new Color32(98,229,119,255);
                    Line(left, left+Vector2.right*Mathf.Clamp(22*hp,1,22),tint,3);
                }
            }
            if (Show(MapLayer.ProductionTime | MapLayer.Product) && frame.production != null)
                foreach (var item in frame.production)
                    if (!fog.Hidden.Contains(item.id) && points.TryGetValue(item.id,out var site) && Visible(site) && !string.IsNullOrEmpty(item.type))
                    {
                        string text = Show(MapLayer.Product) ? DuelMenus.UnitName(item.type) : "";
                        if (Show(MapLayer.ProductionTime))
                        {
                            if (text.Length > 0) text += "  ";
                            text += $"{Math.Ceiling(Math.Max(0, item.finish - motion.Time)):0}s";
                        }
                        Tag(site, text, Disputed, true);
                    }
            for (int pass = 0; pass < 3; pass++)
            foreach (var u in frame.objects)
            {
                bool pinned = Pinned(u.id);
                if (Hidden(u) || (pinned ? 0 : u.mobile ? 2 : 1) != pass || !Visible(points[u.id])) continue;
                string type = u.type ?? "";
                string value = "";
                var kind = LabelKind(u, frame.objects);
                if (Show(kind) && !names.TryGetValue(type, out value))
                    names[type] = value = type switch
                    {
                        "medium" => "MECH",
                        "bridge_horz" or "bridge_vert" => "BRIDGE",
                        "repair" => "REPAIR FACILITY",
                        _ => DuelMenus.UnitName(type)
                    };
                if (pinned) value = ("#" + u.id + " " + value).TrimEnd();
                if (value.Length > 0) Tag(points[u.id],value,Team(u.owner),pinned || kind == MapLayer.Buildings,unitName: u.mobile);
            }
            UpdateIdleRings();
            rangeStart = marks.Count;
            rangeScale = new Vector2(bounds.x / (map.width * 16 * uv.width), bounds.y / (map.height * 16 * uv.height));
            hiddenUnits = fog.Hidden;
            if (Show(MapLayer.Ranges)) DrawRanges(data, frame, selected, selection, rangeScale);
            else { ringClocks.Clear(); animatingRanges = false; }
            for (int i = used; i < labels.Count; i++) labels[i].box.gameObject.SetActive(false);
            for (int i = usedOrderIcons; i < orderIcons.Count; i++) orderIcons[i].gameObject.SetActive(false);
            SetVerticesDirty();
        }
    }
}
