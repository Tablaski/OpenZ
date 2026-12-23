namespace OpenZ
{
                 
                                                                                                                                     
                                                                                                                                    
                                                                                                    
                                                                                                                                      
                                                                                                              
                                                                                                                                   
                                                                                                                                     
                                                                                                                                   
                                                                                                                                      
                                                               
                                                                                                                                      
                                                                                                                                 
                                                                    
                                                                                                                                   
                                                                        
                                                                                                                             
                                                                                                 
                  
    public static class OzRallyKeyCore
    {
        public enum Route { None, Today, SetRally, Cancel, Swallow }

        /// <summary>What the frame holds when PlayerInput reads its keys.</summary>
        public struct Frame
        {
            public bool keyDown;                  // the repair key went down this frame
            public bool tapped;                   // ... sent by the touch layer / the gamepad
            public bool gameOver;                 // the match is over
            public bool menuOpen, menuWasOpen;    // a build menu is open now / was open at the end of the last frame
            public bool armed, armedWas;          // the rally tool is armed now / was armed at the end of the last frame
            public bool esc, leftPress;           // Esc / a left mouse press this frame
        }

        public static Route Decide(Frame f)
        {
            if (!f.keyDown) return Route.None;
            if (f.tapped || f.gameOver) return Route.Today;
            bool owned = f.menuOpen || f.menuWasOpen || f.armed || f.armedWas;
            if (!owned) return Route.Today;
            if (f.esc || f.leftPress) return Route.Swallow;
            if (f.menuOpen != f.menuWasOpen || f.armed != f.armedWas) return Route.Swallow;
            return f.menuOpen ? Route.SetRally : Route.Cancel;
        }

                                                                                                                                    
        public static bool Taken(Route r) => r == Route.SetRally || r == Route.Cancel || r == Route.Swallow;

        /// <summary>Checks: presses of the key by route since the game started (or the last ResetCounts).</summary>
        public static int SetRallies, Cancels, Swallowed, Todays;

        public static void Count(Route r)
        {
            switch (r)
            {
                case Route.SetRally: SetRallies++; break;
                case Route.Cancel: Cancels++; break;
                case Route.Swallow: Swallowed++; break;
                case Route.Today: Todays++; break;
            }
        }

        public static void ResetCounts() { SetRallies = Cancels = Swallowed = Todays = 0; }

        public static string Name(Route r)
        {
            switch (r)
            {
                case Route.Today: return "as before (repair / next robot squad)";
                case Route.SetRally: return "SET RALLY (the build menu's button)";
                case Route.Cancel: return "rally tool cancelled";
                case Route.Swallow: return "nothing (another action of this frame closed the menu)";
                default: return "no press";
            }
        }
    }
}
