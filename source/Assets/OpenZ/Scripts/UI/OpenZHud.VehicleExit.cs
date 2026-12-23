using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                              
                                                                                                                                            
                                                                                                                              
                            
                                                                                                                                               
                                                                                                                                   
                                                                                                                        
                                                                                                                                          
                                                                                                                                           
                                                                                                                                             
                                  
                                                                                                                                              
                                                                                                                                      
                                                                                                                                 
                                                                                                                                          
                                                                                                                                   
                                                                                                                                             
                                                                                                                                            
                                                                                                                                        
                                                                                                                                             
                                                                                              
               
                                                                                                                                       
                  
    public partial class OpenZHud
    {
        /// <summary>The EXIT DRIVER tab in unit-panel units (the EXIT CREW tab: 330, -38, 132 x 32).</summary>
        public static readonly OzRect DriverTabRect = new OzRect(356, -32, 106, 26);
        public const float DriverTabFont = 11f, DriverTabTracking = 0.16f, DriverTabRefreshSec = 0.2f;
        /// <summary>A hidden tab appears this long (real time) after the click that made the selection (PlayerInput.SelectTime): longer than
        /// the 0.35 s double-click window, so the second click of a double-click never lands on it.</summary>
        public const float DriverTabShowAfterSec = 0.4f;
        /// <summary>The EXIT CREW key also lets drivers out when no gun / carrier is selected (off: the key is the gun's only).</summary>
        public static bool KeyExitsDrivers = true;
                                                                                                                                                 
                                                                                                                           
        public static int DriverTabHeldBack, DriverKeyHeldBack;

        HudButton driverBtn; float driverTabAt = -10f, crewTabAt = -10f; int driverTabHash;
        /// <summary>Fix round 2: EXIT CREW showed or was used less than DriverTabShowAfterSec ago (real time).</summary>
        public bool CrewTabRecent => Time.unscaledTime - crewTabAt < DriverTabShowAfterSec;
        /// <summary>Fix round 2, ExitSelected: a gun's / carrier's crew was let out (or EXIT CREW was pressed with one selected) now.</summary>
        void CrewExitUsed() => crewTabAt = Time.unscaledTime;
        /// <summary>Fix round 2, ExitSelected with no gun / carrier selected: the drivers, unless EXIT CREW was shown or used just now.</summary>
        bool KeyDrivers()
        {
            if (!KeyExitsDrivers) return false;
            if (CrewTabRecent) { DriverKeyHeldBack++; return false; }
            return ExitDrivers();
        }
        /// <summary>The checks: the tab's rect, shown and live now, the reason it is greyed.</summary>
        public RectTransform DriverExitButtonRect => driverBtn != null ? driverBtn.Rt : null;
        public bool DriverTabShown => driverBtn != null && driverBtn.Rt && driverBtn.Rt.gameObject.activeSelf;
        public bool DriverTabLive => driverBtn != null && driverBtn.Interactable;
        public string DriverTabTip => driverBtn != null ? driverBtn.Tooltip : null;

        void BuildDriverTab()
        {
            driverBtn = HudButton.Make(unitPanel, "DriverExit", "EXIT DRIVER", new Vector2(DriverTabRect.w, DriverTabRect.h), HudButtonKind.Small, DriverTabFont, DriverTabTracking);
            driverBtn.Rt.Place(DriverTabRect);
            driverBtn.Tooltip = DriverTip(true, false, null);
            driverBtn.OnClick = c => { if (!ExitDrivers()) AudioDirector.UI("ui_order_invalid"); };
            AddBlocker(driverBtn.Rt);
            driverBtn.Rt.gameObject.SetActive(false);
        }

                                                                                                                                              
                                                                                                                                                   
                                                                                                                                                   
        public bool DriverTabOf(ZObject o) => o != null && ZWorld.VehicleExitDeviation && W != null && !W.GameOver && !o.Destroyed && o.KillAt < 0 && o.IsDriverExitVehicle && o.Drivers.Count > 0
                                              && (o.Owner == Player || OzUeHooks.BothTeams(o.Owner));

        /// <summary>The driver of every selected tank / mech that may let him out now climbs out. True: at least one did.</summary>
        public bool ExitDrivers()
        {
            bool any = false;
            foreach (var o in new List<ZObject>(input.Selection)) if (DriverTabOf(o) && o.CanExitDriver(out _)) any |= input.EjectUnit(o);
            driverTabAt = -10f;                                                                              // the tab asks again at once
            return any;
        }

        /// <summary>RefreshUnitPanel, every frame after EXIT CREW's own line.</summary>
        void RefreshDriverTab(List<ZObject> sel, bool crewShown)
        {
            if (driverBtn == null || !driverBtn.Rt) return;
            bool show = false;
            if (crewShown) crewTabAt = Time.unscaledTime;                                                  // fix round 2: EXIT CREW in this place now
            else foreach (var o in sel) if (DriverTabOf(o)) { show = true; break; }
            float since = Mathf.Max(input ? input.SelectTime : -10f, crewTabAt);
            if (show && !DriverTabShown && Time.unscaledTime - since < DriverTabShowAfterSec) { show = false; DriverTabHeldBack++; }   // a double-click's second click lands on the tank (or where EXIT CREW was), not on a tab that just appeared
            driverBtn.Rt.gameObject.SetActiveFast(show);
            if (!show) return;
            int h = sel.Count; foreach (var o in sel) h = h * 31 + (o != null ? o.Id : 0);
            float now = Time.unscaledTime;
            if (h == driverTabHash && now - driverTabAt < DriverTabRefreshSec) return;
            driverTabHash = h; driverTabAt = now;
            int tanks = 0, live = 0, cranes = 0; string why = null;
            foreach (var o in sel)
            {
                if (!DriverTabOf(o)) continue;
                tanks++; if (o.IsCraneExit) cranes++;                                                       // cure 4: the cab-door wording when only cranes are offered
                if (o.CanExitDriver(out var w)) live++; else if (why == null) why = w;
            }
            bool on = live > 0;
            if (driverBtn.Interactable != on) { driverBtn.Interactable = on; driverBtn.Refresh(); }
            driverBtn.Tooltip = DriverTip(on, on && live < tanks, why, tanks > 0 && cranes == tanks, cranes > 0);
        }

        /// <summary>The tooltip (title|text|keycap): live, with the key only while the key lets drivers out; greyed, with CanExitDriver's
        /// reason in plain words. cab (1.6 cure 4): every offered vehicle is a crane: its driver climbs out of the cab door (no hatch).</summary>
        static string DriverTip(bool live, bool someStay, string why, bool cab = false, bool anyCrane = false)
        {
            if (live)
            {
                string key = KeyExitsDrivers ? OzBindings.Cap(OzAction.ExitCrew) : null;
                return (key != null ? key + " · " : "") + (cab ? "EXIT DRIVER|The driver climbs out of the cab and the crane stands empty. For 30 seconds no robot climbs in by itself: right-click a robot onto it to put in a new driver."
                                                               : "EXIT DRIVER|The driver jumps out of the hatch. For 30 seconds no robot climbs in by itself: right-click a robot onto it to put in a new driver.")
                       + (someStay ? (anyCrane ? " A selected vehicle that cannot let its driver out now keeps him." : " A selected tank that cannot let its driver out now keeps him.") : "") + "|" + (key ?? "");
            }
            switch (why)
            {
                case ZWorld.DriverWhyCraneWork: return "EXIT DRIVER|Not while the crane is at work: wait until the repair is done.|";   // cure 4
                case ZWorld.DriverWhyRoom: return cab ? "EXIT DRIVER|No free ground beside the crane: drive it to open ground first.|" : "EXIT DRIVER|No free ground beside the hatch: drive it to open ground first.|";
                case ZWorld.DriverWhyBridge: return "EXIT DRIVER|Not on a bridge: drive it off the bridge first.|";
                case ZWorld.DriverWhyFactory: return "EXIT DRIVER|Not while it drives out of a factory or a repair bay.|";
                default: return "EXIT DRIVER|The driver cannot get out now.|";
            }
        }
    }
}
