using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                                  
                                                                                                                                                                    
                                                                                                                                                                  
                                                                                                                                                                       
                                                                                                                                                                        
                                                                                                                                  
                            
                                                                                                                
                                                                                                                               
               
                                                                                                                                                                    
                                                                                                                                 
                  
    public partial class UnitView
    {
        /// <summary>DV174 fix round 1: his drawn body's turn onto the target, deg per game second (the rules' ZEvilFace.TurnCentiPerTick, the robots' Slew of UnitAim).</summary>
        public static float EvilFaceTurnDegPerSec = ZEvilFace.TurnCentiPerTick;

        void EvilFaceYaw(float dt)
        {
            if (Obj == null || !Obj.IsEvilZod || Obj.EvilDashing || evilBrake || Dying || dt <= 0f || !game) return;
            var t = OzEvilZodFx.ShotHeldTarget(this);                                              // a volley held for his drawn gun (a kill shot's target may be dead already)
            if (t == null && !Obj.IsMoving && walkShown && Obj.AttackObject != null && !Obj.AttackObject.Destroyed) t = Obj.AttackObject;   // the walk tail: the rules stand him and aim
            if (t == null) return;
            var d = game.CenterWorld(t, false) - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.04f) return;
            float aim = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;                                     // as AimYaw
            float mine = Mathf.MoveTowardsAngle(prevYaw, aim, EvilFaceTurnDegPerSec * Mathf.Max(0.25f, game.gameSpeed) * dt);
            if (Mathf.Abs(Mathf.DeltaAngle(mine, aim)) < Mathf.Abs(Mathf.DeltaAngle(yaw, aim))) yaw = mine;
        }
    }
}
