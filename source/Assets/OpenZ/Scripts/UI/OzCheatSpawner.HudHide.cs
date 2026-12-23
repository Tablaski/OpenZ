using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                               
                                                                                                                                              
                                                                                                                                               
                                                                                                                                              
                                       
                            
                                                                                                                                             
                                                                                                       
                                                                                                                                               
                                                                                                                                              
                                                                                                                                           
                                                                                                                                          
                                                
               
                                                                                                            
                  
    public partial class OzCheatSpawner
    {
        /// <summary>N16: the rest of the interface hidden while the overlay is open (on).</summary>
        public static bool HidesHud = true;
                                                                                                         
        public static int HudHides, HudRestores;
        bool hidHud, hudWas, hudRestorePending;
        const string CheatPrefix = "Cheat", GhostName = "CheatGhost";

        /// <summary>Show: open = the overlay's panels on their own canvases, the interface hidden (if shown); closed = the interface back as it was
        /// (now, or once a menu / the first-person view that closed the overlay is gone).</summary>
        void HudForPanel(bool on)
        {
            if (!HidesHud || !hud) return;
            if (on)
            {
                OwnCanvases();
                hudWas = hud.hudVisible; hudRestorePending = false;
                if (hud.hudVisible) { hud.SetVisible(false); hidHud = true; HudHides++; }
                return;
            }
            if (!hidHud) return;
            hidHud = false;
            if (hud.hudVisible || !hudWas) return;                                                       // shown again meanwhile (the hide key), or hidden before the overlay opened: left as it is
            if (hud.Modal || OzFpsView.On) { hudRestorePending = true; return; }                        // a menu / the first-person view took over: back when it is gone
            hud.SetVisible(true); HudRestores++;
        }

        /// <summary>Update, every frame: the interface the overlay hid comes back once the menu / the first-person view that closed it is gone.</summary>
        void HudRestoreTick()
        {
            if (!hudRestorePending || !hud) return;
            if (hud.Modal || OzFpsView.On) return;
            hudRestorePending = false;
            if (!hud.hudVisible) { hud.SetVisible(true); HudRestores++; }
        }

        /// <summary>Update while open: true = the overlay closes now. N16 on: a menu, the first-person view, or the interface shown again (the
        /// hide key); off: as before (the interface hidden, or a menu).</summary>
        bool HudCloses() => HidesHud ? (hud.Modal || OzFpsView.On || hud.hudVisible) : (!hud.hudVisible || hud.Modal);

                                                                                                                                           
        void OwnCanvases()
        {
            if (!HidesHud || !hud || !hud.Root) return;
            var root = hud.Root;
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (!c.name.StartsWith(CheatPrefix)) continue;
                var cv = c.GetComponent<Canvas>();
                if (!cv) cv = c.gameObject.AddComponent<Canvas>();
                if (!cv.overrideSorting) cv.overrideSorting = true;
                int order = hud.sortingOrder + (c.name == GhostName ? 31 : 30);                         // the dragged icon over the panels
                if (cv.sortingOrder != order) cv.sortingOrder = order;
            }
        }

        /// <summary>OpenZHud.IsOverUi while the interface is hidden: the pointer is over one of the open overlay's panels.</summary>
        public static bool Over(Vector2 screen)
        {
            var s = I; if (!HidesHud || !s || !s.shown || !s.hud || !s.hud.Root) return false;
            var root = s.hud.Root;
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i) as RectTransform;
                if (!c || !c.name.StartsWith(CheatPrefix) || c.name == GhostName) continue;
                if (OpenZHud.Contains(c, screen)) return true;
            }
            return false;
        }
    }
}
