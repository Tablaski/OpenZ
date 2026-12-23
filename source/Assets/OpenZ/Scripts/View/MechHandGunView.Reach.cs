using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                                                  
                                                                                                                                         
                                                                                                                                         
                                                                                                                                          
                                                                                                                                       
                                                                                                                                        
                                                                                                                                       
                                                                                                                                  
                                                                                                                                   
                                                                                                                                        
                                                                                                                                           
                                                                                                                   
                                                                                   
                                                                                                                                        
                                                                                                     
                                                                                                                                      
                                                                                                                                      
                                                                                                   
                                                                                                                                         
                                                                                                                 
                  
    public sealed partial class MechHandGunView
    {
        /// <summary>v1's gun arm (both mechs fire from it): its measured reach about the elbow from the arm's rest (deg; outward = the mech's
        /// right) and its climb (deg up or down) at which that turn stays clear of the body.</summary>
        public static float V1ArmOutDeg = 60f, V1ArmInDeg = 29f, V1ArmPitchDeg = 30f;
        /// <summary>k112: sim shots not drawn because their robot was out of the drawn arm's reach that were killing rounds.</summary>
        public static int ReachKillHeld;

        /// <summary>GunFor, once per mech: this model's reach (an own gun arm: the rule's arc + the slack, as before; v1's arm: its own).</summary>
        static void SetReach(Gun g, bool ownArm)
        {
            g.ownArm = ownArm;
            g.reachOut = ownArm ? (float)Sim.ZWorld.HandGunOutDeg + ArcSlackDeg : V1ArmOutDeg;
            g.reachIn = ownArm ? (float)Sim.ZWorld.HandGunInDeg + ArcSlackDeg : V1ArmInDeg;
            g.pitchMax = ownArm ? PitchMaxDeg : V1ArmPitchDeg;
        }

        /// <summary>Can the drawn arm point at p now (the turn and the climb from this frame's rest, solved on the elbow as Pose does)?</summary>
        bool ReachesK112(Gun g, Vector3 p)
        {
            Rest(g, out _, out var f0, out var m0);
            MechHandGunAim.Need(g.elbow.position, f0, m0, p, out float yaw, out float pitch);
            return yaw <= g.reachOut && yaw >= -g.reachIn && Mathf.Abs(pitch) <= g.pitchMax;
        }

        /// <summary>The reach numbers for the counter line.</summary>
        static string ReachText => $"reach: v1's arm {V1ArmOutDeg:0} out / {V1ArmInDeg:0} in, climb {V1ArmPitchDeg:0}; an own arm {(float)Sim.ZWorld.HandGunOutDeg + ArcSlackDeg:0} / {(float)Sim.ZWorld.HandGunInDeg + ArcSlackDeg:0}, {PitchMaxDeg:0}";
    }
}
