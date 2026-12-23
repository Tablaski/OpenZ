namespace OpenZ.Sim
{
                 
                                                                                                                  
                                                                                                                                            
                                                                                                                             
                                                                                                                                   
                                                                                                                                  
                                                                                                                                   
                                                                                                                                   
                                                                                                                               
                                                                                                             
                                                                                                                                       
                                                                                                                                      
                                                                                                                                  
                                                                                                                                   
                                                                                                                                   
                                                                                                                                
                                                                
                                                                                                                                  
                                            
                  
    public sealed partial class ZWorld
    {
                                                                                                                            
        public static bool RuinNoBuildDeviation = true;
                                                                                                                                    
                                                                                                                          
        public static bool FactoryAutoRebuild = true;
                                                                                                                                       
                                                                                                                     
        public static bool RuinReviveDefault = false;

        /// <summary>DV155 statistics (checks): production starts / queue entries refused on a ruin, rebuilt producers emptied, factory
        /// rebuilds switched off (FactoryAutoRebuild false).</summary>
        public static int RuinStartsRefused, RuinRevivedEmpty, RuinRebuildsOff;

                                                                                                                                         
        void RuinRebuildRule(ZObject o)
        {
            if (!RuinNoBuildDeviation || FactoryAutoRebuild || !o.IsProducer || o.IsFort) return;
            o.DoAutoRepair = false; RuinRebuildsOff++;
        }

        /// <summary>AutoRepair, before the health comes back: whatever was left on the ruin goes (nothing in progress, empty queue).
        /// Only a destroyed one: AutoRepair is also the crane's DV61 mend of a damaged building that still stands (ZObject.Buildings.cs,
        /// Stage.ExitBuilding: DoAutoRepair with NextAutoRepairTime 0), and that factory keeps its build and its queue. True = it was a ruin.</summary>
        bool RuinRevives(ZObject o)
        {
            if (!o.Destroyed) return false;
            if (!RuinNoBuildDeviation || !o.IsProducer) return true;
            if (o.Building || o.CurUnit != null || o.Queue.Count > 0) RuinRevivedEmpty++;
            o.StopBuildingProduction();
            return true;
        }

                                                                                                                                            
        void RuinRevived(ZObject o)
        {
            if (!RuinNoBuildDeviation || !RuinReviveDefault || !o.IsProducer || o.Owner == Team.Neutral) return;
            if (o.SetBuildingDefaultProduction()) Emit(ZEventType.ProductionChanged, o);
        }
    }
}
