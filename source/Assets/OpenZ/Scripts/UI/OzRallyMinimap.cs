using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                                   
                                                                                                                                                  
                                                     
                                                                                                                               
                                                                                                                                           
                            
                                                                                                                                                  
                                                                                                                                                    
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                                                             
                                                                                                                                                  
                                                                                                                                 
                                                                                                                                                  
                                                                                                                   
               
                                                                                         
                  
    public static class OzRallyMinimap
    {
        /// <summary>What a left press over the map picture starts.</summary>
        public enum Press { Fly, Rally }
        /// <summary>What a right click (the release of a press that did not drag) over the map picture gives.</summary>
        public enum RightAct { None, Order, Rally }

        /// <summary>A left press over the map picture (the HUD took it as a UI press with no button under it): the armed tool's point, else the fly.</summary>
        public static Press LeftPress(bool armed) => armed ? Press.Rally : Press.Fly;

        /// <summary>The left release after a rally press: a point only while the tool is still armed (Esc or the rally key may have dropped it
        /// meanwhile; the map's tool asks Armed at the release too) and no modal screen is up.</summary>
        public static bool LeftRelease(bool rallyPress, bool armed, bool modal) => rallyPress && armed && !modal;

        /// <summary>A right click over the map picture: selected units take it as their order first (the map: PlayerInput's order), else the rally
        /// tool's factory (OpenZRallyPoints.Building: the armed tool's, or the open menu's) gets the point, else nothing.</summary>
        public static RightAct RightClick(int selected, bool hasFactory) => selected > 0 ? RightAct.Order : hasFactory ? RightAct.Rally : RightAct.None;

        /// <summary>The factory whose route the minimap draws in full: the rally tool's (armed: the one it was armed for; else the open menu's).
        /// Without the rally tool, the open menu's (1.4 as it was).</summary>
        public static ZObject Factory(OpenZHud hud)
        {
            if (hud == null) return null;
            if (hud.Rally) return hud.Rally.Building;
            return hud.Production ? hud.Production.Building : null;
        }

        /// <summary>The move cursor over the minimap: units selected (1.4 as it was) or the rally tool armed (the map's armed cursor).</summary>
        public static bool MoveCursor(bool overMap, int selected, bool armed) => overMap && (selected > 0 || armed);

        /// <summary>The ghost mark under the pointer on the minimap: the tool armed and the pointer over the map picture.</summary>
        public static bool Ghost(bool armed, bool overMap) => armed && overMap;
    }
}
