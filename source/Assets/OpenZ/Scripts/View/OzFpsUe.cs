                                                                                                                                                 
                                   
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                               
                                                                                                                                               
                                                                                                                                            
                                                                                                                                          
                                                                                                              
                                                                                                                                              
                                                                                                                                                  
                                                                                                                                                
                                                                                                                                              
                                                                                                                                               
                                                                                                                                              
                                                                                                                                             
                                                                                                                                         
                                                                                                                                             
                                                                                                                                         
                                                                                                                                     
                                                                                                                                         
                                                                                 
                  
    public static class OzFpsUe
    {
                                                                                                                                                    
                                                                                                                                                                
        public static bool Mine(ZObject u, Team player) => u != null && (OzUeHooks.Active ? u.Owner != Team.Neutral : u.Owner == player);

        /// <summary>OzFpsView.Busy: an editor moment that owns the mouse or the keys (null = none; always null outside the playground): a unit
        /// being placed (click-to-place armed, a drag from the dock, the field's input held), a number being typed, an editor dialog open (the
        /// leave question and the HUD's own modal moments are OzFpsView's own tests).</summary>
        public static string Busy()
        {
            if (!OzUeHooks.Active) return null;
            if (OzUePlace.Busy || OzUePick.InputHeld) return "the Unit editor is placing a unit";
            if (OzUeHooks.Typing) return "a number is being typed";
            if (OzUeHooks.AnyModal) return "an editor dialog is open";
            return null;
        }
    }

    public partial class PlayerInput
    {
                                                                                                                                                      
                                                                                                                                                   
                                                                                                                                                      
                                                                                                                                                  
                                                                                                                                                     
        ZObject FpsHoverAt(ZObject u, Vector2 mp)
        {
            if (!BothSides) return HoverAt(mp);
            if (u == null || W == null) return null;
            Team side = SideOf(u); ZObject h = null, hu = null;
            bool far = HoverPreCull && FarBegin();
            foreach (var o in W.Objects)
            {
                if (o == null || o == u || o.Destroyed || o.Owner == side || o.Owner == Team.Neutral || o.IsBridge) continue;
                if (o.Kind != ZKind.Robot && o.Kind != ZKind.Vehicle && o.Kind != ZKind.Cannon && o.Kind != ZKind.Building) continue;
                if (OzFogOfWar.Covers(o)) continue;
                if (!(far && HoverFar(o, mp)) && ScreenRect(o).Contains(mp)) { if (o.IsUnit) hu = o; else h = o; }
            }
            return hu ?? h;
        }
    }
}
