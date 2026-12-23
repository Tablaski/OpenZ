using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                        
                                                                                                                                        
                                                                                                                                          
                                                                                                                                                
                                                                                                                                               
                            
                                                                                                                                           
                                                                                                                                             
                                                                                                                                                    
                                                                                                                                              
                                                                                                                                               
                                                                                                                                           
                                                         
               
                                                                                                                                              
                                                                                                                                                
                                                                                                                                                
                                                                                                                         
                                                                                                                                              
                                                                                                                                           
                                                                                                                         
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                                                 
                                                                                                                                            
                                                                                                                                             
                                                                                                                                             
                                                                                                                        
                  
    public partial class ZObject
    {
        /// <summary>A gun on one of a fort's four tower spots: exactly the cannons Zod makes not ejectable (ZWorld.MarkFortTurretCannons at the
        /// map start, ZWorld.PlaceCannon for one placed from the fort's store, DV73's door-tower gun on Hard).</summary>
        public bool IsTowerGun => Kind == ZKind.Cannon && !Ejectable;

        /// <summary>DV153: o is a living enemy fort tower gun this unit can hit from where it stands.</summary>
        internal bool TowerGunInReach(ZObject o) =>
            ZWorld.TowerAnswerDeviation && o != null && o.IsTowerGun && !o.Destroyed && o.KillAt < 0 && o.Owner != Owner && o.Owner != Team.Neutral && WithinAttackRadius(o);

                                                                                                                                                          
        internal bool SkipUnreachable(ZObject o) => PathUnreachable(o) && !TowerGunInReach(o);

        /// <summary>The waypoint an automatic chase (idle agro, a squad's help call) gives for target t: Zod's AGRO; DV153: an ATTACK for a fort
        /// tower gun that is not in reach yet (Zod's planner drives to a spot in range with a clear shot).</summary>
        internal WpMode ChaseMode(ZObject t)
        {
            if (!ZWorld.TowerAnswerDeviation || t == null || !t.IsTowerGun || WithinAttackRadius(t)) return WpMode.Agro;
            ZWorld.TowerChases++;
            return WpMode.Attack;
        }

                                                                                                                                                    
                                                                                                                                                  
                                                                                                                                              
                                                                                                                                              
                                                                                                                                                  
                                                                           
        internal bool TowerHelpAfterStep(ZObject a)
        {
            if (!ZWorld.TowerAnswerDeviation || a == null || !a.IsTowerGun) return false;
            if (AttackObject != null && !AttackObject.IsDestroyableImpass) return false;
            foreach (var w in Waypoints)
            {
                if (w.playerGiven || w.attackTo) return false;
                if (w.mode == WpMode.Dodge) continue;
                if (w.mode == WpMode.Move && (w.refId == -1 || (w.refId <= ZPathing.RefStepAside && w.refId >= ZPathing.RefBay))) continue;
                if (w.mode == WpMode.Attack && World?.Get(w.refId) is ZObject r && r.IsDestroyableImpass) continue;
                return false;
            }
            return true;
        }

        /// <summary>DV153 (ProcessAttackWP): no spot with a clear shot at a fort tower gun anywhere: remembered like an unreachable goal, so the
        /// automatic chases do not ask again every half second (the player's own order on it ends as before).</summary>
        void TowerPlanFailed(ZObject t)
        {
            if (!ZWorld.TowerAnswerDeviation || t == null || !t.IsTowerGun) return;
            PS.Remember(t.Id, World.Time + ZPathing.UnreachableMemory);
            ZWorld.TowerPlansFailed++;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV153 switch (code switch; View/ZGame.cs: on, off in 'Zod exact'; headless default off).</summary>
        public static bool TowerAnswerDeviation = false;
        /// <summary>DV153 statistics (the counted check): automatic chases of a tower gun given as an ATTACK, attacks on one with no shot spot,
        /// help-call chases that went in behind a step aside.</summary>
        public static int TowerChases, TowerPlansFailed, TowerStepHelps;

                                                                                                                                               
        public static IDisposable TowerAnswerOff() => new TowerAnswerHold();
        sealed class TowerAnswerHold : IDisposable
        {
            readonly bool was = TowerAnswerDeviation;
            public TowerAnswerHold() { TowerAnswerDeviation = false; }
            public void Dispose() { TowerAnswerDeviation = was; }
        }
    }
}
