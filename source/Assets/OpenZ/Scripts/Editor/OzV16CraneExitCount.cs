using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OpenZ.Sim;

namespace OpenZ.EditorTools
{
    /// <summary>
    /// 1.6 kit player16_reports: the counted check of its four cures, headless on the Sim alone, nothing saved: menu OpenZ/V1.6/Player
    /// Reports: Count (headless, crane exit + cures). One line per fact, [OpenZ V1.6 player reports] PASS n/n. The check turns DV171's switch
    /// on as View/ZGame.cs does at a level start and the DV69 calm start off (the scenes act at once), on top of the counted checks' usual game
    /// switches (OzV11Kit.RunMenu), and puts everything back. The ground: a plain 64 x 40-tile map, red the player, blue a CPU that gives no
    /// orders of its own, no game end.
    ///  C1 cure 4 (ZWorld.CraneExitDeviation): a red crane made as a factory makes it (one full-health grunt inside): EXIT is taken; the crane
    ///     is neutral, empty, stopped, without orders in the same tick; one grunt of red with the driver's hit points stands beside it on a
    ///     robot-passable tile, outside the crane's box; the 30 s lock is set; he is held as getting out for ZWorld.CraneExitHoldTicks;
    ///  C2 a red psycho ordered onto the empty crane gets in at once (the lock ends), the crane is red again, and it repairs a destroyed
    ///     neutral radar (the Revived event within 150 s);
    ///  C3 a crane at work (its CraneAnim on) keeps its driver: EXIT refused with "the crane is at work", nothing changed; after the job
    ///     the EXIT is taken;
    ///  C4 refused: a CPU team's crane, the jeep and the missile launcher (still out of the rule), the switch off (and then the same state
    ///     5 s later as with no EXIT at all);
    ///  C5 nobody presses EXIT: a crane repairing a radar, the switch on and off: the same fingerprint every 100 ticks for 60 s;
    ///  C6 the same EXIT scene twice: the same fingerprint;
    ///  P1 cure 2 (ZWorld.ApcPyroBurnDeviation): a red APC with a pyro squad aboard, the player's Ctrl attack on a blue radar: the order is
    ///     kept; with the switch off it is dropped;
    ///  P2 cure 1 (ZWorld.DamagedAt40Deviation): a crane at exactly 4000 of 10000 HP is damaged (speed factor damaged_unit_speed); with the
    ///     switch off it is not.
    /// </summary>
    public static class OzV16CraneExitCount
    {
        static int pass, fail; static StringBuilder sb;
        static void Check(bool ok, string what) { if (ok) pass++; else fail++; sb.Append(ok ? "PASS  " : "FAIL  ").AppendLine(what); }
        static void Info(string what) => sb.Append("INFO  ").AppendLine(what);

        const Team Me = Team.Red, Cpu = Team.Blue;
        public const int GroundW = 64, GroundH = 40;
        static string groundMap;

        sealed class Scene
        {
            public ZWorld w; public int ox, oy; public List<ZEvent> seen = new List<ZEvent>();
            public void Ticks(long n, Func<bool> stop = null)
            {
                for (long i = 0; i < n; i++)
                {
                    w.Tick(ZConst.TICK);
                    seen.AddRange(w.Events); w.Events.Clear();
                    if (stop != null && stop()) break;
                }
            }
            public void Run(double sec, Func<bool> stop = null) => Ticks((long)Math.Round(sec / ZConst.TICK), stop);
            public List<ZEvent> Take() { var l = new List<ZEvent>(w.Events); seen.AddRange(l); w.Events.Clear(); return l; }
            public ulong State() => w.RulesFingerprint(1469598103934665603UL);
            public ZObject Vehicle(string type, int cx, int cy, Team t) => w.CreateObject("vehicle", type, cx - 16, cy - 16, t);
            public ZObject Robot(string type, int cx, int cy, Team t, int n = 1) => w.CreateRobotGroup(type, cx - 8, cy - 8, t, n);
            /// <summary>A destroyed neutral radar whose top-left tile is (tx, ty).</summary>
            public ZObject Ruin(int tx, int ty)
            {
                var b = w.CreateObject("building", "radar", tx * 16, ty * 16, Team.Neutral);
                b.SetHealth(0); w.UpdateObjectHealth(b); w.Events.Clear();
                return b;
            }
        }

