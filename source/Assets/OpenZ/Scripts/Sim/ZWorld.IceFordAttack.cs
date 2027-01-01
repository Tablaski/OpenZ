using System;

namespace OpenZ.Sim
{


    /// <summary>
    /// The player holds Ctrl over a crossing slab (a ford) and right-clicks: his selected units ATTACK the ford, as they attack a
    /// bridge with Ctrl held: the same key, the same cursor (ATTACK, or NO when nothing selected carries explosives), the same units (only
    /// those with explosives: tanks, guns, the missile launcher, Toughs and squads with grenades; a bridge is attacked by explosives only,
    /// <see cref="ZObject.AttackedByExplosives"/>), the same order flow (the input builds an ATTACK waypoint with Ctrl's attack-to / force-fire
    /// flags; SendWaypoints, CheckWaypoint, ProcessAttackWP, Engage and the unit's own fire as for a bridge).
    /// <para>The target: one neutral map item per slab, type <see cref="IceFordAttackType"/>, made by the RULES the first time a human team's
    /// unit gets such an order (inside CheckWaypointCore, so every lockstep peer makes it at the same tick with the same id). It stands on
    /// one tile of the slab: the slab tile with the most slab tiles round it (5 x 5), so a shell's scatter (16 px) and a thrown grenade's
    /// (24 px) land on the slab; ties: nearest the slab's centre, then the first tile. It blocks nothing (no impassable tile, no sight
    /// block), has no view, and its hit points (<see cref="IceFordAttackHealth"/>) are put back every tick: it is never destroyed.</para>
    /// <para>The damage goes through the slab: a shell or grenade that bursts on a slab tile wears that slab (ZWorld.IceBlast.cs, the calm
    /// blast wear of 29 Nov, unchanged), so the slab's strength falls, it cracks by its stages (hairline, cracked, critical), may break
    /// (vehicles on it sink, N14 rules), refreezes after IceRefreezeTicks and heals as today. Nothing is added to the wear: the attack only
    /// sends the shells there. While a slab is broken its item is no target: every unit with an ATTACK on it drops that waypoint and stops
    /// firing at it (as at a destroyed bridge); after the refreeze it can be ordered again.</para>
    /// <para>Who: a human team's unit (ZWorld.IsHumanTeam, decided in the rules from the unit's team); the computer never gives this order
    /// (its bots never target the item type) and an order with a ford reference from a computer team is refused. Switch
    /// <see cref="IceFordAttack"/> (default on). Off: the input gives the plain Ctrl move as today and the rules never make an item. With no
    /// such order in a match nothing is made and the match is today's tick for tick. Whole numbers, no random draw, no clock, no dictionary.</para>
    ///
    /// <para>
    /// Switch
    /// <see cref="IceFordBurn"/> (default on; off = kit l10_ford_attack exactly: a Pyro is refused at a ford).</para>
    /// <para>WHO: a unit that flames with a Pyro's weapon (<see cref="ZObject.IceFordPyroShooter"/>: a Pyro squad; an APC with Pyros aboard) of a
    /// human team takes the Ctrl attack on a ford whose slab is whole and can still burn (strength above <see cref="IceFordBurnFloor"/>): it
    /// walks into flame range and flames the slab's item, through DV113's Ctrl burn rule (ZObject.PyroForceBurn.cs, a ford item counts as a
    /// burnable target there). A Pyro squad that carries grenades has explosives and throws them, as at a bridge. Mixed selections: each
    /// unit does what it can, as before.</para>
    /// <para>WEAR: every flame shot (hit or miss: the flame lands on the ice either way) adds <see cref="IceFordBurnWearPerShot"/> to the
    /// slab's wear of the next IceTick (Pyro: a shot every 0.1 s, so a squad of four = 400 a second: whole 12000 -> cracked (8500) in about
    /// 8.8 s, critical (6500) in about 13.8 s). The flame never takes the slab below <see cref="IceFordBurnFloor"/> (2500, inside the
    /// critical stage): flame alone never breaks a slab. When the slab is at the floor, the Pyros' attack on it ends (the waypoint is dropped
    /// and the flame stops, as at a fallen bridge) and a new Pyro order on it is refused until the slab has healed above the floor.</para>
    /// <para>THE BURNT SLAB (scorch): a slab the flame wore is SCORCHED until it heals above the cracked border (IceV2Cracked, 8500) or
    /// breaks. On a scorched slab two vehicle rules change (both only there, so a match without a Pyro ford order is today's tick for tick):
    /// the jeep, free on every other ford, takes a light tank's entry hit (IceHitLight 4500: owner's "impassable for enemy vehicles"; it was
    /// It floats over the soft ice and no longer breaks the burnt ford for the enemy).
    /// Robots never touch the ice rules (they wade); every other vehicle takes its hits as today, so at the floor (2500) a light tank, a jeep,
    /// a medium tank, an APC, a heavy tank and a Mammoth break through and sink. The slab heals 1 per 10 ticks as today: a light tank / jeep
    /// sinks there for about 200 s, a medium tank for about 400 s, a heavy tank for about 600 s.</para>
    /// <para>BURN HEAT: per slab, +<see cref="IceFordBurnHeatPerShot"/> per flame shot, at most <see cref="IceFordBurnHeatMax"/>, -1 per tick:
    /// the view's fire and steam, dying down over about 5 s after the flame. The rules read it only to time the Pyros' stop at the floor
    /// (while it is above 0), so it is in the fingerprint with the rest of the burn state.</para>
    /// <para>Deterministic: whole numbers, shot order, slab order, no random draw, no clock. The rules' new state (pending flame wear, scorch,
    /// heat, the stop's next scan) is mixed into the fingerprint only once a flame shot has reached a ford in this match (arrays made at the
    /// first shot): a match without one mixes nothing.</para>
    /// </summary>
    public sealed partial class ZWorld
    {
        /// <summary>N39 switch: Ctrl + right-click on a ford = force attack the ford (its slab wears from the blasts).</summary>
        public static bool IceFordAttack = true;

