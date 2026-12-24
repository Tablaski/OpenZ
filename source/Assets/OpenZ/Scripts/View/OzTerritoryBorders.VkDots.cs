using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzTerritoryBorders
    {
        const float VkDotLift = .10f;
        const int DotSides = 16;
        static readonly float[] DotRadii = { 1f, 1.32f, 1.65f, 1.9f };
        static readonly Color[] DotColors = { Color.white, Color.red, Color.black, Color.clear };
        static readonly int OverlayColor = Shader.PropertyToID("_Color");
        static readonly int OutlinedDots = Shader.PropertyToID("_OutlinedDots");

        readonly List<(MeshRenderer renderer, Mesh mesh, int zone)> vkBorders = new();
        readonly Dictionary<Team, Material> vkMaterials = new();
        GameObject vkRoot;
        Shader vkShader;
        int vkZonesBuilt;
        bool vkFailed;
        int vkSize = -1;

        void UpdateVkDots()
        {
            if (vkFailed) return;
            if (vkSize != SizeIndex)
            {
                HideVkDots();
                DestroyVkDots();
                vkSize = SizeIndex;
            }
            if (!vkRoot)
            {
                vkShader = Shader.Find("OpenZ/Overlay");
                if (!vkShader)
                {
                    vkFailed = true;
                    Debug.LogWarning("[OpenZ Borders] shader OpenZ/Overlay not found for VK dots");
                    return;
                }
                vkRoot = new GameObject("VkTerritoryDots");
                vkRoot.transform.SetParent(transform, false);
            }
            if (!vkRoot.activeSelf) vkRoot.SetActive(true);

            if (vkZonesBuilt < Zones.Count)
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                do
                {
                    int zone = vkZonesBuilt++;
                    var dotMesh = BuildVkZoneMesh(Zones[zone]);
                    if (!dotMesh) continue;
                    var dots = new GameObject("VkZoneDots" + zone);
                    dots.transform.SetParent(vkRoot.transform, false);
                    if (previewZones != null) dots.layer = gameObject.layer;
                    dots.AddComponent<MeshFilter>().sharedMesh = dotMesh;
                    var renderer = dots.AddComponent<MeshRenderer>();
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    vkBorders.Add((renderer, dotMesh, zone));
                }
                while (vkZonesBuilt < Zones.Count && timer.Elapsed.TotalMilliseconds < BuildMsPerFrame);
            }

            foreach (var border in vkBorders)
            {
                Team shown = TeamColors.Shown(Zones[border.zone].Owner);
                if (!vkMaterials.TryGetValue(shown, out var material))
                {
                    material = new Material(vkShader) { name = "VkTerritoryDots " + shown };
                    material.SetFloat(OutlinedDots, 1f);
                    material.SetColor(OverlayColor, VkBorderColor(shown));
                    vkMaterials.Add(shown, material);
                }
                if (border.renderer.sharedMaterial != material) border.renderer.sharedMaterial = material;
            }
        }

        void HideVkDots()
        {
            if (vkRoot && vkRoot.activeSelf) vkRoot.SetActive(false);
        }

        void DestroyVkDots()
        {
            if (vkRoot) Destroy(vkRoot);
            foreach (var border in vkBorders) Destroy(border.mesh);
            foreach (var material in vkMaterials.Values) Destroy(material);
            vkBorders.Clear();
            vkMaterials.Clear();
            vkRoot = null;
            vkZonesBuilt = 0;
        }

        Color VkBorderColor(Team shown) => shown switch
        {
            Team.Neutral when map.planet == "arctic" => new Color(.22f, .22f, .22f),
            Team.Neutral when map.planet == "city" || (game != null && OzCity.IsBridgeGame(game.level)) => Color.white,
            Team.Neutral => new Color(.8f, .8f, .8f),
            Team.Red => new Color(1f, .24f, .19f),
            Team.Blue => new Color(.30f, .68f, 1f),
            _ => TeamColors.OriginalPaint(shown),
        };

        Mesh BuildVkZoneMesh(ZZone z)
        {
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            AddBorder(true, z.Y, z.X, z.X + z.W);
            AddBorder(true, z.Y + z.H, z.X, z.X + z.W);
            AddBorder(false, z.X, z.Y, z.Y + z.H);
            AddBorder(false, z.X + z.W, z.Y, z.Y + z.H);
            if (v.Count == 0) return null;
            var m = new Mesh { name = "ZoneBorder", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetColors(col); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;

            void AddBorder(bool horizontal, int fixedCoordinate, int start, int end)
            {
                var remaining = new List<(int start, int end)> { (start, end) };
                foreach (var earlier in Zones)
                {
                    if (earlier == z || remaining.Count == 0) break;
                    int across = horizontal ? earlier.Y : earlier.X;
                    int acrossSize = horizontal ? earlier.H : earlier.W;
                    if (fixedCoordinate != across && fixedCoordinate != across + acrossSize) continue;
                    int otherStart = horizontal ? earlier.X : earlier.Y;
                    int otherEnd = otherStart + (horizontal ? earlier.W : earlier.H);
                    // Subtract only the shared portion, including where several zones meet this side.
                    for (int i = remaining.Count - 1; i >= 0; i--)
                    {
                        var span = remaining[i];
                        if (otherEnd <= span.start || otherStart >= span.end) continue;
                        remaining.RemoveAt(i);
                        if (span.start < otherStart) remaining.Add((span.start, otherStart));
                        if (otherEnd < span.end) remaining.Add((otherEnd, span.end));
                    }
                }
                foreach (var span in remaining)
                {
                    if (span.start >= span.end) continue;
                    Edge(v, col, t, Position(span.start), Position(span.end), map);
                }

                Vector3 Position(int coordinate) => horizontal
                    ? new Vector3(coordinate / 8f, 0, -fixedCoordinate / 8f)
                    : new Vector3(fixedCoordinate / 8f, 0, -coordinate / 8f);
            }
        }

        // A solid coloured core with a light rim and a dark outer edge, readable on both bright and dark terrain.
        void Edge(List<Vector3> v, List<Color> col, List<int> t, Vector3 a, Vector3 b, ZMapData map)
        {
            float radius = .12f * DotScale;
            float len = Vector3.Distance(a, b);
            int count = Mathf.Max(1, Mathf.FloorToInt(len / 2.8f));
            for (int dot = 0; dot < count; dot++)
            {
                var p = Vector3.Lerp(a, b, (dot + .5f) / count);
                var px = ZGame.WorldToPx(p); var cls = map.ClassAt(px.x >> 4, px.y >> 4);
                if (cls == ZClass.Impassable || cls == ZClass.DeepWater) continue;
                bool blocked = false;
                for (int j = 0; j < 8; j++)
                {
                    float angle = j * Mathf.PI / 4;
                    var q = p + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (radius * DotRadii[DotRadii.Length - 1]);
                    if (previewHeight == null && game.GroundY(q.x, q.z) > game.TerrainY(q.x, q.z) + 1.2f) { blocked = true; break; }
                }
                if (blocked) continue;
                int center = v.Count;
                v.Add(DotGround(p, cls)); col.Add(Color.white);
                int start = center + 1;
                for (int ring = 0; ring < DotRadii.Length; ring++)
                    for (int j = 0; j < DotSides; j++)
                    {
                        float angle = j * (2f * Mathf.PI / DotSides);
                        var q = p + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (radius * DotRadii[ring]);
                        v.Add(DotGround(q, cls)); col.Add(DotColors[ring]);
                    }
                for (int j = 0; j < DotSides; j++)
                {
                    t.Add(center); t.Add(start + (j + 1) % DotSides); t.Add(start + j);
                }
                for (int ring = 0; ring < DotRadii.Length - 1; ring++)
                    for (int j = 0; j < DotSides; j++)
                    {
                        int k = start + ring * DotSides + j, next = start + ring * DotSides + (j + 1) % DotSides;
                        t.Add(k); t.Add(next); t.Add(k + DotSides);
                        t.Add(next); t.Add(next + DotSides); t.Add(k + DotSides);
                    }
            }
        }

        Vector3 DotGround(Vector3 p, ZClass cls)
        {
            float y = previewHeight != null ? previewHeight(p.x, p.z) : game.GroundY(p.x, p.z);
            if (previewHeight == null && cls == ZClass.Water) y = Mathf.Max(y, OzWaterLevel.At(game.level, p.x, p.z, waterY));
            p.y = y + VkDotLift;
            return p;
        }
    }
}