        static Scene New(string set, int seed = 1)
        {
            var w = ZWorld.Create(set, groundMap ??= OzV11Kit.Plain(GroundW, GroundH), seed);
            w.NoGameEnd = true;
            w.Bots.Add(new ZBot(w, Cpu, seed + 101) { Ignored = true });
            w.Events.Clear();
            var s = new Scene { w = w, ox = GroundW * 8, oy = GroundH * 8 };
            s.Ticks(2);
            return s;
        }

        sealed class Hold : IDisposable
        {
            readonly bool ve = ZWorld.VehicleExitDeviation, calm = ZWorld.CalmStartDeviation, crane = ZWorld.CraneExitDeviation, apc = ZWorld.ApcPyroBurnDeviation, d40 = ZWorld.DamagedAt40Deviation;
            public Hold() { ZWorld.VehicleExitDeviation = true; ZWorld.CalmStartDeviation = false; ZWorld.CraneExitDeviation = true; ZWorld.ApcPyroBurnDeviation = true; ZWorld.DamagedAt40Deviation = true; }
            public void Dispose() { ZWorld.VehicleExitDeviation = ve; ZWorld.CalmStartDeviation = calm; ZWorld.CraneExitDeviation = crane; ZWorld.ApcPyroBurnDeviation = apc; ZWorld.DamagedAt40Deviation = d40; }
        }

        /// <summary>C1's scene: a crewed red crane, EXIT. Returns the crane; r = the robot let out (null: none).</summary>
        static ZObject ExitScene(string set, out Scene s, out bool ok, out List<ZEvent> ev, out ZObject r, out long exitTick)
        {
            s = New(set);
            var v = s.Vehicle("crane", s.ox, s.oy, Me);
            s.Run(0.5);
            exitTick = s.w.TickIndex;
            ok = s.w.Eject(Me, v); ev = s.Take();
            var w = s.w;
            r = ev.Where(e => e.type == ZEventType.Created && e.otherId == v.Id).Select(e => w.Get(e.objId)).FirstOrDefault(o => o != null);
            return v;
        }

