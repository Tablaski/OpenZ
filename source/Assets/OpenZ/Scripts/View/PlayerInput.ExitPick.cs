using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                     
                                                                                                                                                
                                                                                                                                             
                                                                                                                                              
                                                                                                                                            
                                                                                                                                               
                                                                                                                         
                                                                                                                
                                                                                                                                              
                                                                                                                                  
                                                                                                                                             
                                                                  
                                                                                                                                             
                                                                                                                                                
                                                              
                                                                                                                                  
                                                                                                                                             
                                                                                                                                                         
                  
    public partial class PlayerInput
    {
                                                                                                                                                       
        public static bool ExitPickOn = true;
                                                                                                                                            
                                             
        public static int ExitPickAtFigure, ExitPickInside, ExitPickClicks;

        static readonly Rect NoPickRect = new Rect(-9999f, -9999f, 0f, 0f);

        /// <summary>ScreenRect, a robot: true = it is getting out of a carrier and r is its pick box (at its figure; none while inside).</summary>
        bool ExitPick(ZObject o, Camera c, out Rect r)
        {
            r = default;
            if (!ExitPickOn || !c) return false;
            int st = BoardingView.ExitFigureState(o, out var fig);
            if (st == 0) return false;                                                                                                                           
            if (st == 1) { r = NoPickRect; ExitPickInside++; return true; }                               // still inside the hull: nothing drawn on its spot
            float tall = OzHeroSquadView.Tall(o);
            r = MinSize(BoxRect(c, fig, 0.6f * tall, 1.85f * tall), 16f * UiK); ExitPickAtFigure++;
            return true;
        }

                                                                                                     
        public static bool WalkingOut(ZObject o) => ExitPickOn && o != null && o.Kind == ZKind.Robot && BoardingView.ExitFigureState(o, out _) == 2;

        /// <summary>CollectClick: when the click hits a robot walking out, only the robots walking out under the pointer count (not the ship
        /// it leaves, whose frame covers the ramp).</summary>
        void ExitPickFirst(List<ZObject> hits)
        {
            if (!ExitPickOn || hits.Count < 2) return;
            bool any = false;
            foreach (var o in hits) if (WalkingOut(o)) { any = true; break; }
            if (!any) return;
            hits.RemoveAll(o => !WalkingOut(o)); ExitPickClicks++;
        }

                                                                                                                                                  
        public void ProofClick(Vector2 mp)
        {
            if (game == null || game.World == null) return;
            additive = false; lastClickType = null;
            CollectClick(mp, false);
            if (Selection.Count > 0) SelectTime = Time.unscaledTime;
        }
    }
}
