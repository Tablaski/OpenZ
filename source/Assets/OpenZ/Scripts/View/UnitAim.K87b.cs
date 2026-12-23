using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                         
                                         
                                                                                                                                              
                                                                                                                                           
                                                                                                                                   
                                                                                                                                             
                                                                                                                                              
                                                                                                                                             
                                                                                                                                               
                                                                                                                                             
                                                                                                                                            
                                            
                                                                                                                                               
                                                                                                                                       
                                                                                                                                           
                                                                                                                                          
                                                                                                                                          
                                                                                          
                                                                           
                                                                                                                                        
                                 
                  
    public partial class UnitAim
    {
        /// <summary>The switch (off = the gun may turn back at once, as in k81c).</summary>
        public static bool TurnRest = true;
        /// <summary>The switch for the MLRS launcher's world-heading slew (off = the launcher's turret code before k81c).</summary>
        public static bool CombatRack = true;
        /// <summary>The vehicle types whose turret rests before it turns back (the medium tank and the MLRS; a type can join with one entry).</summary>
        public static readonly HashSet<string> TurnRestTypes = new HashSet<string> { OzMediumTank.Type, OzMlrs.Type };
        /// <summary>How long after its last turn the gun may not start the other way (s; the turret test's flutter window is 8 frames, 0.27 s),
        /// and how far back (deg) a goal must be to be followed at once.</summary>
        public static float TurnRestS = 0.3f, TurnBackDeg = 3f;
        /// <summary>Statistics (the Play checks): frames a gun rested instead of turning back.</summary>
        public static int TurnRestFrames;

        int tDir; float tDirT = -10f;                                                                                                                           

                                                                                                                                           
                                                                                                                                             
                                              
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void K87bShotSettleTypes() { ShotSettleTypes.Add(OzMediumTank.Type); ShotSettleTypes.Add(OzMlrs.Type); }

        /// <summary>CombatSlew, right before the eased slew (after the idle slew and the rest after a waiting shot): true = the gun brakes or
        /// rests this frame instead of turning back (done for this frame).</summary>
        bool TurnRestSlew(float dt)
        {
            if (!TurnRest || obj == null || !TurnRestTypes.Contains(obj.Type) || !CombatOn || held.Count > 0) { tDir = 0; return false; }   // a waiting shot: at once, as before
            float now = Time.time;
            if (Mathf.Abs(cW) > IdleStillDps) { tDir = cW > 0f ? 1 : -1; tDirT = now; }                     // the way the gun turned last frame
            if (tDir == 0) return false;
            float err = Mathf.DeltaAngle(cH, cGoal);
            if (Mathf.Abs(err) < CombatDeadDeg || Mathf.Abs(err) >= TurnBackDeg || (err > 0f ? 1 : -1) == tDir) return false;   // on it, far back (a new aim) or ahead: as before
            if (now - tDirT >= TurnRestS) { tDir = 0; return false; }                                        // rested: one eased move back
            cW *= Mathf.Exp(-Mathf.Max(0f, dt) / IdleBrakeTau);                                             // brake to a stop, never back
            if (cW * tDir < 0f || Mathf.Abs(cW) < IdleStillDps) cW = 0f;
            cH = Wrap(cH + cW * Mathf.Max(0f, dt));
            TurnRestFrames++;
            return true;
        }

        /// <summary>OnFire, when a rocket leaves an MLRS tube (v1 or v2): the tube's muzzle and its axis go to the drawn rocket the same frame
        /// (View/OpenZFxPlayer.TubeExit.cs: the rocket leaves that tube's mouth along that tube from its first drawn frame).</summary>
        void MlrsTubeNote(Muzzle m)
        {
            if (wtype == OzMlrs.Type && m != null && m.t) OpenZFxPlayer.NoteTube(m.t, m.dirL);
        }
    }
}
