// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenZ.Sim
{
    internal static partial class OzPortfolioGenerator
    {
        internal enum Front { Classic, Confluence, Switchback, Districts, Causeway }

        // Pick the contest before painting the terrain. Explicit constraints take
        // precedence, including the bridge state needed by the requested feature.
        static void ConfigureFront(Settings s, DrawOptions options, Front front, RandomSeed rng)
        {
            if (options.RequiresIslands || s.specialty == Specialty.IslandOutposts ||
                options.Reference != null || options.Routes == MainRoutes.Direct) return;
            if (s.planet == 2) return; // Keep the Arctic lake, shelf and relay plans.
            bool works = s.specialty == Specialty.BridgeWorks;
            bool automatic = options.Bridges == 0 && !works;
            if (options.Routes == MainRoutes.Detours && front == Front.Confluence) front = Front.Switchback;
            if (front == Front.Confluence)
            {
                if (automatic) s.bridges = 2;
                if (s.bridges != 2 || options.Forts == 1) front = Front.Districts;
                else
                {
                    if (options.Forts == 0) s.forts = 2 + rng.Next(3);
                    if (options.Size < 0 && s.size < 2) s.size = 2 + rng.Next(2);
                    if (options.Sectors < 0) s.sectors = 1;
                }
            }
            if (front == Front.Causeway)
            {
                if (automatic) s.bridges = 1;
                if (s.bridges != 1) front = Front.Districts;
            }
            if (front is Front.Switchback or Front.Districts)
            {
                if (automatic) s.bridges = rng.Next(4) switch
                {
                    0 => 1,
                    1 => 2,
                    _ => s.planet == 3 || rng.Next(2) == 0 ? 4 : 2
                };
                if (s.bridges == 3) return;
            }
            if (front != Front.Classic && front != Front.Confluence && options.Forts == 0 && rng.Next(2) == 0)
                s.forts = 1 + rng.Next(3);
            s.front = front;
        }

        sealed partial class Layout
        {
            int branchX, branchY, fork;
            bool HasLocalFront => settings.front != Front.Classic;

            void SelectFront()
            {
                if (!HasLocalFront) return;
                landform = settings.front switch
                {
                    Front.Confluence => Landform.Confluence,
                    Front.Switchback => Landform.Switchback,
                    Front.Districts => Landform.Districts,
                    _ => Landform.Causeway
                };
                axis = settings.front == Front.Confluence ? Axis.Straight : Axis.Offset;
                if (settings.front is Front.Confluence or Front.Districts) links = Links.Junctions;
                if (settings.front == Front.Causeway) composition = Composition.Spine;
                if (settings.front == Front.Confluence) composition = Composition.Confluence;
            }

            // Crossed courses form four real banks. In the other families two
            // independent arms leave a central ground route even with every deck down.
            void DrawFront()
            {
                bool city = map.planet == "city", marsh = map.planet == "jungle";
                int phase = random.Next(17);
                int depth = volcanic ? 5 + wet : city ? 3 + wet : marsh ? 3 + wet : 3 + Math.Min(1, wet);
                branchX = cx - Math.Min(w / 6, 18);
                branchY = cy - Math.Min(h / 6, 18);
                if (landform == Landform.Confluence)
                {
                    Channel(true, 0, cx, cy, depth, true);
                    fork = random.Next(3) switch { 0 => 0, 1 => w / 8, _ => -w / 8 };
                    branchX = cx - Math.Min(w / 5, 16 + random.Next(9));
                    branchY = cy - Math.Min(h / 5, 16 + random.Next(9));
                    Channel(false, 0, cy, cx + fork, depth, true);
                    if (marsh || volcanic && wet > 0)
                    {
                        int bank = w / 5;
                        Ellipse(bank, cy - depth, 10, 9, volcanic ? ZClass.Impassable : ZClass.Water, volcanic ? 2 : 0);
                    }
                    return;
                }
                if (landform == Landform.Causeway)
                {
                    // A dry central avenue between lateral obstacles. Vary their
                    // reach independently of the position of the central capture.
                    int side = w / 4 + random.Next(5) - 2;
                    if (city)
                    {
                        Channel(false, cy - h / 5, cy + h / 9, side, depth, false);
                        Channel(true, side, cx - 9, cy - h / 5, depth, false);
                    }
                    else if (volcanic)
                    {
                        Channel(false, cy - h / 4, cy + h / 6, side, depth + 1, false);
                        Channel(true, side, cx - 8, cy - h / 7, depth - 1, false);
                    }
                    else
                    {
                        Ellipse(side, cy - h / 13, w * (marsh ? .129 : .095), h * .14, ZClass.Water);
                        if (marsh || wet > 0) Ellipse(side + 7, cy + 2, 7 + wet, 7 + wet, ZClass.Water);
                    }
                    return;
                }
                int left = RoadGateX + 3;
                if (landform == Landform.Switchback)
                {
                    branchY = cy - Math.Max(12, h / 9);
                    Channel(true, left, cx + w / 8 + random.Next(6), branchY, depth, false);
                    if (city || volcanic || marsh)
                        Channel(false, branchY, cy + h / 12, left + 6, Math.Max(3, depth - 1), false);
                }
                else
                {
                    // Right-angle docks in City, lobed inlets in Jungle, and
                    // hooked flows in Volcanic. Each elbow has two crossing axes.
                    branchX = Math.Max(19, w / 5);
                    branchY = cy - Math.Max(17, h / 6);
                    Channel(true, branchX, cx - 3, branchY, depth, false);
                    Channel(false, branchY, cy + h / 7, branchX, depth, false);
                    if (marsh) Ellipse(branchX, branchY, 11, 10, ZClass.Water);
                }

                void Channel(bool horizontal, int first, int last, int baseline, int radius, bool through)
                {
                    int length = last - first;
                    for (int k = 0; k <= length; k++)
                    {
                        int along = first + k;
                        double t = (double)k / length;
                        int centre = baseline;
                        int size = radius;
                        if (!city)
                        {
                            centre += (int)Math.Round((marsh ? 4 : 3) * Math.Sin(t * 7 + phase) * Math.Sin(t * Math.PI));
                            size += (int)Math.Round((marsh ? 2 : 1.5) * Math.Sin(phase + t * 12));
                            if (!through) size = Math.Min(size, 2 + length - k);
                        }
                        if (through) size = Math.Min(size, 1 + k / 2);
                        size = Math.Max(1, size);
                        for (int p = centre - size; p < centre + size; p++)
                        {
                            int x = horizontal ? along : p, y = horizontal ? p : along;
                            if ((uint)x >= w || (uint)y >= h) continue;
                            int i = Index(x, y), j = Mirror(i);
                            if (protectedClearance.Contains(i) || !through && reserved[i]) continue;
                            map.classes[i] = map.classes[j] = volcanic ? (int)ZClass.Impassable : (int)ZClass.Water;
                            map.lava[i] = map.lava[j] = volcanic ? 2 : 0;
                            reserved[i] = reserved[j] = false;
                        }
                    }
                }
            }

            bool PlanFrontDecks(List<ZMapData.Obj> decks)
            {
                if (bridgeMode == 1) return true;
                bool ring = landform == Landform.Confluence;
                int x = ring ? branchX - 2 : cx - Math.Min(16, w / 8) - 2;
                var first = BridgePairs(x, bridgeMode == 4, false, ring ? cy : branchY).FirstOrDefault();
                if (first == null) return false;
                decks.AddRange(first);
                if (ring || landform == Landform.Districts)
                {
                    int y = ring ? branchY - 2 : cy - 4;
                    var other = BridgePairs(y, bridgeMode == 4, true, ring ? cx + fork : branchX)
                        .FirstOrDefault(pair => pair.All(b => decks.All(d => !Bounds(d).Inflate(6).Intersects(Bounds(b)))));
                    if (other != null) decks.AddRange(other);
                    else if (ring) return false;
                }
                return true;
            }

            bool PaveConfluence(List<ZMapData.Obj> decks)
            {
                foreach (var b in decks)
                {
                    map.objects.Add(b);
                    PaintBridgeDeck(b);
                }
                var vertical = decks.First(b => b.oid == 6);
                var horizontal = decks.First(b => b.oid == 7);
                int x = vertical.x + 1, y = horizontal.y + 1;
                int edge = RoadGateX + random.Next(4), far = w - edge - 2;
                sideRoad = edge;
                mainRoadY = y;
                // Loop around the central junction of the two channels. Loss of
                // one span reverses the reinforcement route around the other three.
                Road(edge, y, horizontal.x, y);
                Road(horizontal.x + horizontal.extra_links + 4, y, far, y);
                Road(x, y, x, vertical.y - 1);
                Road(x, vertical.y + vertical.extra_links + 5, x, h - 2 - y);
                int gate = fortX + 4, exit = fortY + 12;
                Road(gate, exit, gate, y);
                // On an elongated approach, close a second loop on the far
                // bank. The horizontal span can then be reached from two lanes.
                if (y >= RoadGateX + 20 && (map.planet == "city" || random.Next(2) == 0))
                {
                    int outside = gate < cx ? far : edge;
                    int inside = gate < cx ? w - 2 - x : x;
                    int rear = Math.Max(RoadGateX, y - h / 5);
                    TryDryRoad(RoadCells(outside, y, outside, rear)
                        .Concat(RoadCells(outside, rear, inside, rear)).Concat(RoadCells(inside, rear, inside, y)));
                }
                if (gate < cx ? gate < edge : gate > far)
                    Road(gate, y, gate < cx ? edge : far, y);
                return true;
            }
        }
    }
}
