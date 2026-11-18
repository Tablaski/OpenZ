#if !OPENZ_HARNESS
using System;
using System.Collections.Generic;
using OpenZ.Sim;

namespace OpenZ.EditorTools
{
    /// <summary>The Deviations row DV213 "level 10 ice crossings" (the rule: Sim/ZWorld.Ice.cs), measured headless by the short form of the
    /// level 10 counted check (Editor/OzL10IceCount.cs: every line but the other levels and the computer matches, which the full check runs).</summary>
    public static partial class OpenZParity
    {
        static void AddL10IceDeviation(List<Deviation> list)
        {
            try { list.Add(DevL10Ice()); }
            catch (Exception ex) { list.Add(new Deviation { id = "DV213", change = "DevL10Ice", zod = "-", openz = "-", measured = "probe threw " + ex.GetType().Name + ": " + ex.Message, toggle = "-", status = DevCheck }); }
        }

        static Deviation DevL10Ice()
        {
            string measured; bool pass;
            if (UnityEngine.Resources.Load<UnityEngine.TextAsset>("OpenZ/Maps/" + OzL10IceCount.Level + "_grid") == null) { measured = "level 10 map not installed"; pass = false; }
            else
            {
                string report;
                using (OzV11Kit.GameSwitches()) report = OzL10IceCount.Run(SettingsText, MapText, false);
                measured = OzV11Kit.VerdictCell(report, out pass);
            }
            return new Deviation
            {
                id = "DV213", change = "Level 10 ice crossings: vehicles may drive over the marked crossings; heavy loads crack them, a broken slab sinks the vehicles on it and freezes again after 120 s",
                zod = "level 10's water is plain shallow water: robots wade at 0.7, no vehicle ever enters water",
                openz = "Sim/ZWorld.Ice.cs: the map's ice layer marks 134 crossing tiles in 24 slabs; vehicles drive over them at 0.7 (never open water or the ice sheet); robots everywhere as in Zod and the ice never cracks under them. " +
                        "Load per tick while a vehicle touches a slab: jeep, light tank, shuttle 0; heavy tank 10; Mammoth 60; a swimming Bizon breaks it at once; every other vehicle 5; a slab holds 12000 and heals 1 a tick without load. " +
                        "One heavy tank leaves a slab at about 15 %, a second one soon after sinks; the Mammoth always breaks through. A cracked slab (under 50 %) takes no new routes (x40 weight), heavy tanks weigh every crossing x8; " +
                        "a broken slab sinks every vehicle on it (not the swimming Bizon, not a shuttle in the air), is closed for vehicles and freezes again after 12000 ticks. The computer never sends a heavy tank or Mammoth where only a crossing reaches. " +
                        "View: cracks, the hole, slabs breaking and sinking, splash, refreeze, lamps and their sounds (View/OzL10IceView.cs)",
                measured = measured,
                toggle = "ZWorld.IceDeviation: View/ZGame.cs at every start (PlayerPrefs oz_l10_ice, default on), off in 'Zod exact'; off by default headless, in the parity rows and in the counted checks",
                status = pass ? DevActive : DevCheck,
            };
        }
    }
}
#endif