        /// <summary>The map item type of a ford target (never drawn; no view is made for an object without map source).</summary>
        public const string IceFordAttackType = "ice_ford";

        /// <summary>The item's hit points (put back every tick; x 100 stays inside an int for any percent sum).</summary>
        public const int IceFordAttackHealth = 10000000;

        /// <summary>The input's reference for slab k (the rules turn it into the item's id): -7000 - k.</summary>
        public const int IceFordAttackRefBase = -7000;
        public static int IceFordAttackRef(int k) => IceFordAttackRefBase - k;
        static int IceFordAttackSlabOfRef(int refId) => refId <= IceFordAttackRefBase && refId > IceFordAttackRefBase - 4096 ? IceFordAttackRefBase - refId : -1;

        /// <summary>Counters (checks, the view's note; never read by the rules): orders resolved, items made, attack waypoints dropped at a break.</summary>
        public int IceFordAttackOrders, IceFordAttackItemsMade, IceFordAttackStops;

        ZObject[] iceFordAttackItems;

        /// <summary>The input: the slab index under pixel (px, py) that can be attacked now (whole, not broken), -1 none or the switch off.</summary>
        public int IceFordAttackSlabAt(int px, int py)
        {
            if (!IceFordAttack || iceSlabs.Count == 0) return -1;
            int s = IceSlabIndex(px >> 4, py >> 4);
            return s < 0 || iceSlabs[s].Broken ? -1 : s;
        }

        /// <summary>Checks: slab k's target item (null: none made yet).</summary>
        public ZObject IceFordAttackItem(int k) => iceFordAttackItems == null || k < 0 || k >= iceFordAttackItems.Length ? null : iceFordAttackItems[k];

        /// <summary>CheckWaypointCore (ATTACK): a ford reference becomes slab k's item (made the first time); refused (no target, nothing made)
        /// with the switch off, for a computer team, while the slab is broken, or for a unit without a weapon or explosives (a grunt, a jeep:
        /// the bridge rule, CanAttackObject). Kit l10_ford_burn: a unit that flames with a Pyro's weapon is taken too while the slab can still
        /// burn (<see cref="IceFordBurnOk"/>). Any other waypoint: returns at once, nothing changes.</summary>
        void IceFordAttackOrder(ZObject o, ref ZWaypoint wp)
        {
            int k = IceFordAttackSlabOfRef(wp.refId);
            if (k < 0) return;
            wp.refId = -1;                                                               // no object: CanAttackObject refuses, Ctrl's force-fire refuses the fallback
            if (!IceFordAttack || o == null || k >= iceSlabs.Count || iceSlabs[k].Broken || !IsHumanTeam(o.Owner)) return;
            bool burn = !o.HasExplosives() && IceFordBurnOk(o, k);                       // kit l10_ford_burn: a Pyro burns it
            if (!o.CanAttack() || !(o.HasExplosives() || burn)) return;                  // fix round 3 Dec: a unit that could not attack it makes no target
            var it = IceFordAttackItemFor(k);
            wp.refId = it.Id; wp.x = it.CenterX; wp.y = it.CenterY;
            IceFordAttackOrders++;
            if (burn) IceFordBurnOrders++;
        }

