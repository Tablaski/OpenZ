                                                                                                                                     
                                                                                                                                     
                                                                                                                               
                                                                                                                                   
                                            
  
                                                                                                                                    
                                                                                                                                
                                                                                                                       
                       
                      
                                                                                                                                     
                                                                                                                                   
                                                                                                                                    
                                                                                                                                    
                                                                                                                                  
                                                                                                                                     
                                                                                                                                 
                                                                                                                                      
                                                                                                                                     
                                                                                                                                 
                                                  
using UnityEngine;

namespace OpenZ
{
    public static class OzLowPicture
    {
        public const string Label = "3D PICTURE", Pref = "oz_lite_picture";
        public const string Tip = "3D PICTURE|Works on GRAPHICS QUALITY LOW. Sharp (default). Soft and Softest draw the battlefield with fewer pixels so slow graphics chips keep up; the battlefield looks softer. Menus and text stay sharp. Units and rules never change.|";
        public static readonly string[] Names = { "SHARP", "SOFT", "SOFTEST" };
        /// <summary>LOW's pixel budget per step (SHARP = OzLowScale's own, unchanged).</summary>
        public static readonly int[] BudgetW = { OzLowScale.BudgetW, 1024, 800 }, BudgetH = { OzLowScale.BudgetH, 576, 450 };
        /// <summary>The lowest render scale of SOFT and SOFTEST (SHARP keeps OzLowScale.MinScale): 800x450 still fits a 3840x2160 screen.</summary>
        public const float SoftMinScale = 0.2f;
        public const int Sharp = 0, Soft = 1, Softest = 2;

        static int v = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { v = -1; }

        /// <summary>The saved step: 0 SHARP (default), 1 SOFT, 2 SOFTEST (read once, the same pattern as the other lightest rows).</summary>
        public static int Value
        {
            get { if (v < 0) { int s = PlayerPrefs.GetInt(Pref, 0); v = s >= 1 && s <= 2 ? s : 0; } return v; }
            set
            {
                v = value == 1 || value == 2 ? value : 0; PlayerPrefs.SetInt(Pref, v); PlayerPrefs.Save();
                if (!(OzLowScale.Live && OzLowScale.OnLow))                                              // on LOW OzLowScale's own line names the change (the next frame)
                    Debug.Log($"[OpenZ Quality] LOW: 3D PICTURE {Names[v]} saved ({Pref} {v}); it works while GRAPHICS QUALITY is LOW (now {OzQuality.Names[Mathf.Clamp(OzQuality.Level, 0, 2)]})");
            }
        }
        public static string Name => Names[Value];
        /// <summary>The row's arrows: SHARP -> SOFT -> SOFTEST -> SHARP (dir &lt; 0 the other way).</summary>
        public static void Step(int dir) => Value = (Value + (dir < 0 ? 2 : 1)) % 3;
        /// <summary>Read the saved value again (OzSlowChipStart after it set the row back, the checks).</summary>
        public static void Reload() { v = -1; }

        /// <summary>The pixel budget of a step.</summary>
        public static long Budget(int step) { int s = Mathf.Clamp(step, 0, 2); return (long)BudgetW[s] * BudgetH[s]; }
        public static string BudgetName(int step) { int s = Mathf.Clamp(step, 0, 2); return BudgetW[s] + "x" + BudgetH[s]; }

        /// <summary>The row is built in OPTIONS (not in the Mac player: OzMacPerf owns the scale there).</summary>
        public static bool InOptions => Shown(Application.platform);
        public static bool Shown(RuntimePlatform p) => p != RuntimePlatform.OSXPlayer;
    }
}
