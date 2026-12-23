                                                                                    
                                                                                                                           
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                               
                                                                                                                                        
                                                                                                                                    
                                                                                                                                             
                                                                                                                                            
                                                                                                                                       
                                                                                                                                            
                                                              
                                                                                                                                          
                                                                                                                                            
                                                                                                                                             
                                                                                                                                        
                                                                                                                                       
                                                                                                                                  
                                                                                                         
                  
    public sealed class OzUeDriverTab : MonoBehaviour
    {
        public const string Label = "EXIT DRIVER";

        public static OzUeDriverTab I { get; private set; }
                                                                                                                                      
        public static int Builds, Shows, Clicks, Refused;

        /// <summary>The card's button (null until the STATS box is built): checks click its rect.</summary>
        public HudButton Button { get { var ins = Inspector; return ins != null ? ins.ExitButton : null; } }

                                                                                                        
        internal static OzUeInspector Inspector { get { var r = OzUeStatsRoot.I; return r != null && r.Shell != null ? r.Shell.Inspector : null; } }

        // ------------------------------------------------------------------------------------------------ install: the playground only
        static bool hooked;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoInstall()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => TryInstall(); }
            TryInstall();
        }

        static void TryInstall()
        {
            var ed = OzUnitEditor.I;                                                                     // set in its Awake (only with a world: else the editor stays off)
            if (!ed || !OzUnitEditor.IsPlayground(ed.gameObject.scene) || ed.GetComponent<OzUeDriverTab>()) return;
            ed.gameObject.AddComponent<OzUeDriverTab>();
        }

        void Awake() { I = this; Shows = Clicks = Refused = 0; }

        void OnDestroy() { if (I == this) I = null; }

        // ------------------------------------------------------------------------------------------------ every frame, after the HUD's Update
        void LateUpdate()
        {
            var hud = OpenZHud.I;
            if (!hud || !hud.Root || !OzUnitEditor.UiBuilt) return;
            var ins = Inspector;
            if (ins != null) ins.TickExit(hud);
        }

                                                                                                                                       
                                                                                                                                          
        public static bool CardWants(OpenZHud hud)
        {
            if (!hud || !hud.DriverTabShown || OzUePick.Kind != UeInspect.Unit) return false;
            var o = OzUePick.Inspected;
            if (o == null || !hud.DriverTabOf(o)) return false;
            foreach (var p in OzUePick.Picked) if (p == o) return true;
            return false;
        }

        /// <summary>The game's tab tooltip (title|text|keycap) as the editor's side tip (title|text).</summary>
        public static string SideTip(string game)
        {
            if (string.IsNullOrEmpty(game)) return "";
            var parts = game.Split('|');
            return parts.Length >= 2 ? parts[0] + "|" + parts[1] : parts[0];
        }

                                                                                                                                                   
        internal static void Click()
        {
            Clicks++;
            var hud = OpenZHud.I;
            bool any = hud && hud.ExitDrivers();
            if (!any) { Refused++; AudioDirector.UI("ui_order_invalid"); }
            Debug.Log("[OpenZ UnitEditor] EXIT DRIVER clicked in the picked-unit card: " + (any ? "the driver gets out" : "nobody could get out (the refusal blip)"));
        }
    }
}
