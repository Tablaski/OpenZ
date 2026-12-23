using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{
                                                                                                                                
                                                                                                                           
                                             
    public enum OzAction
    {
        NextRobot, NextVehicle, NextGun, AllRobots, AllVehicles, AllCannons, AllUnits, NearestOnly,
        ScrollUp, ScrollDown, ScrollLeft, ScrollRight, FactoryList, PlaceCannon, ExitCrew, LastMessage, HideHud, MinimalUi,
        RepairVehicles,                                                                                                                                  
        Patrol, StopUnits, HoldPosition, HelpOverlay, ArrangeHud,                                      // bundle_missed_2 CTL1 (DV68 orders + the controls overlay)
        TacticalPause,                                                                                 // 1.5 tactical_pause_megashake: the OPTIONS switch TACTICAL PAUSE's key (View/OzTacticalPause.cs)
    }

                 
                                                                                                                              
                                                                                                                                 
                                                                                                                         
                                                                                                                               
                                                                                                                                
                                                                                                                                                                                             
                                                                                                                            
                                                          
                  
    public static class OzBindings
    {
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
        public static bool RecordShortcut => true;
#else
        public static bool RecordShortcut => false;
#endif

        public sealed class Def
        {
            public OzAction action; public string label, section, pref; public Key key; public bool ctrl, hold;
        }

        public const string SelectSection = "SELECT", CameraSection = "CAMERA", OrderSection = "ORDERS", UiSection = "INTERFACE";

        /// <summary>In OzAction order (checked in the static constructor).</summary>
        public static readonly Def[] Defs =
        {
            D(OzAction.NextRobot, "Next robot squad", SelectSection, Key.R),
            D(OzAction.NextVehicle, "Next vehicle", SelectSection, Key.V),
            D(OzAction.NextGun, "Next gun", SelectSection, Key.G),
            D(OzAction.AllRobots, "All robots", SelectSection, Key.R, true),
            D(OzAction.AllVehicles, "All vehicles", SelectSection, Key.V, true),
            D(OzAction.AllCannons, "All cannons", SelectSection, Key.C, true),
            D(OzAction.AllUnits, "All robots + vehicles", SelectSection, Key.A, true),
            D(OzAction.NearestOnly, "Only the unit nearest to the point", OrderSection, Key.Z, false, true),
            D(OzAction.ScrollUp, "Scroll up", CameraSection, Key.W, false, true),
            D(OzAction.ScrollDown, "Scroll down", CameraSection, Key.S, false, true),
            D(OzAction.ScrollLeft, "Scroll left", CameraSection, Key.A, false, true),
            D(OzAction.ScrollRight, "Scroll right", CameraSection, Key.D, false, true),
            D(OzAction.FactoryList, "Factory list", UiSection, Key.B),
            D(OzAction.PlaceCannon, "Place a stored cannon", UiSection, Key.C),
            D(OzAction.ExitCrew, OpenZ.Sim.ZWorld.CraneExitDeviation ? "Exit crew, tank / mech / crane driver" : "Exit gun / APC crew, tank / mech driver", UiSection, Key.E),   // 1.6 kit player16_reports cure 4: + the crane's driver (37 characters)   // 1.4 DV171: the key also lets the driver of a tank or the mech out (UI/OpenZHud.VehicleExit.cs); 39 characters, no longer than the longest label (40)
            D(OzAction.LastMessage, "Go to the last 5 messages", UiSection, Key.Space),   // bundle_missed_4 ZF26
            D(OzAction.HideHud, "Hide the HUD", UiSection, Key.F10),
            D(OzAction.MinimalUi, "Minimal UI (hide / show the panels)", UiSection, Key.U),   // the OPTIONS switch MINIMAL UI from the keyboard (OpenZHud.MinimalKey.cs); U is on no other action, fixed key or debug key
            D(OzAction.RepairVehicles, "Send damaged vehicles to repair and back", OrderSection, Key.R),   // shares R with NEXT ROBOT: repair wins while a damaged vehicle is selected
                                                                                                                                                                                                               
            D(OzAction.Patrol, "Patrol (then right-click the far end)", OrderSection, Key.Q),
            D(OzAction.StopUnits, "Stop", OrderSection, Key.X),
            D(OzAction.HoldPosition, "Hold position (fire, never chase)", OrderSection, Key.H),
            D(OzAction.HelpOverlay, "Controls help (this list)", UiSection, RecordShortcut ? Key.F3 : Key.F1),
            D(OzAction.ArrangeHud, "Arrange the interface (drag the panels)", UiSection, Key.F2),   // OpenZHud.Arrange.cs
            D(OzAction.TacticalPause, "Tactical pause: freeze / unfreeze time", UiSection, Key.Space),   // 1.5 tactical_pause_megashake: read only while TACTICAL PAUSE is on (View/OzTacticalPause.cs)
        };

        static Def D(OzAction a, string label, string section, Key k, bool ctrl = false, bool hold = false)
            => new Def { action = a, label = label, section = section, key = k, ctrl = ctrl, hold = hold, pref = "oz_key_" + a };

        static readonly Key[] cur = new Key[Defs.Length];
        static bool loaded;
        /// <summary>Bumped on every change (views that show a key refresh when it moves).</summary>
        public static int Version { get; private set; }

        static OzBindings()
        {
            for (int i = 0; i < Defs.Length; i++)
                if ((int)Defs[i].action != i) Debug.LogError("[OzBindings] Defs out of OzAction order at " + i);
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            for (int i = 0; i < Defs.Length; i++)
            {
                int v = PlayerPrefs.GetInt(Defs[i].pref, 0);
                cur[i] = v > 0 && Reserved((Key)v) == null ? (Key)v : Defs[i].key;                                                                                  
            }
            // Protect existing custom functions. An older implicit/explicit F1 help key
            // normally becomes F3, or the next unused key if the player already bound F3.
            // Other saved F1 actions revert to their own defaults without writing preferences.
            if (RecordShortcut)
            {
                for (int i = 0; i < Defs.Length; ++i)
                {
                    int old = PlayerPrefs.GetInt(Defs[i].pref, 0);
                    if (old != (int)Key.F1 && (old != 0 || Defs[i].action != OzAction.HelpOverlay)) continue;
                    if (ConflictOf(Defs[i].action) == null) continue;
                    foreach (var k in new[] { Key.F3, Key.F4, Key.F5, Key.Home, Key.PageUp, Key.PageDown, Key.Insert })
                        if (Array.IndexOf(cur, k) < 0 && Reserved(k) == null) { cur[i] = k; break; }
                }
            }
            // a key map saved before the cannon key became C may hold a plain action the player moved onto C: for exactly that player
            // the cannon key stays on P (saved once, so it shows in CONTROLS and RESET TO DEFAULTS still gives C); 1.3 item 28: that P now places with the dev flag on too (the testing overlay is Alt+P)
            int pc = (int)OzAction.PlaceCannon;
            if (!PlayerPrefs.HasKey(Defs[pc].pref))
                for (int i = 0; i < Defs.Length; i++)
                    if (i != pc && !Defs[i].ctrl && cur[i] == Key.C && cur[i] != Defs[i].key)
                    { cur[pc] = Key.P; PlayerPrefs.SetInt(Defs[pc].pref, (int)Key.P); PlayerPrefs.Save(); break; }
        }

                                                                                                                                    
        public static void Reload() { loaded = false; Version++; }

        public static Def DefOf(OzAction a) => Defs[(int)a];
        public static Key KeyOf(OzAction a) { Load(); return cur[(int)a]; }
        public static bool IsDefault(OzAction a) => KeyOf(a) == Defs[(int)a].key;
        public static int ChangedCount { get { Load(); int n = 0; for (int i = 0; i < Defs.Length; i++) if (cur[i] != Defs[i].key) n++; return n; } }

                                                                                                   
        public static bool Set(OzAction a, Key k, out string why)
        {
            Load();
            why = Reserved(k);
            if (why != null) return false;
            cur[(int)a] = k;
            if (k == Defs[(int)a].key) PlayerPrefs.DeleteKey(Defs[(int)a].pref); else PlayerPrefs.SetInt(Defs[(int)a].pref, (int)k);
            PlayerPrefs.Save();
            Version++;
            Debug.Log($"[OzBindings] {a} = {Cap(k)}{(Defs[(int)a].ctrl ? " (with CTRL)" : "")}{(k == Defs[(int)a].key ? " (default)" : "")}, saved (oz_key_{a}); conflicts: {ConflictText()}");
            return true;
        }

        public static void ResetAll()
        {
            Load();
            for (int i = 0; i < Defs.Length; i++) { cur[i] = Defs[i].key; PlayerPrefs.DeleteKey(Defs[i].pref); }
            PlayerPrefs.Save();
            Version++;
            Debug.Log("[OzBindings] every key back to the default (Zod key map + OpenZ camera), saved");
        }

        // ------------------------------------------------------------------ reads for the input code
        /// <summary>The bound key went down this frame (no modifier test: the callers keep their Ctrl / Alt rules).</summary>
        public static bool Pressed(OzAction a) { var c = Control(a); return c != null && c.wasPressedThisFrame; }
        /// <summary>The bound key is held.</summary>
        public static bool Held(OzAction a) { var c = Control(a); return c != null && c.isPressed; }

        static UnityEngine.InputSystem.Controls.KeyControl Control(OzAction a)
        {
            var kb = Keyboard.current; if (kb == null || OzUeHooks.SilenceAction(a)) return null;   // 1.2 item 6: the playground's silent actions, every key while typing or a dialog is open (View/OzUeHooks.cs)
            if (OzFpsView.On) return null;                                                   // 1.4 fps_view: no bound action while the first-person view is on (it reads its own W A S D; View/OzFpsView.cs)
            try { return kb[KeyOf(a)]; } catch (ArgumentOutOfRangeException) { return null; }
        }

        // ------------------------------------------------------------------ rules
        /// <summary>null = the key can be bound, else why not (shown in CONTROLS).</summary>
        public static string Reserved(Key k)
        {
            if (RecordShortcut && k == Key.F1) return "F1 STARTS OR STOPS RECORDING";
            if (k == Key.None || !Usable(k)) return "NOT A KEY";
            switch (k)
            {
                case Key.Escape: return "ESC IS THE MENU KEY";
                case Key.LeftShift: case Key.RightShift: case Key.LeftCtrl: case Key.RightCtrl: case Key.LeftAlt: case Key.RightAlt:
                case Key.LeftMeta: case Key.RightMeta: case Key.ContextMenu: return "SHIFT / CTRL / ALT ARE MODIFIERS";
                case Key.UpArrow: case Key.DownArrow: case Key.LeftArrow: case Key.RightArrow: return "THE ARROW KEYS ALWAYS SCROLL";
                case Key.PrintScreen: return "PRINT SCREEN IS THE SYSTEM'S";
                case Key.Minus: case Key.Equals: case Key.NumpadPlus: case Key.NumpadMinus: return "+ AND - CHANGE THE GAME SPEED";   // OzSpeedKeys
                case Key.F6: case Key.F7: case Key.F8: case Key.F9: case Key.F11: case Key.F12: return "F6-F9, F11, F12 ARE DEBUG / CAPTURE KEYS";                                                                           
            }
            if (k >= Key.Digit1 && k <= Key.Digit0) return "1 .. 0 ARE THE GROUP KEYS";
            return null;
        }

        static bool Usable(Key k)
        {
            if (!Enum.IsDefined(typeof(Key), k) || k == Key.None) return false;
            if (k.ToString().StartsWith("IME", StringComparison.Ordinal)) return false;
            var kb = Keyboard.current;
            if (kb != null) { try { var _ = kb[k]; } catch (ArgumentOutOfRangeException) { return false; } }
            return true;
        }

                                                                                                        
                                                                  
                                                                                                                                           
                                                                                                                                
        public static bool SharedKey(OzAction a, OzAction b) => (a == OzAction.RepairVehicles && b == OzAction.NextRobot) || (a == OzAction.NextRobot && b == OzAction.RepairVehicles)
            || OzTacticalPause.NoClash(a, b);                                                          // 1.5 tactical_pause_megashake: TACTICAL PAUSE never clashes while it is off, and shares SPACE with the last message on purpose

        public static bool ModifierBlind(OzAction a) => a == OzAction.HideHud || a == OzAction.LastMessage;

        /// <summary>The other action on the same key in the same context (plain / Ctrl), or on the same key at all when one of the
        /// two is modifier-blind (a Ctrl action on such a key would fire both with no red cap), or null.</summary>
        public static Def ConflictOf(OzAction a)
        {
            Load();
            var d = Defs[(int)a]; Key k = cur[(int)a];
            for (int i = 0; i < Defs.Length; i++)
                if (i != (int)a && cur[i] == k && (Defs[i].ctrl == d.ctrl || ModifierBlind(a) || ModifierBlind(Defs[i].action)) && !SharedKey(a, Defs[i].action)) return Defs[i];
            return null;
        }

        public static string ConflictText()
        {
            Load();
            var sb = new StringBuilder(); var seen = new HashSet<int>();
            for (int i = 0; i < Defs.Length; i++)
            {
                var o = ConflictOf((OzAction)i); if (o == null) continue;
                int j = (int)o.action; if (seen.Contains(i) || seen.Contains(j)) continue;
                seen.Add(i); seen.Add(j);
                if (sb.Length > 0) sb.Append(" · ");
                sb.Append(Defs[i].ctrl ? "CTRL+" : "").Append(Cap(cur[i])).Append(": ").Append(Defs[i].label.ToUpperInvariant()).Append(" + ").Append(o.label.ToUpperInvariant());
            }
            return sb.Length == 0 ? "none" : sb.ToString();
        }

        // ------------------------------------------------------------------ display
        /// <summary>Key cap text (OzKeyNames): the label of the player's layout when it is a Latin character, else the key by its place; never another script.</summary>
        public static string Cap(Key k)
        {
            switch (k)
            {
                case Key.Space: return "SPACE";
                case Key.Enter: return "ENTER";
                case Key.NumpadEnter: return "NUM ENTER";
                case Key.Tab: return "TAB";
                case Key.Backspace: return "BACKSPACE";
                case Key.Delete: return "DEL";
                case Key.Insert: return "INS";
                case Key.Home: return "HOME";
                case Key.End: return "END";
                case Key.PageUp: return "PG UP";
                case Key.PageDown: return "PG DN";
                case Key.CapsLock: return "CAPS";
                case Key.Escape: return "ESC";
                case Key.None: return "-";
            }
            if (k >= Key.F1 && k <= Key.F12) return "F" + (1 + (int)k - (int)Key.F1);
            if (k >= Key.Numpad0 && k <= Key.Numpad9) return "NUM " + ((int)k - (int)Key.Numpad0);
            return OzKeyNames.Name(k);                                                      // Latin capitals on any keyboard layout, every special key with a whole name
        }

        public static string Cap(OzAction a) => Cap(KeyOf(a));

                                                                                                                         
        public static string Summary()
        {
            Load();
            var sb = new StringBuilder();
            for (int i = 0; i < Defs.Length; i++) { if (i > 0) sb.Append(' '); sb.Append(Defs[i].action).Append('=').Append(Defs[i].ctrl ? "CTRL+" : "").Append(Cap(cur[i])); }
            return $"{sb} ({ChangedCount} changed, conflicts {ConflictText()})";
        }
    }
}
