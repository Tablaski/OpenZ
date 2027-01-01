using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{



    /// <summary>
    /// design level10_winter\ice_fords\ICE_FORDS_DESIGN.md. Zod has no such rule: level 10's water is plain shallow water there.
    ///   data       the map's ice layer (ZMapData.ice: 0 none, 1 open water, 2 ice sheet, 3 crossing; ZMapData.iceSlab: the slab of a crossing
    ///              tile, 1..N). Every water tile keeps class Water: robots wade everywhere at Zod's 0.7 as before, the ice never cracks under them.
    ///   vehicles   may drive over a CROSSING tile (never open water or the ice sheet), at the water pace 0.7. Zod's vehicle grid weighs a crossing
    ///              tile as water; the heavy grid (heavy tank, Mammoth) x IceHeavyPathMul, so a player's take the road unless the crossing is the only way; the computer's drive on GridHeavyIce, where every crossing is closed.
    ///   wear       each tick every vehicle whose box (1 px in) touches a slab adds its load to the slab's wear: jeep, light tank, shuttle 0; heavy tank
    ///              IceLoadHeavy; Mammoth IceLoadMammoth; a swimming Bizon breaks it at once; every other vehicle IceLoadMedium. A slab worn this tick
    ///              loses its wear from Strength (IceFull = 12000); a slab without load heals +1 every IceHealEvery ticks (full again in 120 s).
    ///   stages     0 whole (75 % and more), 1 hairline (50..75), 2 cracked (25..50), 3 critical (under 25), 4 broken (0). Stage 2 and 3 weigh
    ///              x IceCrackPathMul on both vehicle grids (no new route over it; a direct order still goes), broken = closed for vehicles.
    ///   break      every vehicle touching the slab sinks (not a swimming Bizon, not a shuttle in the air): IceSunk, then the normal death
    ///              (SetHealth(0) + UpdateObjectHealth, no killer, no turret debris). Robots on it stay and wade. The slab is open water for
    ///              IceRefreezeTicks (12000 = 120 s), then whole again at full strength.
    ///   events     IceStage (x, y slab centre px; radius slab index; value stage; flag2 = worse), IceBreak (radius slab), IceSink (objId the vehicle,
    ///              radius slab), IceRefreeze (radius slab).
    /// Deterministic: whole numbers, tick counts, object order and slab order, no random draw. Switch ZWorld.IceDeviation (the game sets it at every
    /// start, off in 'Zod exact'; off headless unless a check sets it). Off, or a map without the layer: no slab exists and nothing runs.
    ///
    /// Three switches, each off = the code path of exe g for that part:
    ///   IceRiskyV2      ENTRY HITS. Every vehicle (not the jeep, not the shuttle) that drives ONTO a slab takes a fixed piece of its strength at
    ///                   once: light IceHitLight 4500, heavy IceHitHeavy 8500, Mammoth IceHitMammoth 11000, Bizon 8500, every other vehicle
    ///                   (medium, APC, crane ...) IceHitMedium 6500. Strength 0 or less = broken: everything on it sinks. A vehicle that left the
    ///                   slab less than IceReentryTicks ago and touches it again takes no new hit. A vehicle that STANDS (no move for
    ///                   IceStillTicks) wears it by its load per tick (light 2, medium 5, heavy 10, Mammoth 15). Stages read the danger
    ///                   exactly (borders = the hits): 0 whole > 11000: everything gets over; 1 hairline 8501..11000: a Mammoth sinks, the
    ///                   rest get over; 2 cracked 6501..8500: heavy and Mammoth sink, light and medium get over; 3 critical 1..6500: medium,
    ///                   heavy, Mammoth sink, a light tank only above 4500. Heal 1 per IceHealEveryV2 ticks (600 a minute).
    ///                   row on whole ice: the first leaves 7500 (cracked), the second 3000 (critical), the THIRD sinks.
    ///   IceBizonNoSink  the Bizon never sinks: it cracks like a heavy tank, and when a slab breaks under it, it swims on (GridAmphib).
    ///   IceCpuFordGate  the computer's vehicles (not the jeep, not the Bizon) see every crossing CLOSED (GridZodIce / GridHeavyIce) unless they
    ///                   hold a FORD PERMIT. No permit in the first IceCpuQuietTicks (4 game minutes, the rules' own tick count); after that at
    ///                   most one permit per computer team per IceCpuPermitEvery (one game minute). A permit is for ONE vehicle (a whole group
    ///                   on one ford is what drowns a column: the second vehicle breaks a cracked slab). It is given in IceTick to the first
    ///                   vehicle (object order) whose order's goal it reaches only over a crossing; it ends IceCpuPermitTicks later once the
    ///                   vehicle is off every slab, or when it dies.
    ///                   28 Nov (strike groups and other order paths): the path search of EVERY order of a gated vehicle runs on GridKindOf
    ///                   (ProcessServerKind, ZCommit.PathServeQueued, ZPathing), so no order of any kind drives it over a crossing without a
    ///                   permit. The bots' own target picks are told about it too, so they do not send a column at a bank: a target a gated
    ///                   vehicle reaches ONLY over a crossing is taken for one vehicle per team at a time, the FORD CLAIM (IceFordClaim, held
    ///                   IceCpuClaimTicks, so the permit scan sees that one vehicle's order first); the classic bot (BigTankReaches), the 2026
    ///                   bot (Reaches26), the frontier guards (CpuDefend), the idle sweep (DV70) ask it; a strike group lays its march with
    ///                   every crossing closed (ZBot.StrikeGroup.cs).
    /// </summary>
    public sealed partial class ZWorld
    {
        public static bool IceDeviation = false;
        // RISKY FORDS. The first vehicle (every vehicle but the jeep and the shuttle) on a whole slab cracks it at once (strength to
        // IceCrackStrength = stage 2: the crack sound and the crack star of the view); any OTHER vehicle on a cracked slab (or the same one coming
        // back after it left) breaks it: every vehicle on it sinks. The cracking vehicle itself only wears it (a heavy tank standing on it
        // breaks it in about 5 s). A cracked slab heals 1 per IceHealEvery ticks (whole again after about 2 minutes). Robots never touch it.

        public const int IceFull = 12000, IceHealEvery = 3, IceRefreezeTicks = 12000, IceCrackStrength = 4800, IceStillTicks = 60;
        public const int IceLoadLight = 2, IceLoadMedium = 5, IceLoadHeavy = 10, IceLoadMammoth = 15;
        public const int IceHeavyPathMul = 8, IceCrackPathMul = 40;

        // kit l10_polish_ice: the three switches (see the summary) and their numbers
        public static bool IceRiskyV2 = true, IceBizonNoSink = true, IceCpuFordGate = true;
        public const int IceHitLight = 4500, IceHitMedium = 6500, IceHitHeavy = 8500, IceHitMammoth = 11000;

        // 0 whole > IceHitMammoth (everything gets over), 1 hairline > IceHitHeavy (a Mammoth sinks), 2 cracked > IceHitMedium (heavy and Mammoth
        // sink), 3 critical 1..IceHitMedium (only a light tank may get over, and only above IceHitLight), 4 broken. (The worker's 8000 / 4000
        // borders let a hairline slab sink a heavy tank: a light tank's crossing left 8500 = hairline, the heavy after it took 8500 = 0.)
        public const int IceV2Hairline = IceHitMammoth, IceV2Cracked = IceHitHeavy, IceV2Critical = IceHitMedium, IceHealEveryV2 = 10, IceReentryTicks = 100;
        public const int IceCpuQuietTicks = 24000, IceCpuPermitEvery = 6000, IceCpuPermitTicks = 6000, IceCpuScanEvery = 100;
        /// <summary>Fixer 29 Nov evening (proof exe 2: the SECOND light tank on F7 sank; editor check rows 3 / 3c / 6 failed). Switch
        /// IceFordCount (default on; off = the rule above exactly). With it, the ford counts CROSSINGS as told to the owner:
        ///   (1) a light tank never wears a slab by standing (its standing load was 2 a tick: a light that waited on the cracked slab, for a
        ///       path search or traffic, lost the 3000 it still had in 25 s and sank on its "second crossing"); only its entry hits count:
        ///       12000 -> 7500 -> 3000 -> the THIRD sinks;
        ///   (2) the same vehicle touching the same slab again within IceReentryTicksCount (10 s) takes no new hit (was 1 s: a vehicle whose
        ///       route over a cracked crossing turned at the bank, or whose box left the slab's edge tile for a moment, paid the hit twice);
        ///   (3) STANDING = no more than IceStillSlackPx of movement from where it settled, for IceStillTicks (was: the very same pixel; a
        ///       vehicle nudged by robots round its goal, or creeping a pixel back and forth, never counted as standing, so a Mammoth parked
        ///       among robots on 1000 never broke its slab: check row 6).
        /// Medium, heavy, Mammoth: first over, the second within minutes sinks (unchanged: 12000 - 6500 - 6500 &lt; 0).</summary>
        public static bool IceFordCount = true;
        public const int IceReentryTicksCount = 1000, IceStillSlackPx = 6;
        /// <summary>28 Nov: how long a team's ford claim holds (two permit scans: the claimed vehicle's order is in place before the scan reads it).</summary>
        public const int IceCpuClaimTicks = 2 * IceCpuScanEvery;

        /// <summary>kit l10_polish_ice: a vehicle on a slab (IceRiskyV2): its id, the last tick it touched, its last place, its standing ticks.</summary>
        public struct IceOn { public int Id, Seen, X, Y, Still, FX, FY; }   // FX, FY (Unity lane 30 Nov): its sub-pixel part last tick (x IceSubPx)
        /// <summary>Unity lane 30 Nov: the sub-pixel part's scale for the standing test (whole numbers in the state and the fingerprint).</summary>
        public const int IceSubPx = 1 << 20;

        /// <summary>One slab of a crossing: its tiles (row-major index), tile box, centre (px), state (whole numbers).</summary>
        public sealed class IceSlab
        {
            public int Index, Id, Strength = IceFull, Stage, RefreezeTicks, Wear, HealAcc, PathState = 1, Breaks, TX0, TY0, TX1, TY1, CenterPxX, CenterPxY;
            public int CrackedBy = -1, CrackerX, CrackerY, StillTicks; public bool CrackerOn;   // kit l10_owner28b: the vehicle that cracked it (-1: nobody on it any more)
            // kit l10_polish_ice (IceRiskyV2): the vehicles on it; for the view to poll: entry hits so far, the last one's vehicle, tick, size
            public readonly List<IceOn> On = new List<IceOn>();
            public int Hits, LastHitObj = -1, LastHitTick, LastHitLoad; public bool BizonHit;
            /// <summary>View only (kit l10_ford_fx polls it; never read by the rules): this slab's last break was a Bizon's (set at the break, cleared
            /// at the refreeze). BizonHit itself lives only one tick.</summary>
            public bool BrokenByBizon;
            public readonly List<int> Tiles = new List<int>();
            public bool Broken => RefreezeTicks > 0;
        }

        readonly List<IceSlab> iceSlabs = new List<IceSlab>();
        int[] iceSlabOf;
        /// <summary>The slabs in slab order (read only for the view and the checks).</summary>
        public IReadOnlyList<IceSlab> IceSlabs => iceSlabs;
        /// <summary>Allow vehicles that damage ice to attempt crossings under OpenZ rules.</summary>
        public bool AllowThinIce { get; private set; } = true;

        // Only check newly occupied tiles so a vehicle caught by refreezing can leave.
        internal bool EntersForbiddenIce(ZObject o, int x, int y)
        {
            if (AllowThinIce || !IceLive || o.Kind != ZKind.Vehicle || o.IsHovercraft || o.IsShuttle) return false;
            int left = (o.LocX + 1) >> 4, right = (o.LocX + o.WidthPix - 2) >> 4;
            int top = (o.LocY + 1) >> 4, bottom = (o.LocY + o.HeightPix - 2) >> 4;
            for (int j = (y + 1) >> 4; j <= (y + o.HeightPix - 2) >> 4; j++)
                for (int i = (x + 1) >> 4; i <= (x + o.WidthPix - 2) >> 4; i++)
                {
                    if (i >= left && i <= right && j >= top && j <= bottom) continue;
                    int slab = IceSlabIndex(i, j);
                    if (slab >= 0 && !iceSlabs[slab].Broken &&
                        (IceHit(o) != 0 || IceFordBurn && IceFordBurnIsScorched(slab))) return true;
                }
            return false;
        }

        /// <summary>DV213 works on this map (switch on and the map has crossings).</summary>
        public bool IceLive => iceSlabs.Count > 0;
        /// <summary>Counters (checks): slabs broken, vehicles sunk, computer heavy tanks / Mammoths sunk, refreezes, stage events, Bizon breaks,
        /// big tank trips the computer held back from a target only a crossing reaches.</summary>
        public int IceBreaks, IceSinks, IceSinksCpuHeavy, IceRefreezes, IceStageEvents, IceBizonBreaks, IceBotHeld;
        /// <summary>kit l10_polish_ice: the rules' own tick count on an ice map (IceTick); counters (checks): entry hits, computer vehicles sunk,
        /// ford permits given / ended, ticks a computer vehicle touched a slab without a permit (must stay 0).</summary>
        public int IceClock, IceHitsTotal, IceSinksCpu, IceCpuPermits, IceCpuPermitsEnded, IceCpuOnIceNoPermit;
        /// <summary>Checks only (never read by the rules): every permit given (tick, team slot, vehicle id).</summary>
        public readonly List<(int tick, int team, int id)> IceCpuPermitLog = new List<(int, int, int)>();

        /// <summary>The slab index of tile (tx, ty), -1 none.</summary>
        public int IceSlabIndex(int tx, int ty) => iceSlabOf == null || tx < 0 || ty < 0 || tx >= Map.width || ty >= Map.height ? -1 : iceSlabOf[ty * Map.width + tx];

        /// <summary>InitPathfinding hook (after the big tanks' grids): the slabs from the map's layer, the crossings open for vehicles.</summary>
        void IceInit(bool enabled)
        {
            iceSlabs.Clear(); iceSlabOf = null;
            IceClock = 0; icePermitId.Clear(); icePermitUntil.Clear(); Array.Clear(iceCpuNext, 0, iceCpuNext.Length);   // kit l10_polish_ice
            if (!enabled) return;
            if (!Map.aiMap) ZIceRun.Apply(Map);
            if (!Map.HasIce) return;
            int w = Map.width, h = Map.height;
            var byId = new SortedDictionary<int, IceSlab>();
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    int s = Map.IceSlabAt(i, j);
                    if (s <= 0 || Map.IceKind(i, j) != 3 || Map.ClassAt(i, j) != ZClass.Water) continue;
                    if (!byId.TryGetValue(s, out var sl)) { sl = new IceSlab { Id = s, TX0 = i, TY0 = j, TX1 = i, TY1 = j }; byId.Add(s, sl); }
                    sl.Tiles.Add(j * w + i);
                    sl.TX0 = Math.Min(sl.TX0, i); sl.TY0 = Math.Min(sl.TY0, j); sl.TX1 = Math.Max(sl.TX1, i); sl.TY1 = Math.Max(sl.TY1, j);
                }
            if (byId.Count == 0) return;
            iceSlabOf = new int[w * h];
            for (int k = 0; k < iceSlabOf.Length; k++) iceSlabOf[k] = -1;
            Path.IceReset(AllowThinIce);
            foreach (var sl in byId.Values)
            {
                sl.Index = iceSlabs.Count; iceSlabs.Add(sl);
                long sx = 0, sy = 0;
                foreach (int t in sl.Tiles) { iceSlabOf[t] = sl.Index; sx += (t % w) * 16 + 8; sy += (t / w) * 16 + 8; Path.IceSetTile(t % w, t / w, 1); }
                sl.CenterPxX = (int)(sx / sl.Tiles.Count); sl.CenterPxY = (int)(sy / sl.Tiles.Count);
            }
            foreach (var sl in iceSlabs) Path.IceRewide(sl.TX0, sl.TY0, sl.TX1, sl.TY1);
            Path.IceZiceRegions();   // kit l10_polish_ice: GridZodIce's regions with the crossings closed (null grid with IceCpuFordGate off: nothing)
        }

        /// <summary>The ice load per tick of vehicle o (-1: it breaks the slab at once and swims on).</summary>
        int IceLoad(ZObject o)
        {
            string t = o.Type;
            if (t == "jeep" || o.IsShuttle || o.IsHovercraft) return 0;
            if (t == ZBigTanks.Light) return IceLoadLight;   // kit l10_owner28b: the light tank cracks it too (only the jeep is free)
            if (t == ZBigTanks.Heavy) return IceLoadHeavy;
            if (t == ZBigTanks.Mammoth) return IceLoadMammoth;
            if (t == ZBigTanks.Bizon) return (!IceBizonNoSink && GridKindOf(o) == ZPathFinder.GridAmphib) ? -1 : IceLoadHeavy;   // kit l10_polish_ice: IceBizonNoSink: it cracks like a heavy tank
            return IceLoadMedium;
        }

        /// <summary>kit l10_polish_ice (IceRiskyV2): the piece of strength vehicle o takes when it drives onto a slab (0: none).</summary>
        static int IceHit(ZObject o)
        {
            string t = o.Type;
            if (t == "jeep" || o.IsShuttle || o.IsHovercraft) return 0;
            if (t == ZBigTanks.Light) return IceHitLight;
            if (t == ZBigTanks.Heavy || t == ZBigTanks.Bizon) return IceHitHeavy;
            if (t == ZBigTanks.Mammoth) return IceHitMammoth;
            return IceHitMedium;
        }

        public static int IceStageOf(int strength) =>
            IceRiskyV2 ? (strength <= 0 ? 4 : strength <= IceV2Critical ? 3 : strength <= IceV2Cracked ? 2 : strength <= IceV2Hairline ? 1 : 0)   // kit l10_polish_ice (borders: skeptic 28 Nov)
            : strength <= 0 ? 4 : strength * 4 < IceFull ? 3 : strength * 2 < IceFull ? 2 : strength * 4 < IceFull * 3 ? 1 : 0;

        readonly int[] iceSeen = new int[16];

        /// <summary>Once a tick after the Bizon's heat (ZWorld.Tick).</summary>
        void IceTick()
        {
            if (iceSlabs.Count == 0) return;
            using var profile = ZRuleProf.ProfileTerrain(ZRuleProf.Ice);
            IceClock++;   // kit l10_polish_ice: the rules' own clock on an ice map (read only by the new switches)
            if (IceRiskyV2) IceTickV2(); else IceTickG();
            if (IceCpuFordGate) IceCpuPermitTick();
            IceFordAttackTick();   /* 1.6 kit l10_ford_attack (N39): Sim/ZWorld.IceFordAttack.cs */
            IceHoleShunTick(); IceHoleEscapeTick();   /* fix1 kit rules16_ford_hole_and_burn_fix1 (N98): Sim/ZWorld.FordHoleClosed.cs */   /* 1.6 kit rules16_ford_hole_and_burn (N98): critical slabs beside an open hole closed for vehicles, never under one (Sim/ZWorld.FordHoleBurn.cs) */
        }

        /// <summary>The rule of exe g (kit l10_owner28b), unchanged: IceRiskyV2 off.</summary>
        void IceTickG()
        {
            int ns = iceSlabs.Count, n = Objects.Count;
            for (int k = 0; k < ns; k++) { iceSlabs[k].Wear = 0; iceSlabs[k].CrackerOn = false; }
            IceBlastApply();   // 1.6 kit l10_owner28: the blasts since the last tick
            for (int i = 0; i < n && i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (o.Kind != ZKind.Vehicle || o.Destroyed || o.KillAt >= 0 || o.ShuttleAirborne) continue;
                int load = IceLoad(o);
                if (load == 0) continue;
                int x0 = (o.LocX + 1) >> 4, y0 = (o.LocY + 1) >> 4, x1 = (o.LocX + o.WidthPix - 2) >> 4, y1 = (o.LocY + o.HeightPix - 2) >> 4, seen = 0;
                for (int ty = y0; ty <= y1; ty++)
                    for (int tx = x0; tx <= x1; tx++)
                    {
                        int s = IceSlabIndex(tx, ty);
                        if (s < 0) continue;
                        bool dup = false; for (int q = 0; q < seen; q++) if (iceSeen[q] == s) { dup = true; break; }
                        if (dup) continue;
                        if (seen < iceSeen.Length) iceSeen[seen++] = s;
                        var sl = iceSlabs[s];
                        if (sl.Broken) continue;
                        if (load < 0) { if (sl.Wear < IceFull * 4) IceBizonBreaks++; sl.Wear = IceFull * 4; }
                        else if (IceStageOf(sl.Strength) == 0) { sl.Strength = Math.Min(sl.Strength, IceCrackStrength); sl.CrackedBy = o.Id; sl.CrackerOn = true; sl.CrackerX = o.LocX; sl.CrackerY = o.LocY; sl.StillTicks = 0; }   // kit l10_owner28b: first crossing cracks
                        else if (o.Id == sl.CrackedBy)                                                                                                               // the cracking vehicle still on it: it wears it only while it STANDS (no move for IceStillTicks)
                        {
                            sl.CrackerOn = true;
                            if (o.LocX == sl.CrackerX && o.LocY == sl.CrackerY) { if (++sl.StillTicks > IceStillTicks) sl.Wear += load; } else sl.StillTicks = 0;
                            sl.CrackerX = o.LocX; sl.CrackerY = o.LocY;
                        }
                        else sl.Wear = IceFull * 4;                                                                                                                  // a second vehicle on a cracked slab: it breaks
                    }
            }
            for (int k = 0; k < ns; k++) if (!iceSlabs[k].CrackerOn) iceSlabs[k].CrackedBy = -1;   // kit l10_owner28b: the cracking vehicle left: the next one (it too) breaks it
            IceSlabsStep(IceHealEvery);
        }

        /// <summary>kit l10_polish_ice (IceRiskyV2): entry hits, standing wear, the stages that read the danger.</summary>
        void IceTickV2()
        {
            int ns = iceSlabs.Count, n = Objects.Count;
            for (int k = 0; k < ns; k++) { iceSlabs[k].Wear = 0; iceSlabs[k].BizonHit = false; }
            IceBlastApply();
            for (int i = 0; i < n && i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (o.Kind != ZKind.Vehicle || o.Destroyed || o.KillAt >= 0 || o.ShuttleAirborne) continue;
                int hit = IceHit(o);
                if (hit == 0 && !IceFordBurnJeep(o)) continue;   /* 1.6 kit l10_ford_burn: a jeep is looked at while a slab is scorched */
                int load = Math.Max(0, IceLoad(o));
                if (IceFordCount && o.Type == ZBigTanks.Light) load = 0;   // fixer 29 Nov: a light tank pays only its crossings
                bool cpu = IceCpuGated(o);
                int x0 = (o.LocX + 1) >> 4, y0 = (o.LocY + 1) >> 4, x1 = (o.LocX + o.WidthPix - 2) >> 4, y1 = (o.LocY + o.HeightPix - 2) >> 4, seen = 0;
                for (int ty = y0; ty <= y1; ty++)
                    for (int tx = x0; tx <= x1; tx++)
                    {
                        int s = IceSlabIndex(tx, ty);
                        if (s < 0) continue;
                        bool dup = false; for (int q = 0; q < seen; q++) if (iceSeen[q] == s) { dup = true; break; }
                        if (dup) continue;
                        if (seen < iceSeen.Length) iceSeen[seen++] = s;
                        if (cpu && !IcePermitHas(o.Id)) IceCpuOnIceNoPermit++;   // checks: a computer vehicle on a slab without a permit (must stay 0)
                        var sl = iceSlabs[s];
                        if (sl.Broken) continue;
                        int hitS = IceFordBurnHit(o, s, hit), loadS = IceFordBurnLoad(o, s, load); if (hitS < 0) continue;   /* 1.6 kit l10_ford_burn: on a scorched slab the jeep takes a light tank's hit, the Bizon none */
                        int e = -1; for (int q = 0; q < sl.On.Count; q++) if (sl.On[q].Id == o.Id) { e = q; break; }
                        if (e < 0)
                        {   // it drives onto the slab: the entry hit
                            sl.On.Add(new IceOn { Id = o.Id, Seen = IceClock, X = o.LocX, Y = o.LocY, Still = 0, FX = (int)(o.XOver * IceSubPx), FY = (int)(o.YOver * IceSubPx) });
                            sl.Wear += hitS; sl.Hits++; IceHitsTotal++; sl.LastHitObj = o.Id; sl.LastHitTick = IceClock; sl.LastHitLoad = hitS;
                            if (hitS != hit) IceFordBurnEntry(o, s);   /* 1.6 kit l10_ford_burn */
                            if (o.Type == ZBigTanks.Bizon) sl.BizonHit = true;
                            continue;
                        }
                        var on = sl.On[e];   // still on it (or back within IceReentryTicks: no new hit); it wears it only while it STANDS
                        if (IceFordCount)
                        {   // fixer 29 Nov: X, Y = where it settled; standing = within IceStillSlackPx of it on consecutive ticks.
                            // Unity lane 30 Nov (editor check FAIL 17/23: a slow heavy tank / Mammoth DRIVING over C1 moves less than 6 px in
                            // 60 ticks at the water pace and was charged the standing wear: it sank on its first crossing): a tick counts as
                            // standing only when the vehicle's OWN drive did not move it this tick (its sub-pixel part XOver / YOver unchanged:
                            // ProcessMove changes it on every driving step; a hold by traffic, a parked vehicle, a nudge by robots (SetCords)
                            // leave it alone) AND it is still within IceStillSlackPx of where it settled.
                            int fx = (int)(o.XOver * IceSubPx), fy = (int)(o.YOver * IceSubPx);
                            bool drove = fx != on.FX || fy != on.FY;
                            bool near = on.Seen == IceClock - 1 && !drove && Math.Abs(o.LocX - on.X) + Math.Abs(o.LocY - on.Y) <= IceStillSlackPx;
                            if (near) { if (++on.Still > IceStillTicks) sl.Wear += loadS; }   /* 1.6 kit l10_ford_burn: loadS = load except a Bizon on a scorched slab */
                            else { on.Still = 0; on.X = o.LocX; on.Y = o.LocY; }
                            on.FX = fx; on.FY = fy; on.Seen = IceClock; sl.On[e] = on;
                            continue;
                        }
                        if (on.Seen == IceClock - 1 && o.LocX == on.X && o.LocY == on.Y) { if (++on.Still > IceStillTicks) sl.Wear += loadS; } else on.Still = 0;
                        on.X = o.LocX; on.Y = o.LocY; on.Seen = IceClock; sl.On[e] = on;
                    }
            }
            int reentry = IceFordCount ? IceReentryTicksCount : IceReentryTicks;   // fixer 29 Nov
            for (int k = 0; k < ns; k++)
            {
                var on = iceSlabs[k].On;
                for (int q = on.Count - 1; q >= 0; q--) if (IceClock - on[q].Seen > reentry) on.RemoveAt(q);
            }
            IceSlabsStep(IceHealEveryV2);
        }

        /// <summary>The slabs' strength, heal, stage events, break and refreeze (both rules; the loop of exe g moved here unchanged).</summary>
        void IceSlabsStep(int healEvery)
        {
            int ns = iceSlabs.Count;
            for (int k = 0; k < ns; k++)
            {
                var sl = iceSlabs[k];
                if (sl.Broken) { if (--sl.RefreezeTicks == 0) IceRefreeze(sl); continue; }
                if (sl.Wear > 0) { sl.Strength = Math.Max(0, sl.Strength - sl.Wear); sl.HealAcc = 0; }
                else if (sl.Strength < IceFull && ++sl.HealAcc >= healEvery) { sl.Strength++; sl.HealAcc = 0; }
                int st = IceStageOf(sl.Strength);
                if (st == sl.Stage) continue;
                bool worse = st > sl.Stage; sl.Stage = st; IceStageEvents++;
                Events.Add(new ZEvent { type = ZEventType.IceStage, objId = -1, otherId = -1, x = sl.CenterPxX, y = sl.CenterPxY, radius = sl.Index, value = st, flag2 = worse, end = Time });
                if (st == 4) IceBreak(sl);
                else IceSlabPath(sl, st >= 2 ? 2 : 1);
            }
        }

        /// <summary>The slab's state on the vehicle grids: 1 open, 2 cracked (heavy weight), 3 closed; vehicles bound over it re-plan.</summary>
        void IceSlabPath(IceSlab sl, int state, bool refresh = false)
        {
            state = IceHoleShunState(sl, state);   /* 1.6 kit rules16_ford_hole_and_burn (N98): a critical slab near an open hole is closed for vehicles (Sim/ZWorld.FordHoleBurn.cs) */
            if (sl.PathState == state && !refresh) return;
            bool worse = state > sl.PathState, refrozen = sl.PathState == 3 && state == 1; sl.PathState = state;
            int w = Map.width;
            foreach (int t in sl.Tiles) Path.IceSetTile(t % w, t / w, state, !AllowThinIce && IceFordBurnIsScorched(sl.Index));
            Path.IceRewide(sl.TX0, sl.TY0, sl.TX1, sl.TY1);
            if (worse || refrozen || refresh) Pathing?.IceReplan(sl.TX0 * 16, sl.TY0 * 16, (sl.TX1 - sl.TX0 + 1) * 16, (sl.TY1 - sl.TY0 + 1) * 16, refrozen);
        }

        readonly List<ZObject> iceVictims = new List<ZObject>();

        void IceBreak(IceSlab sl)
        {
            IceBreaks++; sl.Breaks++; sl.Strength = 0; sl.RefreezeTicks = IceRefreezeTicks; sl.HealAcc = 0;
            bool bizon = IceRiskyV2 && sl.BizonHit; if (bizon) IceBizonBreaks++;   // kit l10_polish_ice: flag2 = a Bizon broke it (it swims on)
            sl.BrokenByBizon = bizon;
            Events.Add(new ZEvent { type = ZEventType.IceBreak, objId = -1, otherId = -1, x = sl.CenterPxX, y = sl.CenterPxY, radius = sl.Index, flag2 = bizon, end = Time });
            iceVictims.Clear();
            int n = Objects.Count;
            for (int i = 0; i < n && i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (o.Kind != ZKind.Vehicle || o.Destroyed || o.KillAt >= 0 || o.ShuttleAirborne) continue;
                if (o.IsHovercraft) continue;
                if (o.Type == ZBigTanks.Bizon && (IceBizonNoSink || GridKindOf(o) == ZPathFinder.GridAmphib)) continue;   // it swims (DV192); kit l10_polish_ice: IceBizonNoSink: never sinks
                if (IceTouches(o, sl)) iceVictims.Add(o);
            }
            IceSlabPath(sl, 3);
            if (IceRiskyV2) sl.On.Clear();
            foreach (var o in iceVictims)
            {
                if (o.Destroyed || o.KillAt >= 0) continue;
                o.IceSunk = true; IceSinks++;
                if (o.Owner != Team.Neutral && !IsHumanTeam(o.Owner) && (o.Type == ZBigTanks.Heavy || o.Type == ZBigTanks.Mammoth)) IceSinksCpuHeavy++;
                if (o.Owner != Team.Neutral && !IsHumanTeam(o.Owner)) IceSinksCpu++;   // kit l10_polish_ice (checks)
                Events.Add(new ZEvent { type = ZEventType.IceSink, objId = o.Id, otherId = -1, x = o.CenterX, y = o.CenterY, radius = sl.Index, end = Time });
                o.SetHealth(0); UpdateObjectHealth(o);
            }
        }

        /// <summary>Checks only: slab `index` breaks now, as at strength 0.</summary>
        public void IceBreakNow(int index)
        {
            var sl = iceSlabs[index]; if (sl.Broken) return;
            sl.Stage = 4; IceStageEvents++;
            Events.Add(new ZEvent { type = ZEventType.IceStage, objId = -1, otherId = -1, x = sl.CenterPxX, y = sl.CenterPxY, radius = sl.Index, value = 4, flag2 = true, end = Time });
            IceBreak(sl);
        }

        void IceRefreeze(IceSlab sl)
        {
            IceRefreezes++; sl.Strength = IceFull; sl.Stage = 0; sl.HealAcc = 0; sl.CrackedBy = -1;
            if (IceRiskyV2) sl.On.Clear();   // kit l10_polish_ice
            sl.BrokenByBizon = false;
            Events.Add(new ZEvent { type = ZEventType.IceRefreeze, objId = -1, otherId = -1, x = sl.CenterPxX, y = sl.CenterPxY, radius = sl.Index, end = Time });
            IceSlabPath(sl, 1);
        }

        /// <summary>The unit's box (1 px in) touches a tile of the slab.</summary>
        public bool IceTouches(ZObject o, IceSlab sl)
        {
            int x0 = (o.LocX + 1) >> 4, y0 = (o.LocY + 1) >> 4, x1 = (o.LocX + o.WidthPix - 2) >> 4, y1 = (o.LocY + o.HeightPix - 2) >> 4;
            for (int ty = y0; ty <= y1; ty++) for (int tx = x0; tx <= x1; tx++) if (IceSlabIndex(tx, ty) == sl.Index) return true;
            return false;
        }

        /// <summary>kit l10_polish_ice: the unit's box (1 px in) touches a tile of any slab (broken or not).</summary>
        public bool IceOnAnySlab(ZObject o)
        {
            if (iceSlabOf == null) return false;
            int x0 = (o.LocX + 1) >> 4, y0 = (o.LocY + 1) >> 4, x1 = (o.LocX + o.WidthPix - 2) >> 4, y1 = (o.LocY + o.HeightPix - 2) >> 4;
            for (int ty = y0; ty <= y1; ty++) for (int tx = x0; tx <= x1; tx++) if (IceSlabIndex(tx, ty) >= 0) return true;
            return false;
        }

        // ------------------------------------------------------------------ kit l10_polish_ice: the computer's FORD PERMITS (IceCpuFordGate)
        readonly int[] iceCpuNext = new int[16];
        readonly List<int> icePermitId = new List<int>(), icePermitUntil = new List<int>();

        static int IceTeamSlot(Team t) => Math.Max(0, Math.Min(15, (int)t));
        static bool IceCpuType(ZObject o) => o != null && o.Kind == ZKind.Vehicle && o.Type != "jeep" && !o.IsShuttle && !o.IsHovercraft && o.Type != ZBigTanks.Bizon;
        /// <summary>A computer vehicle the ford gate holds (switch on, an ice map, not the jeep / shuttle / Bizon, not a player's).</summary>
        public bool IceCpuGated(ZObject o) => AllowThinIce && IceCpuFordGate && IceDeviation && iceSlabs.Count > 0 && IceCpuType(o) && o.Owner != Team.Neutral && !IsHumanTeam(o.Owner);
        public bool IcePermitHas(int id) { for (int i = 0; i < icePermitId.Count; i++) if (icePermitId[i] == id) return true; return false; }
        /// <summary>This computer team may get a ford permit now (after the quiet minutes, and a minute or more after its last permit).</summary>
        public bool IceCpuPermitFree(Team t) => IceClock >= IceCpuQuietTicks && IceClock >= iceCpuNext[IceTeamSlot(t)];
        static bool IceBig(ZObject o) => o.Type == ZBigTanks.Heavy || o.Type == ZBigTanks.Mammoth;

        /// <summary>GridKindOf hook (Sim/ZBigTanks.Ground.cs): the gated computer vehicle's grid; -1 = not gated, or a permit holder that is not a
        /// big tank (its grid as before).</summary>
        internal int IceCpuKind(ZObject o)
        {
            if (!IceCpuGated(o)) return -1;
            bool p = IcePermitHas(o.Id) || IceOnAnySlab(o);   // skeptic 28 Nov: a computer vehicle already ON a slab without a permit (a player's tank its robots took over there) drives off on its open grid, never stuck on tiles its grid calls closed
            if (IceBig(o)) return p ? ZPathFinder.GridHeavy : ZPathFinder.GridHeavyIce;
            return p ? -1 : ZPathFinder.GridZodIce;
        }

        /// <summary>The bots' reach tests: a gated vehicle whose team may get a permit now is tested on its OPEN grid (so the bot may pick a
        /// target over a ford; IceTick then gives the permit to the first such order); else its grid as it is.</summary>
        public int IceReachKind(ZObject u)
        {
            int k = GridKindOf(u);
            if (!IceCpuGated(u) || IcePermitHas(u.Id) || !IceCpuPermitFree(u.Owner)) return k;
            return k == ZPathFinder.GridHeavyIce ? ZPathFinder.GridHeavy : k == ZPathFinder.GridZodIce ? ZPathFinder.GridZod : k;
        }

        bool IceReachOn(ZObject o, int kind, int x, int y, int ring)
        {
            var reach = Pathing?.Reach;
            using (Path.Kind(kind))
            {
                if (reach == null) return Path.InSameRegion(o.CenterX, o.CenterY, x, y, false);
                int c = reach.UnitComp(o, false);
                if (c < 0) return true;
                return reach.Nearest(x, y, false, false, c, out _, out _, ring);
            }
        }

        // ------------------------------------------------------------------ 28 Nov: the team's ONE-VEHICLE FORD CLAIM (IceCpuFordGate)
        readonly int[] iceClaimId = new int[16], iceClaimUntil = new int[16];
        /// <summary>Counters (checks only, never read by the rules): ford claims taken; asks refused because another vehicle of the team held
        /// the claim; orders of the idle sweep / frontier guards held back (a ford target while the team may not get a permit).</summary>
        public int IceFordClaims, IceFordClaimsRefused, IceFordOrdersHeld;

        /// <summary>u may be the ONE vehicle of its team sent at a target it reaches only over a ford now: true when nobody else of its team
        /// holds the claim (it is taken now for IceCpuClaimTicks) or u holds it. A claim of a vehicle that died or changed sides is void. The
        /// claim is not renewed by asking again (the first asked in a window wins; the next window is open to anybody).</summary>
        public bool IceFordClaim(ZObject u)
        {
            int t = IceTeamSlot(u.Owner);
            if (IceClock < iceClaimUntil[t])
            {
                if (iceClaimId[t] == u.Id) return true;
                var c = Get(iceClaimId[t]);
                if (c != null && !c.Destroyed && c.KillAt < 0 && c.Owner == u.Owner) { IceFordClaimsRefused++; return false; }
            }
            iceClaimId[t] = u.Id; iceClaimUntil[t] = IceClock + IceCpuClaimTicks; IceFordClaims++;
            return true;
        }

        /// <summary>u reaches (x, y) within `ring` tiles on its grid as it is now (a gated vehicle without a permit: every crossing closed).</summary>
        public bool IceLandWay(ZObject u, int x, int y, int ring) => IceReachOn(u, GridKindOf(u), x, y, ring);

        /// <summary>The bots' reach tests (BigTankReaches, Reaches26) after a POSITIVE test on <see cref="IceReachKind"/>: true for every unit
        /// that is not a gated computer vehicle (no ice, switch off, other levels: the caller's answer unchanged), for a permit holder, when
        /// the open grid was not used, and when it reaches the point on land; a target only a ford reaches: the team's ford claim.</summary>
        public bool IceFordAfterReach(ZObject u, int x, int y, int ring)
        {
            if (!IceCpuGated(u) || IcePermitHas(u.Id) || IceReachKind(u) == GridKindOf(u)) return true;
            if (IceLandWay(u, x, y, ring)) return true;
            return IceFordClaim(u);
        }

        /// <summary>Order paths with no ford-aware reach test of their own (the idle sweep DV70, the frontier guards DV136): may gated
        /// computer vehicle u be ordered to (x, y)? Not gated / a permit holder / a way on land: yes. A target only a ford reaches: only while
        /// the team may get a permit, and only for the vehicle holding the team's ford claim. Not reached even over a ford: yes (not a ford
        /// order; the order goes out as before).</summary>
        public bool IceFordOrderOk(ZObject u, int x, int y, int ring)
        {
            if (!IceCpuGated(u) || IcePermitHas(u.Id)) return true;
            if (IceLandWay(u, x, y, ring)) return true;
            if (!IceCpuPermitFree(u.Owner)) { IceFordOrdersHeld++; return false; }
            if (!IceReachOn(u, IceReachKind(u), x, y, ring)) return true;
            if (IceFordClaim(u)) return true;
            IceFordOrdersHeld++; return false;
        }

        /// <summary>The frontier guards (DV136, ZBot.CpuDefend.cs): a gated computer vehicle takes only a guard spot it reaches on land (a guard
        /// holds its own bank; it never spends the team's one ford permit of the minute on standing guard). Every other unit / level: true.</summary>
        public bool IceGuardSpotOk(ZObject u, int x, int y)
        {
            if (!IceCpuGated(u) || IcePermitHas(u.Id) || IceLandWay(u, x, y, 1)) return true;
            IceFordOrdersHeld++; return false;
        }

        void IceCpuPermitTick()
        {
            for (int i = icePermitId.Count - 1; i >= 0; i--)
            {
                var o = Get(icePermitId[i]);
                bool gone = o == null || o.Destroyed || o.KillAt >= 0;
                if (!gone && (IceClock < icePermitUntil[i] || IceOnAnySlab(o))) continue;
                icePermitId.RemoveAt(i); icePermitUntil.RemoveAt(i); IceCpuPermitsEnded++;
                if (!gone) o.PS.reissue = true;   // back on its closed grid: plan again
            }
            if (IceClock < IceCpuQuietTicks || IceClock % IceCpuScanEvery != 0) return;
            int n = Objects.Count;
            for (int i = 0; i < n && i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (!IceCpuGated(o) || o.Destroyed || o.KillAt >= 0 || o.Waypoints.Count == 0 || IcePermitHas(o.Id)) continue;
                int t = IceTeamSlot(o.Owner);
                if (IceClock < iceCpuNext[t]) continue;
                var wp = o.Waypoints[0]; int gx = wp.x, gy = wp.y;
                var r = wp.refId >= 0 ? Get(wp.refId) : null; if (r != null) { gx = r.CenterX; gy = r.CenterY; }
                // skeptic 28 Nov: a building's centre lies inside its own blocked footprint: ring = its half size + 2 tiles (as DV199's fort ring),
                // else a fort / turret across a ford never got a permit and the ordered vehicle stood at the bank
                int ring = r != null && r.Kind == ZKind.Building ? Math.Max(r.WidthPix, r.HeightPix) / 32 + 2 : 2;
                bool big = IceBig(o);
                if (IceReachOn(o, big ? ZPathFinder.GridHeavyIce : ZPathFinder.GridZodIce, gx, gy, ring)) continue;   // a way on land: no ford needed
                if (!IceReachOn(o, big ? ZPathFinder.GridHeavy : ZPathFinder.GridZod, gx, gy, ring)) continue;       // not even over a ford
                icePermitId.Add(o.Id); icePermitUntil.Add(IceClock + IceCpuPermitTicks); iceCpuNext[t] = IceClock + IceCpuPermitEvery;
                IceCpuPermits++; IceCpuPermitLog.Add((IceClock, t, o.Id));
                o.PS.reissue = true;   // plan again on its open grid
            }
        }

        /// <summary>The rules fingerprint's ice part: nothing on a map without slabs (every other level's fingerprint as before).</summary>
        ulong IceFingerprint(ulong h)
        {
            if (iceSlabs.Count == 0) return h;
            if (!AllowThinIce) h = PerfMix(h, -1);
            h = PerfMix(h, iceSlabs.Count);
            foreach (var sl in iceSlabs) { h = PerfMix(h, sl.Strength); h = PerfMix(h, sl.Stage); h = PerfMix(h, sl.RefreezeTicks); h = PerfMix(h, sl.CrackedBy); h = PerfMix(h, sl.StillTicks); }
            if (IceRiskyV2 || IceCpuFordGate) h = PerfMix(h, IceClock);   // kit l10_polish_ice: the new state (only with a new switch on: all off = exe g's fingerprint)
            if (IceRiskyV2)
                foreach (var sl in iceSlabs)
                {
                    h = PerfMix(h, sl.Hits); h = PerfMix(h, sl.HealAcc); h = PerfMix(h, sl.On.Count);
                    foreach (var on in sl.On) { h = PerfMix(h, on.Id); h = PerfMix(h, on.Seen); h = PerfMix(h, on.X); h = PerfMix(h, on.Y); h = PerfMix(h, on.Still); if (IceFordCount) { h = PerfMix(h, on.FX); h = PerfMix(h, on.FY); } }
                }
            if (IceCpuFordGate)
            {
                for (int t = 0; t < iceCpuNext.Length; t++) h = PerfMix(h, iceCpuNext[t]);
                h = PerfMix(h, icePermitId.Count);
                for (int i = 0; i < icePermitId.Count; i++) { h = PerfMix(h, icePermitId[i]); h = PerfMix(h, icePermitUntil[i]); }
                for (int t = 0; t < iceClaimId.Length; t++) { h = PerfMix(h, iceClaimId[t]); h = PerfMix(h, iceClaimUntil[t]); }   // 28 Nov: the ford claims
            }
            h = IceHoleShunFingerprint(IceFordBurnFingerprint(IceBlastFingerprint(h)));   /* 1.6 kit rules16_ford_hole_and_burn (N98): slabs closed by the hole rule (none: nothing mixed) */   /* 1.6 kit l10_ford_burn: nothing mixed until a flame reached a ford */
            return h;
        }
    }

    public sealed partial class ZPathFinder
    {
        /// <summary>DV213 (Sim/ZWorld.Ice.cs): per tile 0 no crossing, 1 crossing open, 2 cracked (heavy weight), 3 closed for vehicles.</summary>
        byte[,] iceT; bool iceAny;
        public static int IceSetCalls;

        /// <summary>GridHeavyIce: the heavy grid with every crossing tile closed (the computer's heavy tanks and Mammoths), its regions.</summary>
        Info[,] hiceG, hiceNR; int[,] hiceRegion;
        /// <summary>kit l10_polish_ice: GridZodIce: Zod's vehicle grid with every crossing tile closed (the computer's other vehicles without a
        /// ford permit), its regions. Only on an ice map with ZWorld.IceCpuFordGate on (else null and never read).</summary>
        Info[,] ziceG, ziceNR; int[,] ziceRegion;

        bool allowThinIce = true;
        public void IceReset(bool allowCrossing = true)
        {
            allowThinIce = allowCrossing;
            iceT = new byte[W, H]; iceAny = false;
            hiceG = new Info[W, H]; hiceNR = new Info[W, H]; hiceRegion = new int[W, H];
            for (int i = 0; i < W; i++) for (int j = 0; j < H; j++) { hiceG[i, j] = heavyG[i, j]; hiceNR[i, j] = heavyNR[i, j]; }
            IceObeyReset();   /* 1.6 kit l10_ice_orders (N36): Sim/ZWorld.IceObey.cs */
            ziceG = ziceNR = null; ziceRegion = null;   // kit l10_polish_ice
            if (ZWorld.IceCpuFordGate || !allowThinIce)
            {
                ziceG = new Info[W, H]; ziceNR = new Info[W, H]; ziceRegion = new int[W, H];
                for (int i = 0; i < W; i++) for (int j = 0; j < H; j++) { ziceG[i, j] = vehicle[i, j]; ziceNR[i, j] = vehicleNoRocks[i, j]; }
            }
        }

        /// <summary>KindPass hook: GridHeavyIce = the heavy grid's tile, closed on a crossing.</summary>
        void IceMirror(int x, int y)
        {
            if (hiceG == null) return;
            if (!allowThinIce && iceT[x, y] != 0 && iceT[x, y] != 3)
                amphG[x, y].passable = amphNR[x, y].passable = false;
            IceObeyMirror(x, y);   /* 1.6 kit l10_ice_orders (N36): Sim/ZWorld.IceObey.cs */
            hiceG[x, y] = heavyG[x, y]; hiceNR[x, y] = heavyNR[x, y];
            if (iceT[x, y] != 0) { hiceG[x, y].passable = false; hiceNR[x, y].passable = false; }
            if (ziceG == null) return;
            ziceG[x, y] = vehicle[x, y]; ziceNR[x, y] = vehicleNoRocks[x, y];   // kit l10_polish_ice: GridZodIce = Zod's vehicle grid, closed on a crossing
            if (iceT[x, y] != 0) { ziceG[x, y].passable = false; ziceNR[x, y].passable = false; }
        }

        /// <summary>RebuildRegions hook (map load).</summary>
        void IceRegions() { if (hiceG != null) BuildRegions(hiceG, hiceRegion); if (ziceG != null) BuildRegions(ziceG, ziceRegion); }
        /// <summary>kit l10_polish_ice: GridZodIce's regions now (IceInit, after the crossings are set).</summary>
        public void IceZiceRegions() { if (ziceG != null) BuildRegions(ziceG, ziceRegion); }
        public int IceTileState(int tx, int ty) => iceT == null || !TileOnMap(tx, ty) ? 0 : iceT[tx, ty];

        /// <summary>A crossing tile's state on Zod's vehicle grid and the heavy grid (robots and the Bizon's grid never change).</summary>
        public void IceSetTile(int x, int y, int state, bool scorched = false)
        {
            if (iceT == null || !TileOnMap(x, y) || heavyG == null) return;
            Version++; IceSetCalls++;
            iceT[x, y] = (byte)state; iceAny = true;
            bool open = state != 3 && !scorched;
            vehicle[x, y].passable = open && !objBlocked[x, y];
            vehicleNoRocks[x, y].passable = open && (!objBlocked[x, y] || objDestroyable[x, y]);
            KindPass(x, y);
        }

        int IceSingle(int i, int j, bool heavy, bool diag)
        {
            int b = diag ? baseDiag[i, j] : baseSide[i, j], s = iceT[i, j];
            if (s == 0) return b;
            if (heavy) b *= ZWorld.IceHeavyPathMul;
            if (s >= 2) b *= ZWorld.IceCrackPathMul;
            return b;
        }

        /// <summary>Zod's 2x2 sums (SetTileWideWeights, KindWide) again round the tile box: Zod's vehicle grid and the heavy grid.</summary>
        public void IceRewide(int x0, int y0, int x1, int y1)
        {
            if (iceT == null || heavyG == null || hiceG == null) return;
            Version++;
            for (int i = Math.Max(0, x0 - 1); i <= Math.Min(W - 1, x1); i++)
                for (int j = Math.Max(0, y0 - 1); j <= Math.Min(H - 1, y1); j++)
                {
                    int s = IceSingle(i, j, false, false), d = IceSingle(i, j, false, true), hs = IceSingle(i, j, true, false), hd = IceSingle(i, j, true, true);
                    if (i + 1 < W) { s += IceSingle(i + 1, j, false, false); d += IceSingle(i + 1, j, false, true); hs += IceSingle(i + 1, j, true, false); hd += IceSingle(i + 1, j, true, true); }
                    if (j + 1 < H) { s += IceSingle(i, j + 1, false, false); d += IceSingle(i, j + 1, false, true); hs += IceSingle(i, j + 1, true, false); hd += IceSingle(i, j + 1, true, true); }
                    if (i + 1 < W && j + 1 < H) { s += IceSingle(i + 1, j + 1, false, false); d += IceSingle(i + 1, j + 1, false, true); hs += IceSingle(i + 1, j + 1, true, false); hd += IceSingle(i + 1, j + 1, true, true); }
                    vehicle[i, j].side = vehicleNoRocks[i, j].side = s; vehicle[i, j].diag = vehicleNoRocks[i, j].diag = d;
                    heavyG[i, j].side = heavyNR[i, j].side = hs; heavyG[i, j].diag = heavyNR[i, j].diag = hd;
                    hiceG[i, j].side = hiceNR[i, j].side = hs; hiceG[i, j].diag = hiceNR[i, j].diag = hd;
                    if (ziceG != null) { ziceG[i, j].side = ziceNR[i, j].side = s; ziceG[i, j].diag = ziceNR[i, j].diag = d; }
                    IceObeyRewide(i, j);   /* 1.6 kit l10_ice_orders (N36): Sim/ZWorld.IceObey.cs */   // kit l10_polish_ice
                }
        }

        /// <summary>DirectPathPossible hook: on the heavy grid every crossing tile, on any vehicle grid a cracked one, is no straight line (the A*
        /// weighs it). Robots: never.</summary>
        bool IceLine(int tx, int ty) => iceAny && iceT[tx, ty] != 0 && (gridKind == GridHeavy || (iceT[tx, ty] >= 2 && gridKind != GridZodOrder && gridKind != GridHeavyOrder));

        /// <summary>Checks: the single-tile and 2x2 weights of a tile on Zod's vehicle grid / the heavy grid.</summary>
        public int IceWeight(int tx, int ty, bool heavy) => !TileOnMap(tx, ty) ? 0 : heavy ? heavyG[tx, ty].side : vehicle[tx, ty].side;
    }

    public sealed partial class ZPathing
    {
        /// <summary>Counter (checks): vehicles told to plan again by a slab change.</summary>
        public int IceReplans;

        /// <summary>DV213: a slab cracked / broke: every vehicle on an order whose way crosses it plans again (one already on it keeps going); a slab
        /// refrozen: every vehicle on an order plans again (the bridge pattern, DV36). A slab healed from cracked: new routes only.</summary>
        internal void IceReplan(int rx, int ry, int rw, int rh, bool back)
        {
            if (!Enabled) return;
            foreach (var o in W.Objects)
            {
                if (!ReplanCandidate(o)) continue;
                if (!back)
                {
                    if (o.LocX + o.WidthPix > rx && o.LocX < rx + rw && o.LocY + o.HeightPix > ry && o.LocY < ry + rh) continue;
                    if (!PathCrossesRect(o, rx, ry, rw, rh)) continue;
                }
                o.PS.reissue = true; IceReplans++;
            }
        }
    }

    public sealed partial class ZBot
    {
        /// <summary>DV213: a heavy tank or Mammoth of the computer is sent only where its own land reaches (the bot's map regions from the tile
        /// classes, where a crossing is water): never to a target only a crossing reaches. Every other unit and map: true.
        /// kit l10_polish_ice (IceCpuFordGate on): every gated computer vehicle (not only the big tanks) gets this test, and it passes when the
        /// vehicle holds a ford permit or its team may get one now.</summary>
        bool IceLandReach(ZObject u, int x, int y, int tiles)
        {
            if (!ZWorld.IceDeviation || u == null || !W.IceLive || vehicleRegion == null) return true;
            if (ZWorld.IceCpuFordGate)
            {
                if (!W.IceCpuGated(u)) return true;
                if (W.IcePermitHas(u.Id) || W.IceCpuPermitFree(u.Owner)) return true;
            }
            else if (u.Type != ZBigTanks.Heavy && u.Type != ZBigTanks.Mammoth) return true;
            int r = -1, tx0 = u.LocX >> 4, ty0 = u.LocY >> 4;
            for (int j = ty0; j <= ty0 + 1 && r < 0; j++)
                for (int i = tx0; i <= tx0 + 1 && r < 0; i++)
                    if (i >= 0 && j >= 0 && i < rw && j < rh && vehicleRegion[j * rw + i] >= 0) r = vehicleRegion[j * rw + i];
            if (r < 0) return true;
            int cx = x >> 4, cy = y >> 4, d = Math.Max(1, tiles);
            for (int j = cy - d; j <= cy + d; j++)
                for (int i = cx - d; i <= cx + d; i++)
                    if (i >= 0 && j >= 0 && i < rw && j < rh && vehicleRegion[j * rw + i] == r) return true;
            W.IceBotHeld++;
            return false;
        }
    }

    public partial class ZObject
    {
        /// <summary>DV213: this vehicle went down through a broken ice slab (its death is a sinking, no turret debris).</summary>
        internal bool IceSunk;
    }
}
