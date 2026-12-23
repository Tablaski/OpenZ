namespace OpenZ.Sim
{
                 
                                                                                                                                     
                                                                                                                                     
                                                                                                                                    
                                                                                                                                      
                                                                  
                                                                                                                                 
                            
                                                                                                                               
                                                                                                                                  
                                                                                                                                         
                                                                                                                                        
                                                                                                                           
                                                                                               
                                                                                                                                    
                                                                                                                                         
                                                                                                                                      
                                                                                                                                    
                                                                                        
               
                                                                                                                                        
                                                                                                                                        
                                                                                                                  
                  
    public sealed partial class ZBot
    {
        /// <summary>DV115: game seconds before the first heavy tank / missile launcher pick (8:00, the strike groups' line too).</summary>
        public const double HEAVY_FROM = 480;
        /// <summary>DV115: of every this many vehicles a producer starts from 8:00 on, the first is a heavy tank or a missile launcher.</summary>
        public const int HEAVY_EVERY = 3;
                                                                                                                                          
                                                        
        public const int MIX_EVERY = 2;
        /// <summary>DV115: the robot squads of the mix, in turn.</summary>
        public static readonly string[] MixRotation = { "tough", "psycho", "sniper" };

        static bool MixVehicle(string t) => t == "medium" || t == "light" || t == "jeep";
        static bool MixRobot(string t) => t == "pyro" || t == "tough" || t == "sniper" || t == "psycho" || t == "grunt";

                                                                                                                                       
                                  
        public string HeavyPick(ZObject b, string zodPick)
        {
            if (!ZWorld.BotHeavyDeviation || !MixVehicle(zodPick) || W.Time + TIME_EPS < HEAVY_FROM) return zodPick;
            if (b.Building && b.CurUnit == zodPick && b.BInit + TIME_EPS < HEAVY_FROM) return zodPick;       // the one in the making at 8:00 is finished first
            if (b.BotLateVehicles % HEAVY_EVERY != 0) return zodPick;
            bool heavy = ZBuildLists.InList(b, "heavy"), mlrs = ZBuildLists.InList(b, "missile_launcher");
            if (heavy && mlrs) return (b.BotLateVehicles / HEAVY_EVERY) % 2 == 0 ? "heavy" : "missile_launcher";
            return heavy ? "heavy" : mlrs ? "missile_launcher" : zodPick;
        }

                                                                                                                                     
                                  
        public string RobotMixPick(ZObject b, string zodPick)
        {
            if (!ZWorld.BotHeavyDeviation || !MixRobot(zodPick)) return zodPick;
            if (b.BotMixRobots % MIX_EVERY != MIX_EVERY - 1) return zodPick;
            int turn = b.BotMixRobots / MIX_EVERY;
            for (int i = 0; i < MixRotation.Length; i++)
            {
                string t = MixRotation[(turn + i) % MixRotation.Length];
                if (ZBuildLists.InList(b, t)) return t;
            }
            return zodPick;
        }
    }

    public partial class ZObject
    {
                                                                                                                                               
                               
        public int BotLateVehicles;
                                                                                                                        
        public int BotMixRobots;
    }

    public sealed partial class ZWorld
    {
                                                                                                                                   
                                                                                
        public static bool BotHeavyDeviation = false;

                                                                                                                                     
        void BotMixNoteBuilt(ZObject b, string type)
        {
            if (type == ZElectro.Type || type == "laser") return;
            if (ZBuildLists.IsRobot(type)) b.BotMixRobots++;
            else if (b.BInit + 1e-6 >= ZBot.HEAVY_FROM) b.BotLateVehicles++;                        // BInit: the start of the build that just finished
        }
    }
}
