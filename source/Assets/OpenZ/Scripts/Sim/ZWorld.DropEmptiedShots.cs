namespace OpenZ.Sim
{
                 
                                                                                                                                                  
                                                                                                                                              
                                                                                                                     
                            
                                                                                                                                               
                                                                                                                                           
                                                                  
                                                                                                                                               
                                                                                                                                        
               
                                                                                                                                          
                                                                                                                                                
                                                                                                                                                
                                                                                                                                              
                                                                                                                   
                  
    public sealed partial class ZWorld
    {
        /// <summary>Checks only (never read by a rule): fort guns that dropped an emptied vehicle (committed ones of them), heavy tanks' second
        /// shells at an emptied vehicle not fired (all worlds since the program started).</summary>
        public static int EmptiedFortDropped, EmptiedFortCommitDropped, EmptiedSecondDropped;
    }

    public partial class ZObject
    {
        /// <summary>DV176 (u2_followups): vehicle v was emptied in this tick (ZWorld.DropAttacksOnEmptied, the rule on): this unit's fort gun or
        /// loaded heavy second shell drops it.</summary>
        internal void DropShotsOnEmptied(ZObject v, double time)
        {
            if (v == null) return;
            if (FortGunTarget == v)
            {
                if (FortGunCommitted) ZWorld.EmptiedFortCommitDropped++;
                FortGunTarget = null; FortGunCommitted = false; fortGunScan = time;                       // as the gun does itself for a target gone before it committed (ZObject.FortGun.cs)
                ZWorld.EmptiedFortDropped++;
            }
            if (hpSecondAt >= 0 && hpTargetId == v.Id) { hpSecondAt = -1; ZWorld.EmptiedSecondDropped++; }
        }
    }
}
