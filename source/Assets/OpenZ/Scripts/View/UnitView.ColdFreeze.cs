using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// Kit l10_robot_freeze (N41): the death of a robot that froze solid in the arctic water (Sim/ZWorld.ColdSwim.cs sets ZObject.ColdFrozen and
    /// kills it with no killer; CombatView.Death hands it to OzColdSwimView instead of the usual death). No ragdoll, no pop, no clip: the
    /// body stops in the pose it swam in (the Animator stands still) and OzColdSwimView places it each frame inside its ice block (bob, sink)
    /// and hides it when it has gone under. The death state used is the one that leaves the body alone (Death.Evil: UpdateDeath only ends
    /// it after 6 s, and deathT is held at minus infinity so only OzColdSwimView ends it; EvilZod's own components are not on a robot).
    /// </summary>
    public partial class UnitView
    {
        /// <summary>Frozen in the ice: OzColdSwimView places this body until it hides it.</summary>
        public bool ColdFrozenNow { get; private set; }
        /// <summary>The drawn height of the robot (m), for the ice block.</summary>
        public float ColdBodyHeight => RobotHeight();
        /// <summary>OzColdSwimView: the crust's fade under this robot (0 none .. 1 full), towards 1 while it is on wet water, towards 0 out of it.</summary>
        internal float ColdCrustFade;

        /// <summary>Starts the frozen death. False: a death is already running (the usual death is then left as it is).</summary>
        public bool ColdFreezeBegin()
        {
            if (death != Death.None || Obj == null || Obj.Kind != OpenZ.Sim.ZKind.Robot) return false;
            AnticCancel("death", true);                                                   // props off, the weapon back
            if (TryGetComponent(out RobotWeaponPose wpose)) wpose.BeforeDeath();
            if (hold) hold.Suspended = true;
            if (reactKind != 0) EndReaction();
            OzGlowFade.Begin(gameObject, false);                                          // its glows fade out and stay off on the body
            deathFrom = transform.position;
            death = Death.Evil; deathT = float.NegativeInfinity;                         // ended by Hide() from OzColdSwimView, never by UpdateDeath
            strideSpeed = 0f; walkShown = false;
            if (anim) anim.speed = 0f;                                                   // the pose it swam in, held
            ColdFrozenNow = true;
            Live.Remove(this);
            OzDeathTrace.Mode(this, "frozen in ice (N41)");
            return true;
        }
    }
}
