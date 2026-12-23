                                                                                                                                          
                                                                                                                                                  
                                                                                                                       
namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                                                 
                                                                                                                         
                                                                                                                                                
                                                                                                                                                
                                                                                                                                            
                                                                                                                                            
                                                                                                                                         
                                                                        
                  
    public partial class PlacementPop
    {
        public static bool FillPopOn = true;
                                                                                                            
        public static int FillPops, FillPopsShared;

        /// <summary>OzVehicleColourFill.Begin: a fill has just started on this vehicle / gun.</summary>
        public static void FillPop(UnitView v)
        {
            if (!FillPopOn || !v || v.Dying || v.Obj == null || v.Obj.IsShuttle) return;
            var t = v.transform;
            for (int i = 0; i < jobs.Count; i++) if (jobs[i].t == t) { FillPopsShared++; return; }   // the snipe's jolt (or this fill's) already runs
            if (StartPop(t, JoltStart, JoltPeak, JoltUnder, JoltDuration, false) != null) FillPops++;
        }
    }
}
