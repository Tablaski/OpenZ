using System;
using System.Collections.Generic;
using System.Linq;
using OpenZ.Multiplayer;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        internal const int NeutralStartCostTolerance = 300;
        internal readonly HashSet<ZMapData.Obj> RemovedStartingSources = new HashSet<ZMapData.Obj>();

        void RemoveStartingUnit(ZObject unit)
        {
            if (unit.Source != null) RemovedStartingSources.Add(unit.Source);
            if (unit == PlayableShuttle) PlayableShuttle = null;
            DeleteObject(unit);
        }

        internal void LimitModernBotStartingUnits()
        {
            var modern = Bots.Where(bot => ZAiDifficulty.IsModern(bot.Difficulty)).ToArray();
            if (modern.Length == 0) return;

            var botTeams = new HashSet<Team>(Bots.Select(bot => bot.Team));
            var humans = Objects.Where(o => o.IsFort && !o.Destroyed && o.Owner != Team.Neutral && !botTeams.Contains(o.Owner))
                .Select(o => o.Owner).Distinct().ToArray();
            if (humans.Length == 0) return;

            var counts = Objects.Where(o => o.IsUnit && !o.Destroyed && !o.IsFortDefender).ToLookup(o => o.Owner);
            int limit = humans.Min(team => counts[team].Count());
            foreach (var bot in modern)
            {
                var units = counts[bot.Team];
                // Solo legacy cap never takes a cannon or a fort defence.
                foreach (var unit in units.Where(o => o.Kind != ZKind.Cannon && !o.IsTowerGun).OrderByDescending(o => o.Id)
                    .Take(Math.Max(0, units.Count() - limit)))
                    RemoveStartingUnit(unit);
            }
            FortDoorGuns.RemoveAll(gun => Get(gun.Id) == null);
        }

        // Keep authored turrets, including their facing. Complete the common inventory
        // only if every active player can fit the whole correction without a replacement.
        internal void CompleteOpeningTurrets()
        {
            var forts = Objects.Where(o => o.IsFort && !o.Destroyed && o.Owner != Team.Neutral)
                .OrderBy(o => o.Owner).ToArray();
            if (forts.Length < 2 || forts.Select(f => f.Owner).Distinct().Count() != forts.Length) return;
            var guns = Objects.Where(o => o.IsTowerGun && !o.Destroyed && forts.Any(f => f.Owner == o.Owner)).ToArray();
            var target = guns.GroupBy(o => o.Type).OrderByDescending(g => FortTurretPower(g.Key))
                .ThenBy(g => g.Key, StringComparer.Ordinal)
                .SelectMany(g => Enumerable.Repeat(g.Key, g.GroupBy(o => o.Owner).Max(s => s.Count()))).ToArray();
            if (target.Length > 4 || target.Length * forts.Length == guns.Length) return;
            var plan = new List<(Team owner, string type, int x, int y)>();
            foreach (var f in forts)
            {
                var missing = target.ToList();
                foreach (var gun in guns.Where(o => o.Owner == f.Owner)) missing.Remove(gun.Type);
                if (Objects.Count(o => o.IsUnit && !o.Destroyed && o.Owner == f.Owner) + missing.Count > MAX_UNITS_PER_TEAM) return;
                f.GetCreationMovePoint(out _, out int gateY);
                var mounts = FortTurretMounts(Map, f.LocX, f.LocY, gateY < f.LocY,
                    Objects.Where(o => o.IsBridge && !o.Destroyed).Select(o => (o.LocX, o.LocY, o.WidthPix, o.HeightPix)));
                foreach (var p in mounts)
                {
                    if (missing.Count == 0) break;
                    if (Objects.Any(o => o != f && o.IsUnit && o.LocX < p.x + 32 && o.LocX + o.WidthPix > p.x &&
                        o.LocY < p.y + 32 && o.LocY + o.HeightPix > p.y)) continue;
                    plan.Add((f.Owner, missing[0], p.x, p.y));
                    missing.RemoveAt(0);
                }
                if (missing.Count > 0) return;
            }
            foreach (var p in plan) CreateObject("cannon", p.type, p.x, p.y, p.owner).Ejectable = false;
        }

        // Match authored mobile rosters by model before applying personal extras.
        // Reserve every spawn first. An impossible correction must not favour the
        // first seat processed. A robot entry is one whole squad, not one member.
        internal void CompleteOpeningMobiles()
        {
            if (Time != 0 || DuelIsReplica) return;
            var forts = Objects.Where(o => o.IsFort && !o.Destroyed && o.Owner != Team.Neutral)
                .OrderBy(o => o.Owner).ToArray();
            if (forts.Length < 2 || forts.Select(f => f.Owner).Distinct().Count() != forts.Length) return;
            var units = Objects.Where(o => o.Source != null && !o.Destroyed && !o.IsMinion &&
                !o.IsHero && !o.IsShuttle && !o.IsFortDefender &&
                (o.IsRobot || o.Kind == ZKind.Vehicle) && forts.Any(f => f.Owner == o.Owner) &&
                (skirmishRules == null || skirmishRules.Allows(o.Type))).ToArray();
            var target = units.GroupBy(o => o.Type).OrderBy(g => g.Key, StringComparer.Ordinal)
                .SelectMany(g => Enumerable.Repeat(g.Key, g.GroupBy(o => o.Owner).Max(s => s.Count()))).ToArray();
            if (target.Length * forts.Length == units.Length) return;
            var occupied = Objects.Where(o => !o.Destroyed).ToList();
            var plan = new List<(Team owner, string type, int x, int y)>();
            foreach (var f in forts)
            {
                var missing = target.ToList();
                foreach (var u in units.Where(o => o.Owner == f.Owner)) missing.Remove(u.Type);
                if (missing.Count == 0) continue;
                int extras = skirmishRules == null ? 0 : skirmishRules.Extras.Skip(((int)f.Owner - 1) * 4)
                    .Take(4).Where(t => !string.IsNullOrEmpty(t)).Sum(StartingUnitCount);
                if (Objects.Count(o => o.IsUnit && o.Owner == f.Owner && !o.Destroyed) +
                    missing.Sum(StartingUnitCount) + extras > MAX_UNITS_PER_TEAM) return;
                f.GetCreationMovePoint(out int gx, out int gy);
                var reach = Path.RobotTravelCosts(gx, gy);
                var sites = new List<(int x, int y, int cost)>();
                for (int tx = Math.Max(1, (gx >> 4) - 12); tx <= Math.Min(Path.W - 2, (gx >> 4) + 12); tx++)
                for (int ty = Math.Max(1, (gy >> 4) - 12); ty <= Math.Min(Path.H - 2, (gy >> 4) + 12); ty++)
                {
                    int x = tx * 16, y = ty * 16;
                    if (reach[tx,ty] > 1400 || !NeutralStartGround(x, y) ||
                        HeadStartNearShuttle(tx - 1, ty - 1) ||
                        occupied.Any(o => o.Type == "flag" && FortDistance(x, y, o) < 80 * 80)) continue;
                    sites.Add((x, y, reach[tx,ty]));
                }
                foreach (string type in missing)
                {
                    var p = sites.OrderBy(v => v.cost).ThenBy(v => StartDistance(v.x - gx, v.y - gy))
                        .FirstOrDefault(v => NeutralStartClear(type, v.x, v.y, occupied) &&
                            !plan.Any(q => Math.Abs(q.x - v.x) < 48 && Math.Abs(q.y - v.y) < 48));
                    if (p.x == 0) return;
                    plan.Add((f.Owner, type, p.x, p.y));
                }
            }
            foreach (var p in plan)
            {
                if (ZBuildLists.IsRobot(p.type)) CreateRobotGroup(p.type, p.x - 8, p.y - 8, p.owner);
                else CreateObject("vehicle", p.type, p.x - 16, p.y - 16, p.owner);
            }
        }

        // Independent opening check in duels. Each squad gets at most one objective.
        // Match squads to reachable targets by minimum travel time with dummy slots.
        // This is a conservative veto, not a prediction of the eventual winner.
        static int[] OpeningAssignment(int[,] cost)
        {
            int n = cost.GetLength(0), targets = cost.GetLength(1), m = targets + n;
            var u = new int[n + 1]; var v = new int[m + 1];
            var p = new int[m + 1]; var way = new int[m + 1];
            var min = new int[m + 1]; var used = new bool[m + 1];
            for (int i = 1; i <= n; i++)
            {
                p[0] = i;
                int j = 0;
                for (int k = 0; k <= m; k++) { min[k] = int.MaxValue; used[k] = false; }
                do
                {
                    used[j] = true;
                    int row = p[j], delta = int.MaxValue, next = 0;
                    for (int k = 1; k <= m; k++)
                    {
                        if (used[k]) continue;
                        int d = (k <= targets ? cost[row - 1,k - 1] : 1000000) - u[row] - v[k];
                        if (d < min[k]) { min[k] = d; way[k] = j; }
                        if (min[k] < delta) { delta = min[k]; next = k; }
                    }
                    for (int k = 0; k <= m; k++)
                        if (used[k]) { u[p[k]] += delta; v[k] -= delta; }
                        else min[k] -= delta;
                    j = next;
                } while (p[j] != 0);
                do { int prev = way[j]; p[j] = p[prev]; j = prev; } while (j != 0);
            }
            var result = new int[targets];
            for (int j = 1; j <= targets; j++)
                result[j - 1] = p[j] == 0 ? int.MaxValue : cost[p[j] - 1,j - 1];
            return result;
        }

        static int OpeningRaceBias(List<int[,]>[] paths, List<(int x, int y)> targets)
        {
            int total = 0;
            for (int trial = 0; trial < 32; trial++)
            {
                int[] Arrivals(int side)
                {
                    var matrix = new int[paths[side].Count, targets.Count];
                    for (int r = 0; r < paths[side].Count; r++)
                    {
                        // Paired trials swap perturbations between sides. No game RNG.
                        int k = (trial / 2) * 29 + r * 17 + (side ^ (trial % 2)) * 11;
                        int speed = 85 + (k * 13 + 7) % 31, delay = (k * 73 + 19) % 251;
                        for (int c = 0; c < targets.Count; c++)
                        {
                            var t = targets[c];
                            int d = paths[side][r][t.x >> 4,t.y >> 4];
                            matrix[r,c] = d >= 800000 ? 2000000 : d * speed / 100 + delay;
                        }
                    }
                    return OpeningAssignment(matrix);
                }
                var a = Arrivals(0); var b = Arrivals(1);
                for (int i = 0; i < targets.Count; i++) total += b[i].CompareTo(a[i]);
            }
            return Math.Abs(total);
        }

        // Opening only. A shared pickup is not a surplus, even on an odd-player map.
        // Freeze the original targets so new equipment cannot justify further additions.
        bool openingSurveyed;
