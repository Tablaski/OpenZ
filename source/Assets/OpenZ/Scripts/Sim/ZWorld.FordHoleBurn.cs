using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{

    /// <summary>
    /// the rules before this kit, bit for bit.
    ///
    /// <para><b>N98</b> "when ford has a hole from previous sinking sometimes when passing near it i see some units like mech just walk into it
    /// and sink ... vehicles should not drive into the whole of previous sinking on purpose. (except bizon, he does not care) and robots can
    /// passs its ok".</para>
    /// <para>Cause (headless harness, P of 7 Dec, B7\fords): no vehicle ever drives INTO the open hole: a broken slab is closed on every vehicle
    /// grid and no move, push or approach entered one in any case tried. The vehicle that "walks into it and sinks" breaks ANOTHER slab of the
    /// same ford (or a small ice patch) right beside the hole: the vehicle that sank there earlier had driven over the ford's other slabs first, and every such
    /// entry hit (6500 for a mech) left them CRITICAL (about 5500; heal 10 a second, so critical for about 100 s, while the hole stays open
    /// 120 s). The path finder still routes over a critical slab (a player's order weighs it as whole ice, kit l10_ice_orders; other moves
    /// x40), so the next mech / tank / APC on that slab breaks it and sinks in the old hole's place.</para>
    /// <para>The rule (<see cref="IceHoleShun"/>): while a slab is BROKEN, every other slab with a tile within <see cref="IceHoleShunTiles"/>
    /// tiles of it (its own ford's other slabs; the small ice patches beside it) that is CRITICAL (stage 3) is closed ground on the vehicle grids, as the hole itself (IceSlabPath state
    /// 3: Zod's vehicle grid, the heavy grid, the player-order grids, the computer's ice grids). So no path, approach, follow, idle or
    /// computer move and no push takes a vehicle onto it; a vehicle with no other way stops at the edge (the layer's usual nearest reachable
    /// point; a player's own move onto it stops at the near edge as onto the hole, Sim/ZPathing.IceObeyGoal.cs); vehicles whose path crossed
    /// it re-plan at once (IceReplan, as for a break). It opens again when the hole refreezes or the slab heals to cracked. A slab is
    /// never closed while a vehicle's box is on it (closed tiles under it would stop it ON the ice, where the standing wear sinks it): it closes
    /// the tick the last vehicle is off (IceHoleShunTick, once a tick at the end of IceTick). Robots and the
    /// Bizon (its own amphibious grid) are untouched; a cracked (stage 2) or whole slab is untouched, so a player's order over CRACKED ice is
    /// obeyed as before (N36); the ice rules themselves (hits, breaks, sinking, heal, refreeze) are untouched: a vehicle already standing on
    /// such a slab is not moved and may drive off it.</para>
    ///
    /// <para><b>N99</b> "fire from pyros into ford (with CTR ) seems slighly cracks it but never destroyed it completely to make it impassable for
    /// enemy vehicles (bug, it should destoy it if player wants )".</para>
    /// <para>Cause: kit l10_ford_burn gave the flame a FLOOR (2500, inside critical): IceFordBurnApply never wore a slab below it,
    /// IceFordBurnTick dropped the Pyros' attack there, IceFordBurnOk refused a new Pyro order on it; the slab then healed back.</para>
    /// <para>The rule (<see cref="IceFordBurnBreaks"/>): the floor is 0. The flame wears the slab at the same rate (IceFordBurnWearPerShot 22 a
    /// shot) on through critical to 0, and the slab BREAKS by the ice rules' own break (IceSlabsStep -> IceBreak: the IceStage 4 and IceBreak
    /// events the ice view plays, every vehicle on it sinks, the Bizon swims on, closed for vehicles, refreezes after IceRefreezeTicks). At
    /// the break the Pyros' attack ends by kit l10_ford_attack's broken-slab rule. The heal (1 per 10 ticks) is unchanged. No other weapon
    /// is touched.</para>
    /// <para>Deterministic: whole numbers, slab order, no random draw, no clock, no dictionary. The new state (the shunned flags) follows from
    /// the slabs' own state each time it changes; it is mixed into the fingerprint through the slabs' PathState only while a slab is shunned.</para>
    /// </summary>
    public sealed partial class ZWorld
    {
        // ------------------------------------------------------------------ N99
        /// <summary>N99 switch: sustained Pyro Ctrl fire breaks a ford slab (floor 0). Off = the flame stops at IceFordBurnFloorKept.</summary>
        public static bool IceFordBurnBreaks = true;

        /// <summary>The lowest strength the flame may leave: 0 (a break) with <see cref="IceFordBurnBreaks"/>, else kit l10_ford_burn's 2500.</summary>
        public static int IceFordBurnFloor => IceFordBurnBreaks ? 0 : IceFordBurnFloorKept;

        // ------------------------------------------------------------------ N98
        /// <summary>N98 switch: a critical slab of a ford with an open hole is closed for vehicles while the hole is open.</summary>
        public static bool IceHoleShun = true;

        /// <summary>Counters (checks only, never read by the rules): slabs closed / opened again by the rule.</summary>
        public int IceHoleShunCloses, IceHoleShunOpens;

        /// <summary>How near (tiles, any tile of one slab to any tile of the other, also diagonally) a slab must lie to an open hole to be shunned.</summary>
        public const int IceHoleShunTiles = 3;

        bool[] iceNearHole;        // [i * n + j]: slabs i and j lie within IceHoleShunTiles of each other (i != j), made once per slab layout

        bool IceSlabsNear(int i, int j)
        {
            int n = iceSlabs.Count;
            if (iceNearHole == null || iceNearHole.Length != n * n)
            {
                var near = new bool[n * n]; int w = Map.width;
                for (int a = 0; a < n; a++)
                    for (int b = a + 1; b < n; b++)
                    {
                        bool hit = false;
                        foreach (int ta in iceSlabs[a].Tiles)
                        {
                            int ax = ta % w, ay = ta / w;
                            foreach (int tb in iceSlabs[b].Tiles)
                                if (Math.Abs(tb % w - ax) <= IceHoleShunTiles && Math.Abs(tb / w - ay) <= IceHoleShunTiles) { hit = true; break; }
                            if (hit) break;
                        }
                        near[a * n + b] = near[b * n + a] = hit;
                    }
                iceNearHole = near;
            }
            return iceNearHole[i * n + j];
        }

        /// <summary>A broken slab lies within IceHoleShunTiles of slab sl.</summary>
        bool IceHoleNear(IceSlab sl)
        {
            for (int i = 0; i < iceSlabs.Count; i++) if (i != sl.Index && iceSlabs[i].Broken && IceSlabsNear(sl.Index, i)) return true;
            return false;
        }

        /// <summary>A vehicle's box (1 px in, as the ice rules see it) touches slab sl now. A slab is never closed under a vehicle: closed tiles
        /// under it would stop its moves and leave it standing on the ice (the standing wear then sinks it).</summary>
        bool IceHoleShunOccupied(IceSlab sl)
        {
            int n = Objects.Count;
            for (int i = 0; i < n && i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (o.Kind != ZKind.Vehicle || o.Destroyed || o.KillAt >= 0 || o.ShuttleAirborne) continue;
                if (o.LocX + o.WidthPix <= sl.TX0 * 16 || o.LocX >= (sl.TX1 + 1) * 16 || o.LocY + o.HeightPix <= sl.TY0 * 16 || o.LocY >= (sl.TY1 + 1) * 16) continue;
                if (IceTouches(o, sl)) return true;
            }
            return false;
        }

        /// <summary>IceSlabPath hook (first line): the state slab sl gets on the vehicle grids. A critical slab with an open hole within
        /// IceHoleShunTiles and no vehicle on it is closed (3). Every other case: <paramref name="state"/> unchanged.</summary>
        int IceHoleShunState(IceSlab sl, int state)
        {
            if (IceHoleFordState(sl, state, out int fs)) return fs;   /* fix1 kit rules16_ford_hole_and_burn_fix1 (N98): Sim/ZWorld.FordHoleClosed.cs */
            if (!IceHoleShun || state != 2 || sl.Broken || sl.Stage < 3 || !IceHoleNear(sl) || IceHoleShunOccupied(sl)) return state;
            return 3;
        }

        /// <summary>IceTick (last): every slab gets the state the rule wants now (a hole opened or refroze, a slab became critical or healed,
        /// a vehicle drove off a critical slab beside a hole). Nothing to do while no slab is broken and none is closed by the rule.</summary>
        void IceHoleShunTick()
        {
            if (!IceHoleShun && !IceHoleFordClosed) return;   /* fix1 kit rules16_ford_hole_and_burn_fix1 (N98): Sim/ZWorld.FordHoleClosed.cs */
            bool any = false;
            for (int k = 0; k < iceSlabs.Count && !any; k++) if (iceSlabs[k].Broken || iceSlabs[k].PathState == 3) any = true;
            if (!any) return;
            for (int k = 0; k < iceSlabs.Count; k++)
            {
                var sl = iceSlabs[k];
                if (sl.Broken) continue;
                int want = IceHoleShunState(sl, sl.Stage >= 2 ? 2 : 1);
                if (want == sl.PathState) continue;
                bool close = want == 3;
                IceSlabPath(sl, sl.Stage >= 2 ? 2 : 1);
                if (close && sl.PathState == 3) IceHoleShunCloses++; else if (!close && sl.PathState != 3) IceHoleShunOpens++;
            }
        }

        /// <summary>Slab k is closed for vehicles by this rule now (critical, not broken, an open hole near it): read by the player's move goal.</summary>
        public bool IceHoleShunned(int k) => (IceHoleShun || IceHoleFordClosed) /* fix1 */ && k >= 0 && k < iceSlabs.Count && !iceSlabs[k].Broken && iceSlabs[k].PathState == 3;

        /// <summary>The rules fingerprint (ZWorld.Ice.cs IceFingerprint): the slabs closed by this rule (nothing while none is: today's value).</summary>
        ulong IceHoleShunFingerprint(ulong h)
        {
            if (!IceHoleShun && !IceHoleFordClosed) return h;   /* fix1 kit rules16_ford_hole_and_burn_fix1 (N98): Sim/ZWorld.FordHoleClosed.cs */
            for (int i = 0; i < iceSlabs.Count; i++) if (!iceSlabs[i].Broken && iceSlabs[i].PathState == 3) h = PerfMix(h, 1000 + i);
            return h;
        }
    }
}
