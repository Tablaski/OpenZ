namespace OpenZ.Sim
{
                 
                                                                                                                                                
                                                                                                                   
                                                                                                                                          
                                                                                                                                                 
                                                                                                                                                
                                                                                                                                                 
                                                  
                                                                                                                                               
                                                                                                                                               
                                                                                                                                                
                                                                                                                                        
                                                                                                                        
                                                                                                                                              
                                                                                                               
                                                                                                                                              
                                                                                                                                           
                                                                                                                     
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV176 switch (code switch; View/ZGame.cs: on at every start, off in 'Zod exact'; headless default off, as DV171 / DV173: kit
        /// u2_followups). Off = as before: EXIT DRIVER leaves the others' targets and orders on the emptied vehicle, a shot-out crew keeps Zod's
        /// clean-up (with DV81's human queued orders).</summary>
        public static bool EmptiedTargetsDeviation = false;

        /// <summary>Checks only (never read by a rule): targets dropped by the EXIT, attack waypoints dropped by the EXIT, queued attack waypoints
        /// of the computer's teams dropped after a shot-out crew (all worlds since the program started).</summary>
        public static int EmptiedTargetsDropped, EmptiedOrdersDropped, EmptiedQueuedDropped;

                                                                                                                                                   
                                                                                                                                               
                                                                                                      
        void DropAttacksOnEmptied(ZObject v, bool exit)
        {
            if (!EmptiedTargetsDeviation || v == null) return;
            for (int k = 0; k < Objects.Count; k++)
            {
                var o = Objects[k];
                if (o == v) continue;
                o.DropShotsOnEmptied(v, Time);                                                   // u2_followups: a fort gun committed to it and a heavy's loaded second shell at it drop it too (Sim/ZWorld.DropEmptiedShots.cs)
                if (exit && o.AttackObject == v) { o.Disengage(); EmptiedTargetsDropped++; }
                int from = exit ? 0 : 1;
                bool firstGone = false;
                for (int i = o.Waypoints.Count - 1; i >= from; i--)
                {
                    var q = o.Waypoints[i];
                    if ((q.mode != WpMode.Attack && q.mode != WpMode.Agro) || q.refId != v.Id) continue;
                    o.Waypoints.RemoveAt(i);
                    if (i == 0) firstGone = true;
                    if (exit) EmptiedOrdersDropped++; else EmptiedQueuedDropped++;
                }
                if (firstGone) o.StopMove();
            }
        }
    }
}
