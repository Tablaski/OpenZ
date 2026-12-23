using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{
                 
                                                                                                                                      
                                                                                                                                 
                                                                                                                                   
                                                                                                                                     
                                         
                                                                                                                       
                                                                           
                                                                                                                                     
                                                                                                                                  
                                                                                                                                 
                                                                
                                                                                                                                       
                                                                                                                    
                                                                                                              
                  
    public static class OzSelect16
    {
        /// <summary>The switch. False = the 1.5 behaviour (Zod's: the menu keeps the selection, units take the right-click).</summary>
        public static bool On = true;
                                                                                                                                         
                                                      
        public static int UnitsDropped, MenuRightClicks;
        static int logged;

                                                                                                                                  
        public static bool MenuOwnsRight()
        {
            if (!On) return false;
            var hud = OpenZHud.I;
            if (!hud || !hud.Rally || hud.Modal) return false;
            var input = hud.input;
            if (!input || input.Placing != null) return false;
            return hud.Rally.Building != null;
        }

                                                                                                                                    
                                                                    
        public static bool RightForMenu(int selected)
        {
            if (!MenuOwnsRight()) return false;
            if (selected > 0)
            {
                MenuRightClicks++;
                if (logged++ < 6) Debug.Log($"[OpenZ Select16] right-click with the build menu open and {selected} unit(s) selected: the building's rally point, no unit order");
            }
            return true;
        }

        /// <summary>OpenZProductionWindow, on the release that is a click on an own fort / factory: without Shift the units go.</summary>
        public static void PlainClick(OpenZHud hud, Keyboard kb)
        {
            if (!On || hud == null || hud.input == null) return;
            if (kb != null && kb.shiftKey.isPressed) return;                                             // Shift-click: the units stay (the menu still owns the right-click)
            var sel = hud.input.Selection; if (sel.Count == 0) return;
            UnitsDropped += sel.Count;
            if (logged++ < 6) Debug.Log($"[OpenZ Select16] click on an own building: {sel.Count} selected unit(s) dropped, only the building's menu");
            sel.Clear();
        }
    }
}
