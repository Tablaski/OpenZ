namespace OpenZ.Sim
{
    /// <summary>
    /// 1.6 kit player16_reports: three rule cures for a player's report of 29 Nov 2026. Each sits behind its own static switch;
    /// switch off = the rule of 1.5 / P exactly. Deterministic: integer and double comparisons of sim state only, no random draw,
    /// no clock, no view state, no new object state.
    /// <list type="number">
    /// <item><see cref="DamagedAt40Deviation"/> (ZObject.cs ShowDamaged): Zod's damaged tests are both strict (zvehicle.cpp:71-83:
    /// damaged = health under 40 %, partly damaged = over 40 % and under 70 %), so a vehicle at EXACTLY 40 % was neither: full speed,
    /// it could run, no damage smoke. On: exactly 40 % counts as damaged (speed x damaged_unit_speed 0.8, no run, the damaged look).
    /// With the stock table only a vehicle whose maximum hit points are a multiple of 5 can be at exactly 40 % (the crane: 10000 HP,
    /// so 4000 HP), or a vehicle with a Custom health set in the Unit editor.</item>
    /// <item><see cref="ApcPyroBurnDeviation"/> (ZObject.PyroForceBurn.cs PyroBurnShooter): DV113 let only Pyro robots burn a building or
    /// bridge on the player's Ctrl order; an APC carrying Pyros was refused (it is a vehicle and has no explosives). On: an APC whose
    /// crew weapon is the Pyro's takes the same Ctrl order and flames the building with its crew's fire (Zod's APC weapon: the Pyro's
    /// row, damage x the Pyros aboard), and the Ctrl cursor shows ATTACK for it. Plain right-click, the CPU, map items: unchanged.</item>
    /// <item><see cref="FortBlastSparesTowersDeviation"/> (ZWorld.cs ProcessMissileDamage): a blast picks its victims by a flat map
    /// distance from the impact to each object's rule centre; a fort's tower guns stand on rule spots inside the fort's rectangle
    /// (bfort.cpp:534-548), so a shell aimed at the fort's walls hurt them although they are drawn up on the corner towers. On (and
    /// only while DV208 TowerDrawnReachDeviation is on, i.e. in the game, never in 'Zod exact' or headless checks): a missile whose
    /// target is a fort building never hurts a fort tower gun. A shell aimed at the tower gun itself, or at any other target, is as
    /// before (its blast still uses the flat distance).</item>
    /// <item><see cref="CraneExitDeviation"/> (29 Nov, the owner's order; ZObject.VehicleExit.cs, ZWorld.cs Eject, UI/OpenZHud.VehicleExit.cs):
    /// the crane's driver gets out with EXIT DRIVER like a tank's driver; the crane becomes an empty neutral vehicle that any robot can
    /// take and drive and repair with again. Refused while the crane is at work or in a ruin (<see cref="ZObject.CraneExitBusy"/>). Human
    /// teams only (DV171's rule: the computer never uses it). No new object state: DV171's own fields carry it.</item>
    /// </list>
    /// </summary>
    public sealed partial class ZWorld
    {
        /// <summary>Cure 1 switch: a vehicle at exactly 40 % health is damaged (slowed). Off = Zod's strict test (full speed at 40.000 %).</summary>
        public static bool DamagedAt40Deviation = true;

        /// <summary>Cure 2 switch: an APC with Pyros aboard burns a building or bridge on the player's Ctrl order. Off = Pyro robots only.</summary>
        public static bool ApcPyroBurnDeviation = true;

        /// <summary>Cure 3 switch: a shell aimed at a fort building spares that fort's tower guns (needs TowerDrawnReachDeviation on too).
        /// Off = the flat-distance blast hurts them as in 1.5.</summary>
        public static bool FortBlastSparesTowersDeviation = true;

        /// <summary>Statistics (checks only, no rule reads it): tower guns cure 3 kept out of a blast aimed at their fort.</summary>
        public static int FortBlastTowersSpared;

        /// <summary>Cure 3, ProcessMissileDamage: true = o is a fort tower gun and m was aimed at a fort building: skip it.</summary>
        bool FortBlastSparesTower(ZMissile m, ZObject o)
        {
            if (!FortBlastSparesTowersDeviation || !TowerDrawnReachDeviation || m == null || o == null || m.nuke || m.targetId < 0) return false;
            if (!o.IsTowerGun || o.Id == m.targetId) return false;
            var t = Get(m.targetId);
            if (t == null || !t.IsFort) return false;
            if (FortBlastTowersSpared < int.MaxValue) FortBlastTowersSpared++;
            return true;
        }

        /// <summary>Cure 4 switch: the crane's driver can get out with EXIT DRIVER exactly like a tank's (DV171, Sim/ZObject.VehicleExit.cs:
        /// the same order, the same refusals, the same empty neutral vehicle, the same 30 s lock, the same getting-out hold). Only while DV171's
        /// own switch VehicleExitDeviation is on too (on in the game, off in 'Zod exact' and in headless checks). Off = the crane's EXIT is
        /// refused as in 1.5 (CanEjectDrivers: only the APC and ejectable guns).</summary>
        public static bool CraneExitDeviation = true;

        /// <summary>Cure 4: the crane driver's getting-out hold (DV132, ticks at 100 Hz): the view's cab-door exit (View/BoardingView.cs:
        /// doorExit 0.8 s: the hop out of the cab door, then the walk to his spot) + 0.2 s for the walk round the cab to a spot on the far
        /// side. Fixed: integer ticks, no view input.</summary>
        public const int CraneExitHoldTicks = 100;

        /// <summary>Cure 4: CanExitDriver's reason for a crane at work or in a ruin (the HUD's tooltip names it).</summary>
        public const string DriverWhyCraneWork = "the crane is at work";
    }

    public partial class ZObject
    {
        /// <summary>Cure 4: a crane whose driver EXIT DRIVER may let out (both switches on). A pure read.</summary>
        public bool IsCraneExit => ZWorld.CraneExitDeviation && ZWorld.VehicleExitDeviation && Kind == ZKind.Vehicle && Type == "crane";

        /// <summary>DV171 + cure 4: the vehicles EXIT DRIVER is for: the hatch vehicles (light, medium, heavy tank, mech, Mammoth, Bizon) and,
        /// with cure 4 on, the crane. Switch off = IsHatchVehicle exactly. The jeep and the missile launcher stay out (the owner's 1.4 order).</summary>
        public bool IsDriverExitVehicle => IsHatchVehicle || IsCraneExit;

        /// <summary>Cure 4: a crane that must keep its driver now: its repair job has begun (its crane order past the drive to the entrance:
        /// a new order waits for the job's end, CanOverwriteWP; DV141 keeps the driver inside then too, so no crane is ever emptied in the
        /// middle of a job, no job is left half done by an EXIT and no CraneAnim stays on), or it stands in a ruin it could rebuild
        /// (CraneInRuin, DV141: an empty crane there could stand where no robot can reach it). On its way to a job (stage GotoEntrance) the
        /// EXIT is taken and the order ends with the rest of its orders, nothing repaired yet. A pure read of sim state.</summary>
        public bool CraneExitBusy => IsCraneExit && ((Waypoints.Count > 0 && Waypoints[0].mode == WpMode.CraneRepair && !CanOverwriteWP()) || (World != null && CraneInRuin()));
    }
}
