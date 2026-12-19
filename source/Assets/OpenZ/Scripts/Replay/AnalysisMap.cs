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
        Shapes = 1, Names = 2, Borders = 4, Numbers = 8, Health = 16, Paths = 32,
        Orders = 64, Idle = 128, Groups = 256, Fire = 512
    }

    internal sealed class AnalysisMap : MaskableGraphic
    {
        // Reconstruct boundaries between tile centres. Keep the CPU work off the UI thread.
        internal static (int width, int height, Color32[] pixels, MapLayer available) Bake(AnalysisRecording data)
        {
            var map = data.Map;
            int samples = Math.Min(24, 4096 / Math.Max(map.width, map.height));
            int w = map.width * samples, h = map.height * samples;
            var pixels = new Color32[w * h];
            int ground = map.planet switch
            {
                "desert" => 0x957958, "arctic" => 0x839ba5, "volcanic" => 0x654b4a,
                "city" => 0x545e68, "jungle" => 0x365948, _ => 0x475e4e
            };
            int[] palette = { ground, 0xc3ac80, 0x286383, 0x212d35, 0x143954, 0xbe5334 };
            int Tile(int x, int y)
            {
                int i = Math.Clamp(y, 0, map.height - 1) * map.width + Math.Clamp(x, 0, map.width - 1);
                return map.HasLava && map.lava[i] > 0 ? 5 : Math.Clamp(map.classes[i], 0, 4);
            }
            var weights = new float[palette.Length];
            for (int y = 0; y < h; y++)
            {
                float v = (y + .5f) / samples - .5f;
                int row = (int)Math.Floor(v);
                v -= row;
                int a = 0, b = 0, c = 0, d = 0, last = -2;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + .5f) / samples - .5f;
                    int col = (int)Math.Floor(u);
                    u -= col;
                    if (last != col)
                    {
                        last = col;
                        a = Tile(col, row); b = Tile(col + 1, row);
                        c = Tile(col, row + 1); d = Tile(col + 1, row + 1);
                    }
                    int kind = a, light = 0;
                    if (a != b || a != c || a != d)
                    {
                        weights[a] = weights[b] = weights[c] = weights[d] = 0;
                        weights[a] += (1-u)*(1-v); weights[b] += u*(1-v);
                        weights[c] += (1-u)*v; weights[d] += u*v;
                        if (weights[b] > weights[kind]) kind = b;
                        if (weights[c] > weights[kind]) kind = c;
                        if (weights[d] > weights[kind]) kind = d;
                        float edge = Math.Max(0, 1 - Math.Abs(weights[kind] - .5f) * 6);
                        light = (int)(edge * (kind switch { 2 => 55, 3 => 26, 4 => 16, _ => -19 }));
                    }
                    int rgb = palette[kind];
                    pixels[(h-1-y)*w+x] = new Color32((byte)((rgb >> 16) + light),
                        (byte)(((rgb >> 8) & 255) + light), (byte)((rgb & 255) + light), 255);
                }
            }
            MapLayer available = 0;
            if (map.zones?.Count > 0) available |= MapLayer.Borders | MapLayer.Numbers;
            if (data.Shots.Count > 0) available |= MapLayer.Fire;
            foreach (var frame in data.Frames)
            {
                if (frame.aiGroups != null)
                    foreach (var group in frame.aiGroups)
                        if (group?.members?.Length > 0) available |= MapLayer.Groups;
                foreach (var unit in frame.objects)
                {
                    if (unit.destroyed) continue;
                    available |= MapLayer.Shapes | MapLayer.Names;
                    if (unit.maxHp > unit.hp && unit.hp > 0) available |= MapLayer.Health;
                    if (!unit.mobile) continue;
                    if (unit.route?.Length >= 2) available |= MapLayer.Paths;
                    if (!string.IsNullOrEmpty(unit.order)) available |= MapLayer.Orders;
                    if (Idle(unit)) available |= MapLayer.Idle;
                }
            }
            return (w, h, pixels, available);
        }

        static bool Idle(DebugUnit u) => u.owner > 0 && u.order == "None" && !ZBuildLists.IsCannon(u.type);
        static readonly Color32[] Teams =
        {
            new(184,198,207,255), new(255,87,83,255), new(76,166,255,255), new(91,221,134,255),
            new(255,216,78,255), new(219,133,255,255), new(63,229,221,255), new(255,255,255,255), new(39,39,49,255)
        };
        static Color32 Team(int owner) => Teams[(uint)owner < Teams.Length ? owner : 0];
        static readonly Color32 Ink = new(9,17,26,255);
        enum Shape { Solid, Robot, Vehicle, Cannon, Building, Fort, Flag, Ring, Group, Supply }
        const int Cell = 64;
        internal static Texture2D Symbols()
        {
            var atlas = new Texture2D(Cell * 10, Cell, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear };
            var pixels = new Color32[atlas.width * Cell];
            for (int y = 0; y < Cell; y++)
            for (int x = 0; x < atlas.width; x++)
            {
                float dx = (x % Cell - 31.5f) / 26, dy = (y - 31.5f) / 26;
                float u = Mathf.Abs(dx), v = Mathf.Abs(dy), r = Mathf.Sqrt(u*u + v*v);
                bool inside = (Shape)(x / Cell) switch
                {
                    Shape.Solid => true,
                    Shape.Vehicle => u < 1 && v < .7f && u + v < 1.4f,
                    Shape.Cannon => u + v < 1.1f,
                    Shape.Building => Mathf.Max(u,v) < .9f,
                    Shape.Fort => u < .95f && dy > -.88f && dy < 1.05f - .55f*u,
                    Shape.Flag => dx > -.55f && dy < 1 && (dx < -.36f || Mathf.Abs(dy-.55f) < .45f - .31f*(dx+.4f)),
                    Shape.Ring => r > .84f && r < 1,
                    Shape.Group => r > .86f && r < 1 && Mathf.Sin(12*Mathf.Atan2(dy,dx)) > -.3f,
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
        readonly List<Rect> occupied = new();
        readonly List<(Rect rect,int zone)> badges = new();
        readonly int[] army = new int[Teams.Length], territories = new int[Teams.Length];

        internal int TerritoryAt(Vector2 uv)
        {
            var point = Vector2.Scale(new Vector2(uv.x,1-uv.y),size);
            foreach (var badge in badges) if (badge.rect.Contains(point)) return badge.zone;
            return -1;
        }

        internal string Balance()
        {
            string result = "";
            for (int i = 1; i < Teams.Length; i++)
                if (army[i] + territories[i] > 0)
                    result += $"    T{i}   {army[i]} units  /  {territories[i]} zones";
            return result;
        }
        readonly List<(Vector2 point, int id)> targets = new();
        readonly Dictionary<int, string> groups = new();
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
                float left = ((int)m.shape + .04f) / 10, right = left + .092f;
                mesh.AddVert(p-x-y, m.color, new Vector2(left,.04f));
                mesh.AddVert(p-x+y, m.color, new Vector2(left,.96f));
                mesh.AddVert(p+x+y, m.color, new Vector2(right,.96f));
                mesh.AddVert(p+x-y, m.color, new Vector2(right,.04f));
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

        void Tag(Vector2 p, string value, Color32 color, bool priority, int zone = -1)
        {
            bool number = zone >= 0;
            float width = Mathf.Min(size.x, Mathf.Clamp(12 + value.Length * 7.6f, 24, 208));
            for (int i = 0; i < (number ? 1 : 4); i++)
            {
                float x = i switch { 2 => p.x+12, 3 => p.x-width-12, _ => p.x-width/2 };
                float y = size.y-p.y + (number ? -10 : i switch { 0 => 12, 1 => -36, _ => -10 });
                var rect = new Rect(Mathf.Clamp(x,0,size.x-width), Mathf.Clamp(y,0,Mathf.Max(0,size.y-20)), width, 20);
                bool blocked = false;
                foreach (var other in occupied)
                    if (rect.Overlaps(other)) { blocked = true; break; }
                if (blocked && (!priority || i < 3)) continue;
                occupied.Add(rect);
                if (number) badges.Add((rect,zone));
                if (used == labels.Count)
                {
                    var bg = Hud.Img(transform, "Map label", new Color(.025f,.055f,.09f,.89f));
                    bg.raycastTarget = false;
                    var text = Hud.Label(bg.transform, "Name", "", 14, Color.white, 0, OzStyle.Plain).FillParent(OzH.C,3,0,3,0);
                    if (text.graphic is TMPro.TMP_Text tmp)
                    {
                        tmp.richText = false;
                        tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                        tmp.overflowMode = TMPro.TextOverflowModes.Ellipsis;
                    }
                    text.graphic.raycastTarget = false;
                    labels.Add((bg.rectTransform, text));
                }
                var item = labels[used++];
                item.box.gameObject.SetActive(true);
                item.box.TL(rect.x,rect.y,width,20);
                item.text.color = Color.Lerp(color, Color.white, .55f);
                item.text.Set(value);
                return;
            }
        }

        internal void Render(AnalysisRecording data, DebugFrame frame, Rect uv, Vector2 bounds, MapLayer layers, int selected, int territory, AiDecisionGroup filter)
        {
            size = bounds;
            used = 0;
            marks.Clear(); badges.Clear(); occupied.Clear(); targets.Clear(); groups.Clear(); points.Clear();
            bool Show(MapLayer layer) => (layers & layer) != 0;
            var map = data.Map;
            Vector2 Point(float x, float y) => new((x/(map.width*16)-uv.x)*bounds.x/uv.width,
                (1-y/(map.height*16)-uv.y)*bounds.y/uv.height);
            bool Visible(Vector2 p) => p.x >= 0 && p.x <= bounds.x && p.y >= 0 && p.y <= bounds.y;
            Array.Clear(army,0,army.Length);
            Array.Clear(territories,0,territories.Length);
            bool Hidden(DebugUnit unit) => unit.destroyed || (filter != null && unit.mobile && Array.IndexOf(filter.members,unit.id) < 0);
            foreach (var u in frame.objects)
            {
                points[u.id] = Point(u.x,u.y);
                if (u.mobile && !u.destroyed && (uint)u.owner < army.Length) army[u.owner]++;
            }
            if (Show(MapLayer.Groups) && frame.aiGroups != null)
                foreach (var g in frame.aiGroups)
                    if (g?.members != null)
                        foreach (int id in g.members) groups[id] = g.id;
            var zones = map.zones;
            for (int i = 0; zones != null && i < zones.Count; i++)
            {
                var z = zones[i];
                if (z == null) continue;
                int owner = i < frame.territoryOwners.Length ? frame.territoryOwners[i] : 0;
                if ((uint)owner < territories.Length) territories[owner]++;
                var color = Team(owner);
                Vector2 a = Point(z.x*16f,z.y*16f), b = Point((z.x+(float)z.w)*16,(z.y+(float)z.h)*16);
                if (Show(MapLayer.Borders) || i == territory)
                {
                    a += new Vector2(1,-1); b += new Vector2(-1,1);
                    Vector2 c = new(a.x,b.y), d = new(b.x,a.y);
                    color.a = (byte)(i == territory ? 78 : owner == 0 ? 0 : 25);
                    marks.Add(((a+b)/2, new Vector2(b.x-a.x,a.y-b.y),color,Shape.Solid,0));
                    color.a = 190;
                    if (i == territory) color = OzUi.Amber;
                    Line(a,c,color,1.5f); Line(c,b,color,1.5f); Line(b,d,color,1.5f); Line(d,a,color,1.5f);
                }
                if ((Show(MapLayer.Numbers) || i == territory) && b.x > 0 && b.y < bounds.y && a.x < bounds.x && a.y > 0)
                {
                    Vector2 badge = new(Mathf.Max(0,a.x)+17,Mathf.Min(bounds.y,a.y)-15);
                    if (Visible(badge)) Tag(badge,(i+1).ToString(),color,false,i);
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
            if (Show(MapLayer.Paths))
                foreach (var u in frame.objects)
                {
                    if (Hidden(u) || !u.mobile || u.route == null) continue;
                    var start = points[u.id];
                    for (int i = 1; i < u.route.Length && marks.Count < 8000; i += 2)
                    {
                        var end = Point(u.route[i-1],u.route[i]);
                        Line(start,end,u.id == selected ? (Color32)OzUi.Amber : Team(u.owner),u.id == selected ? 3 : 1.5f);
                        Symbol(end,5,Color.white,Shape.Robot);
                        start = end;
                    }
                }
            // Paint stationary objects first and reserve label space for the pinned unit.
            for (int pass = 0; pass < 3; pass++)
            foreach (var u in frame.objects)
            {
                bool pinned = u.id == selected;
                if (Hidden(u) || (pinned ? 2 : u.mobile ? 1 : 0) != pass) continue;
                Vector2 p = points[u.id];
                if (!Visible(p)) continue;
                string type = u.type ?? "";
                bool prop = type is "rock" or "hut" || type.StartsWith("map_object",StringComparison.Ordinal);
                Shape shape = !Show(MapLayer.Shapes) ? Shape.Robot :
                    u.mobile ? ZBuildLists.IsRobot(type) ? Shape.Robot : ZBuildLists.IsCannon(type) ? Shape.Cannon : Shape.Vehicle :
                    type == "flag" ? Shape.Flag : type.StartsWith("fort_",StringComparison.Ordinal) ? Shape.Fort :
                    type == "grenades" ? Shape.Supply : Shape.Building;
                float diameter = prop ? 6 : shape switch { Shape.Robot => 12, Shape.Fort => 26, Shape.Flag => 24, _ => 18 };
                float angle = shape == Shape.Vehicle && float.IsFinite(u.heading) ? (90-u.heading)*Mathf.Deg2Rad : 0;
                var color = Team(u.owner);
                if (!prop)
                {
                    targets.Add((p,u.id));
                    occupied.Add(new Rect(p.x-7,size.y-p.y-7,14,14));
                }
                Symbol(p,diameter+3,u.owner == 8 ? (Color32)Color.white : Ink,shape,angle);
                Symbol(p,diameter,color,shape,angle);
                if (Show(MapLayer.Idle) && Idle(u)) Symbol(p,diameter+8,OzUi.Amber,Shape.Ring);
                if (groups.ContainsKey(u.id)) Symbol(p,diameter+13,Color.white,Shape.Group);
                if (pinned) Symbol(p,diameter+18,OzUi.Amber,Shape.Ring);
                if (Show(MapLayer.Health) && u.hp > 0 && u.hp < u.maxHp)
                {
                    var left = p + new Vector2(-11,diameter/2+5);
                    float hp = (float)u.hp/u.maxHp;
                    Line(left, left+Vector2.right*22,Ink,5);
                    Line(left, left+Vector2.right*(22*hp),hp < .35f ? Team(1) : Team(3),3);
                }
            }
            for (int pass = 0; pass < 3; pass++)
            foreach (var u in frame.objects)
            {
                bool pinned = u.id == selected;
                if (Hidden(u) || (pinned ? 0 : u.mobile ? 2 : 1) != pass || !Visible(points[u.id])) continue;
                string type = u.type ?? "";
                if (!pinned && (type is "rock" or "hut" || type.StartsWith("map_object",StringComparison.Ordinal))) continue;
                if (!names.TryGetValue(type,out string name))
                    names[type] = name = type == "medium" ? "MECH" : DuelMenus.UnitName(type);
                string value = Show(MapLayer.Names) ? name : "";
                if (pinned) value = "#" + u.id + " " + value;
                if (groups.TryGetValue(u.id,out string group)) value += " " + group;
                if (Show(MapLayer.Orders) && u.mobile && !string.IsNullOrEmpty(u.order)) value += " " + u.order;
                if (value.Length > 0) Tag(points[u.id],value,Team(u.owner),pinned);
            }
            for (int i = used; i < labels.Count; i++) labels[i].box.gameObject.SetActive(false);
            SetVerticesDirty();
        }
    }
}
