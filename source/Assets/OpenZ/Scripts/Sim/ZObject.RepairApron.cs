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

        /// <summary>The Mammoth and Bizon are repaired at the entrance when in-place repair is enabled.</summary>
        public static bool RepairApronFor(ZObject u) => u != null && ZWorld.RepairApronDeviation &&
            ZWorld.RepairInPlaceDeviation && u.Kind == ZKind.Vehicle && ZBigTanks.Is(u.Type);

        /// <summary>ProcessUnitRepairWP, Stage.Wait -> EnterBuilding: the point it drives to (the pad = GetRepairCenter), the entrance for a big tank.</summary>
        void RepairApronPoint(ZObject t, ref int cx, ref int cy)
        {
            if (!RepairApronFor(this) || !t.GetRepairEntrance(out int ex, out int ey)) return;
            AlignServiceStop(ref ex, ref ey);
            cx = ex; cy = ey; RepairApronStops++;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>1.6 kit repair16_station: the big tanks are repaired on the apron at the station's door (Sim/ZObject.RepairApron.cs).</summary>
        public static bool RepairApronDeviation = true;
    }
}
