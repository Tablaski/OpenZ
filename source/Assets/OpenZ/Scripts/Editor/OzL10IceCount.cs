#if !OPENZ_HARNESS
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OpenZ.Sim;

namespace OpenZ.EditorTools
{
    /// <summary>
    /// Version 1.6, level 10 "The Wall": the counted check of DV213 ice crossings (Sim/ZWorld.Ice.cs, design
    /// level10_winter\ice_fords\ICE_FORDS_DESIGN.md section 6). Headless (ZWorld.Create + Tick, no scene). The test lane is crossing C1
    /// (tiles x 40..43, y 64..71: slabs 14, 15, 16 of the layer), north shore tile row 60, south shore row 74. Menu OpenZ/L10 The Wall/Checks.
    /// </summary>
    public static class OzL10IceCount
    {
        public const string Level = "L10";
        const int LaneX = 42 * 16, NorthY = 60 * 16, SouthY = 75 * 16;
        // fixer 29 Nov (the editor check of 29 Nov, FAIL 13/20, was mostly its own set-up: every vehicle was sent to the SAME south point
        // (42,75) beside three pines (40,74 / 40,76 / 39,75); the second one pushed the first, both planned through the pines and a rock and
        // SHOT them, and those blasts broke slab 16 and the bank slab 17). Now: (1) the lane tests run on LaneMap: level 10 without the
        // destroyable map items (rocks, pines, huts, crates; flags stay) in the box x 26..60, y 46..86 round crossing C1, so no vehicle has
        // anything to shoot on its way (the rules have no hold-fire order: a vehicle with explosives plans through a destroyable rock / tree
        // and shells it, ZPathing NoRocks); (2) every test vehicle has its OWN parking spot on C1's south bank (2 x 2 tiles of free ground,
        // no crossing tile next to it), the first one the deepest: P1 tiles 42-43 x 77-78, P2 tiles 37-38 x 73-74, P3 tiles 39-40 x 73-74
        // (centres below); the way to P1 (x 41-42) passes beside P2 and P3, never over them; (3) a SECOND vehicle is driven onto slab 14
        // first (Via14: a direct order onto the slab, then on to its spot), since the A* weighs a cracked crossing x 40 (x 320 on the heavy
        // grid): a heavy tank sent straight to the south bank over cracked C1 may take the long way round over other fords and never test
        // what the title says.
        const int P1X = 43 * 16, P1Y = 78 * 16, P2X = 38 * 16, P2Y = 74 * 16, P3X = 40 * 16, P3Y = 74 * 16, Via14Y = 66 * 16;

        /// <summary>Fixer 29 Nov: level 10 without its units (NoUnits) and without the destroyable map items round crossing C1 (flags stay).</summary>
        static string LaneMap(string json)
        {
            var m = ZMapData.FromJson(OzV11Kit.NoUnits(json));
            m.objects.RemoveAll(o => o.kind != null && o.kind.StartsWith("map_item:") && o.kind != "map_item:flag" && o.x >= 26 && o.x <= 60 && o.y >= 46 && o.y <= 86);
            return UnityEngine.JsonUtility.ToJson(m);
        }

        static bool Parked(ZObject o) => !o.IsMoving && o.Waypoints.Count == 0;

        /// <summary>Fixer 29 Nov: drive u onto slab 14 (a direct order), and once it touches slab 14 (or stopped short of a slab that is not
        /// broken) on to (x, y). Call the returned action after every tick. After a break it is not sent on (it sank, or it waits at the bank).</summary>
        static Action Via14(ZWorld w, ZObject u, int x, int y)
        {
            var sl = Slab(w, 14); bool second = false;
            Go(w, u, LaneX, Via14Y);
            return () =>
            {
                if (second || !Alive(u)) return;
                if (w.IceTouches(u, sl) || (!sl.Broken && Parked(u))) { second = true; Go(w, u, x, y); }
            };
        }
        /// <summary>Fixer 29 Nov evening (check rows 3 / 3c FAIL: "a second light right after the first: sank"): a vehicle that may get OVER
        /// (the light tank) is led over all three slabs of C1, one leg per slab: onto slab 14 (42,66), slab 15 (42,69), slab 16 (41,71), then to
        /// (x, y). Ordered from slab 14 straight to its spot, the A* (cracked crossing x 40) may turn it back at the bank and round, or bring it
        /// back onto slab 14: a CROSSING is what the row counts. Each leg starts when it touches that slab (or parked short of it, not broken).</summary>
        static Action ViaC1(ZWorld w, ZObject u, int x, int y)
        {
            var legs = new (ZWorld.IceSlab sl, int x, int y)[] { (Slab(w, 15), 42 * 16, 69 * 16), (Slab(w, 16), 41 * 16, 71 * 16), (null, x, y) };
            var s14 = Slab(w, 14); int leg = -1;
            Go(w, u, LaneX, Via14Y);
            return () =>
            {
                if (leg >= legs.Length - 1 || !Alive(u)) return;
                var cur = leg < 0 ? s14 : legs[leg].sl;
                if (cur.Broken || !(w.IceTouches(u, cur) || Parked(u))) return;
                leg++; Go(w, u, legs[leg].x, legs[leg].y);
            };
        }
        public static int CpuMatches = 20; public static double CpuSeconds = 360, SameSeconds = 60;
        /// <summary>Test 12 (28 Nov): computer matches with the strike groups on, their length (the groups start at 8:00), and the bound for a
        /// strike group vehicle standing at a bank (ticks of the rules' clock: the group's own stall release StrikeStallSec 20 s + 5 s).</summary>
        public static int StrikeMatches = 4; public static double StrikeSeconds = 900; public const int BankLimit = 2500;

        static void SetRules(bool ice)
        {
            ZWorld.IceDeviation = ice; ZWorld.MammothDeviation = true; ZWorld.BizonDeviation = true; ZWorld.BizonAmphibDeviation = true;
            ZWorld.IceRiskyV2 = true; ZWorld.IceBizonNoSink = true; ZWorld.IceCpuFordGate = true;   // kit l10_polish_ice: the rule as staged (each off = exe g)
            ZWorld.IceBlastWear = true; ZWorld.IceBlastCalm = true;                                  // 29 Nov: calm blast wear (Sim/ZWorld.IceBlast.cs; off = kit l10_owner28's wear)
            ZWorld.IceFordCount = true;                                                               // 29 Nov evening: crossings counted as told to the owner
        }

