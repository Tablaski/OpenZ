using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                          
                                                                                                                                      
                                                                                                                                            
                                       
                                                                                                                                         
                                                                                                                                        
                                                                                                                                              
                                                                                                                                           
                                                                                                                       
                                                                                                                                         
                                               
                                                                                                                                
                                                                                                 
                                                                                                                                         
                                                                                                                                      
                                                                                                                                        
                                                                                                                                        
                                                                                                                                 
                                                                                                                                          
                                                                                                                                            
                                                                                                                                         
                                                                                                                      
                                                                                                                                    
                  
    public partial class UnitAim
    {
        /// <summary>The switch (the Play checks turn it off for their comparison runs and back on).</summary>
        public static bool CombatSteady = true;
        /// <summary>A goal that jumps more than CombatJumpDeg must hold CombatCommitS s before the turret follows it; within CombatDeadDeg of the
        /// goal and slower than CombatDeadSpeed deg/s the turret holds still.</summary>
        public static float CombatCommitS = 0.25f, CombatJumpDeg = 8f, CombatDeadDeg = 0.35f, CombatDeadSpeed = 6f;
        /// <summary>Statistics (the Play checks): frames a goal jump was held back, frames held still in the dead band, re-syncs after a snap
        /// or a switch, frames the gun stayed on its live target after a shot, and the largest heading correction drawn (deg).</summary>
        public static int CombatHoldFrames, CombatDeadFrames, CombatResyncs, CombatMarksSkipped;
        public static float CombatCorrMax;

        bool cInit, cOnLast; float cH, cW, cGoal, cCand, cCandT; bool cCandOn; int cSnaps = -1;

        /// <summary>The layer runs for this gun: k81b's steady fixes and this switch on, a vehicle's turret (not the MLRS rack, not a cannon).</summary>
        bool CombatOn => SteadyOn && CombatSteady && !robot && yawJ != null && yawJ.t && yawJ.t.parent && obj != null && (obj.Kind == ZKind.Vehicle || CombatGunOn)   // 1.2 v2 units: + the gun cannon's turret, v1 and v2 (View/UnitAim.Gun.cs)
                         && (wtype != "missile_launcher" || CombatRack) && muzzles.Count > 0;   // k87b, item 148: the MLRS launcher too (View/UnitAim.K87b.cs)

        /// <summary>The drawn barrels' mean world heading (deg) for a yaw / pitch / muzzle-climb pose (the joints are left in that pose).</summary>
        bool CombatMeasure(float yaw, float pitch, float kick, out float heading)
        {
            Pose(yaw, pitch, kick);
            return ProofBarrelHeading(out heading);
        }

        /// <summary>SolveGun, in place of the local SmoothDamp of the yaw: gy / gp = the solve's goal (local angles), smooth / speed = the slew
        /// (with the waiting shot's deadline). False = the layer is off for this gun (the code before runs).</summary>
        bool CombatSlew(float gy, float gp, float smooth, float speed, float dt)
        {
            bool on = CombatOn;
            if (on != cOnLast) { cInit = false; cOnLast = on; }
            if (!on) return false;
            if (Time.time < holdUntil && CombatSkipMark()) CombatMarksSkipped++;
            float pNow = pitchJ != null ? pitchJ.ang : 0f;
            if (!CombatMeasure(gy, gp, 0f, out float goalW) || !CombatMeasure(yawJ.ang, pNow, 0f, out float nowW)) { cInit = false; return false; }
            int snaps = MyStat().Snaps;
            if (!cInit || snaps != cSnaps)
            {   // first frame, after a switch, or a shot's snap (UnitAim.Snap set the joint): start from what is drawn
                if (cInit) CombatResyncs++;
                cH = nowW; cW = 0f; cGoal = goalW; cCandOn = false; cInit = true;
            }
            cSnaps = snaps;
                                                                                                                                                
                                                                                                     
                                                                          
                                                                               
                                                                        
            if(obj.Type=="heavy" && held.Count==0 && Time.time-lastShot<.077f && Time.time<holdUntil)
            {
                cGoal=cH=nowW;
                cW=yawJ.vel=0;
                cCandOn=false;
                return true;
            }
            bool settledBack = ShotSettleBack();                                                       // k84b: the light tank's gun rested after a shot that waited for it: back to its live target at once (View/UnitAim.ShotSettle.cs)
            if (settledBack || held.Count > 0 || Mathf.Abs(Mathf.DeltaAngle(cGoal, goalW)) <= CombatJumpDeg) { cGoal = goalW; cCandOn = false; }
            else
            {
                if (cCandOn && Mathf.Abs(Mathf.DeltaAngle(cCand, goalW)) <= CombatJumpDeg) cCandT += dt;
                else { cCandOn = true; cCandT = 0f; }
                cCand = goalW;
                if (cCandT >= CombatCommitS) { cGoal = goalW; cCandOn = false; }
                else CombatHoldFrames++;
            }
            if (CombatIdleSlew(smooth, speed, dt)) { yawJ.ang = Wrap(yawJ.ang + Mathf.DeltaAngle(nowW, cH)); yawJ.vel = cW; return true; }   // k81d, item 132: the idle turret never turns back under a turning hull (View/UnitAim.IdleHold.cs)
            if (ShotSettleSlew(dt)) { yawJ.ang = Wrap(yawJ.ang + Mathf.DeltaAngle(nowW, cH)); yawJ.vel = cW; return true; }   // k84b, item 132: after a shot that waited for the gun, its turn eases out and it rests, never back and forth (View/UnitAim.ShotSettle.cs)
            if (TurnRestSlew(dt)) { yawJ.ang = Wrap(yawJ.ang + Mathf.DeltaAngle(nowW, cH)); yawJ.vel = cW; return true; }   // k87b, item 132: the medium tank's and the MLRS launcher's gun never starts back within 0.3 s of its last turn (View/UnitAim.K87b.cs)
            float err = Mathf.DeltaAngle(cH, cGoal);
            if (held.Count == 0 && Mathf.Abs(err) < CombatDeadDeg && Mathf.Abs(cW) < CombatDeadSpeed) { cW = 0f; CombatDeadFrames++; }
            else cH = Wrap(Mathf.SmoothDamp(cH, cH + err, ref cW, smooth, speed, dt));
            yawJ.ang = Wrap(yawJ.ang + Mathf.DeltaAngle(nowW, cH));                                      // first estimate; CombatHeading makes it exact
            yawJ.vel = cW;
            return true;
        }

        /// <summary>SolveGun's last pose: the yaw that puts the drawn barrels (this frame's pitch and muzzle climb included) exactly on the
        /// slew's world heading. Returns the yaw to pose (unchanged when the layer is off).</summary>
        float CombatHeading(float ya, float pa, float kick)
        {
            if (!cInit || !CombatOn) return ya;
            float k = kick > 0.01f && pitchJ != null ? kick : 0f;
            for (int i = 0; i < 2; i++)
            {
                if (!CombatMeasure(ya, pa, k, out float h)) return ya;
                float d = Mathf.DeltaAngle(h, cH);
                if (i == 0) CombatCorrMax = Mathf.Max(CombatCorrMax, Mathf.Abs(d));
                ya = Wrap(ya + d);
            }
            yawJ.ang = ya;
            return ya;
        }

        /// <summary>Target(): after a shot that left on target (UnitAim.Mark), the gun stays on its live target instead of turning to that
        /// shell's own landing point for 0.35 s and back. A kill shot (no live target) keeps the point as before.</summary>
        bool CombatSkipMark()
        {
            if (!CombatOn || obj == null || ShotSettleKeeps()) return false;                            // k84b: a shot that waited for the gun keeps its mark while the gun rests (View/UnitAim.ShotSettle.cs)
            var t = obj.AttackObject;
            if (t == null || t.Destroyed) t = predicted;
            return t != null && !t.Destroyed && t.KillAt < 0;
        }
    }
}
