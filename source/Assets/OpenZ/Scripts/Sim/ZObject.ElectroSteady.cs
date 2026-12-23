using System;

namespace OpenZ.Sim
{
                 
                                                                                                                      
                                                                                                                              
                                                                                                                      
                                                                                                                                
                                                                                                                             
                                                                                                                                   
                                                                                                                                    
                                                                                                                                  
                                                                                                                                
                                                                                                                       
                                                                                                                                   
                                                                                                                                   
                                                                                                                                  
                                                                                                                                    
                                                                                                                                  
                                                                                                                                                
                                                                                           
                                                                                                                       
                                                                                                                              
                                              
                  
    public partial class ZObject
    {
        /// <summary>DV83 applies to this unit: an Electrobot on foot, the switch on.</summary>
        public bool ElectroSteady => ZWorld.ElectroSteadyDeviation && IsElectrobot;

        bool elStood;

        /// <summary>DV83, ProcessServer in front of the waypoint step: true = he stands this tick (the waypoint step is skipped;
        /// the passive check and the weapon run as on every tick).</summary>
        bool ElectroStand()
        {
            if (!ElectroSteady) return false;
            if (ElectroStandNow()) { elStood = true; return true; }
            if (elStood) { elStood = false; if (Waypoints.Count > 0) SetVelocity(); }       // the bolt is out: on with the order from where he stands
            return false;
        }

        bool ElectroStandNow()
        {
            var wp = Waypoints[0];
            if (wp.mode == WpMode.ForceMove || wp.mode == WpMode.EnterFort || PathInBuildingStage) return false;
            bool agro = wp.mode == WpMode.Agro;
            if (!agro && elPhase == ElectroPhase.Recharging) return false;                  // an order goes on while he recharges
            if (wp.mode == WpMode.Attack || agro)
            {
                var own = World.Get(wp.refId);
                if (own != null && CanAttackObject(own) && WithinAttackRadius(own)) return false;   // its own target is in range: the waypoint stands and fires at it (Zod)
            }
            var t = AttackObject != null && CanAttackObject(AttackObject) && WithinAttackRadius(AttackObject) ? AttackObject : ElectroNearestInRange();
            if (t == null) return false;
            if (agro) KillWP(); else StopMove();                                            // an agro / help walk ends here: he stands and fights
            Engage(t);
            PS.lastProgress = World.Time; PS.stillX = double.NaN; PS.heldTicks = 0; PS.wait = ZPathWait.None;                                     
            World.ElectroStands++;
            return true;
        }

                                                                                                                     
                                                                                                                                     
                                                                                                                                              
        bool ElectroCloseIn(ZObject t)
        {
            if (!ElectroSteady || elPhase == ElectroPhase.Windup || t == null || !t.IsMoving) return false;
            double rx = t.CenterX - CenterX, ry = t.CenterY - CenterY;
            if (t.Dx * rx + t.Dy * ry <= 0) return false;                                   // standing still or coming nearer
            return Math.Sqrt(rx * rx + ry * ry) > RangeTo(t) - ZWorld.ElectroStandBand;
        }

        /// <summary>DV83: the nearest enemy unit he can hit from where he stands (range, clear line), ties by object order.</summary>
        ZObject ElectroNearestInRange()
        {
            ZObject best = null; double bd = double.MaxValue;
            foreach (var o in World.Objects)
            {
                if (!o.IsUnit || o.Destroyed || o.KillAt >= 0 || o.Owner == Team.Neutral || o.Owner == Owner || !CanAttackObject(o)) continue;
                double d = Dist(CenterX, CenterY, o.CenterX, o.CenterY);
                if (d >= bd || d > RangeTo(o) || !WithinAttackRadius(o)) continue;
                bd = d; best = o;
            }
            return best;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV83 switch (see ZObject.ElectroSteady.cs). The game turns it on at every start when the Electrobot is in
        /// the game; headless default off.</summary>
        public static bool ElectroSteadyDeviation = false;
        /// <summary>DV83: against an agro target that moves away he closes to this many px inside his range before he stands (a jeep
        /// covers 6 px in the 0.35 s windup, 10 px on a road).</summary>
        public const int ElectroStandBand = 12;
        /// <summary>DV83 statistics (checks): ticks an Electrobot of this world stood to fire in front of a waypoint.</summary>
        public int ElectroStands;
    }
}
