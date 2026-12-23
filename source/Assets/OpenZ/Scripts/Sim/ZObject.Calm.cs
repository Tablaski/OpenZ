using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                                                          
                                                                                              
                                                                                                                                         
                                                                                                                                        
                                                                                                                                            
                                                                                                                                      
                                                                                                                                       
                                                                                                                                        
                                                                                                                         
                                                                                                                                            
                                                                                    
                                                                                                                                       
                                                                                                          
                                                                                                                                        
                                                                                                                                       
                                                                
                                                                                                                                      
                                                                                                                                   
                                                                                                                                     
                                                                                                                                     
                                                                         
                                                                                                                                    
                                                                                                                                  
                                                                                                                                   
                                                                                                                                      
                                                                                                                                     
                                                                                                  
                                                                                                                                       
                                                                                                                                         
                                     
                                                                                                                                         
                                                                                                                                         
                                                                                                                                    
                                                                                                                                 
                                                                                        
                                                        
                                                                                                                            
                                                                                                                                   
                                                                                  
                                                                                                                                    
                                                                                                                               
                                                                                                                                
                                                                                                                               
                                                                                                                                  
                                                                                                                                
                                                                                    
                                                                                                                                   
                                                                                                                  
                  
    public sealed partial class ZWorld
    {
                                                                                
        public static double CalmRobotDodgeRest = 8.0;   // grunts, psychos, pyros, lasers: from the start of one step aside of a squad to the next
        public static int CalmShootFirst = 1;            // ... and not before the squad has fired once since, while an enemy is in range (0 = this part off)
        public static bool CalmStandFirm = true;         // Toughs and Snipers never step aside
        public static bool CalmDodgeEnds = false;        // NOT shipped (true = the other robots: a step aside ends when what it was for has gone off; counted, it costs them fights against grenades) ...
        public static double CalmDodgeEndWait = 0.1;     // ... this long after it
        public static bool CalmVehicleArbiter = false;                                                                                                                                                                     
        public static double CalmDodgeHold = 1.0;        // ... a step aside under way is not re-aimed for this long
        public static double CalmDodgeRest = 2.5;        // ... from the start of one step aside to the start of the next
        public static double CalmManoeuvreHold = 1.0;    // ... a duel manoeuvre this young is not broken off by a step aside
        /// <summary>false = a unit on the player's plain move still walks towards and after an enemy it meets (the attack-move as before).</summary>
        public static bool CalmOrderNoChase = true;
        public static double CalmOrderFightFar = 64, CalmOrderFightRest = 3.0;   // an attack on the way of his order: never this far from its way; then it walks on this long
        /// <summary>A unit on the player's order: steps aside that follow one another (each shell re-aims the step under way, as before) end
        /// this long after the first began, or this far from where it left its way: the step under way is finished, then it is back on
        /// his order.</summary>
        public static double CalmOrderAsideTime = 4.0, CalmOrderAsideFar = 64;
        /// <summary>Statistics (checks): steps aside not taken (vehicles; robots by the rest; robots that shoot first; Toughs and Snipers
        /// that stand), attacks on the way ended because the target left the range or the unit its way.</summary>
        public static int CalmOrderAsidesHeld, CalmDodgesEnded, CalmDodgesHeld, CalmRobotDodgesHeld, CalmShootsFirst, CalmStoodFirm, CalmChasesEnded;
    }

    public partial class ZObject
    {
        /// <summary>A/B of the headless runner only (the game never sets it): the teams the fight rules apply to, one bit per team; -1 = all.</summary>
        internal static int CalmTeams = -1;
        bool CalmFightOn => ZWorld.CalmMoveDeviation && (CalmTeams < 0 || ((CalmTeams >> (int)Owner) & 1) != 0);

        /// <summary>A unit of a player's team that still holds an order the player gave (any waypoint of its list).</summary>
        public bool PlayerOrderHeld
        {
            get
            {
                if (World == null || Owner == Team.Neutral || Waypoints.Count == 0 || !World.IsHumanTeam(Owner)) return false;
                for (int i = 0; i < Waypoints.Count; i++) if (Waypoints[i].playerGiven) return true;
                return false;
            }
        }

        /// <summary>A Tough or a Sniper on foot, the switch on: it never steps aside, it stands and fires.</summary>
        public bool CalmStandsFirm => ZWorld.CalmMoveDeviation && ZWorld.CalmStandFirm && IsRobot && (Type == "tough" || Type == "sniper");

        /// <summary>DodgeMissile, after every reason the rules already have not to step aside and before its random draws: not now.</summary>
        bool CalmHoldsDodge(double timeTillExplode)
        {
            if (!CalmFightOn) return false;
            double now = World.Time; var c = Calm;
            bool dodging = Waypoints.Count > 0 && Waypoints[0].mode == WpMode.Dodge;
            if (IsRobot)
            {
                if (ZWorld.CalmStandFirm && (Type == "tough" || Type == "sniper")) { ZWorld.CalmStoodFirm++; return true; }
                if (ZWorld.CalmRobotDodgeRest > 0)
                {
                    var q = (IsMinion && Leader != null ? Leader : this).Calm;             // the squad's state is kept by its leader
                    if (now < q.dodgeNext) { ZWorld.CalmRobotDodgesHeld++; return true; }
                    if (ZWorld.CalmShootFirst > 0 && (ZWorld.CalmShootFirst > 1 || q.dodgeStart > -50) && q.lastShot <= q.dodgeStart && ElectroNearestInRange() != null) { ZWorld.CalmShootsFirst++; return true; }
                    q.dodgeStart = now; q.dodgeNext = now + ZWorld.CalmRobotDodgeRest; c.dodgeOver = now + timeTillExplode;
                }
            }
            else if (ZWorld.CalmVehicleArbiter && !PlayerOrderHeld)
            {
                if ((dodging && now - c.dodgeStart < ZWorld.CalmDodgeHold) || (!dodging && now < c.dodgeNext) || (duel != null && duel.active && now - duel.start < ZWorld.CalmManoeuvreHold))
                { ZWorld.CalmDodgesHeld++; return true; }
                c.dodgeStart = now; c.dodgeNext = now + ZWorld.CalmDodgeRest;
            }
            // a unit on the player's order: steps aside one after the other do not carry it away from its way
            if (dodging && PlayerOrderHeld)
            {
                double dx = CenterX - c.leftX, dy = CenterY - c.leftY;
                if (now - c.leftAt >= ZWorld.CalmOrderAsideTime || dx * dx + dy * dy >= ZWorld.CalmOrderAsideFar * ZWorld.CalmOrderAsideFar) { ZWorld.CalmOrderAsidesHeld++; return true; }
            }
            if (!dodging) { c.leftAt = now; c.leftX = CenterX; c.leftY = CenterY; }
            return false;
        }

        /// <summary>ProcessDodgeWP, only with ZWorld.CalmDodgeEnds (not shipped: off): the shell or grenade this robot stepped aside from
        /// has gone off: the step aside ends here (as shipped, and before: it walks on to its point, up to half as far again).</summary>
        bool CalmDodgeOver()
        {
            if (!CalmFightOn || !ZWorld.CalmDodgeEnds || !IsRobot || World.Time < Calm.dodgeOver + ZWorld.CalmDodgeEndWait) return false;
            ZWorld.CalmDodgesEnded++;
            return true;
        }

                                                                                                                                                      
        void CalmShot(double time)
        {
            if (!ZWorld.CalmMoveDeviation || !IsRobot) return;
            (IsMinion && Leader != null ? Leader : this).Calm.lastShot = time;
        }

                                                                                                                                         
                                                               
        bool CalmKeepsOrder()
        {
            if (!ZWorld.CalmMoveDeviation || !ZWorld.CalmOrderNoChase || World == null || Owner == Team.Neutral || !World.IsHumanTeam(Owner)) return false;
            bool held = false;
            for (int i = 0; i < Waypoints.Count; i++) if (Waypoints[i].playerGiven) { if (Waypoints[i].fightOnWay) return false; held = true; }
            return held;
        }

        /// <summary>CheckAttackTo (the attack on the way of an attack-move), for each enemy it would choose from: on the player's order
        /// only an enemy the unit can hit from where it stands on its way (inside its attack range, a clear line). So it stops on its
        /// way and fires; it does not walk towards an enemy that is only near (before: attack range + 40 px).</summary>
        bool CalmMayFight(ZObject o)
        {
            if (!CalmKeepsOrder()) return true;
            return World.Time >= Calm.noFightUntil && WithinAttackRadius(o);
        }

        /// <summary>ProcessAttackWP, an attack on the way in front of the player's order (not an attack he ordered, not a rock in the way):
        /// it ends, and the order goes on, the moment the target is out of the unit's range (no chase), or the unit is more than
        /// CalmOrderFightFar px from where it left its way (a vehicle's duel manoeuvres); after the second it walks on for
        /// CalmOrderFightRest s before it may stop to fight again.</summary>
        bool CalmNoChase(ZObject t)
        {
            if (t == null || !t.IsUnit || Waypoints[0].playerGiven || !CalmKeepsOrder()) return false;
            var c = Calm; double now = World.Time;
            if (c.fightRef != t.Id || now - c.fightSeen > 0.05) { c.fightRef = t.Id; c.fightX = CenterX; c.fightY = CenterY; }
            c.fightSeen = now;
            double dx = CenterX - c.fightX, dy = CenterY - c.fightY;
            bool far = dx * dx + dy * dy > ZWorld.CalmOrderFightFar * ZWorld.CalmOrderFightFar;
            if (!far && WithinAttackRadius(t)) return false;
            if (far) c.noFightUntil = now + ZWorld.CalmOrderFightRest;
            c.fightRef = -1; ZWorld.CalmChasesEnded++;
            return true;
        }
    }
}