        ZObject IceFordAttackItemFor(int k)
        {
            if (iceFordAttackItems == null || iceFordAttackItems.Length != iceSlabs.Count) iceFordAttackItems = new ZObject[iceSlabs.Count];
            var it = iceFordAttackItems[k];
            if (it != null && Get(it.Id) == it) return it;
            IceFordAttackAim(iceSlabs[k], out int tx, out int ty);
            it = CreateObject("map_item", IceFordAttackType, tx * 16, ty * 16, Team.Neutral);
            it.MaxHealth = it.Health = IceFordAttackHealth;
            iceFordAttackItems[k] = it; IceFordAttackItemsMade++;
            return it;
        }

        /// <summary>The item's tile: the slab tile with the most tiles of the same slab within 2 tiles; ties nearest the slab's centre, then the
        /// first in the slab's tile list (row by row).</summary>
        void IceFordAttackAim(IceSlab sl, out int bx, out int by)
        {
            int w = Map.width, best = -1; long bestD = long.MaxValue; bx = sl.TX0; by = sl.TY0;
            foreach (int t in sl.Tiles)
            {
                int tx = t % w, ty = t / w, n = 0;
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (IceSlabIndex(tx + dx, ty + dy) == sl.Index) n++;
                long ex = tx * 16 + 8 - sl.CenterPxX, ey = ty * 16 + 8 - sl.CenterPxY, d = ex * ex + ey * ey;
                if (n > best || (n == best && d < bestD)) { best = n; bestD = d; bx = tx; by = ty; }
            }
        }

        /// <summary>IceTick (after the slabs' step): the items' hit points back; a broken slab's item is no target: its attackers stop.
        /// Kit l10_ford_burn: the burn's own step first (scorch, heat, the Pyros' stop at the floor).</summary>
        void IceFordAttackTick()
        {
            if (iceFordAttackItems == null) return;
            IceFordBurnTick();
            for (int k = 0; k < iceFordAttackItems.Length; k++)
            {
                var it = iceFordAttackItems[k];
                if (it == null) continue;
                if (it.Health < it.MaxHealth) it.Health = it.MaxHealth;
                if (k >= iceSlabs.Count || !iceSlabs[k].Broken) continue;
                int n = Objects.Count;
                for (int i = 0; i < n && i < Objects.Count; i++) if (Objects[i].IceFordAttackStop(it)) IceFordAttackStops++;
            }
        }

        /// <summary>Kit l10_ford_burn switch: a Pyro's Ctrl attack on a ford flames it (wear down to the floor, never a break). Off = kit
        /// <summary>Kit l10_ford_burn switch: a Pyro's Ctrl attack on a ford flames it (wear down to the floor, never a break). Off = kit
        /// l10_ford_attack exactly (a Pyro is refused at a ford, no scorch, the jeep and Bizon rules never run).</summary>
        public static bool IceFordBurn = true;

        /// <summary>The wear of one flame shot (a Pyro fires every 0.1 s: a squad of four = 400 a second); the lowest strength the flame may
        /// leave (inside the critical stage 1..6500; under a light tank's entry hit 4500, so a light tank and a jeep sink there too); the burn
        /// heat of one shot and its cap (decays 1 a tick: about 5 s to die down from full).</summary>
        public const int IceFordBurnWearPerShot = 22                                                                                        , IceFordBurnFloorKept = 2500 /* 1.6 kit rules16_ford_hole_and_burn (N99): the floor is now the property IceFordBurnFloor, 0 with IceFordBurnBreaks (Sim/ZWorld.FordHoleBurn.cs) */, IceFordBurnHeatPerShot = 10, IceFordBurnHeatMax = 500;

        /// <summary>Counters (checks, the look hook and the view; never read by the rules): Pyro orders taken on a ford, flame shots that
        /// reached a slab, Pyro attacks ended at the floor, slabs burning now (heat above 0), the worst stage a flamed slab reached, the slabs
        /// scorched now, jeep entry hits and Bizon entries without a hit on a scorched slab.</summary>
        public int IceFordBurnOrders, IceFordBurnShots, IceFordBurnStops, IceFordBurnSlabsBurning, IceFordBurnStageReached, IceFordBurnScorched, IceFordBurnJeepHits, IceFordBurnBizonFree;

        int[] iceBurnPend, iceBurnScar, iceBurnHeat, iceBurnStopAt;
        int iceBurnScarCount;

