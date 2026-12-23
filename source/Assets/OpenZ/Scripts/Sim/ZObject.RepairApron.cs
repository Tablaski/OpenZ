namespace OpenZ.Sim
{
                 
                                                                                                                                          
                                                                                                                                              
                                                                                                                                        
                                                                                                                                       
                                                                                                                                           
                                                                                                                                          
                                                                                                                                          
                                                                                           
                  
    public partial class ZObject
    {
                                                                                     
        public static int RepairApronStops;

                                                                                                                                              
                                                                                                                                          
                                                                                               
                                                                                                                                                  
                                                                                                                                              
                                                                                                                                                
                                                                                                                                    
        public static readonly string[] RepairApronKinds = { "heavy", "missile_launcher", "jeep", "light", "medium", "apc", "crane", ZMTank.Type };                                                                                                                

        /// <summary>This vehicle is repaired on the apron at the door (the switch on, DV62 on, a big tank or a kind of RepairApronKinds).</summary>
        public static bool RepairApronFor(ZObject u) => u != null && ZWorld.RepairApronDeviation && ZWorld.RepairInPlaceDeviation && u.Kind == ZKind.Vehicle && !u.IsShuttle
                                                        && (ZBigTanks.Is(u.Type) || System.Array.IndexOf(RepairApronKinds, u.Type) >= 0);

                                                                                                                                                                 
        void RepairApronPoint(ZObject t, ref int cx, ref int cy)
        {
            if (!RepairApronFor(this) || !t.GetRepairEntrance(out int ex, out int ey)) return;
            AlignServiceStop(ref ex, ref ey);
            cx = ex; cy = ey; RepairApronStops++;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>1.6 kit repair16_station: the big tanks are repaired on the apron at the station's door (Sim/ZObject.RepairApron.cs).</summary>
        public static bool RepairApronDeviation = false;
    }
}
