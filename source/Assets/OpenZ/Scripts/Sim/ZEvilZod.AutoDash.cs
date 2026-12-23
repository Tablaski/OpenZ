using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                                         
                                                                                                                                                                 
                            
                                                                                                                                                   
                                                                                                                                                               
                                                                                                                                                                              
                                                                                                                                                                    
                                                                                                                                                                      
                                                                                      
                                                                                                                                                                  
                                                                                                                                                                     
                                                                                 
               
                                                                                                                                                                           
                                                                                                                                                                  
                                                                                                                                                                
                                                                                                                                                                    
                                                                                                                                                                    
                                                                                                                                                            
                  
    public static class ZEvilAutoDash
    {
        /// <summary>He counts as under attack while the last enemy hit on him is at most this old (s, sim time).</summary>
        public const double UnderFireSec = 2.0;
    }

    public partial class ZObject
    {
        long evilAutoNextTry;
        /// <summary>Checks: the auto dashes this EvilZod started.</summary>
        public int EvilAutoDashes { get; private set; }

        /// <summary>EvilStep, no dash running: true = an auto dash started this tick (its windup holds him from this tick on).</summary>
        bool EvilAutoDash(double time, long now)
        {
            if (!ZWorld.EvilAutoDashDeviation || evilDashReady != 0 || now < evilAutoNextTry) return false;
            if (time - LastEnemyHit > ZEvilAutoDash.UnderFireSec || EvilGuarding || HoldPosition || KillAt >= 0 || Stunned || !CanOverwriteWP()) return false;
            for (int i = 0; i < Waypoints.Count; i++) if (Waypoints[i].playerGiven) return false;       // a player order runs: it wins (DV16)
            evilAutoNextTry = now + ZEvilZod.RetryTicks;
            var t = EvilAutoTarget();
            if (t == null || !EvilDashAllowed(t, now) || !EvilDashPlan(t, out int lx, out int ly)) return false;
            if (Waypoints.Count == 0 || Waypoints[0].mode != WpMode.Attack || Waypoints[0].refId != t.Id)
                Waypoints.Insert(0, new ZWaypoint { mode = WpMode.Attack, refId = t.Id, x = t.CenterX, y = t.CenterY });
            UpdatedWaypoints = true;
            EvilDashBegin(t, lx, ly, now, true);
            EvilHold(time);
            EvilAutoDashes++; World.EvilAutoDashes++;
            return true;
        }

        /// <summary>The nearest enemy unit on the ground he can attack, inside the dash range, with a clear line and no barrier; null when an enemy he can attack
        /// stands in his shot range (he fires at it) or nobody is there. Object order, whole px.</summary>
        ZObject EvilAutoTarget()
        {
            ZObject best = null; long bestD2 = long.MaxValue, reach2 = (long)ZEvilZod.DashRangePx * ZEvilZod.DashRangePx;
            foreach (var o in World.UnitObjects)
            {
                if (o == this || o.Owner == Team.Neutral || o.Owner == Owner || o.Destroyed || o.KillAt >= 0 || !CanAttackObject(o)) continue;
                long dx = o.CenterX - CenterX, dy = o.CenterY - CenterY, d2 = dx * dx + dy * dy;
                if (d2 > reach2) continue;
                if (WithinAttackRadius(o)) return null;                                        // an enemy in his range: he stands and fires (the passive engage)
                if (o.ShuttleAirborne || d2 >= bestD2) continue;
                if (!World.Sight.Clear(this, o) || World.EngageBarrierBetween(CenterX, CenterY, o.CenterX, o.CenterY)) continue;
                best = o; bestD2 = d2;
            }
            return best;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>1.4 DV161 round 3 switch: EvilZod's auto dash (Sim/ZEvilZod.AutoDash.cs). On by default, the game never sets it; nothing happens without an EvilZod.</summary>
        public static bool EvilAutoDashDeviation = true;
        /// <summary>1.4 statistics of this world (checks): auto dashes started (they count in EvilDashes too).</summary>
        public int EvilAutoDashes;
    }
}