        /// <summary>The view: slab k's burn heat now (0..IceFordBurnHeatMax; 0 = no fire).</summary>
        public int IceFordBurnHeat(int k) => iceBurnHeat == null || k < 0 || k >= iceBurnHeat.Length ? 0 : iceBurnHeat[k];
        /// <summary>The view and the checks: slab k was worn by flame and has not healed above the cracked border since (nor broken).</summary>
        public bool IceFordBurnIsScorched(int k) => iceBurnScar != null && k >= 0 && k < iceBurnScar.Length && iceBurnScar[k] != 0;
        /// <summary>The view: any flame shot reached a ford in this match (the arrays exist).</summary>
        public bool IceFordBurnEver => iceBurnHeat != null;

        /// <summary>The rules and the cursor: slab k can be burnt now (switch on, whole, strength above the floor) by unit o (a Pyro's weapon).</summary>
        internal bool IceFordBurnOk(ZObject o, int k) =>
            IceFordBurn && PyroForceBurnDeviation && o != null && o.IceFordPyroShooter && k >= 0 && k < iceSlabs.Count && !iceSlabs[k].Broken && iceSlabs[k].Strength > IceFordBurnFloor;

        /// <summary>The cursor (View/PlayerInput.IceFordAttack.cs): slab k can still burn (switch on, whole, above the floor).</summary>
        public bool IceFordBurnable(int k) => IceFordBurn && PyroForceBurnDeviation && k >= 0 && k < iceSlabs.Count && !iceSlabs[k].Broken && iceSlabs[k].Strength > IceFordBurnFloor;

        /// <summary>DV113's Ctrl burn rule (ZObject.PyroForceBurn.cs PyroBurnUnit): o is a ford item a Pyro may flame now.</summary>
        internal bool IceFordBurnTarget(ZObject o)
        {
            if (!IceFordBurn || o == null || o.Kind != ZKind.MapItem || iceFordAttackItems == null || o.Type != IceFordAttackType) return false;
            int k = IceFordItemSlab(o);
            return k >= 0 && !iceSlabs[k].Broken && iceSlabs[k].Strength > IceFordBurnFloor;
        }

        int IceFordItemSlab(ZObject it)
        {
            if (iceFordAttackItems == null) return -1;
            for (int k = 0; k < iceFordAttackItems.Length; k++) if (iceFordAttackItems[k] == it) return k;
            return -1;
        }

        /// <summary>ZObject.ProcessAttackDamage, the hitscan branch (every shot, hit or miss): a flame shot at a ford item wears its slab.</summary>
        internal void IceFordBurnShot(ZObject shooter, ZObject t)
        {
            if (!IceFordBurn || t == null || iceFordAttackItems == null || t.Type != IceFordAttackType || shooter == null || !shooter.IceFordPyroShooter) return;
            int k = IceFordItemSlab(t);
            if (k < 0 || iceSlabs[k].Broken) return;
            int ns = iceSlabs.Count;
            if (iceBurnPend == null || iceBurnPend.Length != ns) { iceBurnPend = new int[ns]; iceBurnScar = new int[ns]; iceBurnHeat = new int[ns]; iceBurnStopAt = new int[ns]; }
            iceBurnPend[k] = Math.Min(IceFull, iceBurnPend[k] + IceFordBurnWearPerShot);
            iceBurnHeat[k] = Math.Min(IceFordBurnHeatMax, iceBurnHeat[k] + IceFordBurnHeatPerShot);
            IceFordBurnShots++;
        }

        /// <summary>IceTick, first in the wear step (ZWorld.IceBlast.cs IceBlastApply): the flame since the last tick joins the load, never
        /// below the floor; the slab is scorched from now on.</summary>
        void IceFordBurnApply()
        {
            if (iceBurnPend == null || iceBurnPend.Length != iceSlabs.Count) return;
            for (int k = 0; k < iceBurnPend.Length; k++)
            {
                int p = iceBurnPend[k];
                if (p <= 0) continue;
                iceBurnPend[k] = 0;
                var sl = iceSlabs[k];
                if (sl.Broken) continue;
                int add = Math.Min(p, Math.Max(0, sl.Strength - sl.Wear - IceFordBurnFloor));
                if (add <= 0) continue;
                sl.Wear += add;
                if (iceBurnScar[k] == 0) { iceBurnScar[k] = 1; iceBurnScarCount++; if (!AllowThinIce) IceSlabPath(sl, sl.PathState, true); }
                IceFordBurnStageReached = Math.Max(IceFordBurnStageReached, IceStageOf(sl.Strength - sl.Wear));
            }
        }

