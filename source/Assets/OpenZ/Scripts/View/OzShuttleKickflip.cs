using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                         
                                                                                                                                          
                                                                                                                                              
                                                                                                                                        
                                                                                                                                        
                                                                                                                                           
                                                                          
                  
    public static class OzShuttleKickflip
    {
        static readonly OzKickflipGesture gesture = new OzKickflipGesture();
        static readonly int[] ids = new int[OzKickflipGesture.MaxShips];
        static readonly bool[] both = new bool[OzKickflipGesture.MaxShips];
                                                                                                                               
        public static int Clicks, Doubles, ShipDoubles;
                                                                                       
        public static int LastShips;

        /// <summary>PlayerInput, a right-button order click on the map (before its orders are flushed): queued = a Shift queue click,
        /// nearestOnly = the Z order (one unit only).</summary>
        public static void OrderClick(List<ZObject> selection, Vector2 screen, Vector3 ground, bool queued, bool nearestOnly)
        {
            if (selection == null) return;
            Clicks++;
            int n = 0;
            for (int k = 0; k < selection.Count && n < ids.Length; k++)
            {
                var o = selection[k];
                if (o != null && o.IsShuttle && !o.Destroyed) ids[n++] = o.Id;
            }
            float ui = Mathf.Max(0.75f, Screen.height / 1080f);
            bool dbl = gesture.Click(Time.unscaledTime, screen.x, screen.y, ground.x, ground.z, ui, !queued && !nearestOnly, ids, n, both);
            if (dbl) Doubles++;
            if (n == 0) return;
            var px = ZGame.WorldToPx(ground); int ships = 0;
            for (int k = 0; k < n; k++)
            {
                var v = OzPlayableShuttle.OfId(ids[k]); if (!v) continue;
                bool d = dbl && both[k]; if (d) ships++;
                if (!queued) v.KickflipClick(d, px.x, px.y);                                             // a queue click is no order yet
                else v.KickflipQueued(px.x, px.y);                                                        // K411: ... until the queue is sent (then it may flip by itself)
            }
            if (ships > 0) { ShipDoubles++; LastShips = ships; }
        }
    }
}