        static ZWorld World(string settings, string json, int seed)
        {
            var w = OzV11Kit.World(settings, OzV11Kit.NoUnits(json), seed);
            OzV11Kit.Dummy(w, 80 * 16, 4 * 16);
            var red = w.CreateRobotGroup("grunt", 8 * 16, 100 * 16, Team.Red, 1);   // keeps red alive when every test vehicle sinks
            red.MoveSpeed = 0; red.Damage = 0; red.MaxHealth = red.Health = 1000000000;
            w.Events.Clear();
            return w;
        }

        static ZObject Veh(ZWorld w, string type, int cx, int cy) => OzV11Kit.Place(w, type, cx, cy, Team.Red);
        static void Go(ZWorld w, ZObject u, int x, int y) => OzV11Kit.PlayerMove(w, u, x, y, false);

        static ZWorld.IceSlab Slab(ZWorld w, int id) => w.IceSlabs.First(s => s.Id == id);
        static int Pct(int s) => (int)Math.Round(100.0 * s / ZWorld.IceFull);
        static bool Alive(ZObject o) => OzV11Kit.Alive(o);

        /// <summary>Ticks until done() or max; each() after every tick. Returns the ticks run.</summary>
        static int RunUntil(ZWorld w, int max, Func<bool> done, Action each = null)
        {
            int t = 0;
            for (; t < max; t++) { w.Tick(ZConst.TICK); each?.Invoke(); w.Events.Clear(); if (done != null && done()) break; }
            return t;
        }

        static bool South(ZObject o) => o.CenterY >= SouthY - 24;   // (the north shore rows 56..60, the south rows 74..79)
        static bool North(ZObject o) => o.CenterY <= NorthY + 24;