        /// <summary>IceFordAttackTick: the scorch ends (healed above cracked, or broken), the heat cools, and at the floor the Pyros' attack ends.</summary>
        void IceFordBurnTick()
        {
            if (iceBurnScar == null || iceBurnScar.Length != iceSlabs.Count) return;
            int burning = 0;
            for (int k = 0; k < iceBurnScar.Length; k++)
            {
                var sl = iceSlabs[k];
                if (iceBurnScar[k] != 0 && (sl.Broken || sl.Strength > IceV2Cracked)) { iceBurnScar[k] = 0; iceBurnScarCount--; if (!AllowThinIce) IceSlabPath(sl, sl.PathState, true); }
                if (iceBurnHeat[k] > 0) { iceBurnHeat[k]--; burning++; }
                // the Pyros' stop: once at the floor, then every 50 ticks while the fire still burns (a squad member that was still walking)
                if (iceBurnHeat[k] <= 0 || sl.Broken || sl.Strength > IceFordBurnFloor || k >= iceFordAttackItems.Length || iceFordAttackItems[k] == null) { iceBurnStopAt[k] = 0; continue; }
                if (iceBurnStopAt[k] != 0 && IceClock < iceBurnStopAt[k]) continue;
                iceBurnStopAt[k] = IceClock + 50;
                var it = iceFordAttackItems[k];
                int n = Objects.Count;
                for (int i = 0; i < n && i < Objects.Count; i++) { var u = Objects[i]; if (u.IceFordPyroShooter && !u.HasExplosives() && u.IceFordAttackStop(it)) IceFordBurnStops++; }
            }
            IceFordBurnSlabsBurning = burning; IceFordBurnScorched = iceBurnScarCount;
        }

        /// <summary>IceTickV2 (ZWorld.Ice.cs): a vehicle with no entry hit of its own (the jeep) is looked at only while a slab is scorched.</summary>
        bool IceFordBurnJeep(ZObject o) => IceFordBurn && iceBurnScarCount > 0 && o.Type == "jeep";

        /// <summary>IceTickV2, per slab s the vehicle touches: its entry hit there (-1: none at all, the slab is skipped as before). Scorched slab:
        /// the jeep takes a light tank's hit, the Bizon none. Every other case: <paramref name="hit"/> unchanged.</summary>
        int IceFordBurnHit(ZObject o, int s, int hit)
        {
            if (!IceFordBurn || iceBurnScarCount <= 0 || iceBurnScar == null || iceBurnScar[s] == 0) return hit == 0 ? -1 : hit;
            if (o.Type == "jeep") return IceHitLight;
            if (o.Type == ZBigTanks.Bizon) return 0;
            return hit == 0 ? -1 : hit;
        }

        /// <summary>IceTickV2: the standing wear on slab s (the Bizon none on a scorched slab).</summary>
        int IceFordBurnLoad(ZObject o, int s, int load) =>
            IceFordBurn && iceBurnScarCount > 0 && iceBurnScar != null && iceBurnScar[s] != 0 && o.Type == ZBigTanks.Bizon ? 0 : load;

        /// <summary>Counters at the entry (checks): called by IceTickV2 when a jeep / Bizon drives onto a scorched slab.</summary>
        void IceFordBurnEntry(ZObject o, int s)
        {
            if (iceBurnScar == null || iceBurnScar[s] == 0) return;
            if (o.Type == "jeep") IceFordBurnJeepHits++; else if (o.Type == ZBigTanks.Bizon) IceFordBurnBizonFree++;
        }

        /// <summary>The rules fingerprint (ZWorld.Ice.cs IceFingerprint): the pending flame wear and the scorch, only once a flame shot reached a
        /// ford (a match without one mixes nothing: today's fingerprint).</summary>
        ulong IceFordBurnFingerprint(ulong h)
        {
            if (iceBurnPend == null) return h;
            h = PerfMix(h, iceBurnPend.Length); h = PerfMix(h, iceBurnScarCount);
            for (int k = 0; k < iceBurnPend.Length; k++) { h = PerfMix(h, iceBurnPend[k]); h = PerfMix(h, iceBurnScar[k]); h = PerfMix(h, iceBurnStopAt[k]); h = PerfMix(h, iceBurnHeat[k]); }
            return h;
        }
    }

    public partial class ZObject
    {
        /// <summary>Kit l10_ford_attack: the ford item `it` is no target now (its slab is broken): an ATTACK on it ends (as at a destroyed bridge)
        /// and the gun leaves it. True when something changed.</summary>
        internal bool IceFordAttackStop(ZObject it)
        {
            bool did = false;
            if (Waypoints.Count > 0 && Waypoints[0].mode == WpMode.Attack && Waypoints[0].refId == it.Id) { KillWP(); did = true; }
            if (AttackObject == it) { Disengage(); did = true; }
            return did;
        }
    }
}
