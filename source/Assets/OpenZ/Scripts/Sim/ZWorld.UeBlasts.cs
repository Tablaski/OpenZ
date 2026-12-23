using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                        
                                                                                                                                    
                                                                                                                                          
                                                                                                                                      
                                                                                                                                      
                                                                                                             
                                                                                                                                         
                                                                                       
                  
    public sealed partial class ZWorld
    {
        /// <summary>Checks: the test blasts queued so far in this world.</summary>
        public int PlaygroundBlasts;

        /// <summary>One neutral blast at (x, y) px: radiusPx (8 px a metre), damage = the HP at its centre, bursting in the
        /// afterTicks-th rule tick from now (1 = the next tick).</summary>
        public void PlaygroundBlast(int x, int y, int radiusPx, int damage, int afterTicks)
        {
            if (radiusPx <= 0 || damage <= 0) return;
            if (afterTicks < 1) afterTicks = 1;
            if (damage > ZConst.MAX_UNIT_HEALTH) damage = ZConst.MAX_UNIT_HEALTH;
            missiles.Add(new ZMissile { x = x, y = y, radius = radiusPx, damage = damage, team = Team.Neutral, explodeTime = Time + (afterTicks - 0.5) * ZConst.TICK });
            PlaygroundBlasts++;
        }
    }
}
