using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// <list type="bullet">
    /// <item>The crane's driver (DV31, Sim/ZObject.VehiclesNb.cs CraneGunStep) comes up and fires his rifle for a VETERAN crew too, and
    /// can be sniped then (DV141, Sim/ZObject.CraneSnipe.cs, at DV12's x0.25); the view kept a veteran inside (ShowHatchDriver's DV12
    /// guard), so his shots and the hits on him came from an empty hatch. He is now drawn up with his gun whenever the rules have him up
    /// (CraneGunUp), like any crane driver. The light / medium / M-tank / heavy tank keep DV12's guard (their veteran lid is the owner's
    /// open decision); the Mammoth and the Bizon keep DV211's exception.</item>
    /// <item>Check round: the light tank v2's driver RESTING in the open hatch (DV75) was drawn with his arms down in the opening and NO gun
    /// (View/BoardingView.LightV2Hatch.cs: the idle clip holds the gun 2 to 44 cm under the plate, so it was not drawn). He now rests "at the
    /// ready": the same shooting clip, the same measured lift and arms-out as when he fights (LightV2HatchClear with ready = true), so his
    /// gun is in his hands and clear of the plate; he still looks round slowly (DV75's rest look: PlaceCommander's aim is unchanged).
    /// Switch <see cref="LightV2RestGun"/> (false = the arms-down rest of 1.2 to 1.5).</item>
    /// </list>
    /// View only: reads the sim, writes nothing; no allocation.
    /// </summary>
    public partial class BoardingView
    {
        /// <summary>Check round of kit rules16_driver_guns: the light tank v2's resting driver holds his gun (the shooting pose and its
        /// lift). False = the arms-down rest without a drawn gun of 1.2 to 1.5.</summary>
        public static bool LightV2RestGun = true;

        /// <summary>ShowHatchDriver: a veteran crane driver who is up in the rules is drawn up (switch: ZWorld.HatchGunAlways).</summary>
        static bool VeteranCraneUp(ZObject v) => ZWorld.HatchGunAlways && v.CraneGunUp;

        /// <summary>PlaceCommander: the light tank v2's driver holds his gun up when he is engaged and (check round) while his crew rests in
        /// the open hatch, and (veteran check round) whenever the lid is open with no target (the 0 to 1.4 s of Zod's close after his last
        /// target, a lid that stays open between targets): before, his arms went into the opening there and no gun was drawn. Rising and
        /// sinking through the opening still keep the arms in (1.2's plate clearance). Every other vehicle: engaged as before (their idle
        /// driver already holds his gun).</summary>
        static bool LightV2GunReady(Rig r, bool engaged) =>
            engaged || (LightV2RestGun && r != null && r.obj != null && (r.obj.Resting || r.obj.LidOpen) && IsLightV2Hatch(r));

        /// <summary>The Electrobot as a hatch driver (tank hatch, crane cab hatch) holds his gun. electrobot_v1 hid it there on purpose:
        /// his own hold (RobotV3_Electrobot's shooting / idle clips) carries the tesla gatling at his right HIP, below the hatch rim, and it
        /// went through every turret in the measured hatch test, so he rested his forearms on the collar (electro_hatch). Now, for the
        /// HATCH FIGURE ONLY (a figure BoardingView spawns for a lid rig; the Electrobot on foot, in seats and in the shuttle is
        /// untouched): his Animator plays the shared base controller (RobotBS01, the one his override controller sits on, so no asset is
        /// loaded) and its plain "shooting" clip; his own gun is shown and held at the SHOULDER by <see cref="ElectroHatchHold"/> (fix after
        /// check exe 22: WeaponHold alone put the gun's carry handle in the palm at his waist, the gatling hangs 0.71 under that handle, so
        /// the gun sat under the rim, needed 0.45 m of the light tank v2's lift (cap 0.30 m) and stayed undrawn there, his arms in); his
        /// bolts leave its Muzzle. False = the forearms-on-the-collar pose without a gun of electrobot_v1.</summary>
        public static bool ElectroHatchGun = true;
        /// <summary>Hatch figures of the Electrobot that got the gun pose (checks / look file).</summary>
        public static int ElectroHatchArmed;

        /// <summary>SpawnCrew: may this figure's own weapon be shown? Every type but the Electrobot: yes (as before). The Electrobot: in a
        /// lid rig with <see cref="ElectroHatchGun"/>; then his Animator is put on the base controller and his shoulder hold
        /// (<see cref="ElectroHatchHold"/>) is added (once, at spawn).</summary>
        static bool CrewGunShown(Rig r, GameObject go)
        {
            if (FigureType(go) != "electrobot") return true;
            if (!ElectroHatchGun || r == null || !r.lid || !go) return false;
            var an = go.GetComponentInChildren<Animator>();
            if (an && an.runtimeAnimatorController is AnimatorOverrideController aoc && aoc.runtimeAnimatorController)
                an.runtimeAnimatorController = aoc.runtimeAnimatorController;                             // RobotBS01: the plain rifle clips (shooting)
            ElectroHatchHold.For(go);                                                                     // check exe 22 fix: the gun at his shoulder, clear of the rim (View/ElectroHatchHold.cs)
            ElectroHatchArmed++;
            return true;
        }

        /// <summary>SpawnCrew (lid rig): the muzzle node of the hatch figure: the usual names; an armed Electrobot: his gun's ElectroMuzzle.</summary>
        static Transform HatchMuzzle(GameObject go)
        {
            var m = FindMuzzle(go);
            if (m || !ElectroHatchGun || FigureType(go) != "electrobot") return m;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "ElectroMuzzle" || t.name == "EmitterTip") return t;
            return null;
        }

        /// <summary>The hatch commander's clip (BoardingView.cs CommanderClip): the Electrobot with his gun holds the ready "shooting" pose
        /// at all times (the base idle carries the rifle low, under the rim); without it his forearms on the collar (electro_hatch).</summary>
        static string ElectroHatchClip => ElectroHatchGun ? "shooting" : "electro_hatch";
    }
}
