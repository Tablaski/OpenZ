namespace OpenZ.Sim
{
                 
                                                                                                                                            
                                                                                               
                                                                                                                                             
                                                                                                                                             
                                                                                                                                           
                                                                                                                                             
                                                                                                                             
                                                                                                                                           
                                                                                                                                     
                                                                                                                                        
                                                                                                                                        
                                                                                                                                     
                                                                                                                                  
                  
    public sealed partial class ZWorld
    {
                                                                                                                                                  
        public const double CpuBuildFasterScale = 0.9;
        readonly bool[] cpuBuildFaster = new bool[3];                                         // Neutral, Red, Blue; all false = Zod
                                                                                                                                                    
        public int CpuBuildFasterRecalcs { get; private set; }

                                                                                                                            
        public bool CpuBuildFaster(Team t) { int i = (int)t; return i > 0 && i < cpuBuildFaster.Length && cpuBuildFaster[i]; }

        /// <summary>DV175: one side on or off; a change recalculates the running item of every producer of that side (from its start).</summary>
        public void SetCpuBuildFaster(Team t, bool on)
        {
            int i = (int)t;
            if (i <= 0 || i >= cpuBuildFaster.Length || cpuBuildFaster[i] == on) return;
            cpuBuildFaster[i] = on;
            foreach (var b in Objects)
                if (b.Owner == t && b.IsProducer && b.CurUnit != null) { b.RecalcBuildTime(); CpuBuildFasterRecalcs++; }
        }

        /// <summary>DV175, View/ZGame.cs: on = the difficulty asks for it (MAYHEM). Only a match of a human against the computer (exactly one
        /// side the computer's): that side builds faster, the human's never; anything else (on false, both or no side the computer's): none.</summary>
        public void SetCpuBuildFaster(bool on, Team human, bool blueCpu, bool redCpu)
        {
            bool vsCpu = on && blueCpu != redCpu;
            SetCpuBuildFaster(Team.Red, vsCpu && redCpu && human != Team.Red);
            SetCpuBuildFaster(Team.Blue, vsCpu && blueCpu && human != Team.Blue);
        }
    }
}