        static void C1(string set)
        {
            var s0 = New(set); var c0 = s0.Vehicle("crane", s0.ox, s0.oy, Me);
            Check(c0.DriverType == "grunt" && c0.Drivers.Count == 1 && c0.Drivers[0] == s0.w.S.Unit("grunt").MaxHealth,
                  $"C0 a crane made for a team carries one full-health grunt (the factory's crew): driver {c0.DriverType} x {c0.Drivers.Count}");
            int dHp = c0.Drivers.Count > 0 ? c0.Drivers[0] : -1;
            bool can = c0.CanExitDriver(out string why0);
            Check(can, $"C0 CanExitDriver on the crewed red crane: {can} ({why0 ?? "-"})");

            var v = ExitScene(set, out var s, out bool ok, out var ev, out var r, out long t0);
            bool empty = v.Owner == Team.Neutral && v.Drivers.Count == 0 && v.Waypoints.Count == 0 && !v.IsMoving && v.AttackObject == null;
            bool robot = r != null && r.Kind == ZKind.Robot && r.Type == "grunt" && r.Owner == Me && r.Health == dHp;
            bool beside = r != null && s.w.Path.TilePassable(r.CenterX >> 4, r.CenterY >> 4, true)
                          && !(r.CenterX >= v.LocX && r.CenterX < v.LocX + v.WidthPix && r.CenterY >= v.LocY && r.CenterY < v.LocY + v.HeightPix);
            int created = ev.Count(e => e.type == ZEventType.Created && e.otherId == v.Id), ejected = ev.Count(e => e.type == ZEventType.Ejected && e.objId == v.Id);
            Check(ok && empty && robot && beside && created == 1 && ejected == 1 && v.DriverOutLockUntilTick == t0 + ZObject.DriverOutLockTicks,
                  $"C1 EXIT taken {ok}; the crane neutral, empty, stopped, no order {empty}; one grunt of red with the driver's {dHp} HP {robot} "
                  + $"at {(r != null ? $"({r.CenterX - v.CenterX:+0;-0}, {r.CenterY - v.CenterY:+0;-0}) px from the crane's centre" : "MISSING")} on a free tile outside the crane {beside}; "
                  + $"events Created {created} / Ejected {ejected}; lock until tick {v.DriverOutLockUntilTick} (EXIT at {t0})");
            int hold = ZObject.DriverOutHoldTicks("crane");
            s.Ticks(hold - 1); bool held = r != null && r.ExitWalking(s.w.Time);
            s.Ticks(1); bool free = r != null && !r.ExitWalking(s.w.Time);
            Check(hold == ZWorld.CraneExitHoldTicks && held && free, $"C1 the driver held as getting out for {hold} ticks (held at +{hold - 1}: {held}, free at +{hold}: {free})");
            Check(v.AutoEnterLocked, "C1 nobody climbs into the empty crane by himself during the 30 s lock (AutoEnterLocked)");

            // C2: a second robot takes it and it repairs again
            s.Run(2);
            var psy = s.Robot("psycho", s.ox - 64, s.oy + 48, Me);
            s.w.SendWaypoints(Me, psy, new[] { new ZWaypoint { mode = WpMode.Enter, refId = v.Id, x = v.CenterX, y = v.CenterY } });
            s.Run(15, () => v.Owner == Me && v.Drivers.Count > 0);
            bool taken = v.Owner == Me && v.Drivers.Count == 1 && v.DriverType == "psycho" && v.DriverOutLockUntilTick == -1;
            Check(taken, $"C2 a red psycho ordered onto the empty crane gets in at once (owner {v.Owner}, driver {v.DriverType} x {v.Drivers.Count}, lock {v.DriverOutLockUntilTick})");
            var ruin = s.Ruin((s.ox >> 4) + 8, (s.oy >> 4) - 3);
            s.w.SendWaypoints(Me, v, new[] { new ZWaypoint { mode = WpMode.CraneRepair, refId = ruin.Id, x = ruin.CenterX, y = ruin.CenterY } });
            bool kept = v.Waypoints.Count > 0 && v.Waypoints[0].mode == WpMode.CraneRepair;
            int from = s.seen.Count;
            s.Run(150, () => !ruin.Destroyed);
            bool revived = s.seen.Skip(from).Any(e => e.type == ZEventType.Revived && e.objId == ruin.Id) || !ruin.Destroyed;
            Check(taken && kept && revived, $"C2 the retaken crane takes a repair order ({kept}) and rebuilds a destroyed neutral radar ({revived})");
        }

