using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                 
                                                                                                                                              
                                                                                                                                              
                                                                                                              
                                                                                                                                              
                                                                                                                       
                            
                                                                                                                                            
                                                                                                                                           
                                                                                                                                              
                                                                                                                                               
                                                                                                                                               
                                                                                                                                                 
                                                                                                          
                                                                                                                                               
                                                                                                                                          
                                                                                                                                           
                                                                                                            
               
                  
    public partial class UnitView
    {
        /// <summary>Off = a knockdown frozen in its arc hangs in the air through his death's hold (as before this kit).</summary>
        public static bool DeathHoldLands = true;
                                                                                                                                                  
                                                                               
        public static int DeathHoldArcFrames, DeathHoldLanded, DeathGripOffs;

        /// <summary>LateUpdate, while a death is held (its hold line, before its return): a knockdown frozen in its blast arc at his death event
        /// (vehicle_exit_gun's DeathWinsNow) runs the arc on to its freeze point, the landing (reactFreezeT), at the frame's own step, with its
        /// clips. Nothing else: a frozen stagger / flinch / lying knockdown is already at its freeze point (it stays still); a frame Sync ran
        /// (it then took the step itself through ReactStep) is skipped; the get-up is never reached (reactFreezeT &lt; lieEnd).</summary>
        void DeathHoldLand(float dt)
        {
            if (!DeathWinsOn || !DeathHoldLands || !reactFrozen || reactKind != 3 || death != Death.None || syncedFrame == Time.frameCount) return;
            if (reactT < 0f || reactT >= reactFreezeT - 1e-4f || dt <= 0f) return;
            float step = Mathf.Min(dt, reactFreezeT - reactT);
            ApplyReaction(step);                                                                         // kind 3 before lieEnd: reactAnchor -> reactLand and the lie pose only
            ReactAnim(step);                                                                             // blast_airborne, then death_back as the body lands (the grip stays suspended)
            DeathHoldArcFrames++; if (reactT >= reactFreezeT - 1e-4f) DeathHoldLanded++;
        }

        /// <summary>Die, right after EndReaction: no gun grip / left-arm IK on a dying body (EndReaction of a knockdown had switched it on).</summary>
        void DeathWinsGripOff()
        {
            if (!DeathWinsOn || !hold || hold.Suspended) return;
            hold.Suspended = true; DeathGripOffs++;
        }

                                                                                                                                               
                                                                                                                                             
        public bool InKnockdownArc => reactKind == 3 && reactT >= 0f && reactT < flyEnd;
        public float KnockArcLeft => InKnockdownArc ? flyEnd - reactT : 0f;
        public bool GripPosing => hold && hold.enabled && !hold.Suspended && (!anim || anim.enabled);
        public bool AnimOn => anim && anim.enabled;

                                                                           
        public static void DeathOwnsStatsReset() { DeathHoldArcFrames = DeathHoldLanded = DeathGripOffs = 0; }
    }
}
