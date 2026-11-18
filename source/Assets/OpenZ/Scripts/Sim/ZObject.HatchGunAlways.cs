namespace OpenZ.Sim
{
    /// <summary>
    /// A hatch driver who is SHOWN up fires his own weapon by the hatch-gun rule (DV87 part A, Sim/ZObject.DriverFire.cs).
    /// Two states drew a driver up in a lid tank's hatch, gun in his hands, who never fired:
    /// <list type="bullet">
    /// <item>a VETERAN crew of a Mammoth or a Bizon while DV211 holds its lid open for the fight (Sim/ZObject.BigTankUp.cs; the view shows
    /// him then, View/BoardingView.cs ShowHatchDriver): DV87 left every veteran out because on the other tanks the view never shows one.
    /// ZWorld.VeteranLidRule) every veteran in a lid tank is drawn and fires whenever his lid is open, is sniped at the normal chance
    /// then, and comes up four times less (lid roll 1 in 5; Mammoth / Bizon up in one fight of four).</item>
    /// <item>a resting crew (DV75, Sim/ZObject.IdleRest.cs) that an enemy has WOKEN: the driver stays up in the hatch for up to
    /// ZWorld.IdleRestWakeSeconds (4 s; 0.2 s once the tank is hit) with a target in reach, and DV87 kept him silent (!Resting). He now
    /// fires during that wake, from his first shot ZWorld.CraneGunPopSeconds after he could (his reaction), exactly as when the lid opens.
    /// A calm rest (nobody woke the crew) still fires nothing: there is nothing to fire at.</item>
    /// </list>
    /// Deterministic: sim state only (the lid, the rest's wake time, the DV211 hold, the rank), no draw of its own; the shots themselves use
    /// DV87's own rolls. Switch <see cref="ZWorld.HatchGunAlways"/> (default on: inert where DV87 is off, i.e. 'Zod exact' and headless
    /// checks that do not turn DV87 on; false = DV87 exactly as in 1.5).
    /// </summary>
    public partial class ZObject
    {
        /// <summary>1.6: the driver of this lid tank is up in the hatch for the hatch-gun rule: Zod's open lid (not a calm rest), or a
        /// rest an enemy has woken. Without the switch: DV87's own test (open lid, no rest).</summary>
        bool HatchGunUpNow => ZWorld.HatchGunAlways ? (LidOpen || Resting) && (!Resting || restWakeAt >= 0) : LidOpen && !Resting;

        /// <summary>
        /// (ZObject.VeteranLid.cs: he is drawn whenever his lid is open, so he fires like any driver); or (rule off) a veteran Mammoth /
        /// Bizon crew while DV211 holds the lid open for the fight (the view shows him then).</summary>
        bool HatchGunRankOk => !VeteranActive || VeteranLidRuled || (ZWorld.HatchGunAlways && btHeld);

        /// <summary>DriverFireStep, with each shot of the hatch driver: the 1.6 counters (checks and the look file).</summary>
        void HatchGunAlwaysCount()
        {
            if (!ZWorld.HatchGunAlways) return;
            if (VeteranActive && ZWorld.HatchGunVeteranShots < int.MaxValue) ZWorld.HatchGunVeteranShots++;
            if (Resting && ZWorld.HatchGunRestShots < int.MaxValue) ZWorld.HatchGunRestShots++;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>1.6 kit rules16_driver_guns: a hatch driver who is shown up fires (veteran Mammoth / Bizon crews while held up, a
        /// woken resting crew). Default on; false = DV87 as in 1.5.</summary>
        public static bool HatchGunAlways = true;
        /// <summary>1.6 counters (all worlds): hatch-driver shots by a veteran crew; by a woken resting crew.</summary>
        public static int HatchGunVeteranShots, HatchGunRestShots;
    }
}
