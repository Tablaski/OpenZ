using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                                                           
                                                                                                                                                   
                                                                                                        
                                                                                                                                              
                                                                                                                                             
                                                                                                                                
                                                                                                                                                 
                                                                                                                                              
                                                                                                                                                
                                                                                                                                            
                                                                                                                                             
                                                                                                           
                            
                                                                                                                                                  
                                                                                                                                               
                                                                                                                                               
                                                                                                                                              
                                                               
                                                                                                                                                   
                                                                                                                                      
                                                                                                                                                    
               
                                                                                                                                                    
                                                                                                                                                     
                                                                                                                                                  
                                                                                                                                             
                    
                  
    public partial class ZObject
    {
                                                                                                                                                      
                                                                                                                                           
                                                                                                                                             
                                                                                                                                            
                                                                                                                                           
                                                                                                                                            
                                                                                                                                             
                                                                                                                                             
                                                                                                                                             
                                                                                                                               
        internal int TowerBodyPad(int radius, ZObject t) =>
            ZWorld.FortGunAnswerDeviation && radius > 0 && t != null && t != this && t.IsTowerGun ? ZWorld.FortTowerBodyPx : 0;

        /// <summary>DV204: the fort tower gun this unit's own answer waypoint is on (-1: none).</summary>
        int fgaGun = -1;

        /// <summary>DV204 (ProcessAttackWP): this attack is the unit's answer to fort tower gun t: the calm-move rule does not end it out of range.</summary>
        internal bool FortGunAnswering(ZObject t) => ZWorld.FortGunAnswerDeviation && t != null && t.Id == fgaGun && t.IsTowerGun;

        /// <summary>DV204 (ProcessAttackWP): no spot with a clear shot at the gun this unit answers: remembered like an unreachable goal (DV153 does
        /// the same for every tower gun while its switch is on).</summary>
        void FortGunPlanFailed(ZObject t)
        {
            if (!FortGunAnswering(t) || ZWorld.TowerAnswerDeviation) return;
            PS.Remember(t.Id, World.Time + ZPathing.UnreachableMemory);
        }

        /// <summary>DV204: the nearest living enemy fort tower gun that shoots at this unit, or at a unit of its side while this unit is in the gun's
        /// own reach, and that this unit can damage. null: none.</summary>
        ZObject FortGunOnUs()
        {
            ZObject best = null; long bd = long.MaxValue;
            foreach (var g in World.NearUnits(CenterX, CenterY, ZWorld.FortGunLookPx + ZWorld.TowerDrawnLookPad, World.Objects))   // 1.5 DV208 round 6 (kit tower_reach_fair_r6): the look square covers a tower gun's reach both ways (Sim/ZObject.TowerDrawnReach.cs)
            {
                if (g.Kind != ZKind.Cannon || !g.IsTowerGun || g.Destroyed || g.KillAt >= 0 || g.Owner == Owner || g.Owner == Team.Neutral) continue;
                var v = g.AttackObject;
                if (v == null || v.Owner != Owner || v.Destroyed) continue;
                if (v != this && !Within(g.CenterX, g.CenterY, CenterX, CenterY, g.RangeTo(this))) continue;
                if (!CanAttackObject(g)) continue;
                long dx = g.CenterX - CenterX, dy = g.CenterY - CenterY, d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = g; }
            }
            return best;
        }

                                                                                                                                                     
                                                                                                                                                
                                                                                                                                                       
        bool FortGunInReachFirst()
        {
            if (AttackObject != null && AttackObject.IsTowerGun && !AttackObject.Destroyed && WithinAttackRadius(AttackObject)) return false;   // already on one: Zod keeps it
            if (IsRobot && IsMoving && !FiresOnMove) return false;
            int k = 0; while (k < Waypoints.Count && Waypoints[k].mode == WpMode.Dodge) k++;
            if (k < Waypoints.Count && Waypoints[k].mode == WpMode.Attack && Waypoints[k].playerGiven) return false;   // a target the player named
            ZObject best = null; long bd = long.MaxValue;
            foreach (var g in World.NearUnits(CenterX, CenterY, ZWorld.FortGunLookPx + ZWorld.TowerDrawnLookPad, World.Objects))   // 1.5 DV208 round 6 (kit tower_reach_fair_r6): the look square covers a tower gun's reach both ways (Sim/ZObject.TowerDrawnReach.cs)
            {
                if (g.Kind != ZKind.Cannon || !g.IsTowerGun || g.Destroyed || g.KillAt >= 0 || g.Owner == Owner || g.Owner == Team.Neutral) continue;
                if (!CanAttackObject(g) || !WithinAttackRadius(g)) continue;
                long dx = g.CenterX - CenterX, dy = g.CenterY - CenterY, d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = g; }
            }
            if (best == null) return false;
            if (AttackObject != best) { Engage(best); ZWorld.FortGunEngages++; }
            return true;
        }

        /// <summary>DV204: this unit may turn off what it is doing for the gun (waypoint k = its first one after a sidestep).</summary>
        bool FortGunMayTurn(int k)
        {
            if (HoldPosition || CrocWary || !CanMove) return false;
            if (k >= Waypoints.Count) return true;                                     // idle (or only stepping aside)
            var w = Waypoints[k];
            switch (w.mode)
            {
                case WpMode.Move: return !w.sprint;                                    // a move, a flag run; a sprint is the player's run
                case WpMode.Agro: return true;                                         // an automatic chase of something else
                case WpMode.Attack: return !w.playerGiven;                                                                                 
                default: return false;                                                 // enter, repair, pick up, fort, factory exit
            }
        }

        /// <summary>DV204, CheckPassiveEngageCore on its half-second beat (before Zod's own pick): true = this beat is done (the unit answers a
        /// fort tower gun).</summary>
        bool FortGunAnswer(bool engageOnly)
        {
            if (!ZWorld.FortGunAnswerDeviation || Kind == ZKind.Cannon || IsFortDefender || IsShuttle || IsEvilZod || World == null) return false;
            var g = FortGunOnUs();
            if (g == null) return FortGunInReachFirst();
            if (AttackObject != null && AttackObject.IsTowerGun && !WithinAttackRadius(AttackObject)) Disengage();   // a tower gun it no longer reaches
            bool reach = WithinAttackRadius(g), fire = reach && !(IsRobot && IsMoving && !FiresOnMove);   // a walking robot does not fire (Zod)
            if (fire && AttackObject != g && !(AttackObject != null && AttackObject.IsTowerGun)) { Engage(g); ZWorld.FortGunEngages++; }   // before any other target
            int k = 0; while (k < Waypoints.Count && Waypoints[k].mode == WpMode.Dodge) k++;
            if (k < Waypoints.Count && Waypoints[k].mode == WpMode.Attack && World.Get(Waypoints[k].refId) is ZObject on && on.IsTowerGun && !on.Destroyed && on.KillAt < 0)
                return true;                                                           // already on a fort tower gun (its own answer or an order)
            if (engageOnly || !FortGunMayTurn(k)) return fire;
            if (!reach && PathUnreachable(g)) return false;                            // no shot spot found lately
            Waypoints.Insert(k, new ZWaypoint { mode = WpMode.Attack, refId = g.Id, x = g.CenterX, y = g.CenterY });
            fgaGun = g.Id;
            ZWorld.FortGunAnswers++;
            return true;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV204 switch (code switch; View/ZGame.cs: on at every start, off in 'Zod exact'; headless default off).</summary>
        public static bool FortGunAnswerDeviation = false;
        /// <summary>DV204: how far (px, square half side) a unit looks for a fort tower gun on it: the longest tower gun's reach (howitzer
        /// 200 px, 220 from the tower) and a margin.</summary>
        public const int FortGunLookPx = 256;
        /// <summary>DV204 body reach: the radius (px) of a fort tower's body round its gun's centre (3 m, 1.5 tiles).</summary>
        public const int FortTowerBodyPx = 24;
        /// <summary>DV204 statistics (the counted check): answer waypoints given, guns engaged without a turn.</summary>
        public static int FortGunAnswers, FortGunEngages;

                                                                                                                                               
        public static IDisposable FortGunAnswerOff() => new FortGunAnswerHold();
        sealed class FortGunAnswerHold : IDisposable
        {
            readonly bool was = FortGunAnswerDeviation;
            public FortGunAnswerHold() { FortGunAnswerDeviation = false; }
            public void Dispose() { FortGunAnswerDeviation = was; }
        }
    }
}
