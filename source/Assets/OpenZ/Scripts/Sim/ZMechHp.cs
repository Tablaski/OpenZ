using System;

namespace OpenZ.Sim
{
    /// <summary>
    /// OpenZ deviation DV147 "the mech's health x 0.95" (1.2 owner item 179: the mech carries a second weapon now, its hand gun, DV146).
    public static class ZMechHp
    {
        public const string Type = "medium";
        public const double Factor = 0.95 * 0.90;
        public const double RangeFactor = 0.95;
        /// <summary>The mech's health field under DV147 from the row's own field (Zod's 0.675676 -> 0.641892).</summary>
        public static double Health(double rowHealth) => Math.Round(rowHealth * Factor, 6);
        public static int Range(int pixels) => (int)Math.Round(pixels * RangeFactor, MidpointRounding.AwayFromZero);
        /// <summary>ZSettings.Parse, after the rows are read: the mech's row x <see cref="Factor"/> while the switch is on. True when applied.</summary>
        public static bool Apply(ZSettings s)
        {
            if (!ZWorld.MechHpDeviation || s == null) return false;
            var u = s.Unit(Type);
            if (u == null) return false;
            u.health = Health(u.health);
            u.attack_radius = Range(u.attack_radius);
            Applied++;
            return true;
        }
        /// <summary>Statistics (the counted check): parses that gave the mech the DV147 health.</summary>
        public static int Applied;

        /// <summary>A settings text parsed with the switch off whatever a Play session left (Zod's mech: the Unit editor's ZodEngine set).</summary>
        public static ZSettings ParseZod(string text)
        {
            using (ZWorld.MechHpOff()) return ZSettings.Parse(text ?? "");
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV147 the Mech's 1.7 preset (Sim/ZMechHp.cs). View/ZGame.cs sets it at every start (off in 'Zod exact'); off by
        /// default so headless worlds, the parity's Zod rows and the tests keep Zod's mech.</summary>
        public static bool MechHpDeviation = false;

        /// <summary>The parity's Zod rows and the counted checks: Zod's mech while this lives (a Play session leaves the switch on).</summary>
        public static IDisposable MechHpOff() => new MechHpHold();
        sealed class MechHpHold : IDisposable
        {
            readonly bool was = MechHpDeviation;
            public MechHpHold() { MechHpDeviation = false; }
            public void Dispose() { MechHpDeviation = was; }
        }
    }
}
