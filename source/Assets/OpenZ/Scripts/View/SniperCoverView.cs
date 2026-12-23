using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                            
                                                                                                            
                                                                                                                                     
                                                                                                                                     
                                                                           
               
                                                                                   
                  
    public static class SniperCoverView
    {
        /// <summary>Drawn zaps that missed (Play report).</summary>
        public static int ZapMissesDrawn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Statics() { ZapMissesDrawn = 0; }

        /// <summary>The rules decide this robot's stance (a sniper on foot, DV122 on).</summary>
        public static bool RulesDraw(ZObject o) => o != null && o.ProneTargetRule;

        /// <summary>RobotWeaponPose's pose route: the stance to pose (the rules' one while they decide it, else its own).</summary>
        public static WeaponsV2Logic.Stance Drawn(ZObject o, WeaponsV2Logic.Stance own)
        {
            if (!RulesDraw(o)) return own;
            return o.Stance == ZStance.Prone ? WeaponsV2Logic.Stance.Prone : o.Stance == ZStance.Kneel ? WeaponsV2Logic.Stance.Kneel : WeaponsV2Logic.Stance.Stand;
        }

        /// <summary>OpenZElectroFx.Bolt: a bolt with no target is a zap that missed a kneeling / lying sniper: its end is the ground at the
        /// event's point (px). True = it was one (end set).</summary>
        public static bool ZapMissAt(ZEvent e, ref Vector3 end)
        {
            if (e.type != ZEventType.ElectroBolt || e.otherId >= 0) return false;
            var p = ZGame.PxToWorld(e.x, e.y);
            p.y = OpenZElectroFx.Ground(p.x, p.z) + 0.05f;
            end = p; ZapMissesDrawn++;
            return true;
        }
    }
}
