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
        Names = 2, Borders = 4, Numbers = 8, Health = 16, Paths = 32,
        Orders = 64, Idle = 128, Groups = 256, Fire = 512, Opening = 1024, Damaged = 2048, Production = 4096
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
            if (data.Opening != null && Array.Exists(data.Opening, team => team >= 0)) available |= MapLayer.Opening;
            if (map.zones?.Count > 0) available |= MapLayer.Borders | MapLayer.Numbers;
            if (data.Shots.Count > 0) available |= MapLayer.Fire;
            for (int index = 0; index < data.Frames.Length; index++)
            {
                var frame = data.Frames[index];
                if (frame.production?.Length > 0) available |= MapLayer.Production;
                foreach (var unit in frame.objects)
                {
                    if (unit.destroyed) continue;
                    if (unit.owner is >= 1 and <= 8 && (unit.mobile || unit.type is "flag" or "fort_front" or "fort_back"))
                        data.Participants.Add(unit.owner);
                    available |= MapLayer.Names;
                    if (HasHealth(unit)) available |= MapLayer.Health | MapLayer.Damaged;
                    if (!unit.mobile) continue;
                    if (unit.route?.Length >= 2) available |= MapLayer.Paths;
                    if (!string.IsNullOrEmpty(unit.order)) available |= MapLayer.Orders;
                    if (Idle(unit))
                    {
                        data.IdleHistory.Record(unit, index, frame.gameTime);
                        available |= MapLayer.Idle;
                    }
                }
            }
            return (w, h, pixels, available);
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
        static readonly Color32 Ink = new(9,17,26,255);
        enum Shape { Solid, Robot, Vehicle, Cannon, Building, Fort, Flag, Ring, Turret, Supply }
        const int Cell = 128;
        internal static Texture2D Symbols()
        {
            var atlas = new Texture2D(Cell * 10, Cell, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear };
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

        readonly List<(Vector2 point, int id)> targets = new();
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
                float left = ((int)m.shape + margin) / 10, right = ((int)m.shape + 1 - margin) / 10;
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

        internal int Pick(Vector2 uv)
        {
            float best = 14*14;
            int id = -1;
            var p = Vector2.Scale(uv, size);
            foreach (var target in targets)
            {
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
                if (area.Contains(new Vector2(target.point.x / size.x, target.point.y / size.y)) &&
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
        void Tag(Vector2 p, string value, Color32 color, bool priority, int zone = -1, bool unitName = false)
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
            float offset = unitName ? 10 : priority ? 19 : 9;
            if (unitName)
            {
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

        void Dashed(Vector2 a, Vector2 b, Color32 color, float dash)
        {
            bool vertical = a.x == b.x;
            float fixedAxis = vertical ? a.x : a.y;
            if (fixedAxis < 0 || fixedAxis > (vertical ? size.x : size.y)) return;
            float start = vertical ? a.y : a.x, end = vertical ? b.y : b.x;
            if (start > end) (start,end) = (end,start);
            end = Mathf.Min(end,vertical ? size.y : size.x);
            if (start < 0) start %= dash+4;
            for (; start < end && marks.Count < 5500; start += dash+4)
            {
                float stop = Mathf.Min(end,start+dash);
                if (vertical) Line(new Vector2(a.x,start),new Vector2(a.x,stop),color,1.6f);
                else Line(new Vector2(start,a.y),new Vector2(stop,a.y),color,1.6f);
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
                    side.Power += Math.Max(0,data.Settings?.Unit(u.type)?.build_time ?? 0);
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
            bool always = OzRangeRingsOption.Always, grouped = OzGroupedRangeOption.On;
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
                if (!u.mobile || u.destroyed || u.owner <= 0) continue;
                ringClocks.TryGetValue(u.id, out var clock);
                if (u.id == selected || selection.Contains(u.id))
                {
                    if (clock == null || clock.dropped >= 0)
                        ringClocks[u.id] = clock = new SelectionRing { start = now };
                }
                if (clock == null) continue;
                int radius = data.RangeAt(u, frame.tick);
                if (radius <= 0) continue;
                float age = OzRingHold.Age(ref clock.start, ref clock.held, now, always, expand + hold);
                if (age >= expand + hold + fade) continue;
                var (growth, alpha) = AttackRangeRings.AnimationAt(age, expand, hold, fade);
                if (clock.dropped >= 0) alpha *= Mathf.Clamp01(1 - (now - clock.dropped) / drop);
                animatingRanges |= !always || age < expand || clock.dropped >= 0;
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

        internal void Render(AnalysisRecording data, DebugFrame frame, Rect uv, Vector2 bounds, MapLayer layers, int selected, int hovered, int territory, HashSet<int> selection, HashSet<int> models, AnalysisMotion motion)
        {
            this.motion = motion;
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
            bool Hidden(DebugUnit unit) => unit.type == ZWorld.DetailPropType || unit.destroyed;
            foreach (var u in frame.objects)
            {
                var position = motion.Position(u);
                points[u.id] = Point(position.x, position.y);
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
                int opening = Show(MapLayer.Opening) ? data.Opening[i] : -1;
                var objective = opening == 0 ? Disputed : Team(opening);
                var color = Team(owner);
                Vector2 a = Point(z.x*16f,z.y*16f), b = Point((z.x+(float)z.w)*16,(z.y+(float)z.h)*16);
                if (b.x <= 0 || b.y >= bounds.y || a.x >= bounds.x || a.y <= 0) continue;
                a += new Vector2(1,-1); b += new Vector2(-1,1);
                Vector2 c = new(a.x,b.y), d = new(b.x,a.y);
                if (Show(MapLayer.Borders) || i == territory)
                {
                    color.a = (byte)(i == territory ? 84 : owner == 0 ? 0 : 44);
                    marks.Add(((a+b)/2, new Vector2(b.x-a.x,a.y-b.y),color,Shape.Solid,0));
                    color.a = (byte)(owner == 0 ? 100 : 215);
                    if (i == territory) color = Color.white;
                    float stroke = i == territory ? 3 : 1.5f;
                    Line(a,c,color,stroke); Line(c,b,color,stroke); Line(b,d,color,stroke); Line(d,a,color,stroke);
                }
                if (opening >= 0)
                {
                    float dash = opening == 0 ? 2 : 6;
                    a += new Vector2(3,-3); b += new Vector2(-3,3);
                    c = new Vector2(a.x,b.y); d = new Vector2(b.x,a.y);
                    Dashed(a,c,objective,dash); Dashed(c,b,objective,dash);
                    Dashed(b,d,objective,dash); Dashed(d,a,objective,dash);
                }
                if (Show(MapLayer.Numbers) || i == territory)
                {
                    Vector2 badge = new(Mathf.Max(0,a.x)+14,Mathf.Min(bounds.y,a.y)-12);
                    if (Visible(badge)) Tag(badge,(i+1).ToString(),opening >= 0 ? objective : Team(owner),false,i);
                }
            }
            if (Show(MapLayer.Fire))
            {
                int lo = 0, hi = data.Shots.Count;
                while (lo < hi)
                {
                    int mid = (lo+hi)/2;
                    if (data.Shots[mid].tick <= frame.tick) lo = mid+1;
                    else hi = mid;
                }
                for (int i = lo-1; i >= 0; i--)
                {
                    var shot = data.Shots[i];
                    if (shot.tick < frame.tick-25) break;
                    var end = Point(shot.x,shot.y);
                    if (!shot.impact && points.TryGetValue(shot.source, out var from)) Line(from,end,OzUi.Amber,1.6f);
                    Symbol(end,shot.impact ? 19 : 6,OzUi.Amber,Shape.Ring);
                }
            }
            if (Show(MapLayer.Paths) || selected >= 0 || hovered >= 0 || selection.Count > 0)
                foreach (var u in frame.objects)
                {
                    if (Hidden(u) || !u.mobile || u.route == null || (!Show(MapLayer.Paths) && !Pinned(u.id))) continue;
                    var start = points[u.id];
                    for (int i = 1; i < u.route.Length && marks.Count < 8000; i += 2)
                    {
                        var end = Point(u.route[i-1],u.route[i]);
                        Line(start,end,Team(u.owner),Pinned(u.id) ? 3 : 1.5f);
                        Symbol(end,5,Color.white,Shape.Robot);
                        start = end;
                    }
                    if (u.route.Length >= 2 && Visible(start))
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
                    u.mobile ? ZBuildLists.IsRobot(type) ? Shape.Robot : ZBuildLists.IsCannon(type) ? Shape.Cannon : Shape.Vehicle :
                    type == "flag" ? Shape.Flag : type.StartsWith("fort_",StringComparison.Ordinal) ? Shape.Fort :
                    type == "grenades" ? Shape.Supply : Shape.Building;
                float diameter = prop ? 6 : shape switch { Shape.Robot => 16, Shape.Fort => 34, Shape.Flag => 22, _ => 19 };
                float angle = shape == Shape.Vehicle && float.IsFinite(u.heading) ? (90-u.heading)*Mathf.Deg2Rad : 0;
                var color = Team(u.owner);
                if (!prop)
                {
                    targets.Add((p,u.id));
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
                if (shape == Shape.Flag && Show(MapLayer.Opening))
                {
                    int zone = data.ZoneAt(u.x,u.y);
                    int opening = zone < 0 ? -1 : data.Opening[zone];
                    if (opening >= 0)
                    {
                        Vector2 corner = p + new Vector2(11,10);
                        occupied.Add(new Rect(corner.x-6,size.y-corner.y-6,12,12));
                        Shape icon = opening == 0 ? Shape.Cannon : Shape.Robot;
                        Symbol(corner,12,Ink,icon);
                        Symbol(corner,8,opening == 0 ? Disputed : Team(opening),icon);
                    }
                }
                if (Show(MapLayer.Idle) && Idle(u))
                {
                    idleRings.Add((marks.Count, data.IdleHistory.Since(u.id, frame.gameTime)));
                    Symbol(p, diameter + 10, Color.white, Shape.Ring);
                }
                if (pinned) Symbol(p,diameter+18,color,Shape.Ring);
                if (HasHealth(u) && (Show(MapLayer.Health) || Show(MapLayer.Damaged) && 2L*u.hp <= u.maxHp))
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
            if (Show(MapLayer.Production) && frame.production != null)
                foreach (var item in frame.production)
                    if (points.TryGetValue(item.id,out var site) && Visible(site) && !string.IsNullOrEmpty(item.type))
                    {
                        double seconds = Math.Ceiling(Math.Max(0,item.finish-frame.gameTime));
                        Tag(site,$"{DuelMenus.UnitName(item.type)}  {seconds:0}s",Disputed,true);
                    }
            for (int pass = 0; pass < 3; pass++)
            foreach (var u in frame.objects)
            {
                bool pinned = Pinned(u.id);
                if (Hidden(u) || (pinned ? 0 : u.mobile ? 2 : 1) != pass || !Visible(points[u.id])) continue;
                string type = u.type ?? "";
                if (!pinned && (type is "rock" or "hut" or "flag" or "grenades" or "fort_front" or "fort_back" or "bridge_horz" or "bridge_vert" || type.StartsWith("map_object",StringComparison.Ordinal))) continue;
                if (!names.TryGetValue(type,out string name))
                    names[type] = name = type == "medium" ? "MECH" : DuelMenus.UnitName(type);
                string value = Show(MapLayer.Names) || pinned ? name : "";
                if (pinned) value = "#" + u.id + " " + value;
                if (value.Length > 0) Tag(points[u.id],value,Team(u.owner),pinned,unitName: u.mobile);
            }
            UpdateIdleRings();
            rangeStart = marks.Count;
            rangeScale = new Vector2(bounds.x / (map.width * 16 * uv.width), bounds.y / (map.height * 16 * uv.height));
            DrawRanges(data, frame, selected, selection, rangeScale);
            for (int i = used; i < labels.Count; i++) labels[i].box.gameObject.SetActive(false);
            for (int i = usedOrderIcons; i < orderIcons.Count; i++) orderIcons[i].gameObject.SetActive(false);
            SetVerticesDirty();
        }
    }
}
