using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{

    /// <summary>
    /// Zod has no such rule: level 10's water is plain
    /// shallow water there. Before this kit no rule of the project counted cold at all.
    ///   where      every map of the snow biome (ZMapData.planet "arctic", "ice", "snow" or "winter": <see cref="BiomeIsCold"/>; level 10 today). A later
    ///              snow level gets the rule by its planet alone. Every other map: nothing runs, nothing changes.
    ///   swimming   a robot whose centre is on an OPEN WATER tile: a Water / DeepWater tile that is not ice (map ice layer 2 = ice sheet, 3 = a crossing
    ///              slab that holds; a slab that is broken is open water until it refreezes). Not on land, not on a ford or ice, not on a
    ///              bridge deck (none on level 10), never inside a vehicle (a robot that gets in is no longer an object). Vehicles and the Bizon
    ///              never count. Not the fort roof defender, not EvilZod (his own death look; a boss in a lake by accident would be a cheap end).
    ///   cold       ZObject.ColdTicks: +1 every tick the robot swims, -<see cref="OzColdSwim.DrainPerTick"/> every tick it does not (it drains twice as
    ///              fast as it builds). <see cref="OzColdSwim.FullTicks"/> = 1400 ticks = 14 s of swimming in a row from warm.
    ///   frozen     at full: ZObject.ColdFrozen, then the normal death with no killer and no kill credit (SetHealth(0) + UpdateObjectHealth, as the
    ///              ice crossing's sinking); the view shows the robot frozen in a block of ice that bobs 3 s and sinks (View/OzColdSwimView.cs).
    ///   routes     on such a map the robots' path weight of every open-water tile is x <see cref="OzColdSwim.OpenWaterPathMul"/> (fords and ice keep
    ///              Zod's water weight), and a straight line over open water is no straight line for a robot (the A* decides), so the computer's
    ///              squads and every automatic route walk round the lakes over land and the fords. A player's click INTO the water still walks
    ///              in, and where water is the only way the route still swims (his risk: the thermometer over the robot warns him).
    ///              Route study (the 30 key places of level 10, 435 routes): Zod's weights put a 10-tile swim on a route and
    ///              61 routes had a swim longer than 82 px (70 % of the slowest robot's 14 s); at x5 the longest swim on any route is 2.4 tiles
    ///              and the routes are 8.7 % longer on average.
    ///   retreat    the weights alone still froze 5 to 15 computer robots in a 15-minute match (squad members walking in their leader's V formation
    ///              straight over water, attack moves, members idle where the order ended; headless matches 3 Dec). So while a COMPUTER team's robot
    ///              swims with <see cref="OzColdSwim.RetreatTicks"/> (3 s) of cold or more, its squad leader gets a move to the nearest dry land
    ///              (<see cref="ColdShore"/>: a land tile with no open water round it), again every <see cref="OzColdSwim.RetreatEveryTicks"/>
    ///              per squad while it is still in the water (the computer's own next order may send it back; the rule then turns it again).
    ///              This retreat is for computer teams only: the human player's orders into the water are kept, the thermometer warns him.
    ///   automatic  (review fix 3 Dec) no automatic placement leaves a robot in the water: (1) a group move to a point on land never gives a
    ///              robot an arrival spot on open water (ZSlots.Candidates hook, <see cref="ColdSlotWet"/>); a click INTO the water keeps every
    ///              spot; (2) a HUMAN squad with no order running (leader idle: no waypoint, not moving, no target) that has a member cold in the water is walked to dry land
    ///              (<see cref="ColdStraggler"/>), unless its last order was a click into the water or a stop in it (ZObject.ColdOrderWet):
    ///              that stays the player's own risk; (3) a computer team's move whose goal is open water goes to the nearest dry land instead
    ///              (<see cref="ColdBotGoals"/>, SendWaypoints hook), so the retreat and the computer's own orders no longer undo each other.
    /// Deterministic: whole ticks and tile tests, object order, no random draw, no float. Switch <see cref="OzColdSwim.On"/> (the game sets it at
    /// every start: <see cref="OzColdSwim.Game"/> and not 'Zod exact'; headless default off). Off: no grid change, no tick work, no fingerprint
    /// part: the match is today's bit for bit.
    /// </summary>
    public static class OzColdSwim
    {
        /// <summary>The rule switch read by the rules (grids at the world's creation, every tick, the fingerprint). False = today's game exactly.</summary>
        public static bool On = false;
        /// <summary>The build's choice for the game: ZGame sets <see cref="On"/> = Game and not 'Zod exact' at every level start.</summary>
        public static bool Game = true;
        /// <summary>Ticks of swimming from warm to frozen (100 ticks a second: 14 s).</summary>
        public const int FullTicks = 1400;
        /// <summary>Cold lost per tick out of the water (twice as fast as it builds).</summary>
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
        /// <summary>Counters (checks, the view's proof lines): robots frozen (human / computer teams), robot ticks spent swimming, the highest cold
        /// any robot reached (ticks), robots that started a swim, open-water tiles weighted, swims that ended before full.</summary>
        public int ColdFrozenHuman, ColdFrozenCpu, ColdSwimTicks, ColdTopTicks, ColdSwimStarts, ColdWaterTiles, ColdSwimsSurvived;
        /// <summary>Counters: computer squads sent to the nearest land, robots whose nearest land was not found within the search.</summary>
        public int ColdRetreats, ColdRetreatNoShore;
        /// <summary>Counters (review fix): human squads walked out of the water while idle, computer move goals on open water
        /// moved to land, robot arrival spots on open water skipped, computer squads sent back to land more than 3 times in a row (retreats
        /// at most 2 s apart), the longest such run.</summary>
        public int ColdStragglersHuman, ColdBotGoalsMoved, ColdSlotsSkipped, ColdRetreatLoops, ColdRetreatRunTop;
        bool coldKnown, coldMap;
        readonly List<ZObject> coldBridges = new List<ZObject>();
        double coldBridgesAt = -1;

        /// <summary>This map is of the snow biome (its planet), whatever the switch says.</summary>
        public bool ColdWaterMap { get { if (!coldKnown) { coldKnown = true; coldMap = Map != null && Map.HasIce && OzColdSwim.BiomeIsCold(Map.planet); } return coldMap; } }
        /// <summary>The rule runs on this map now.</summary>
        public bool ColdSwimLive => ColdWaterMap && (DuelIsReplica ? replicaColdWater : OzColdSwim.On);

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
            // A coordinated attack may finish crossing to a dry firing post. Keep a full retreat interval in reserve.
            if (UseAi2026TacticalGroups && o.ColdTicks + OzColdSwim.RetreatTicks < OzColdSwim.FullTicks &&
                lead.PathMode == WpMode.Attack)
                foreach (var bot in Bots)
                    if (bot.Team == lead.Owner && bot.FinishingVolleyCrossing(lead)) return;
            if (TickIndex - lead.ColdRetreatTick < OzColdSwim.RetreatEveryTicks) return;
            lead.ColdRetreatRun = TickIndex - lead.ColdRetreatTick <= 2 * OzColdSwim.RetreatEveryTicks ? lead.ColdRetreatRun + 1 : 1;   // (sent back again within 2 s: the same run)
            if (lead.ColdRetreatRun == 4) ColdRetreatLoops++;
            if (lead.ColdRetreatRun > ColdRetreatRunTop) ColdRetreatRunTop = lead.ColdRetreatRun;
            lead.ColdRetreatTick = TickIndex;
            // The nearest landing for the leader can leave a trailing member in the water.
            bool stalled = lead != o && lead.ColdRetreatRun >= 4 && !ColdSwimmingNow(lead);
            bool critical = lead == o && lead.Minions.Count > 0 &&
                o.ColdTicks + OzColdSwim.RetreatTicks >= OzColdSwim.FullTicks;
            bool modern = false;
            if (stalled || critical)
                foreach (var bot in Bots)
                    if (bot.Team == lead.Owner && ZAiDifficulty.IsModern(bot.Difficulty)) { modern = true; break; }
            ZObject trailing = null;
            if (critical && modern)
                foreach (var member in lead.Minions)
                    if (!member.Destroyed && member.KillAt < 0 && member.Owner == lead.Owner &&
                        member.ColdTicks + OzColdSwim.RetreatTicks >= OzColdSwim.FullTicks &&
                        (trailing == null || member.ColdTicks > trailing.ColdTicks) && ColdSwimmingNow(member))
                        trailing = member;
            // Seek the first dry tile for an urgent rescue, or more formation space after repeated attempts.
            int sx, sy;
            if (!(trailing != null && ColdShore(trailing.CenterX >> 4, trailing.CenterY >> 4, 0, out sx, out sy)) &&
                !(modern && stalled && ColdShore(lead.CenterX >> 4, lead.CenterY >> 4, 3, out sx, out sy)) &&
                !ColdShore(o.CenterX >> 4, o.CenterY >> 4, 2, out sx, out sy) &&
                !ColdShore(o.CenterX >> 4, o.CenterY >> 4, 1, out sx, out sy)) { ColdRetreatNoShore++; return; }
            if (SendWaypoints(o.Owner, lead, new[] { ZWaypoint.Move(sx * 16 + 8, sy * 16 + 8, false) })) ColdRetreats++;
        }

        /// <summary>A HUMAN team's robot cold for 3 s in the water while its squad has no order running: its leader (or the robot itself when it
        /// is alone) has no waypoint, does not move and has no target, and it stands on land, or in the water while its last order did NOT
        /// send it into the water (<see cref="ZObject.ColdOrderWet"/>: an arrival spot it could not reach, a formation that left a member in
        /// the lake). The leader gets one move to the nearest dry land round it (its members follow), at most once every RetreatEveryTicks per
        /// squad. Never moved: a squad still on its way or fighting, and a robot whose last order was a click into the water or a stop in it
        /// (that is the player's own risk; the thermometer warns him).</summary>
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

        /// <summary>Fix1 round 2 (N41, exe of 6 Dec): a HUMAN team's robot that swims where the player's click put it (its own or its leader's
        /// <see cref="ZObject.ColdOrderWet"/>) does not walk out of the water by its own idle rules: when every waypoint of its leader is a walk
        /// the robots started themselves (ZObject.CheckPassiveEngage's grab of a flag, a vehicle or a crate: not given by the player, attackTo;
        /// it starts when the 20 s calm start ends), the leader and its members drop it at once (the DV84 watch then counts that grab as failed
        /// and leaves the target alone for a while). Kept: every order of the player (playerGiven), a chase or attack of an enemy, a squad
        /// with no wet mark (walked out by ColdStraggler as before). Computer teams never come here. Whole numbers / bools only.</summary>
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

        /// <summary>The nearest DRY tile (8-neighbour steps over the robots' passable tiles, fixed order): passable for a robot, with no open water
        /// within <paramref name="margin"/> tiles round it (2: the squad's V trailing its leader stays on land; 1 where the land is too narrow),
        /// within <see cref="OzColdSwim.RetreatSearchTiles"/> steps.</summary>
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

        /// <summary>Dry land for a retreat: robot-passable, and no open water or broken slab within <paramref name="margin"/> tiles.</summary>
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
        internal int ColdTicks;
        internal bool ColdFrozen;
        /// <summary>A computer squad leader: the tick of the rule's last move to dry land (none: a large negative number).</summary>
        internal long ColdRetreatTick = long.MinValue / 2;
        /// <summary>A computer squad leader: retreats in a row (each within 2 s of the last), for the counters only.</summary>
        internal int ColdRetreatRun;
        /// <summary>The robot's last order (SendWaypoints, rule live) ended in the water: a move / forced move to a wet tile, or a stop given in
        /// the water. Such a robot idle in the water is the player's choice and is never walked out (ZWorld.ColdStraggler).</summary>
        internal bool ColdOrderWet;
        /// <summary>0 warm .. 1 frozen (view only).</summary>
        public double ColdShare => ColdTicks <= 0 ? 0 : ColdTicks >= OzColdSwim.FullTicks ? 1 : ColdTicks / (double)OzColdSwim.FullTicks;
    }
}
