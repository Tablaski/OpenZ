using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{
    /// <summary>
    /// 1.6 kit select16_building (player report, 28 Nov
    /// Zod opens the production
    /// window on a press on an own fort / factory and KEEPS the selection (zplayer.cpp:3327-3331), and its rally right-click works
    /// only with nothing selected (zplayer.cpp:2866-2878), so with units still selected the right-click moved them and set no rally.
    /// Now the build menu has one owner:
    ///  - a plain click (no Shift) on an own fort / factory selects only that building: the selected units are dropped
    ///    (OpenZProductionWindow.Update, the release that opens the menu);
    ///  - while the build menu is open, or its SET RALLY tool is armed (OpenZRallyPoints.Building != null), a right-click on the map
    ///    or the minimap is the building's rally point, also when units stayed selected (Shift-click on the building, the factory
    ///    list, a message): PlayerInput gives no order for that click, Q arms no patrol, an armed patrol is dropped, and the map
    ///    cursor is the plain arrow (as with nothing selected).
    /// A box never takes a building into the selection (PlayerInput.OwnPickable: robots, vehicles, cannons) and closes the menu (b30),
    /// so there is no mixed box. The R / SET RALLY key already belongs to the open menu (K327, View/OzRallyKey.cs).
    /// Switch: <see cref="On"/> (false = 1.5 exactly). View / input side only: the simulation never reads it.
    /// </summary>
    public static class OzSelect16
    {
        /// <summary>The switch. False = the 1.5 behaviour (Zod's: the menu keeps the selection, units take the right-click).</summary>
        public static bool On = true;
        /// <summary>Checks: units dropped by a plain click on an own building; right-clicks (map or minimap) that went to the building's
        /// rally while units were selected.</summary>
        public static int UnitsDropped, MenuRightClicks;
        static int logged;

        /// <summary>The build menu (open, or its armed SET RALLY tool) owns the right-click on the map and the minimap.</summary>
        public static bool MenuOwnsRight()
        {
            if (!On) return false;
            var hud = OpenZHud.I;
            if (!hud || !hud.Rally || hud.Modal) return false;
            var input = hud.input;
            if (!input || input.Placing != null) return false;
            return hud.Rally.Building != null;
        }

        /// <summary>The rally side asks this for a right-click: true = the click is the building's rally point whatever is selected
        /// (counted and logged when units were selected).</summary>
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