        static void C3(string set)
        {
            var s = New(set);
            var v = s.Vehicle("crane", s.ox, s.oy, Me);
            var ruin = s.Ruin((s.ox >> 4) + 8, (s.oy >> 4) - 3);
            s.Run(0.3);
            s.w.SendWaypoints(Me, v, new[] { new ZWaypoint { mode = WpMode.CraneRepair, refId = ruin.Id, x = ruin.CenterX, y = ruin.CenterY } });
            s.Run(120, () => s.seen.Any(e => e.type == ZEventType.CraneAnim && e.flag && e.objId == v.Id));
            bool working = s.seen.Any(e => e.type == ZEventType.CraneAnim && e.flag && e.objId == v.Id);
            s.Ticks(5);
            bool can = v.CanExitDriver(out string why);
            ulong before = s.State();
            bool ok = s.w.Eject(Me, v); s.Take();
            Check(working && !can && why == ZWorld.DriverWhyCraneWork && !ok && v.Owner == Me && v.Drivers.Count == 1 && s.State() == before,
                  $"C3 a crane at work (CraneAnim on {working}) keeps its driver: CanExitDriver {can} ({why ?? "-"}), EXIT {ok}, owner {v.Owner}, nothing changed {s.State() == before}");
            s.Run(150, () => !ruin.Destroyed && v.Waypoints.Count == 0);
            s.Run(1);
            bool after = s.w.Eject(Me, v); s.Take();
            Check(!ruin.Destroyed && after && v.Owner == Team.Neutral, $"C3 after the job (radar rebuilt {!ruin.Destroyed}) the EXIT is taken ({after})");
        }

        static void C4(string set)
        {
            {
                var s = New(set); var v = s.Vehicle("crane", s.ox, s.oy, Cpu); s.Run(0.3);
                bool ok = s.w.Eject(Cpu, v); s.Take();
                Check(!ok && v.Owner == Cpu && v.Drivers.Count == 1, $"C4 a CPU team's crane: EXIT refused ({ok}); the computer never lets a driver out");
            }
            foreach (var t in new[] { "jeep", "missile_launcher" })
            {
                var s = New(set); var v = s.Vehicle(t, s.ox, s.oy, Me); s.Run(0.3);
                bool ok = s.w.Eject(Me, v); s.Take();
                Check(!ok && v.Owner == Me && v.Drivers.Count == 1, $"C4 the {t}: EXIT refused ({ok}), still left out of the rule");
            }
            ulong Probe(bool press)
            {
                var s = New(set); var v = s.Vehicle("crane", s.ox, s.oy, Me); s.Run(0.5);
                if (press) { bool ok = s.w.Eject(Me, v); s.Take(); if (ok) return 0; }
                s.Run(5); return s.State();
            }
            ZWorld.CraneExitDeviation = false;
            ulong pressed = Probe(true), none = Probe(false);
            ZWorld.CraneExitDeviation = true;
            Check(pressed != 0 && pressed == none, $"C4 the switch off: EXIT on the crane refused, the state 5 s later the same as with no EXIT at all ({pressed:X16} / {none:X16})");
        }

        static void C5(string set)
        {
            List<ulong> Prints(bool on)
            {
                ZWorld.CraneExitDeviation = on;
                var s = New(set, 3);
                var v = s.Vehicle("crane", s.ox, s.oy, Me);
                s.Robot("grunt", s.ox - 96, s.oy + 64, Me, 3);
                var ruin = s.Ruin((s.ox >> 4) + 8, (s.oy >> 4) - 3);
                s.w.SendWaypoints(Me, v, new[] { new ZWaypoint { mode = WpMode.CraneRepair, refId = ruin.Id, x = ruin.CenterX, y = ruin.CenterY } });
                var l = new List<ulong>();
                for (int k = 0; k < 60; k++) { s.Ticks(100); l.Add(s.State()); }
                ZWorld.CraneExitDeviation = true;
                return l;
            }
            var a = Prints(true); var b = Prints(false);
            int differ = 0; for (int i = 0; i < Math.Min(a.Count, b.Count); i++) if (a[i] != b[i]) differ++;
            Check(a.Count == b.Count && differ == 0, $"C5 nobody presses EXIT (a crane repairing, a squad beside it, 60 s): the switch on and off give the same fingerprint at all {a.Count} points ({differ} differ)");
        }

        static void C6(string set)
        {
            ExitScene(set, out var s1, out _, out _, out _, out _); s1.Run(5);
            ExitScene(set, out var s2, out _, out _, out _, out _); s2.Run(5);
            Check(s1.State() == s2.State(), $"C6 the same EXIT scene twice: the same fingerprint ({s1.State():X16})");
        }