        public static string Run(string settings, Func<string, string> mapText, bool full)
        {
            var sb = new StringBuilder(); int pass = 0, total = 0;
            void V(bool ok, string what) { total++; if (ok) pass++; sb.AppendLine(OzV11Kit.Verdict(ok, what)); }
            string json = mapText(Level);
            var map = ZMapData.FromJson(json);
            int crossings = 0; if (map.HasIce) for (int i = 0; i < map.ice.Length; i++) if (map.ice[i] == 3) crossings++;
            V(map.HasIce && crossings == 134 && map.iceSlab.Max() == 24, $"D the level's ice layer: {(map.HasIce ? "present" : "MISSING")}, {crossings} crossing tiles (134), {(map.HasIce ? map.iceSlab.Max() : 0)} slabs (24)");
            if (!map.HasIce) return Finish(sb, pass, total);
            SetRules(true);
            string lane = LaneMap(json);   // fixer 29 Nov: tests 1 to 7 (nothing destroyable round C1); tests 8, 9, 10, 12 and 13a keep the level's own map

            // kit l10_polish_ice (IceRiskyV2): tests 1, 2, 3, 5, 7 describe the new rule: every vehicle but the jeep takes a fixed piece of a slab
            // when it drives onto it (light 4500, medium / APC / crane 6500, heavy 8500, Mammoth 11000 of 12000); 0 or less = broken, all on it sink.
            // 1: the jeep never touches the ice
            {
                int ev = 0, minS = ZWorld.IceFull, crossed = 0;
                var w = World(settings, lane, 11);
                var c = Veh(w, "jeep", LaneX, NorthY); bool atSouth = false; int legs = 0;
                Go(w, c, LaneX, SouthY);
                RunUntil(w, 120000, () => legs >= 25, () =>
                {
                    ev += w.Events.Count(e => e.type == ZEventType.IceStage || e.type == ZEventType.IceBreak);
                    foreach (var sl in w.IceSlabs) minS = Math.Min(minS, sl.Strength);
                    if (c.Waypoints.Count > 0 || c.IsMoving) return;
                    bool s = South(c), n = North(c);
                    if (!(s && !atSouth) && !(n && atSouth)) return;
                    legs++; atSouth = s; Go(w, c, LaneX, s ? NorthY : SouthY);
                });
                crossed += legs;
                V(minS == ZWorld.IceFull && ev == 0 && crossed >= 25 && w.IceHitsTotal == 0, $"1 a jeep: {crossed} crossings of C1, slab strength min {Pct(minS)} %, ice events {ev}, entry hits {w.IceHitsTotal}");
            }

            // 2: the FIRST crossing of whole ice: every vehicle gets over and leaves each slab of C1 at 12000 minus its hit (no heal while it is on C1)
            int Hit(string type) => type == "light" ? ZWorld.IceHitLight : type == "heavy" ? ZWorld.IceHitHeavy : type == ZBigTanks.Mammoth ? ZWorld.IceHitMammoth : ZWorld.IceHitMedium;
            foreach (var type in new[] { "light", "medium", "heavy", ZBigTanks.Mammoth })
            {
                var w = World(settings, lane, 12);
                var a = Veh(w, type, LaneX, NorthY); Go(w, a, P1X, P1Y);
                var mins = new Dictionary<int, int>(); foreach (var s in w.IceSlabs) mins[s.Id] = ZWorld.IceFull;
                int worse = 0;
                RunUntil(w, 30000, () => !Alive(a) || South(a) && Parked(a), () =>
                {
                    foreach (var s in w.IceSlabs) mins[s.Id] = Math.Min(mins[s.Id], s.Strength);
                    worse += w.Events.Count(e => e.type == ZEventType.IceStage && e.flag2);
                });
                int want = ZWorld.IceFull - Hit(type), st = ZWorld.IceStageOf(want);
                bool all = mins[14] == want && mins[15] == want && mins[16] == want;
                V(Alive(a) && South(a) && w.IceSinks == 0 && all && worse >= 3,
                  $"2 first crossing, {type}: alive {Alive(a)}, over {South(a)}, slabs 14 / 15 / 16 lowest {mins[14]} / {mins[15]} / {mins[16]} (wanted {want} = stage {st}), crack events {worse}");
            }

            // 3: the SAME type again right after the first (little heal): the light tank gets over (12000 - 2 x 4500 = 3000, critical: still above 0); medium, heavy
            //    and Mammoth break slab 14 and sink. Fixer 29 Nov: the first parks at P1, the second is driven onto slab 14 (Via14) and on to P2;
            //    no vehicle has anything to shoot (LaneMap), so no blast wears C1 (blast hits reported: wanted 0).
            foreach (var type in new[] { "light", "medium", "heavy", ZBigTanks.Mammoth })
            {
                var w = World(settings, lane, 13);
                var a = Veh(w, type, LaneX, NorthY); Go(w, a, P1X, P1Y);
                RunUntil(w, 30000, () => !Alive(a) || South(a) && Parked(a));
                int s14 = Slab(w, 14).Strength;
                bool want = type == "light";
                var b = Veh(w, type, LaneX, NorthY); var legB = want ? ViaC1(w, b, P2X, P2Y) : Via14(w, b, P2X, P2Y);   // fixer 29 Nov evening: the light is led over C1
                int firstBreak = -1, hits0 = Slab(w, 14).Hits, low14 = ZWorld.IceFull;
                RunUntil(w, 30000, () => !Alive(b) || South(b) && Parked(b), () => { legB(); low14 = Math.Min(low14, Slab(w, 14).Strength); foreach (var e in w.Events) if (e.type == ZEventType.IceBreak && firstBreak < 0) firstBreak = w.IceSlabs[e.radius].Id; });
                V(Alive(a) && Alive(b) == want && (want ? firstBreak < 0 && South(b) : firstBreak == 14 && b.IceSunk) && w.IceBlastHits == 0,
                  $"3 a second {type} right after the first: {(Alive(b) ? "crossed" : "sank")} (wanted {(want ? "crossed" : "sank")}), slab 14 when it set off {s14}, entry hits on slab 14 by it {Slab(w, 14).Hits - hits0} (1), slab 14 lowest {low14}, first slab broken {firstBreak}, the first one alive {Alive(a)}, blasts on slabs {w.IceBlastHits} (0)");
            }

            // 3c (critic 28 Nov, point 8; IceHitLight 4500): THREE light tanks in a row, each sent when the one before is over: the first two get
            //     over (12000 -> 7500 cracked -> about 3000 critical, plus a little heal), the THIRD breaks slab 14 and sinks.
            //     Fixer 29 Nov: own spots P1, P2, P3; #2 and #3 driven onto slab 14 first (Via14).
            {
                var w = World(settings, lane, 13);
                var l1 = Veh(w, "light", LaneX, NorthY); Go(w, l1, P1X, P1Y);
                RunUntil(w, 30000, () => !Alive(l1) || South(l1) && Parked(l1));
                var l2 = Veh(w, "light", LaneX, NorthY); var leg2 = ViaC1(w, l2, P2X, P2Y);   // fixer 29 Nov evening: #2 led over C1
                int h2 = Slab(w, 14).Hits;
                RunUntil(w, 30000, () => !Alive(l2) || South(l2) && Parked(l2), leg2);
                int s2 = Slab(w, 14).Strength; h2 = Slab(w, 14).Hits - h2;
                var l3 = Veh(w, "light", LaneX, NorthY); var leg3 = Via14(w, l3, P3X, P3Y);
                int brk3 = -1;
                RunUntil(w, 30000, () => !Alive(l3) || South(l3) && Parked(l3), () => { leg3(); foreach (var e in w.Events) if (e.type == ZEventType.IceBreak && brk3 < 0) brk3 = w.IceSlabs[e.radius].Id; });
                V(Alive(l1) && Alive(l2) && !Alive(l3) && l3.IceSunk && brk3 == 14 && ZWorld.IceHitLight == 4500 && w.IceBlastHits == 0,
                  $"3c three light tanks in a row: #1 {(Alive(l1) ? "over" : "sank")}, #2 {(Alive(l2) ? "over" : "sank")} (slab 14 after it {s2}, its entry hits on slab 14 {h2} (1)), #3 {(Alive(l3) ? "over" : "sank")} (wanted over, over, sank), first slab broken {brk3} (14), blasts on slabs {w.IceBlastHits} (0)");
            }

            // 4: a heavy tank that stops on a slab sinks at an exact tick
            {
                // Unity lane 30 Nov: the row 'passed' before only through the fault (the heavy was charged standing wear WHILE DRIVING and
                // sank at tick 1828, before it ever stopped). With standing = really stopped, the parked heavy stood about 40 ticks and then
                // the game's own idle flag pull sent it to the neutral flag on the south bank (792,1208): it never stood. The level's flags are
                // now its own team's (nothing to pull it), and the row also wants the break about 4 s (60 + 3500 / 10 = 410 ticks) after it stops.
                int stood = -1;
                int Once()
                {
                    var w = World(settings, lane, 14);
                    var a = Veh(w, "heavy", LaneX, NorthY);
                    foreach (var f in w.Objects) if (f.Type == "flag") f.Owner = a.Owner;
                    Go(w, a, LaneX, 67 * 16);
                    int tick = 0, at = -1, stop = -1;
                    RunUntil(w, 30000, () => at >= 0, () => { tick++; if (stop < 0 && Parked(a) && w.IceTouches(a, Slab(w, 14))) stop = tick; if (w.Events.Any(e => e.type == ZEventType.IceSink && e.objId == a.Id)) at = tick; });
                    stood = stop < 0 || at < 0 ? -1 : at - stop;
                    return at;
                }
                int t1 = Once(), t2 = Once();
                V(t1 > 0 && t1 == t2 && stood >= 380 && stood <= 450, $"4 a heavy tank stopped on slab 14: sank at tick {t1}, again {t2} (same run twice), {stood} ticks after it stopped (wanted about 410 = 4 s)");
            }

            // 5: the Bizon never sinks (IceBizonNoSink): over a slab a medium tank cracked it breaks it (12000 - 6500 - 8500 < 0, IceBreak flag2)
            //    and swims on at its 0.6 water pace; nothing of it sinks
            //    Fixer 29 Nov: the medium parks at P1; the Bizon (amphibious: sent straight south it may swim the open water beside C1 and
            //    never touch a slab) is driven onto slab 14 first (Via14), then on to P2.
            {
                var w2 = World(settings, lane, 16);
                var md = Veh(w2, "medium", LaneX, NorthY); Go(w2, md, P1X, P1Y);
                RunUntil(w2, 30000, () => !Alive(md) || South(md) && Parked(md));
                var bz = Veh(w2, ZBigTanks.Bizon, LaneX, NorthY); var legZ = Via14(w2, bz, P2X, P2Y);
                int wade0 = ZWorld.BizonWadeTicks; bool bizonFlag = false;
                RunUntil(w2, 30000, () => !Alive(bz) || South(bz) && Parked(bz), () => { legZ(); foreach (var e in w2.Events) if (e.type == ZEventType.IceBreak && e.flag2) bizonFlag = true; });
                V(Alive(bz) && !bz.IceSunk && South(bz) && w2.IceBreaks >= 1 && bizonFlag && w2.IceSinks == 0 && ZWorld.BizonWadeTicks > wade0,
                  $"5 the Bizon after a medium tank: alive {Alive(bz)}, over {South(bz)}, slabs broken {w2.IceBreaks} (Bizon flag {bizonFlag}), sinks {w2.IceSinks}, ticks at its water pace {ZWorld.BizonWadeTicks - wade0}");
                // fixer 29 Nov evening (lead)
                sb.AppendLine(Alive(bz) && !bz.IceSunk && w2.IceBreaks >= 1
                    ? $"info  5 IN PLAIN WORDS: the slab BROKE under the Bizon and the Bizon did NOT sink: it is alive ({bz.Health} health), it swam on and {(South(bz) ? "reached its spot on the south bank" : "did NOT reach its spot")}."
                    : $"info  5 IN PLAIN WORDS: FAULT: Bizon alive {Alive(bz)}, sunk {bz.IceSunk}, slabs broken {w2.IceBreaks}.");
            }

            // 6: twenty robots on a breaking slab live and wade at 0.7.
            //    Fixer 29 Nov, read against the staged rule: the Mammoth's entry hit (11000) leaves whole slab 14 at 1000 (stage 3); robots never load
            //    the ice (only vehicles are counted); the slab breaks only when the Mammoth STANDS: no move for IceStillTicks (60), then 15 a tick,
            //    so about 60 + 67 = 127 ticks after it stops (the 20000 ticks waited were plenty). The old test put the five squads on the
            //    slab's tiles 0, 2, 4, 6, 8 (row-major: (40,65), (40,66), (42,66), (40,67), (42,67)), one of them inside the Mammoth's goal box
            //    (tiles 41-42 x 65-66, goal 42,66) and one just below it: it could not settle at a fixed pixel among its own robots (traffic, nudges), so its standing
            //    counter kept restarting, no wear, and the slab even healed (1 per 10 ticks while nothing wears it). No rule fault: the robots
            //    changed it only through traffic. Now the squads stand on the slab's tiles OUTSIDE the Mammoth's box (column 40 and column 43),
            //    and the report says how long the Mammoth stood before the break.
            {
                var w = World(settings, lane, 17);
                var bots = new List<ZObject>();
                var sl = Slab(w, 14);
                var spots = sl.Tiles.Where(t => t % 90 == 40 || t % 90 == 43).ToList();   // (40,65) (40,66) (40,67) (43,66) (43,67)
                for (int k = 0; k < 5; k++) { int t = spots[k % spots.Count]; var g = w.CreateRobotGroup("grunt", (t % 90) * 16, (t / 90) * 16, Team.Red, 4); bots.AddRange(OzV11Kit.Squad(g)); }
                double speedBefore = bots.Where(r => w.Map.ClassAt(r.CenterX >> 4, r.CenterY >> 4) == ZClass.Water).Select(r => w.Map.TileWalkSpeed(r.CenterX, r.CenterY)).DefaultIfEmpty(0).Average();
                // fixer 29 Nov evening (row 6 FAIL: hit at 837, never a break): the goal is now (42,67): the Mammoth's box 41-42 x 66-67 lies
                // wholly on slab 14 (Via14Y = 66 put its top row on the land tile 42,65), between the robot columns 40 and 43; and the rule
                // (IceFordCount) counts it as standing while it stays within IceStillSlackPx of where it settled (robots round it nudged it
                // a pixel back and forth, and the old rule wanted the very same pixel). The report says how long it touched the slab and stood.
                var m = Veh(w, ZBigTanks.Mammoth, LaneX, NorthY); Go(w, m, LaneX, 67 * 16);
                int hitTick = -1, brkTick = -1, tick = 0, inBox = 0, touchTicks = 0, stillTicks = 0, mx = -1, my = -1;
                RunUntil(w, 20000, () => sl.Broken, () =>
                {
                    tick++;
                    if (!sl.Broken && Alive(m) && w.IceTouches(m, sl)) { touchTicks++; if (!m.IsMoving && m.Waypoints.Count == 0) stillTicks++; mx = m.LocX; my = m.LocY; }
                    if (hitTick < 0 && sl.Hits > 0) hitTick = tick;
                    if (sl.Broken && brkTick < 0) brkTick = tick;
                    if (hitTick >= 0 && !sl.Broken) inBox = bots.Count(r => Alive(r) && r.LocX + r.WidthPix > m.LocX && r.LocX < m.LocX + m.WidthPix && r.LocY + r.HeightPix > m.LocY && r.LocY < m.LocY + m.HeightPix);
                });
                RunUntil(w, 300, null);
                int alive = bots.Count(Alive);
                double speedAfter = bots.Where(r => Alive(r) && w.Map.ClassAt(r.CenterX >> 4, r.CenterY >> 4) == ZClass.Water).Select(r => w.Map.TileWalkSpeed(r.CenterX, r.CenterY)).DefaultIfEmpty(0).Average();
                V(bots.Count == 20 && alive == 20 && sl.Broken && Math.Abs(speedAfter - 0.7) < 1e-9 && Math.Abs(speedBefore - 0.7) < 1e-9 && w.IceStageEvents > 0 && m.IceSunk,
                  $"6 {bots.Count} robots on slab 14 while a Mammoth breaks it: alive {alive}, pace on the water tiles before {speedBefore:F2} after {speedAfter:F2}, slab broken {sl.Broken}, Mammoth entry hit at tick {hitTick}, break at tick {brkTick} ({(hitTick >= 0 && brkTick >= 0 ? brkTick - hitTick : -1)} ticks after the hit; about {ZWorld.IceStillTicks} + {(ZWorld.IceFull - ZWorld.IceHitMammoth + ZWorld.IceLoadMammoth - 1) / ZWorld.IceLoadMammoth} once it stands), Mammoth sank {m.IceSunk}, robots inside its box at the end {inBox}, ticks it touched slab 14 {touchTicks} (parked {stillTicks}), last place on it {mx},{my}");
            }

            // 7 (kit l10_polish_ice): THE FIRST VEHICLE CRACKS, A SECOND ONE BREAKS. A medium tank crosses C1 alone: slab 14 cracked (stage 2,
            //    since the skeptic's borders: stage 3 critical, 5500 = 'a medium after it sinks'), no sink. Then two medium tanks nose to tail (one move order each, 34 px apart): the first of them breaks slab 14 as it drives
            //    on (5500 - 6500 < 0) and sinks; the one behind sinks too if it is on the slab at that tick (the column case).
            //    Fixer 29 Nov: #1 parks at P1 (alive: nothing near it shoots any more); b and c are driven onto slab 14 first (Via14, then P2 /
            //    P3); c is not sent on after the break (it sank with b or waits at the north bank). Blast hits on slabs reported (wanted 0).
            {
                var w = World(settings, lane, 18);
                var a = Veh(w, "medium", LaneX, NorthY); Go(w, a, P1X, P1Y);
                var sl = Slab(w, 14); int s1 = ZWorld.IceFull;   // the lowest strength (it heals 1 per 10 ticks once the tank is past)
                RunUntil(w, 30000, () => !Alive(a) || South(a) && Parked(a), () => s1 = Math.Min(s1, sl.Strength));
                int st1 = sl.Stage;
                var b = Veh(w, "medium", LaneX, NorthY); var c = Veh(w, "medium", LaneX, NorthY - 34);
                var legB = Via14(w, b, P2X, P2Y); var legC = Via14(w, c, P3X, P3Y);
                int brk = -1;
                RunUntil(w, 30000, () => brk >= 0 && (!Alive(c) || Parked(c)), () => { legB(); legC(); foreach (var e in w.Events) if (e.type == ZEventType.IceBreak && brk < 0) brk = w.IceSlabs[e.radius].Id; });
                V(Alive(a) && st1 == ZWorld.IceStageOf(ZWorld.IceFull - ZWorld.IceHitMedium) && st1 == 3 && s1 == ZWorld.IceFull - ZWorld.IceHitMedium && brk == 14 && b.IceSunk && w.IceBlastHits == 0,
                  $"7 first cracks, second breaks: medium #1 over C1 alive {Alive(a)}, slab 14 stage {st1}, lowest strength {s1} (3 critical / {ZWorld.IceFull - ZWorld.IceHitMedium}); the next medium broke slab {brk} (14) and sank {b.IceSunk}; the one behind it {(Alive(c) ? "alive" : "sank")}, sinks {w.IceSinks}, blasts on slabs {w.IceBlastHits} (0)");
            }

            // 7b (skeptic 28 Nov): THE LOOK NEVER LIES. For every strength 1..12000 the stage says exactly which kinds get over (only the light
            //     tank on stage 3 is a gamble): stage 0 all, 1 all but the Mammoth, 2 light + medium, 3 never a medium / heavy / Mammoth
            {
                int lies = 0, firstLie = -1;
                for (int s = 1; s <= ZWorld.IceFull; s++)
                {
                    int st = ZWorld.IceStageOf(s);
                    bool li = s > ZWorld.IceHitLight, me = s > ZWorld.IceHitMedium, he = s > ZWorld.IceHitHeavy, ma = s > ZWorld.IceHitMammoth;
                    bool ok = st == 0 ? li && me && he && ma : st == 1 ? li && me && he && !ma : st == 2 ? li && me && !he && !ma : st == 3 ? !me && !he && !ma : false;
                    if (!ok) { lies++; if (firstLie < 0) firstLie = s; }
                }
                V(lies == 0, $"7b the stage tells the danger: strengths whose stage lies about a medium / heavy / Mammoth {lies} (first {firstLie})");
            }

            // 8: routes (a vehicle's 2 x 2 footprint flood on a grid kind, the A* move rule)
            {
                bool Joined(ZWorld w, int kind, int ax, int ay, int bx, int by)
                {
                    int W = w.Map.width, H = w.Map.height; var seen = new bool[W * H]; var q = new Queue<int>();
                    using (w.Path.Kind(kind))
                    {
                        int Start(int x, int y) { for (int r = 0; r < 6; r++) for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) { int xx = x + dx, yy = y + dy; if (w.Path.StepOk(xx, yy, xx, yy, false, false)) return yy * W + xx; } return -1; }
                        int s0 = Start(ax, ay), goal = Start(bx, by); if (s0 < 0 || goal < 0) return false;
                        seen[s0] = true; q.Enqueue(s0);
                        while (q.Count > 0)
                        {
                            int c = q.Dequeue(); if (c == goal) return true; int cx = c % W, cy = c / W;
                            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = cx + dx, ny = cy + dy; if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= W || ny >= H || seen[ny * W + nx]) continue;
                                if (!w.Path.StepOk(cx, cy, nx, ny, false, false)) continue;
                                seen[ny * W + nx] = true; q.Enqueue(ny * W + nx);
                            }
                        }
                    }
                    return false;
                }
                var w = World(settings, json, 19);
                var c1 = w.IceSlabs.Where(s => s.Id >= 14 && s.Id <= 16).ToList();
                bool Open() => c1.All(s => s.Tiles.All(t => w.Path.TilePassableKind(t % 90, t / 90, ZPathFinder.GridZod)));
                bool Shut() => c1.All(s => s.Tiles.All(t => !w.Path.TilePassableKind(t % 90, t / 90, ZPathFinder.GridZod) && !w.Path.TilePassableKind(t % 90, t / 90, ZPathFinder.GridHeavy)));
                bool open0 = Open(), across0 = Joined(w, ZPathFinder.GridZod, 41, 59, 41, 73);
                foreach (var s in c1) w.IceBreakNow(s.Index);
                bool shut = Shut();
                RunUntil(w, ZWorld.IceRefreezeTicks + 2, null);
                bool open1 = Open(), across1 = Joined(w, ZPathFinder.GridZod, 41, 59, 41, 73);
                ZWorld.IceDeviation = false; var z = World(settings, json, 19); bool zodAcross = Joined(z, ZPathFinder.GridZod, 41, 59, 41, 73); ZWorld.IceDeviation = true;
                V(open0 && across0 && shut && open1 && across1 && !zodAcross,
                  $"8a crossing C1 for vehicles: open {open0}, north joined to south {across0} (switch off: {zodAcross}); broken: closed for vehicles {shut}; refrozen: open {open1}, joined {across1}");
                // the forts (red 25,93 / blue 56,7): joined for a player's heavy tank only over the crossings; never for the computer's
                bool pl = Joined(w, ZPathFinder.GridHeavy, 26, 90, 57, 13), cpu = Joined(w, ZPathFinder.GridHeavyIce, 26, 90, 57, 13), zod = Joined(z, ZPathFinder.GridZod, 26, 90, 57, 13);
                V(pl && !cpu && !zod, $"8b the two forts joined for a vehicle: a player's heavy tank {pl} (over crossings), the computer's heavy tank / Mammoth {cpu}, Zod's map (switch off) {zod}");
            }

            // 9: switch off = Zod's level 10 tick for tick; every other level the same with the switch on and off
            {
                ulong Sig(string mj, bool rule, int seed)
                {
                    ZWorld.IceDeviation = rule;
                    var w = ZWorld.Create(settings, mj, seed);
                    w.Bots.Add(new ZBot(w, Team.Blue, 102)); w.Bots.Add(new ZBot(w, Team.Red, 1));
                    ulong h = 1469598103934665603UL; int t = 0;
                    double end = w.Time + SameSeconds;
                    while (w.Time < end && !w.GameOver) { w.Tick(ZConst.TICK); w.Events.Clear(); if (++t % 100 == 0) h = w.RulesFingerprint(h); }
                    return w.RulesFingerprint(h);
                }
                var stripped = ZMapData.FromJson(json); stripped.ice = null; stripped.iceSlab = null;
                string sj = UnityEngine.JsonUtility.ToJson(stripped);
                ulong off = Sig(json, false, 3), none = Sig(sj, true, 3);
                V(off == none, $"9a level 10 with the switch off = level 10 without the ice layer: {SameSeconds:F0} s computer vs computer, fingerprints {(off == none ? "same" : "DIFFERENT")} ({off:X16})");
                if (full)
                    foreach (var lv in new[] { "L02", "L07", "L16", "L17", "L18" })
                    {
                        string mj; try { mj = mapText(lv); } catch { mj = null; }
                        if (mj == null) { sb.AppendLine("info  9 " + lv + " not installed"); continue; }
                        ulong a = Sig(mj, true, 3), b = Sig(mj, false, 3);
                        V(a == b, $"9 {lv}: {SameSeconds:F0} s computer vs computer, switch on = off ({(a == b ? "same" : "DIFFERENT")} fingerprint {a:X16})");
                    }
                SetRules(true);
            }

            // 10: computer against computer on level 10
            if (full)
            {
                int errors = 0, cpuHeavySunk = 0, sinks = 0, breaks = 0, refreezes = 0, held = 0, ends = 0; int cpuSunk = 0, permits = 0, noPermit = 0, early = 0, tooSoon = 0; double played = 0; string err = "";
                for (int m = 0; m < CpuMatches; m++)
                {
                    try
                    {
                        var w = ZWorld.Create(settings, json, 100 + m);
                        w.Bots.Add(new ZBot(w, Team.Blue, 202 + m)); w.Bots.Add(new ZBot(w, Team.Red, 7 + m));
                        double end = w.Time + CpuSeconds;
                        while (w.Time < end && !w.GameOver) { w.Tick(ZConst.TICK); w.Events.Clear(); }
                        played += w.Time; if (w.GameOver) ends++;
                        cpuHeavySunk += w.IceSinksCpuHeavy; sinks += w.IceSinks; breaks += w.IceBreaks; refreezes += w.IceRefreezes; held += w.IceBotHeld;
                        cpuSunk += w.IceSinksCpu; permits += w.IceCpuPermits; noPermit += w.IceCpuOnIceNoPermit;   // kit l10_polish_ice (IceCpuFordGate)
                        foreach (var p in w.IceCpuPermitLog) if (p.tick < ZWorld.IceCpuQuietTicks) early++;
                        for (int q = 1; q < w.IceCpuPermitLog.Count; q++)
                            for (int r = 0; r < q; r++)
                                if (w.IceCpuPermitLog[q].team == w.IceCpuPermitLog[r].team && w.IceCpuPermitLog[q].tick - w.IceCpuPermitLog[r].tick < ZWorld.IceCpuPermitEvery) tooSoon++;
                    }
                    catch (Exception ex) { errors++; if (err.Length == 0) err = ex.GetType().Name + ": " + ex.Message; }
                }
                V(errors == 0 && noPermit == 0 && early == 0 && tooSoon == 0 && cpuSunk <= permits,
                  $"10 {CpuMatches} computer matches on level 10 ({played / 60:F0} game minutes, {ends} ended): errors {errors}{(err.Length > 0 ? " (" + err + ")" : "")}, ford permits {permits} (before minute 4: {early}; two in one minute for one team: {tooSoon}), ticks a computer vehicle stood on a slab without a permit {noPermit}, computer vehicles sunk {cpuSunk} (heavy / Mammoth {cpuHeavySunk}), all vehicles sunk {sinks}, slabs broken {breaks}, refrozen {refreezes}, trips held back {held}");
            }
            // 11 (kit l10_polish_ice, IceCpuFordGate): a COMPUTER medium tank (red gets a bot here) ordered over C1: its grid is GridZodIce (every
            //    crossing closed), no slab touched in the first 4 game minutes; any permit only after that
            {
                var w = World(settings, json, 21);
                w.Bots.Add(new ZBot(w, Team.Red, 5));
                var a = Veh(w, "medium", LaneX, NorthY);
                bool gated = w.GridKindOf(a) == ZPathFinder.GridZodIce; int touchedEarly = 0, firstPermit = -1;
                Go(w, a, LaneX, SouthY);
                RunUntil(w, ZWorld.IceCpuQuietTicks + 12000, () => firstPermit >= 0 && (!Alive(a) || South(a)), () =>
                {
                    if (w.IceClock < ZWorld.IceCpuQuietTicks && Alive(a) && w.IceOnAnySlab(a)) touchedEarly++;
                    if (w.IceClock % 200 == 0 && Alive(a) && a.Waypoints.Count == 0 && !South(a)) Go(w, a, LaneX, SouthY);   // keep the order on (the bot may take it over)
                    if (firstPermit < 0 && w.IceCpuPermitLog.Count > 0) firstPermit = w.IceCpuPermitLog[0].tick;
                });
                V(gated && touchedEarly == 0 && w.IceCpuOnIceNoPermit == 0 && (firstPermit < 0 || firstPermit >= ZWorld.IceCpuQuietTicks),
                  $"11 a computer medium tank ordered over C1: crossings closed for it {gated}, ticks on a slab in the first 4 minutes {touchedEarly}, ticks on a slab without a permit {w.IceCpuOnIceNoPermit}, first permit at tick {firstPermit} (>= {ZWorld.IceCpuQuietTicks}), over {South(a)}, sunk {a.IceSunk}");
            }

            // 12 (28 Nov, strike groups and other order paths): computer against computer on level 10 with the strike groups ON (DV107, from
            //    minute 8). (a) Every computer vehicle that drives onto a slab holds a ford permit at that tick, none before minute 4, and one
            //    team's permits lie a minute or more apart: so at most ONE computer vehicle per team per minute enters a ford. (b) No strike
            //    group member stands at a bank: a gated vehicle of a forming or marching group (StrikeHeld) that stands still (8 px) with its box
            //    within 2 tiles of a crossing tile for more than BankLimit ticks (25 s) fails. Not exercised = no group formed (reported).
            if (full)
            {
                bool wasSg = ZWorld.StrikeGroupDeviation;
                int errors = 0, entries = 0, noPermit = 0, early = 0, tooSoon = 0, permits = 0, groups = 0, fordLeft = 0, overBank = 0, worstBank = 0, worstAny = 0, claims = 0, refused = 0, held = 0;
                double played = 0; string err = "";
                try
                {
                    ZWorld.StrikeGroupDeviation = true;
                    for (int m = 0; m < StrikeMatches; m++)
                    {
                        try
                        {
                            var w = ZWorld.Create(settings, json, 300 + m);
                            var bb = new ZBot(w, Team.Blue, 402 + m); var br = new ZBot(w, Team.Red, 17 + m);
                            w.Bots.Add(bb); w.Bots.Add(br);
                            int MW = w.Map.width, MH = w.Map.height; var near = new bool[MW * MH];
                            for (int ty = 0; ty < MH; ty++)
                                for (int tx = 0; tx < MW; tx++)
                                    if (w.Path.IceTileState(tx, ty) != 0)
                                        for (int j = Math.Max(0, ty - 2); j <= Math.Min(MH - 1, ty + 2); j++)
                                            for (int i = Math.Max(0, tx - 2); i <= Math.Min(MW - 1, tx + 2); i++) near[j * MW + i] = true;
                            bool NearFord(ZObject o)
                            {
                                int x0 = o.LocX >> 4, y0 = o.LocY >> 4, x1 = (o.LocX + o.WidthPix - 1) >> 4, y1 = (o.LocY + o.HeightPix - 1) >> 4;
                                for (int j = y0; j <= y1; j++) for (int i = x0; i <= x1; i++) if (i >= 0 && j >= 0 && i < MW && j < MH && near[j * MW + i]) return true;
                                return false;
                            }
                            var on = new HashSet<int>(); var still = new Dictionary<int, (int x, int y, int since)>();
                            double end = w.Time + StrikeSeconds;
                            while (w.Time < end && !w.GameOver)
                            {
                                w.Tick(ZConst.TICK); w.Events.Clear();
                                foreach (var o in w.Objects)
                                {
                                    if (!w.IceCpuGated(o) || o.Destroyed || o.KillAt >= 0) { on.Remove(o.Id); still.Remove(o.Id); continue; }
                                    bool now = w.IceOnAnySlab(o);
                                    if (now && !on.Contains(o.Id)) { entries++; if (!w.IcePermitHas(o.Id)) noPermit++; if (w.IceClock < ZWorld.IceCpuQuietTicks) early++; }
                                    if (now) on.Add(o.Id); else on.Remove(o.Id);
                                    if (now || !NearFord(o)) { still.Remove(o.Id); continue; }
                                    if (!still.TryGetValue(o.Id, out var s) || Math.Abs(o.CenterX - s.x) > 8 || Math.Abs(o.CenterY - s.y) > 8) { still[o.Id] = (o.CenterX, o.CenterY, w.IceClock); continue; }
                                    int stood = w.IceClock - s.since;
                                    if (o.Waypoints.Count > 0) worstAny = Math.Max(worstAny, stood);
                                    if (o.StrikeHeld) { worstBank = Math.Max(worstBank, stood); if (stood == BankLimit + 1) overBank++; }
                                }
                            }
                            played += w.Time;
                            groups += bb.StrikeGroupsFormed + br.StrikeGroupsFormed;
                            foreach (var b in new[] { bb, br })
                                foreach (var e in b.StrikeEvents)
                                    if (e.kind == ZBot.StrikeEventKind.MemberLeft && e.note != null && e.note.Contains("ice ford")) fordLeft++;
                            permits += w.IceCpuPermits; claims += w.IceFordClaims; refused += w.IceFordClaimsRefused; held += w.IceFordOrdersHeld;
                            for (int q = 1; q < w.IceCpuPermitLog.Count; q++)
                                for (int r = 0; r < q; r++)
                                    if (w.IceCpuPermitLog[q].team == w.IceCpuPermitLog[r].team && w.IceCpuPermitLog[q].tick - w.IceCpuPermitLog[r].tick < ZWorld.IceCpuPermitEvery) tooSoon++;
                        }
                        catch (Exception ex) { errors++; if (err.Length == 0) err = ex.GetType().Name + ": " + ex.Message; }
                    }
                }
                finally { ZWorld.StrikeGroupDeviation = wasSg; }
                V(errors == 0 && noPermit == 0 && early == 0 && tooSoon == 0 && overBank == 0,
                  $"12 {StrikeMatches} computer matches on level 10 with strike groups ({played / 60:F0} game minutes): errors {errors}{(err.Length > 0 ? " (" + err + ")" : "")}, strike groups formed {groups}{(groups == 0 ? " (NOT EXERCISED)" : "")}, members that left a group for want of a land way {fordLeft}; computer vehicles onto a slab {entries}, of them without a permit {noPermit}, before minute 4 {early}; permits {permits} (two in one minute for one team: {tooSoon}); ford claims {claims} (refused {refused}, orders held {held}); longest stand of a strike group vehicle at a bank {worstBank} ticks (limit {BankLimit}, over it {overBank}); longest stand of any computer vehicle with an order at a bank {worstAny} ticks (info)");
            }

            // 13 (fixer 29 Nov, Sim/ZWorld.IceBlast.cs, switch IceBlastCalm): BLASTS ARE LOCAL AND SMALL.
            //    a) a heavy tank on C1's south bank (tiles 41-42 x 76-77) shells the pine at (40,74), 3 tiles south of slab 16 (made immortal so it
            //       stands the whole minute), for 60 s on the level's OWN map: no shell centre lies on a slab tile, so every slab of the level stays
            //       whole (12000) and no blast is counted on a slab. Info: the same minute with the switch off (kit l10_owner28's wear).
            //    b) five direct heavy shells (one barrel each: the tank's damage / 2, its blast radius) on slab 15's centre: 12000 - 5 x the calm
            //       wear (+ a little heal between them), stage 1 hairline, not broken; the neighbour slabs 14 and 16 untouched.
            //    c) ten 100 000 000-damage blasts in ONE tick on whole slab 16: not broken; it stops at the cracked stage's floor (6501, stage 2).
            {
                (int shells, int minAll, int min16, int breaks, int hits, int dmg, int rad) Pine(bool calm)
                {
                    bool was = ZWorld.IceBlastCalm; ZWorld.IceBlastCalm = calm;
                    try
                    {
                        var w = World(settings, json, 31);
                        var pine = w.Objects.FirstOrDefault(o => o.Type == "map_object2" && !o.Destroyed && (((o.LocX >> 4) == 40 && (o.LocY >> 4) == 74) || ((o.CenterX >> 4) == 40 && (o.CenterY >> 4) == 74)));
                        var tk = Veh(w, "heavy", 42 * 16, 77 * 16);
                        if (pine == null) return (-1, -1, -1, -1, -1, tk.Damage, tk.DamageRadius);
                        pine.MaxHealth = pine.Health = 1000000000;
                        OzV11Kit.PlayerAttack(w, tk, pine);
                        int shells = 0, minAll = ZWorld.IceFull, min16 = ZWorld.IceFull, t = 0;
                        RunUntil(w, 6000, null, () =>
                        {
                            t++;
                            shells += w.Events.Count(e => e.type == ZEventType.MissileExploded && e.objId == tk.Id);
                            foreach (var s in w.IceSlabs) { minAll = Math.Min(minAll, s.Strength); if (s.Id == 16) min16 = Math.Min(min16, s.Strength); }
                            if (t % 200 == 0 && Alive(tk) && Alive(pine) && tk.Waypoints.Count == 0) OzV11Kit.PlayerAttack(w, tk, pine);   // keep it shooting the whole minute
                        });
                        return (shells, minAll, min16, w.IceBreaks, w.IceBlastHits, tk.Damage, tk.DamageRadius);
                    }
                    finally { ZWorld.IceBlastCalm = was; }
                }
                var on = Pine(true); var off = Pine(false);
                V(on.shells >= 10 && on.minAll == ZWorld.IceFull && on.hits == 0 && on.breaks == 0,
                  $"13a a heavy tank on the bank shells a pine beside C1 for 60 s: shells {on.shells} (10 or more), lowest strength of every slab {on.minAll} ({ZWorld.IceFull}), blasts on slabs {on.hits} (0), slabs broken {on.breaks} (0)");
                sb.AppendLine($"info  13a the same minute with IceBlastCalm off (kit l10_owner28's wear): shells {off.shells}, slab 16 lowest {off.min16}, every slab lowest {off.minAll}, blasts on slabs {off.hits}, slabs broken {off.breaks}");

                var wb = World(settings, lane, 32);
                var s14b = Slab(wb, 14); var s15b = Slab(wb, 15); var s16b = Slab(wb, 16);
                int rad = Math.Max(8, on.rad), shell = Math.Max(1, on.dmg / 2), wear = ZWorld.IceBlastCalmWear(shell), min15 = ZWorld.IceFull;
                for (int k = 0; k < 5; k++) wb.AddMissileForTest(new ZMissile { x = s15b.CenterPxX, y = s15b.CenterPxY, damage = shell, radius = rad, team = Team.Red, explodeTime = wb.Time + 0.2 * (k + 1) });
                RunUntil(wb, 150, null, () => min15 = Math.Min(min15, s15b.Strength));
                int want5 = ZWorld.IceFull - 5 * wear;
                V(min15 >= want5 && min15 <= want5 + 20 && ZWorld.IceStageOf(min15) == 1 && !s15b.Broken && s14b.Strength == ZWorld.IceFull && s16b.Strength == ZWorld.IceFull,
                  $"13b five direct heavy shells ({shell} damage, {wear} wear each) on slab 15: lowest {min15} (wanted {want5} .. {want5 + 20} = stage {ZWorld.IceStageOf(want5)} hairline), broken {s15b.Broken}, neighbours 14 / 16 {s14b.Strength} / {s16b.Strength} ({ZWorld.IceFull})");

                int min16c = ZWorld.IceFull;
                for (int k = 0; k < 10; k++) wb.AddMissileForTest(new ZMissile { x = s16b.CenterPxX, y = s16b.CenterPxY, damage = 100000000, radius = rad, team = Team.Red, explodeTime = wb.Time + 0.1 });
                RunUntil(wb, 60, null, () => min16c = Math.Min(min16c, s16b.Strength));
                V(!s16b.Broken && min16c == ZWorld.IceBlastCalmFloor && ZWorld.IceStageOf(min16c) == 2,
                  $"13c ten huge blasts in one tick on whole slab 16: broken {s16b.Broken}, lowest {min16c} (wanted {ZWorld.IceBlastCalmFloor} = stage 2, the cracked floor)");
            }

            sb.AppendLine($"info  blast wear (IceBlastCalm {ZWorld.IceBlastCalm}): damage x {ZWorld.IceBlastCalmPct} %, {ZWorld.IceBlastCalmMin} .. {ZWorld.IceBlastCalmMax} a blast, only on the slab under its centre, never below {ZWorld.IceBlastCalmFloor} in one tick from above cracked");
            sb.AppendLine($"info  numbers: full {ZWorld.IceFull}, hits light {ZWorld.IceHitLight} medium {ZWorld.IceHitMedium} heavy {ZWorld.IceHitHeavy} Mammoth {ZWorld.IceHitMammoth}, standing loads medium {ZWorld.IceLoadMedium} heavy {ZWorld.IceLoadHeavy} Mammoth {ZWorld.IceLoadMammoth}, heal 1 per {ZWorld.IceHealEveryV2} ticks, refreeze {ZWorld.IceRefreezeTicks} ticks, path x{ZWorld.IceHeavyPathMul} heavy, x{ZWorld.IceCrackPathMul} cracked; computer: quiet {ZWorld.IceCpuQuietTicks} ticks, one ford permit per team per {ZWorld.IceCpuPermitEvery} ticks");
            sb.AppendLine($"info  crossing count (IceFordCount {ZWorld.IceFordCount}): a light tank never wears a slab by standing; the same vehicle back on a slab within {ZWorld.IceReentryTicksCount} ticks takes no new hit; standing = its own drive did not move it (sub-pixel part unchanged) and within {ZWorld.IceStillSlackPx} px, for {ZWorld.IceStillTicks} ticks. TABLE: light 12000 -> 7500 (over) -> 3000 (over) -> 3rd SINKS; medium 5500 (over) -> 2nd SINKS; heavy 3500 (over) -> 2nd SINKS; Mammoth 1000 (over) -> 2nd SINKS; Bizon 3500 (over) -> breaks it and swims on");
            return Finish(sb, pass, total);
        }

        static string Finish(StringBuilder sb, int pass, int total) { sb.AppendLine((pass == total ? "PASS " : "FAIL ") + pass + "/" + total); return sb.ToString(); }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("OpenZ/L10 The Wall/Checks/Count ice crossing rule DV213 (all)")]
        static void MenuAll() => OzV11Kit.RunMenu("L10 ice crossings DV213 (all)", () => Save(Run(OzV11Kit.SettingsText, OzV11Kit.MapText, true)));
        [UnityEditor.MenuItem("OpenZ/L10 The Wall/Checks/Count ice crossing rule DV213 (short)")]
        static void MenuShort() => OzV11Kit.RunMenu("L10 ice crossings DV213 (short)", () => Save(Run(OzV11Kit.SettingsText, OzV11Kit.MapText, false)));

        static string Save(string report)
        {
            try { System.IO.File.WriteAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "../../../../work/staging/v1_6/kits/l10_ice/proof/count_")) + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt", report); } catch { }
            return report;
        }
#endif
    }
}
#endif
