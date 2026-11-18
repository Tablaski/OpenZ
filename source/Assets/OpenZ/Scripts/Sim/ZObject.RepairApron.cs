namespace OpenZ.Sim
{
    /// <summary>
    /// RULES CHANGE, behind its own switch: the MAMMOTH and the BIZON are about 5.0 m wide over
    /// their tracks, the station's bay is 4.7 m between its west tower and the crane's east post (measured off the models, kit README):
    /// no place in the bay is clear. With <see cref="ZWorld.RepairApronDeviation"/> on, a big tank drives from its waiting spot to the
    /// station's entrance (Zod's door point, 64 px south of the pad) and is repaired THERE, nose to the door, instead of driving in to the
    /// pad; everything else of DV62 is as it was (it claims the bay, the 5 s heal in 0.25 s ticks, call-off, the way back, the doorstep).
    /// Every other vehicle kind: unchanged. Deterministic (whole numbers, no random draw). Off (the default; ZGame turns it on with DV62,
    /// off in 'Zod exact' and with PlayerPrefs oz_repair_apron 0) = bit for bit as before.
    /// </summary>
    public partial class ZObject
    {
        /// <summary>Proof counter: repair trips that stopped on the apron.</summary>
        public static int RepairApronStops;

        /// <summary>Round 3 (critic 27 Nov: the heavy tank still touched the deck lip, nose up on the ramp): every other kind whose drawn fit
        /// in the bay is SQUEEZED (no clear place inside, measured in Play for every vehicle kind, kit README) takes the same apron rule.
        /// A fixed list, so the rules stay the same on every PC (the fit itself is view only).
        /// Round 4 (critic 27 Nov: the five pad kinds still touched the deck's front lip for under a second on the door ramp, 40-73 cells): EVERY
        /// vehicle kind is on the list, so no vehicle climbs the ramp or touches the deck: the jeep, the light tank, the mech ("medium"), the
        /// APC, the crane and the medium tank (DV145 "mtank", the tenth kind) join the heavy tank and the missile launcher (the Mammoth and the
        /// Bizon by ZBigTanks.Is). Still one list behind the same switch; off = every kind drives onto the pad as before.</summary>
        public static readonly string[] RepairApronKinds = { "heavy", "missile_launcher", "jeep", "light", "medium", "apc", "crane", ZMTank.Type };

        /// <summary>This vehicle is repaired on the apron at the door (the switch on, DV62 on, a big tank or a kind of RepairApronKinds).</summary>
        public static bool RepairApronFor(ZObject u) => u != null && ZWorld.RepairApronDeviation && ZWorld.RepairInPlaceDeviation && u.Kind == ZKind.Vehicle && !u.IsShuttle
                                                        && (ZBigTanks.Is(u.Type) || System.Array.IndexOf(RepairApronKinds, u.Type) >= 0);

        /// <summary>ProcessUnitRepairWP, Stage.Wait -> EnterBuilding: the point it drives to (the pad = GetRepairCenter), the entrance for a big tank.</summary>
        void RepairApronPoint(ZObject t, ref int cx, ref int cy)
        {
            if (!RepairApronFor(this) || !t.GetRepairEntrance(out int ex, out int ey)) return;
            cx = ex; cy = ey; RepairApronStops++;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>1.6 kit repair16_station: the big tanks are repaired on the apron at the station's door (Sim/ZObject.RepairApron.cs).</summary>
        public static bool RepairApronDeviation = false;
    }
}