        static void P1(string set)
        {
            bool Kept(bool on, out string info)
            {
                ZWorld.ApcPyroBurnDeviation = on;
                try
                {
                    var s = New(set);
                    var apc = s.Vehicle("apc", s.ox, s.oy, Me);
                    var pyros = s.Robot("pyro", s.ox - 48, s.oy, Me, 3);
                    s.w.SendWaypoints(Me, pyros, new[] { new ZWaypoint { mode = WpMode.Enter, refId = apc.Id, x = apc.CenterX, y = apc.CenterY } });
                    s.Run(15, () => apc.Passengers.Count > 0);
                    var radar = s.w.CreateObject("building", "radar", ((s.ox >> 4) + 10) * 16, ((s.oy >> 4) - 2) * 16, Cpu);
                    s.Run(0.2);
                    s.w.SendWaypoints(Me, apc, new[] { new ZWaypoint { mode = WpMode.Attack, refId = radar.Id, x = radar.CenterX, y = radar.CenterY, forceFire = true } });
                    bool kept = apc.Waypoints.Count > 0 && apc.Waypoints[0].mode == WpMode.Attack && apc.Waypoints[0].refId == radar.Id;
                    info = $"passengers {apc.Passengers.Count}, crew weapon {apc.CrewWeaponType}, order kept {kept}";
                    return kept;
                }
                finally { ZWorld.ApcPyroBurnDeviation = true; }
            }
            bool on = Kept(true, out string a), off = Kept(false, out string b);
            Check(on && !off, $"P1 an APC with pyros aboard, the player's Ctrl attack on a blue radar: switch on {a}; switch off {b}");
        }

        static void P2(string set)
        {
            var s = New(set);
            var v = s.Vehicle("crane", s.ox, s.oy, Me);
            v.SetHealth(v.MaxHealth * 2 / 5);
            bool exact = v.Health * 5 == v.MaxHealth * 2;
            bool on = v.ShowDamaged && !v.ShowPartiallyDamaged;
            ZWorld.DamagedAt40Deviation = false; bool off = v.ShowDamaged || v.ShowPartiallyDamaged; ZWorld.DamagedAt40Deviation = true;
            Check(exact && on && !off, $"P2 a crane at exactly {v.Health} of {v.MaxHealth} HP: damaged (speed x {s.w.S.damaged_unit_speed}) {on}; switch off: damaged or partly damaged {off} (full speed)");
        }

        public static string Run(string settings)
        {
            pass = fail = 0; sb = new StringBuilder();
            var t0 = DateTime.UtcNow;
            try
            {
                using (new Hold())
                {
                    Info($"cure 4 switch {ZWorld.CraneExitDeviation}, DV171 {ZWorld.VehicleExitDeviation}, the crane driver's hold {ZObject.DriverOutHoldTicks("crane")} ticks, first ring {ZWorld.DriverExitRing1("crane")} px");
                    C1(settings); C3(settings); C4(settings); C5(settings); C6(settings); P1(settings); P2(settings);
                }
            }
            catch (Exception ex) { Check(false, "the check threw " + ex.GetType().Name + ": " + ex.Message + " " + ex.StackTrace); }
            Info($"run time {(DateTime.UtcNow - t0).TotalSeconds:0.0} s (the check's own, not a rule input)");
            sb.AppendLine($"[OpenZ V1.6 player reports] {(fail == 0 ? "PASS" : "FAIL")} {pass}/{pass + fail}");
            return sb.ToString();
        }

#if UNITY_EDITOR && !OPENZ_HARNESS
        [UnityEditor.MenuItem("OpenZ/V1.6/Player Reports: Count (headless, crane exit + cures)")]
        static void Menu() => OzV11Kit.RunMenu("player reports: count (crane exit + cures)", () => Run(OzV11Kit.SettingsText));
#endif
    }
}
