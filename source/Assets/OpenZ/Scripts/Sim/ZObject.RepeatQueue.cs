namespace OpenZ.Sim
{
                 
                                                                                                                                      
                                                                                                                                    
                                                                                                                                      
                                                                                                                             
                            
                                                                                                                                                 
                                                                                                                                                     
                                                                                                                                              
                                                                                                                                         
                                                       
                                                                                                                                                
                                                                                                           
                                                                                                                                              
                                                                                                                                         
                                                                                                                          
                                                                                                                                               
                                                    
                                                                                                                                         
                                                                                                                                           
                                                   
               
                                                                                                                                         
                                                                                                                                            
                                                                                                                                             
                                                                                         
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV169 REPEAT QUEUE (off in the rule file; View/ZGame.cs turns it on at every start unless 'Zod exact').</summary>
        public static bool RepeatQueueDeviation = false;
        /// <summary>DV169 statistics (checks, Play log): units the rule sent back to the end of a queue.</summary>
        public int RepeatQueueTurns { get; internal set; }
                                                                                                                                     
        public int RepeatQueueSkips { get; internal set; }

                                                                                                                                          
                                                                                                     
        public bool SetBuildingRepeatQueue(Team team, ZObject b, bool on)
        {
            if (!RepeatQueueDeviation || !FifoQueueDeviation || !Owns(team, b) || !b.IsProducer) return false;
            b.RepeatQueue = on; Emit(ZEventType.ProductionChanged, b); return true;
        }
    }

    public partial class ZObject
    {
                                                                                                                                     
        public bool RepeatQueue;

        /// <summary>DV169, called first in ResetProduction's DV21 branch (a unit was just built): true = this rule made the step. The finished
        /// unit (CurUnit) goes to the end of the queue, then the front entry is started; an entry the building cannot build any more is
        /// skipped and dropped. False = the rule is off for this building: today's step runs unchanged.</summary>
        bool RepeatQueueStep()
        {
            if (!ZWorld.RepeatQueueDeviation || !RepeatQueue || CurUnit == null) return false;
            Queue.Add(CurUnit);
            World.RepeatQueueTurns++;
            StopBuildingProduction(false);
            while (Queue.Count > 0)
            {
                string next = Queue[0];
                Queue.RemoveAt(0);
                if (ZBuildLists.InList(this, next)) { SetBuildingProduction(next); return true; }
                World.RepeatQueueSkips++;
            }
            return true;
        }
    }
}
