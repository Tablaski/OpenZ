namespace OpenZ.Sim
{
                 
                                                                                                                                       
                                                                                                                
                                                                                                                                    
                                                                                                                                 
                                                                                                                                       
                                                                                                                                        
                                                                                                                                     
                                                                                                                                   
                                                                                                                                     
                                                                                                                                     
                                                                                                                                    
                                                                                                                      
                                                                                                          
                  
    public partial class ZObject
    {
        /// <summary>DV57: a light robot (grunt / psycho / laser) that fires while it walks, on this waypoint.</summary>
        public bool FiresOnMove
        {
            get
            {
                if (!ZWorld.FireOnMoveDeviation || Kind != ZKind.Robot || IsFortDefender) return false;
                if (Type != "grunt" && Type != "psycho" && Type != "laser") return false;
                if (Waypoints.Count == 0) return true;
                var m = Waypoints[0].mode;
                return m != WpMode.EnterFort && m != WpMode.CraneRepair && m != WpMode.UnitRepair;
            }
        }

                                                                                                             
        public int WalkShots { get; private set; }
        public int WalkHits { get; private set; }

        /// <summary>ProcessMove's step: Zod drops the target of every moving robot; a DV57 walker keeps it.</summary>
        void WalkDisengage()
        {
            if ((FiresOnMove || EvilGuarding) && AttackObject != null && !AttackObject.Destroyed) return;
            Disengage();
        }

        /// <summary>ProcessAttackDamage before the cooldown: a walking DV57 shooter whose target left its range drops it (true = no shot).</summary>
        bool WalkShotOutOfRange(ZObject t) => IsMoving && FiresOnMove && !WithinAttackRadius(t);

        /// <summary>DV57: a shot fired while walking (gun only, lower accuracy).</summary>
        bool WalkingShot => IsMoving && FiresOnMove;

        void NoteWalkShot(bool hit) { WalkShots++; if (hit) WalkHits++; ZWorld.WalkShotsTotal++; if (hit) ZWorld.WalkHitsTotal++; }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV57 fire on the move (see ZObject.FireOnMove.cs). PlayerPrefs oz_fire_on_move; ZGame sets it at every start.</summary>
        public static bool FireOnMoveDeviation = true;
        /// <summary>DV57: hit chance while walking, x Zod's damage_chance (veterans x1.10 first).</summary>
        public const double WalkHitFactor = 0.6;
                                                                                                                      
        public static int WalkShotsTotal, WalkHitsTotal;
    }
}
