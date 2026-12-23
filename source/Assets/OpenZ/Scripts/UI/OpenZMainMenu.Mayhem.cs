                                                                                                         
using System.Text;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                              
                                                                                                                                                
                                                                                                                                             
                                                                                                                                              
                                                                                                                             
                  
    public partial class OpenZMainMenu
    {
        /// <summary>The C key on the battlefield screen: the next difficulty (EASY, MEDIUM, HARD, MAYHEM, EASY), with the tab sound.</summary>
        void DifficultyKey() { SetDifficulty(OpenZDifficulty.Next(OpenZDifficulty.Choice)); Sfx("ui_tab_switch"); }

                                                                                                                               
                                                                        
        public void ProofDifficultyKey() => DifficultyKey();
                                                                                                                                   
        public string ProofDifficultyLit => Lit(("CpuEasy", cpuEasy), ("CpuMedium", cpuMedium), ("CpuAi2026", cpuAi2026), ("CpuHard", cpuNormal), ("CpuMayhem", cpuMayhem));
        /// <summary>The OPTIONS row's lit button(s) by name.</summary>
        public string ProofOptDifficultyLit => Lit(("OptEasy", optEasy), ("OptMedium", optMedium), ("OptAi2026", optAi2026), ("OptHard", optNormal), ("OptMayhem", optMayhem));
        /// <summary>The DIFFICULTY block's hint as shown.</summary>
        public string ProofDifficultyHint => cpuHint != null ? cpuHint.text : "";
                                                                                                                                                                           
        public RectTransform ProofDifficultyButton(int i)
        {
            if (!OzAi2026.Offered && i >= 2) i++;                                                                                            
            var b = i == 0 ? cpuEasy : i == 1 ? cpuMedium : i == 2 ? cpuAi2026 : i == 3 ? cpuNormal : i == 4 ? cpuMayhem : null;
            return b != null ? b.Rt : null;
        }

        static string Lit(params (string name, HudButton b)[] bs)
        {
            var s = new StringBuilder();
            foreach (var (n, b) in bs) if (b != null && b.Selected) { if (s.Length > 0) s.Append(" + "); s.Append(n); }
            return s.ToString();
        }
    }
}
