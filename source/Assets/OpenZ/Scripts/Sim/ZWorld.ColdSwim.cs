using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                           
                                                                                                                                          
                                                                                        
                                                                                                                                                          
                                                                                                                  
                                                                                                                                                         
                                                                                                                                          
                                                                                                                                                 
                                                                                                                                                  
                                                                                                                                                        
                                                                                                                               
                                                                                                                                                    
                                                                                                                                                 
                                                                                                                                                      
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                    
                                                                                                                             
                                                                                                                                                
                                                                
                                                                                                                                                    
                                                                                                                                                     
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                             
                                                                                                                                           
                                                                                                                                             
                                                                                                                                                
                                                                                                                                                                              
                                                                                                                                            
                                                                                                                                               
                                                                                                                                              
                                                                                                                                                  
                                                                                                                                                
                                               
                  
    public static class OzColdSwim
    {
        /// <summary>The rule switch read by the rules (grids at the world's creation, every tick, the fingerprint). False = today's game exactly.</summary>
        public static bool On = false;
                                                                                                                                            
        public static bool Game = true;
        /// <summary>Ticks of swimming from warm to frozen (100 ticks a second: 14 s).</summary>
        public const int FullTicks = 1400;
                                                                                                
        public const int DrainPerTick = 2;
        /// <summary>Factor on a robot's path weight of an open-water tile on a cold map (Zod's water weight x this; fords and ice x 1).</summary>
        public const int OpenWaterPathMul = 5;
        /// <summary>A computer team's robot that has swum this long (ticks, 3 s) is sent to the nearest land (its squad, one move order).</summary>
        public const int RetreatTicks = 300;
        /// <summary>At most one such order per squad in this many ticks (1 s): the computer's own next order into the water is turned again soon.</summary>
        public const int RetreatEveryTicks = 100;
        /// <summary>How far (tiles, ring by ring) the nearest land is looked for.</summary>
        public const int RetreatSearchTiles = 20;

        /// <summary>The snow biome by the map's planet (the same names as View/OzFogBiomeLooks.BiomeOf).</summary>
        public static bool BiomeIsCold(string planet)
        {
            if (string.IsNullOrEmpty(planet)) return false;
            string p = planet.ToLowerInvariant();
            return p == "arctic" || p == "ice" || p == "snow" || p == "winter";
        }
    }

    public sealed partial class ZWorld
    {
                                                                                                                                                    
                                                                                                                                     
        public int ColdFrozenHuman, ColdFrozenCpu, ColdSwimTicks, ColdTopTicks, ColdSwimStarts, ColdWaterTiles, ColdSwimsSurvived;
        /// <summary>Counters: computer squads sent to the nearest land, robots whose nearest land was not found within the search.</summary>
        public int ColdRetreats, ColdRetreatNoShore;
                                                                                                                              
                                                                                                                                            
                                                               
        public int ColdStragglersHuman, ColdBotGoalsMoved, ColdSlotsSkipped, ColdRetreatLoops, ColdRetreatRunTop;
        bool coldKnown, coldMap;
        readonly List<ZObject> coldBridges = new List<ZObject>();
        double coldBridgesAt = -1;

                                                                                                    
        public bool ColdWaterMap { get { if (!coldKnown) { coldKnown = true; coldMap = Map != null && OzColdSwim.BiomeIsCold(Map.planet); } return coldMap; } }
        /// <summary>The rule runs on this map now.</summary>
        public bool ColdSwimLive => OzColdSwim.On && ColdWaterMap;

        /// <summary>Tile (tx, ty) is open water: Water / DeepWater and not ice (layer 2 sheet, 3 crossing). A crossing's state is not read here.</summary>
        public bool ColdOpenWaterTile(int tx, int ty)
        {
            var c = Map.ClassAt(tx, ty);
            if (c != ZClass.Water && c != ZClass.DeepWater) return false;
            int k = Map.IceKind(tx, ty);
            return k != 2 && k != 3;
        }

        /// <summary>The robot swims now: its centre on open water, or on a crossing slab that is broken; not on a bridge deck.</summary>
        public bool ColdSwimmingNow(ZObject o)
        {
            int tx = o.CenterX >> 4, ty = o.CenterY >> 4;
            var c = Map.ClassAt(tx, ty);
            if (c != ZClass.Water && c != ZClass.DeepWater) return false;
            int k = Map.IceKind(tx, ty);
            if (k == 2) return false;                                                   // the ice sheet holds
            if (k == 3)
            {
                int si = IceSlabIndex(tx, ty);
                if (si < 0 || si >= IceSlabs.Count) return false;                       // the ice rule off: a crossing is ice like the sheet
                if (!IceSlabs[si].Broken) return false;                                  // a slab that holds
            }
            if (coldBridgesAt != Time) { coldBridgesAt = Time; coldBridges.Clear(); foreach (var b in Objects) if ((b.Type == "bridge_vert" || b.Type == "bridge_horz") && !b.Destroyed) coldBridges.Add(b); }
            foreach (var b in coldBridges) if (o.IntersectsObject(b)) return false;      // on a deck over the water
            return true;
        }

        /// <summary>InitPathfinding, after the tile weights: on a cold map with the rule on, every open-water tile weighs x OpenWaterPathMul in the
        /// robots' grids and is no straight line for a robot (ZPathFinder.ColdSwim.cs). Off / any other map: nothing.</summary>
        void ColdSwimGrids()
        {
            Path.ColdClear();
            ColdWaterTiles = 0;
            if (!ColdSwimLive) return;
            for (int j = 0; j < Map.height; j++)
                for (int i = 0; i < Map.width; i++)
                    if (ColdOpenWaterTile(i, j)) { Path.ColdOpenWater(i, j, OzColdSwim.OpenWaterPathMul); ColdWaterTiles++; }
        }

        /// <summary>Once a tick (after the ice crossings): the cold of every robot that swims rises, of every other robot falls; at full it freezes.</summary>
        void ColdSwimTick()
        {
            if (!ColdSwimLive || GameOver) return;                                        // (like lava: nothing after the game is over)
            int n = Objects.Count;
            for (int i = 0; i < n && i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (!o.IsRobot || o.Destroyed || o.KillAt >= 0 || o.MaxHealth <= 0 || o.IsFortDefender || o.IsEvilZod) continue;
                if (ColdSwimmingNow(o))
                {
                    if (o.ColdTicks == 0) ColdSwimStarts++;
                    o.ColdTicks++; ColdSwimTicks++;
                    if (o.ColdTicks > ColdTopTicks) ColdTopTicks = o.ColdTicks;
                    if (o.ColdTicks >= OzColdSwim.FullTicks) { ColdFreeze(o); continue; }
                    if (IsHumanTeam(o.Owner)) { ColdKeepClick(o); if (o.ColdTicks >= OzColdSwim.RetreatTicks) ColdStraggler(o); }   // fix1 round 2: the click's own walk-outs dropped first
                    else if (o.ColdTicks >= OzColdSwim.RetreatTicks) ColdRetreat(o);
                }
                else if (o.ColdTicks > 0)
                {
                    o.ColdTicks -= OzColdSwim.DrainPerTick;
                    if (o.ColdTicks <= 0) { o.ColdTicks = 0; ColdSwimsSurvived++; }
                }
            }
        }

        /// <summary>A computer robot cold for 3 s or more in the water: its squad (its leader's order) moves to the nearest dry land, at most once
        /// every RetreatEveryTicks per squad.</summary>
        void ColdRetreat(ZObject o)
        {
            var lead = o.Leader != null && !o.Leader.Destroyed && o.Leader.KillAt < 0 ? o.Leader : o;
            if (TickIndex - lead.ColdRetreatTick < OzColdSwim.RetreatEveryTicks) return;
            lead.ColdRetreatRun = TickIndex - lead.ColdRetreatTick <= 2 * OzColdSwim.RetreatEveryTicks ? lead.ColdRetreatRun + 1 : 1;   // (sent back again within 2 s: the same run)
            if (lead.ColdRetreatRun == 4) ColdRetreatLoops++;
            if (lead.ColdRetreatRun > ColdRetreatRunTop) ColdRetreatRunTop = lead.ColdRetreatRun;
            lead.ColdRetreatTick = TickIndex;
            if (!ColdShore(o.CenterX >> 4, o.CenterY >> 4, 2, out int sx, out int sy) && !ColdShore(o.CenterX >> 4, o.CenterY >> 4, 1, out sx, out sy)) { ColdRetreatNoShore++; return; }
            if (SendWaypoints(o.Owner, lead, new[] { ZWaypoint.Move(sx * 16 + 8, sy * 16 + 8, false) })) ColdRetreats++;
        }

                                                                                                                                                 
                                                                                                                                           
                                                                                                                                             
                                                                                                                                               
                                                                                                                                             
                                                                                 
        void ColdStraggler(ZObject o)
        {
            var lead = o.Leader ?? o;
            if (lead.Destroyed || lead.KillAt >= 0 || !lead.IsRobot || lead.IsMinion) return;
            if (lead.Waypoints.Count != 0 || lead.IsMoving || lead.AttackObject != null) return;
            if (lead.ColdOrderWet || o.ColdOrderWet) return;                               // his own click into the water (or a stop in it): it holds for
            // EVERY member of the squad, wherever its leader stands (fix1, N41: the member that leads after a freeze may stand on land or a slab;
            // was 'lead.ColdOrderWet && ColdSwimmingNow(lead)'); a squad that got into the water with no such order (marks false) is still walked out
            if (TickIndex - lead.ColdRetreatTick < OzColdSwim.RetreatEveryTicks) return;
            lead.ColdRetreatTick = TickIndex;
            int lx = lead.CenterX >> 4, ly = lead.CenterY >> 4;
            if (!ColdShore(lx, ly, 2, out int sx, out int sy) && !ColdShore(lx, ly, 1, out sx, out sy)) { ColdRetreatNoShore++; return; }
            if (SendWaypoints(lead.Owner, lead, new[] { ZWaypoint.Move(sx * 16 + 8, sy * 16 + 8, false) })) ColdStragglersHuman++;
        }

        /// <summary>Counter (checks): self-started walks (a grab of a flag / vehicle / crate) dropped from a human squad the player clicked into the water.</summary>
        public int ColdGrabsDropped;

                                                                                                                                               
                                                                                                                                                 
                                                                                                                                                
                                                                                                                                                
                                                                                                                                           
                                                                                                                                           
        void ColdKeepClick(ZObject o)
        {
            var lead = o.Leader ?? o;
            if (lead.Destroyed || lead.KillAt >= 0 || lead.IsMinion || !(lead.ColdOrderWet || o.ColdOrderWet)) return;
            int n = lead.Waypoints.Count;
            if (n == 0) return;
            for (int i = 0; i < n; i++)
            {
                var w = lead.Waypoints[i];
                if (w.playerGiven || !w.attackTo || (w.mode != WpMode.Move && w.mode != WpMode.Enter && w.mode != WpMode.PickupGrenades)) return;
            }
            lead.Waypoints.Clear(); lead.StopMove();
            foreach (var m in lead.Minions) if (m != null) { m.Waypoints.Clear(); m.StopMove(); }
            ColdGrabsDropped++;
        }

        /// <summary>Tile (tx, ty) is wet for a robot: open water, or a crossing slab broken now (off the map: false).</summary>
        public bool ColdWetTile(int tx, int ty)
        {
            if (tx < 0 || ty < 0 || tx >= Map.width || ty >= Map.height) return false;
            return ColdOpenWaterTile(tx, ty) || ColdBrokenSlab(tx, ty);
        }

        /// <summary>ZSlots.Candidates hook (robots): while the rule runs, a group move's arrival spot (x, y) on wet water is skipped unless the
        /// clicked point (px, py) is itself on wet water (then the player chose the water and every spot stays). Rule off: false, nothing changes.</summary>
        internal bool ColdSlotWet(int px, int py, int x, int y)
        {
            if (!ColdSwimLive || !ColdWetTile(x >> 4, y >> 4) || ColdWetTile(px >> 4, py >> 4)) return false;
            ColdSlotsSkipped++;
            return true;
        }

        /// <summary>SendWaypoints hook: a COMPUTER team's robot sent to a point on wet water (a move, an attack move, a forced move) is sent to
        /// the nearest dry land round that point instead (margin 2 tiles, else 1; none within the search: the order stays as it is). A human
        /// team's order, an attack on a unit, any other order and the rule off: the list is returned unchanged (the same object).</summary>
        internal IList<ZWaypoint> ColdBotGoals(Team team, ZObject o, IList<ZWaypoint> list)
        {
            if (!ColdSwimLive || list == null || o == null || !o.IsRobot) return list;
            if (list.Count == 0) o.ColdOrderWet = ColdSwimmingNow(o);                      // a stop: in the water = left there on purpose
            else { var last = list[list.Count - 1]; o.ColdOrderWet = (last.mode == WpMode.Move || last.mode == WpMode.ForceMove) && ColdWetTile(last.x >> 4, last.y >> 4); }
            foreach (var m in o.Minions) if (m != null) m.ColdOrderWet = o.ColdOrderWet;     // (a member that takes over the squad keeps the mark)
            if (list.Count == 0 || IsHumanTeam(team)) return list;
            ZWaypoint[] copy = null;
            for (int i = 0; i < list.Count; i++)
            {
                var w = list[i];
                if (w.mode != WpMode.Move && w.mode != WpMode.ForceMove) continue;
                int tx = w.x >> 4, ty = w.y >> 4;
                if (!ColdWetTile(tx, ty)) continue;
                if (!ColdShore(tx, ty, 2, out int sx, out int sy) && !ColdShore(tx, ty, 1, out sx, out sy)) continue;
                if (copy == null) { copy = new ZWaypoint[list.Count]; list.CopyTo(copy, 0); }
                w.x = sx * 16 + 8; w.y = sy * 16 + 8; copy[i] = w;
                ColdBotGoalsMoved++;
            }
            return copy ?? list;
        }


        static readonly int[] coldRingX = { 0, -1, 1, 0, -1, 1, -1, 1 }, coldRingY = { -1, 0, 0, 1, -1, -1, 1, 1 };
        readonly Queue<int> coldQ = new Queue<int>();
        bool[] coldSeen;

                                                                                                                                                    
                                                                                                                                                 
                                                                               
        public bool ColdShore(int tx, int ty, int margin, out int sx, out int sy)
        {
            sx = sy = -1;
            int W = Map.width, H = Map.height;
            if (tx < 0 || ty < 0 || tx >= W || ty >= H) return false;
            if (coldSeen == null || coldSeen.Length != W * H) coldSeen = new bool[W * H]; else Array.Clear(coldSeen, 0, coldSeen.Length);
            coldQ.Clear(); coldQ.Enqueue(ty * W + tx); coldSeen[ty * W + tx] = true;
            int ring = 0, left = 1, next = 0;
            while (coldQ.Count > 0)
            {
                int c = coldQ.Dequeue(), cx = c % W, cy = c / W;
                if (ring > 0 && ColdDry(cx, cy, margin)) { sx = cx; sy = cy; return true; }
                if (ring < OzColdSwim.RetreatSearchTiles)
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = cx + coldRingX[k], ny = cy + coldRingY[k];
                        if (nx < 0 || ny < 0 || nx >= W || ny >= H || coldSeen[ny * W + nx] || !Path.TilePassable(nx, ny, true)) continue;
                        coldSeen[ny * W + nx] = true; coldQ.Enqueue(ny * W + nx); next++;
                    }
                if (--left == 0) { ring++; left = next; next = 0; }
            }
            return false;
        }

                                                                                                                                               
        bool ColdDry(int x, int y, int margin)
        {
            if (!Path.TilePassable(x, y, true)) return false;
            for (int dy = -margin; dy <= margin; dy++)
                for (int dx = -margin; dx <= margin; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= Map.width || ny >= Map.height) continue;
                    if (ColdOpenWaterTile(nx, ny) || ColdBrokenSlab(nx, ny)) return false;
                }
            return true;
        }

        /// <summary>A crossing tile (ice layer 3) whose slab is broken now (open water until it refreezes).</summary>
        bool ColdBrokenSlab(int tx, int ty)
        {
            if (Map.IceKind(tx, ty) != 3) return false;
            int si = IceSlabIndex(tx, ty);
            return si >= 0 && si < IceSlabs.Count && IceSlabs[si].Broken;
        }

        /// <summary>Frozen solid: lost with no killer (no kill credit), the view plays the ice block.</summary>
        void ColdFreeze(ZObject o)
        {
            o.ColdTicks = OzColdSwim.FullTicks; o.ColdFrozen = true;
            if (IsHumanTeam(o.Owner)) ColdFrozenHuman++; else ColdFrozenCpu++;
            o.SetHealth(0); UpdateObjectHealth(o);
        }

        /// <summary>The rules fingerprint's cold part: nothing while the rule does not run (every match as before).</summary>
        ulong ColdSwimFingerprint(ulong h)
        {
            if (!ColdSwimLive) return h;
            int n = 0;
            foreach (var o in Objects) if (o.ColdTicks != 0 || o.ColdRetreatTick >= 0 || o.ColdOrderWet) { h = PerfMix(h, o.Id); h = PerfMix(h, o.ColdTicks); h = PerfMix(h, o.ColdRetreatTick); h = PerfMix(h, o.ColdOrderWet ? 1 : 0); n++; }
            h = PerfMix(h, ColdRetreats); h = PerfMix(h, ColdStragglersHuman); h = PerfMix(h, ColdBotGoalsMoved);
            return PerfMix(h, n);
        }
    }

    public partial class ZObject
    {
        /// <summary>Kit l10_robot_freeze (ZWorld.ColdSwim.cs): cold of this robot in ticks (0 warm .. OzColdSwim.FullTicks frozen); the view's
        /// thermometer reads it. ColdFrozen: it froze solid (its death is the ice block).</summary>
        public int ColdTicks;
        public bool ColdFrozen;
        /// <summary>A computer squad leader: the tick of the rule's last move to dry land (none: a large negative number).</summary>
        public long ColdRetreatTick = long.MinValue / 2;
        /// <summary>A computer squad leader: retreats in a row (each within 2 s of the last), for the counters only.</summary>
        public int ColdRetreatRun;
        /// <summary>The robot's last order (SendWaypoints, rule live) ended in the water: a move / forced move to a wet tile, or a stop given in
        /// the water. Such a robot idle in the water is the player's choice and is never walked out (ZWorld.ColdStraggler).</summary>
        public bool ColdOrderWet;
        /// <summary>0 warm .. 1 frozen (view only).</summary>
        public double ColdShare => ColdTicks <= 0 ? 0 : ColdTicks >= OzColdSwim.FullTicks ? 1 : ColdTicks / (double)OzColdSwim.FullTicks;
    }
}