#if UNITY_EDITOR
        internal Action<string> OpeningTrace;
#endif
        internal void BalanceNeutralStartingUnits(bool preserveMatchedMultiplayerPlacements = false)
        {
            if (openingSurveyed || Time != 0 || DuelIsReplica) return;
            var forts = Objects.Where(o => o.IsFort && !o.Destroyed && o.Owner != Team.Neutral)
                .GroupBy(o => o.Owner).OrderBy(g => g.Key)
                .Select(g => g.FirstOrDefault(o => o.Type == "fort_front") ?? g.First()).ToArray();
            if (forts.Length < 2) return;
            openingSurveyed = true;
            if (forts.Length == 2 && !AreAllied(forts[0].Owner, forts[1].Owner) && TryBalanceSm08Opening()) return;
            var pickups = Objects.Where(o => !o.IsTowerGun && o.CanBeEntered()).OrderBy(o => o.Id).ToArray();
            if (pickups.Length == 0) return;
            var terrain = new NeutralStartTerrain(this);
            var occupied = Objects.Where(o => !o.Destroyed).ToList();
            var gates = forts.Select(f => { f.GetCreationMovePoint(out int x, out int y); return (x, y); }).ToArray();
            var costs = new int[forts.Length][,];
            var racePaths = forts.Select(f => new List<int[,]>()).ToArray();
            var allies = forts.Select(f => Enumerable.Range(0, forts.Length)
                .Where(j => AreAllied(f.Owner, forts[j].Owner)).ToArray()).ToArray();

            for (int i = 0; i < forts.Length; i++)
            {
                // In hundredths of a ground tile at grunt speed. Include the actual squad
                // starts and speeds, not a straight-line distance from a fort centre.
                int referenceSpeed = Math.Max(1, S.Unit("grunt")?.move_speed ?? 1);
                var squads = Objects.Where(o => o.Owner == forts[i].Owner && o.IsRobot && !o.IsMinion &&
                    !o.Destroyed && !o.IsFortDefender && o.MoveSpeed > 0).OrderBy(o => o.Id).ToArray();
                if (squads.Length == 0 || squads.Length > 12)
                {
                    costs[i] = Path.RobotTravelCosts(gates[i].x, gates[i].y);
                    continue;
                }
                foreach (var robot in squads)
                {
                    var path = Path.RobotTravelCosts(robot.CenterX, robot.CenterY);
                    var best = costs[i];
                    for (int x = 0; x < Path.W; x++)
                    for (int y = 0; y < Path.H; y++)
                    {
                        if (path[x,y] == int.MaxValue) continue;
                        path[x,y] = (int)Math.Min(int.MaxValue, (long)path[x,y] * referenceSpeed / robot.MoveSpeed);
                        if (best != null && path[x,y] < best[x,y]) best[x,y] = path[x,y];
                    }
                    if (forts.Length == 2) racePaths[i].Add(path);
                    if (best == null) costs[i] = forts.Length == 2 ? (int[,])path.Clone() : path;
                }
            }

            // Do not infer a monopoly from a blocked spawn or a disconnected island.
            int Claim(int x, int y, out int first, out int lead)
            {
                first = int.MaxValue;
                int second = int.MaxValue, seat = -1;
                for (int i = 0; i < costs.Length; i++)
                {
                    int d = costs[i][x >> 4, y >> 4];
                    if (d < first) { first = d; seat = i; }
                }
                if (seat >= 0)
                    for (int j = 0; j < costs.Length; j++)
                        if (!AreAllied(forts[seat].Owner, forts[j].Owner))
                            second = Math.Min(second, costs[j][x >> 4, y >> 4]);
                lead = second == int.MaxValue ? 0 : second - first;
                return lead <= Math.Max(NeutralStartCostTolerance, first / 8) ? -1 : seat;
            }

            var sharedOpening = new List<ZObject>();
            var local = new List<(ZObject item, int seat, int time, int lead, int[] profile)>();
            var totals = new int[forts.Length];
            int SideTotal(int seat) => allies[seat].Sum(i => totals[i]);
            foreach (var item in pickups)
            {
                if ((uint)item.CenterX >= Path.WidthPix || (uint)item.CenterY >= Path.HeightPix) continue;
                int seat = Claim(item.CenterX, item.CenterY, out int time, out int lead);
                var profile = terrain.Profile(item, item.CenterX, item.CenterY);
#if UNITY_EDITOR
                if (OpeningTrace != null)
                {
                    string access = string.Join("|", costs.Select(c => c[item.CenterX >> 4, item.CenterY >> 4])
                        .Select(c => c == int.MaxValue ? "blocked" : c.ToString()));
                    string claim = seat < 0 ? "shared-or-isolated" : forts[seat].Owner.ToString();
                    OpeningTrace($"{item.Id},{item.Type},{item.CenterX},{item.CenterY},{claim},{access},{lead}," +
                        string.Join(",", profile) + "," + terrain.CoveredTargets(item));
                }
#endif
                if (seat < 0) { sharedOpening.Add(item); continue; }
                local.Add((item, seat, time, lead, profile));
                totals[seat] += OpeningValue(item, profile, time);
            }

            var slots = forts.Select(f => new List<(int x, int y, int time, int lead)>()).ToArray();
            if (local.Count == 0) return;
            for (int tx = 1; tx < Path.W - 1; tx++)
            for (int ty = 1; ty < Path.H - 1; ty++)
            {
                int x = tx * 16, y = ty * 16;
                int seat = Claim(x, y, out int time, out int lead);
                if (seat >= 0 && NeutralStartGround(x, y)) slots[seat].Add((x, y, time, lead));
            }

            bool checkRace = forts.Length == 2 && racePaths.All(p => p.Count > 0) && pickups.Length <= 128;
            var added = new int[forts.Length];
            var moved = new HashSet<int>();
            foreach (var group in local.GroupBy(p => (p.item.Type, p.item.Health))
                         .OrderByDescending(g => g.Max(p => OpeningValue(p.item, p.profile, p.time)))
                         .ThenBy(g => g.Key.Type, StringComparer.Ordinal))
            {
                // Pair each seat with the richest set of this exact model. No global
                // minimum across seats, which used to erase whole categories in FFA.
                var donor = group.GroupBy(p => p.seat).OrderByDescending(g => g.Count())
                    .ThenByDescending(g => g.Sum(p => OpeningValue(p.item, p.profile, p.time)))
                    .ThenBy(g => g.Key).First();
                int from = donor.Key;
                for (int seat = 0; seat < forts.Length; seat++)
                {
                    if (AreAllied(forts[seat].Owner, forts[from].Owner)) continue;
                    var available = group.Where(p => p.seat == seat).ToList();
                    foreach (var src in donor.OrderByDescending(p => OpeningValue(p.item, p.profile, p.time)))
                    {
                        var unit = src.item;
                        var mirror = MirrorOpening(unit, forts[from], forts[seat]);
                        int Difference(int[] p, int time, int lead) =>
                            ProfileGap(src.profile, p) + Math.Abs(time - src.time) / 50 +
                            Math.Abs(Math.Min(lead, 1200) - Math.Min(src.lead, 1200)) / 100;
                        var match = available.OrderBy(p => p.item.CenterX == mirror.x && p.item.CenterY == mirror.y ? 0 : 1)
                            .ThenBy(p => Difference(p.profile, p.time, p.lead)).ThenBy(p => p.item.Id).FirstOrDefault();
                        var old = match.item;
                        int value = OpeningValue(unit, src.profile, src.time);
                        int before = 0, penalty = int.MaxValue;
                        if (old != null)
                        {
                            available.Remove(match);
                            before = OpeningValue(old, match.profile, match.time);
                            penalty = Difference(match.profile, match.time, match.lead);
                            if ((old.CenterX == mirror.x && old.CenterY == mirror.y && ProfileGap(src.profile, match.profile) == 0) ||
                                terrain.UnderGun(old) || penalty <= 6 || before >= value || moved.Contains(old.Id)) continue;
                            occupied.Remove(old);
                        }
                        else if (added[seat] >= 2 || SideTotal(from) - SideTotal(seat) <= value / 2 ||
                            unit.WidthPix != 32 || unit.HeightPix != 32 || unit.IsShuttle) continue;

                        // A close race on one side of a near-symmetric layout can put
                        // its partner just across the ownership threshold. Keep the pair.
                        if (old == null && (sharedOpening.Any(IsMirror) ||
                            group.Any(other => other.seat == seat && IsMirror(other.item)))) continue;

                        bool IsMirror(ZObject o) => o.Type == unit.Type && o.Health == unit.Health &&
                            (FortDistance(mirror.x, mirror.y, o) <= 64 * 64 ||
                             forts.Length == 2 && FortDistance(Map.WidthPix - unit.CenterX,
                                 Map.HeightPix - unit.CenterY, o) <= 64 * 64);
                        var role = terrain.Role(unit, unit.CenterX, unit.CenterY, forts[from], gates[from]);
                        int bx = -1, by = -1, gain = 0;
                        int deficit = SideTotal(from) - SideTotal(seat);
                        int minGain = Math.Max(1, (SideTotal(from) + SideTotal(seat)) / 20);
                        // Bounded search. Prefer a verified reflection/rotation; on irregular
                        // terrain compare reachable sites in the same capture-time band.
                        var options = slots[seat].Where(p => Math.Abs(p.time - src.time) <= NeutralStartCostTolerance &&
                            (old == null || (FortDistance(p.x, p.y, old) <= 64 * 64 &&
                                GetZoneIndex(p.x - 16, p.y - 16) == old.ZoneIndex)))
                            .OrderBy(p => p.x == mirror.x && p.y == mirror.y ? 0 : 1)
                            .ThenBy(p => Math.Abs(p.time - src.time) + Math.Abs(Math.Min(p.lead,1200) - Math.Min(src.lead,1200)) / 3)
                            .ThenBy(p => StartDistance(p.x - mirror.x, p.y - mirror.y)).Take(128);
                        foreach (var p in options)
                        {
                            if (!NeutralStartClear(unit.Type, p.x, p.y, occupied) ||
                                old != null && !terrain.KeepsGunCoverage(old, p.x, p.y)) continue;
                            var candidate = terrain.Profile(old ?? unit, p.x, p.y);
                            int gap = ProfileGap(src.profile, candidate);
                            if (gap > Math.Min(12, src.profile.Sum() / 4)) continue;
                            // Never counter a home defence with a siege position over another fort.
                            if (candidate[2] != 0 || src.profile[2] != 0) continue;
                            int score = Difference(candidate, p.time, p.lead);
                            if (terrain.Role(unit, p.x, p.y, forts[seat], gates[seat]) != role) score += 4;
                            int delta = OpeningValue(unit, candidate, p.time) - before;
                            if (delta <= 0 || deficit - Math.Abs(deficit - delta) < minGain ||
                                score >= penalty || score > 16) continue;
                            bx = p.x; by = p.y; gain = delta; penalty = score;
                            if (p.x == mirror.x && p.y == mirror.y && gap == 0) break;
                        }
                        if (bx >= 0 && checkRace)
                        {
                            var entries = Objects.Where(o => !o.IsTowerGun && o.CanBeEntered() &&
                                (uint)o.CenterX < Path.WidthPix && (uint)o.CenterY < Path.HeightPix).ToList();
                            var targets = entries.Select(o => (x:o.CenterX, y:o.CenterY)).ToList();
                            int baseline = OpeningRaceBias(racePaths, targets);
                            if (old == null) targets.Add((bx, by));
                            else targets[entries.IndexOf(old)] = (bx, by);
                            // Reject even a small increase in the independent capture imbalance.
                            if (OpeningRaceBias(racePaths, targets) > baseline) bx = -1;
                        }
                        if (bx >= 0)
                        {
                            if (old == null)
                            {
                                old = CreateObject(unit.Kind == ZKind.Cannon ? "cannon" : "vehicle",
                                    unit.Type, bx - 16, by - 16, Team.Neutral);
                                old.Health = unit.Health;
                                added[seat]++;
                            }
                            else
                            {
                                old.SetCords(bx - 16, by - 16);
                                old.ZoneIndex = GetZoneIndex(old.LocX, old.LocY);
                                old.InitRealMoveSpeed(Map);
                                moved.Add(old.Id);
                            }
                            totals[seat] += gain;
                        }
                        if (old != null) occupied.Add(old);
                    }
                }
            }
        }

        // The lava channels on SM08 make geometric mirrors poor matches. Pair the home
        // equipment and put the contested objectives at comparable robot travel costs.
        // Require the original layout and validate every destination before moving anything.
        internal static readonly (string type, int fromX, int fromY, int x, int y)[] Sm08Opening =
        {
            ("gun", 784, 496, 544, 1264),
            ("gun", 512, 784, 592, 1040),
            ("gun", 912, 752, 816, 992),
            ("light", 1040, 1280, 656, 1312),
            ("light", 1104, 832, 1104, 896),
            ("flag", 792, 792, 632, 1064)
        };

        internal bool IsSm08Layout => Map.file == "p02_bb_orig08.map" && Map.width == 86 && Map.height == 110;

        bool TryBalanceSm08Opening()
        {
            if (!IsSm08Layout) return false;
            var occupied = Objects.Where(o => !o.Destroyed).ToList();
            var moves = new List<(ZObject item, int x, int y)>();
            foreach (var site in Sm08Opening)
            {
                if (site.type != "flag" && !occupied.Any(o => o.Type == site.type && o.Owner == Team.Neutral)) continue;
                var item = occupied.FirstOrDefault(o => o.Type == site.type && o.Owner == Team.Neutral &&
                    o.CenterX == site.fromX && o.CenterY == site.fromY);
                if (item == null || item.IsTowerGun || !NeutralStartGround(site.x, site.y) ||
                    !NeutralStartClear(site.type, site.x, site.y, occupied)) return false;
                int x = site.x - item.WidthPix / 2, y = site.y - item.HeightPix / 2;
                if (item.Type == "flag" && GetZoneIndex(x, y) != item.ZoneIndex) return false;
                moves.Add((item, x, y));
            }
            foreach (var (item, x, y) in moves)
            {
                item.SetCords(x, y);
                item.ZoneIndex = GetZoneIndex(x, y);
                item.InitRealMoveSpeed(Map);
            }
            return true;
        }

        static int ProfileGap(int[] a, int[] b)
        {
            int sum = 0;
            for (int i = 0; i < a.Length; i++) sum += Math.Abs(a[i] - b[i]);
            return sum;
        }

        int OpeningValue(ZObject unit, int[] profile, int time)
        {
            int production = Math.Max(30, (int)(S.Unit(unit.Type)?.build_time ?? 0));
            return Math.Max(1, (int)((production + profile.Sum() * 3L) * 2000 / (2000 + time)
                * unit.Health / Math.Max(1, unit.MaxHealth)));
        }

        (int x, int y) MirrorOpening(ZObject item, ZObject a, ZObject b)
        {
            // Select a map isometry from fort positions and local tile correspondence.
            int best = int.MaxValue, bx = 0, by = 0;
            for (int mode = 1; mode < 8; mode++)
            {
                (int x, int y) Transform(int x, int y)
                {
                    if ((mode & 4) != 0) (x, y) = (y, x);
                    return ((mode & 1) != 0 ? -x : x, (mode & 2) != 0 ? -y : y);
                }
                var centre = Transform(a.CenterX - Map.WidthPix / 2, a.LocY + 32 - Map.HeightPix / 2);
                int error = Math.Abs(centre.x + Map.WidthPix / 2 - b.CenterX) +
                    Math.Abs(centre.y + Map.HeightPix / 2 - b.LocY - 32);
                var d = Transform(item.CenterX - a.CenterX, item.CenterY - a.LocY - 32);
                int x = b.CenterX + d.x, y = b.LocY + 32 + d.y;
                for (int dx = -40; dx <= 40; dx += 16)
                for (int dy = -40; dy <= 40; dy += 16)
                {
                    var offset = Transform(dx, dy);
                    if (Map.ClassAt((item.CenterX + dx) >> 4, (item.CenterY + dy) >> 4) !=
                        Map.ClassAt((x + offset.x) >> 4, (y + offset.y) >> 4)) error += 8;
                }
                if (error < best) { best = error; bx = x; by = y; }
            }
            return (bx, by);
        }

        bool NeutralStartGround(int x, int y)
        {
            const int half = ZConst.TILE;
            if (x - half < 0 || y - half < 0 || x + half >= Path.WidthPix || y + half >= Path.HeightPix ||
                Path.WithinImpassable(x - half, y - half, half * 2, half * 2, out _, out _, false)) return false;
            for (int ty = (y - half) / half; ty <= (y + half - 1) / half; ty++)
                for (int tx = (x - half) / half; tx <= (x + half - 1) / half; tx++)
                    if (Map.ClassAt(tx, ty) != ZClass.Ground && Map.ClassAt(tx, ty) != ZClass.Road) return false;
            return true;
        }

        bool NeutralStartClear(string type, int x, int y, List<ZObject> occupied)
        {
            const int half = ZConst.TILE;
            if (InExitLane(x, y, ZPathing.VehicleRadiusOf(type)) ||
                NearGateFace(x - half, y - half, x + half, y + half, 0) ||
                occupied.Any(o => x - half < o.LocX + o.WidthPix && x + half > o.LocX &&
                    y - half < o.LocY + o.HeightPix && y + half > o.LocY)) return false;
            if (ParkingKeepOutMap != Map.file) return true;
            foreach (var (px, py, radius) in ParkingKeepOut)
            {
                int dx = Math.Max(0, Math.Abs(x - px) - half);
                int dy = Math.Max(0, Math.Abs(y - py) - half);
                if (dx * dx + dy * dy <= radius * radius) return false;
            }
            return true;
        }

        static int FortDistance(int x, int y, ZObject fort) => StartDistance(x - fort.CenterX, y - fort.CenterY);
        static int StartDistance(int dx, int dy) => dx * dx + dy * dy;

        [Flags]
        enum NeutralStartRole
        {
            OpenGround = 0, Roadside = 1, OnRoad = 2, Junction = 4, Flag = 8,
            Factory = 16, Bridge = 32, Front = 64, Rear = 128
        }

        sealed class NeutralStartTerrain
        {
            readonly ZWorld world;
            readonly (int x, int y)[] junctions;
            readonly ZObject[] flags, factories, bridges;
            const int RoadSampleRadius = 3, RoadSampleWidth = 2 * RoadSampleRadius + 1;
            readonly int[] sampledRoad = new int[RoadSampleWidth * RoadSampleWidth];
            readonly int[] connectedRoad = new int[RoadSampleWidth * RoadSampleWidth];
            int roadSample;

            // Separate channels: a radar or a road cannot stand in for a factory.
            // Weights are a prior for offline A/B testing, not predicted win rates.
            readonly ZObject[] objectives;
            readonly Dictionary<int, int> territory = new Dictionary<int, int>();
            static int Asset(ZObject o)
            {
                if (o.Type == "vehicle_factory") return 12 + 4 * o.Level;
                if (o.Type == "robot_factory") return 8 + 3 * o.Level;
                if (o.Type == "repair") return 8;
                if (o.Type == "radar") return 6;
                if (o.IsBridge) return 7;
                if (o.Type == "grenades") return 2;
                if (o.CanBeEntered()) return 3 + Math.Min(15, (int)(o.U?.build_time ?? 0) / 25);
                return 0;
            }

            bool InOpeningRange(ZObject unit, int x, int y, int tx, int ty)
            {
                int range = unit.Kind == ZKind.Cannon ? unit.AttackRadius : 64;
                return StartDistance(tx - x, ty - y) <= range * range &&
                    (unit.Kind != ZKind.Cannon || !unit.LosActive || world.Sight.Clear(x, y, 0, tx, ty, 0));
            }

#if UNITY_EDITOR
            internal string CoveredTargets(ZObject unit) => string.Join("|", objectives.Where(o => o != unit &&
                InOpeningRange(unit, unit.CenterX, unit.CenterY, o.CenterX, o.CenterY))
                .Select(o => $"{o.Type}#{o.Id}@zone{o.ZoneIndex}"));
#endif

            internal int[] Profile(ZObject unit, int x, int y)
            {
                var result = new int[11];
                bool Covers(int tx, int ty) => InOpeningRange(unit, x, y, tx, ty);
                territory.TryGetValue(world.GetZoneIndex(x - 16, y - 16), out int home);
                result[0] = home / 3;
                foreach (var o in objectives)
                {
                    if (o == unit || !Covers(o.CenterX, o.CenterY)) continue;
                    if (o.Type == "flag")
                    {
                        territory.TryGetValue(o.ZoneIndex, out int weight);
                        result[1] += 10 + weight;
                    }
                    else if (o.IsFort) result[2] += 20;
                    else
                    {
                        int channel = o.Type == "vehicle_factory" ? 3 : o.Type == "robot_factory" ? 4 :
                            o.Type == "repair" ? 5 : o.Type == "radar" ? 6 : o.IsBridge ? 7 :
                            o.Kind == ZKind.Cannon ? 8 : 9;
                        result[channel] += o.Kind == ZKind.Cannon ? Math.Max(6, Asset(o)) : Asset(o);
                    }
                }
                // A wide intersection often occupies several neighbouring road tiles.
                if (junctions.Any(p => Covers(p.x, p.y))) result[10] = 8;
                return result;
            }

            internal NeutralStartTerrain(ZWorld world)
            {
                this.world = world;
                objectives = world.Objects.Where(o => !o.Destroyed &&
                    (o.IsFort || o.Kind == ZKind.Cannon || o.Type == "flag" || Asset(o) != 0)).ToArray();
                foreach (var zone in objectives.Where(o => o.ZoneIndex >= 0).GroupBy(o => o.ZoneIndex))
                    territory[zone.Key] = zone.Sum(Asset);
                flags = world.Flags.ToArray();
                factories = world.Objects.Where(o => !o.Destroyed && (o.Type == "robot_factory" ||
                    o.Type == "vehicle_factory" || o.Type == "repair")).ToArray();
                bridges = world.Objects.Where(o => o.IsBridge).ToArray();
                var crossings = new List<(int, int)>();
                for (int y = 0; y < world.Map.height; y++)
                    for (int x = 0; x < world.Map.width; x++)
                        if (Road(x, y) && RoadBranches(x, y) >= 3) crossings.Add((x * 16 + 8, y * 16 + 8));
                junctions = crossings.ToArray();
            }

            bool Road(int x, int y) => x >= 0 && y >= 0 && x < world.Map.width && y < world.Map.height &&
                world.Map.ClassAt(x, y) == ZClass.Road;

            internal bool UnderGun(ZObject item) => objectives.Any(o => o != item && o.Kind == ZKind.Cannon &&
                FortDistance(item.CenterX, item.CenterY, o) <= o.AttackRadius * o.AttackRadius &&
                (!o.LosActive || world.Sight.Clear(o.CenterX, o.CenterY, 0, item.CenterX, item.CenterY, 0)));

            internal bool KeepsGunCoverage(ZObject unit, int x, int y)
            {
                if (unit.Kind != ZKind.Cannon) return true;
                int rangeSquared = unit.AttackRadius * unit.AttackRadius;
                return junctions.All(p => StillCovers(p.x, p.y)) &&
                    objectives.All(target => target == unit || StillCovers(target.CenterX, target.CenterY));

                bool StillCovers(int toX, int toY) =>
                    !Covers(unit.CenterX, unit.CenterY, toX, toY) || Covers(x, y, toX, toY);

                bool Covers(int fromX, int fromY, int toX, int toY) =>
                    StartDistance(toX - fromX, toY - fromY) <= rangeSquared &&
                    (!unit.LosActive || world.Sight.Clear(fromX, fromY, 0, toX, toY, 0));
            }

            // Count distinct arms of the same road on the perimeter, including diagonal approaches.
            int RoadBranches(int x, int y)
            {
                const int r = RoadSampleRadius, width = RoadSampleWidth;
                int head = 0, tail = 0;
                roadSample++;
                Visit(r, r);
                while (head < tail)
                {
                    int cell = connectedRoad[head++];
                    int ix = cell % width, iy = cell / width;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            Visit(ix + dx, iy + dy);
                }
                int arms = 0;
                bool last = sampledRoad[width] == roadSample;
                for (int step = 0; step < width - 1; step++) Count(step, 0);
                for (int step = 0; step < width - 1; step++) Count(width - 1, step);
                for (int step = width - 1; step > 0; step--) Count(step, width - 1);
                for (int step = width - 1; step > 0; step--) Count(0, step);
                return arms;

                void Visit(int tx, int ty)
                {
                    if ((uint)tx >= width || (uint)ty >= width) return;
                    int cell = ty * width + tx;
                    if (sampledRoad[cell] == roadSample || !Road(x + tx - r, y + ty - r)) return;
                    sampledRoad[cell] = roadSample;
                    connectedRoad[tail++] = cell;
                }

                void Count(int tx, int ty)
                {
                    bool road = sampledRoad[ty * width + tx] == roadSample;
                    if (road && !last) arms++;
                    last = road;
                }
            }

            internal NeutralStartRole Role(ZObject unit, int x, int y, ZObject fort, (int x, int y) gate)
            {
                const int tile = ZConst.TILE;
                int tx = x / tile, ty = y / tile;
                var role = Road(tx, ty) ? NeutralStartRole.OnRoad : NeutralStartRole.OpenGround;
                for (int oy = -2; oy <= 2 && role == NeutralStartRole.OpenGround; oy++)
                    for (int ox = -2; ox <= 2; ox++)
                        if (Road(tx + ox, ty + oy)) { role = NeutralStartRole.Roadside; break; }

                int junctionRange = unit.Kind == ZKind.Cannon ? Math.Max(4 * tile, unit.AttackRadius) : 4 * tile;
                if (junctions.Any(p => StartDistance(p.x - x, p.y - y) <= junctionRange * junctionRange &&
                    (!unit.LosActive || world.Sight.Clear(x, y, 0, p.x, p.y, 0)))) role |= NeutralStartRole.Junction;
                if (flags.Any(flag => FortDistance(x, y, flag) <= 80 * 80)) role |= NeutralStartRole.Flag;
                if (factories.Any(factory => NearFootprint(x, y, factory))) role |= NeutralStartRole.Factory;
                if (bridges.Any(bridge => NearFootprint(x, y, bridge))) role |= NeutralStartRole.Bridge;

                int direction = Math.Sign(gate.y - fort.CenterY) * (y - fort.CenterY);
                if (direction > Math.Abs(x - fort.CenterX)) role |= NeutralStartRole.Front;
                if (-direction > Math.Abs(x - fort.CenterX)) role |= NeutralStartRole.Rear;
                return role;
            }

            static bool NearFootprint(int x, int y, ZObject o)
            {
                int dx = Math.Max(0, Math.Max(o.LocX - x, x - o.LocX - o.WidthPix));
                int dy = Math.Max(0, Math.Max(o.LocY - y, y - o.LocY - o.HeightPix));
                return StartDistance(dx, dy) <= 64 * 64;
            }
        }
    }
}
