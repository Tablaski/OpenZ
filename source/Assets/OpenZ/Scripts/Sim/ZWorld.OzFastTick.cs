// OpenZ (GPL-3.0) - version 1.6 task 1 (deep optimisation), kit perf16_simfast (handout N1): the rule tick faster, BIT FOR BIT, for the
// coming 4-player matches (about 280 units; with packed armies the unit-against-unit spacing is the largest part of a tick).
// No rule, number, order of objects, order of random draws or floating-point expression changes: each cure only skips work whose
// answer is already known to be "skip this pair".
// In Blocker, PushApart and Unstack (Sim/ZSeparation.cs) every neighbour b was first put through the long pair rules (Separable,
// PairExempt, PassesOwn, MatesPass, GateSpacing x CloseShare, PushStart ...) and only then through the distance test that throws most
// of them out. Those rules only READ state (no field written, no random draw), so the result is the same when a cheaper distance test
// that can only throw out pairs the old test throws out runs first:
//   Blocker:   dn2 >= KfGateBound(a)^2  =>  dn2 >= (GateSpacing(a, b) * CloseShare(a, b))^2, because GateSpacing(a, b) <= max(round(18 x
//              BodyScale(a)), Radius(a) + Radius(b) + 1) <= max(that, Radius(a) + kfMaxR + 1) and CloseShare <= 1.
//   PushApart: d2 >= KfPushBound(a)^2  =>  d2 >= PushStart(a, b, min)^2, |PushStart| <= MinSpacing(a, b) + PushClear (+ the dead-band).
//   Unstack:   the same two |dx| < 1.5, |dy| < 1.5 tests, moved in front of the rules.
// kfMaxR is the largest radius among this tick's units (BuildHash: the same units the cells hold, and the neighbour lists only ever
// come from those cells). The distance expressions are the old ones, term for term, so the doubles are equal. No allocation, nothing
// kept between ticks but one int and one flag.
// Switch: ZWorld.OzFastTick (master) and ZPathing.OzFastPairs; false = the 1.5 code path exactly. Both positions give the same match
// (the proof: the world's fingerprint every 100 ticks, -oz-simprint, switch off against on), so two players with different settings
// cannot fall out of step. Test player: -ozsimfast 0|1 (View/OzSimFastArgs.cs).
using System;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        /// <summary>1.6 kit perf16_simfast master switch: the bit-for-bit faster rule tick. False = the 1.5 path exactly.</summary>
        public static bool OzFastTick = false;
    }

    public sealed partial class ZPathing
    {
        /// <summary>The distance test before the pair rules in Blocker, PushApart, Unstack (ZWorld.OzFastTick must be on too).</summary>
        public static bool OzFastPairs = true;

        bool kfOn;                 // this tick's switch (set in BuildHash)
        int kfMaxR;                // the largest Radius among this tick's units

        /// <summary>BuildHash, after the units are listed: this tick's bounds.</summary>
        void KfBegin()
        {
            kfOn = ZWorld.OzFastTick && OzFastPairs;
            if (!kfOn) return;
            int mr = 0;
            foreach (var o in units) { int r = Radius(o); if (r > mr) mr = r; }
            kfMaxR = mr;
        }

        /// <summary>Blocker: the squared bound of GateSpacing(a, b) * CloseShare(a, b) for every b of this tick's cells; +inf when off.</summary>
        double KfGateBound2(ZObject a)
        {
            if (!kfOn) return double.PositiveInfinity;
            int g = Math.Max((int)Math.Round(SquadSpacing * ZFormation.BodyScale(a.Type)), Radius(a) + kfMaxR + 1);   // GateSpacing's two terms, Radius(b) <= kfMaxR
            return (double)g * g;
        }

        /// <summary>PushApart: the squared bound of |PushStart(a, b, MinSpacing * CloseShare)|; +inf when off.</summary>
        double KfPushBound2(ZObject a)
        {
            if (!kfOn) return double.PositiveInfinity;
            double g = Radius(a) + kfMaxR + PushClear + DeadBand;                        // PushStart in [min - DeadBand, min + PushClear], min <= Ra + Rb
            return g * g;
        }
    }
}
