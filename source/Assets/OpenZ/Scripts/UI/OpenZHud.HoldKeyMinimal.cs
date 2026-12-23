                                                                                                                                          
                                                                      
using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{
                 
                                                                                                                                               
                                                                                                                                               
                                                                                                                                          
                                                                                                                                                 
                                                                                                                                            
                                                                                                                                            
                                                                                                                                         
                                                                                                                                  
                  
    public partial class OpenZHud
    {
        public static bool HoldKeyMinimalOn = true;
        /// <summary>Checks: MINIMAL UI flips made by the HOLD POSITION key with nothing selected since the game started.</summary>
        public static int HoldKeyMinimalFlips { get; private set; }

        /// <summary>OpenZHud.Update, a frame the MINIMAL UI key itself was not pressed.</summary>
        void HoldKeyMinimalTick(Keyboard kb)
        {
            if (!HoldKeyMinimalOn || kb == null || OzUnitEditor.Active || input == null || input.Selection.Count > 0) return;
            if (kb.ctrlKey.isPressed || kb.altKey.isPressed || OzTrackpadScroll.CmdHeld(kb)) return;
            if (OzBindings.KeyOf(OzAction.HoldPosition) == OzBindings.KeyOf(OzAction.MinimalUi) || !OzBindings.Pressed(OzAction.HoldPosition)) return;
            if (!MinimalUiKey()) return;
            HoldKeyMinimalFlips++;
            Debug.Log($"[OpenZ HUD] {OzBindings.Cap(OzAction.HoldPosition)} with nothing selected: MINIMAL UI {(OzSettingTips.MinimalUi ? "ON" : "OFF")}");
        }
    }
}
