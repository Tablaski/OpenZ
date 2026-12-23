using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                  
                                                                                                                                          
                                                                                                                                           
                                                                                                                               
                                                                                                                                         
                                                                                                                                         
                                                                                                                                         
                                                                                                                                       
                                                                                                                                        
                                                                                                                                 
                                                                                             
                  
    public static partial class OzFactoryReminder
    {
                                                                                                                                                 
        public static bool CapturedChoiceCounts = true;
                                                                                                                             
        public static int KeptChoice;

                                                                                                                                       
        public static string DefaultUnit(ZObject b)
        {
            if (b == null) return null;
            var list = ZBuildLists.For(b);
            return list.Count > 0 ? list[0] : null;
        }

        /// <summary>It runs its default production: the default unit with nothing queued (Zod's own queue rule keeps one repeat copy of
        /// it), or nothing at all (stopped: he has to choose).</summary>
        public static bool OnDefaultProduction(ZObject b)
        {
            if (b == null || b.CurUnit == null) return true;
            if (b.CurUnit != DefaultUnit(b)) return false;
            int q = b.Queue.Count;
            return q == 0 || (q == 1 && !ZWorld.FifoQueueDeviation && b.Queue[0] == b.CurUnit);
        }

        /// <summary>Watch, on a capture by him: does it get the mark?</summary>
        static bool TakenOnDefault(ZObject b) => !CapturedChoiceCounts || OnDefaultProduction(b);
    }
}
