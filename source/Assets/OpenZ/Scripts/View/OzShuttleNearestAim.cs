using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                           
                                                                                                                                           
                                                                                                                                               
                                                                                                                                              
                                                                                                                                              
                                                                   
                                                                                                                                           
                                                                                                                                         
                  
    public static class OzShuttleNearestAim
    {
        /// <summary>The toast of a refused click.</summary>
        public const string NoPlaceText = "NO PLACE TO LAND HERE";
        /// <summary>The search's time a frame (ms; at least one place is tried when the frame's budget is not spent yet).</summary>
        public static float BudgetMs = 1.5f;
                                                                                                                             
        public static int Redirected, NoPlace;

        sealed class Near { public int k, held = -1; public int state; public bool has, none; public float at; }   // state: 0 = searching, 1 = found, 2 = none
        static readonly Dictionary<long, Near> cache = new Dictionary<long, Near>();
        static ZWorld cacheWorld; static int frameAt = -1;
        static readonly System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();

        /// <summary>OzShuttleOrderAim.NeverAt, for a place where ship s can never land: true = no landing spot within the rule's radius either
        /// (the NO cursor, the red mark). The switch off: true (the old answer stands).</summary>
        public static bool NoneNear(ZWorld w, ZObject s, int x, int y)
        {
            if (!ZWorld.ShuttleNearestLandingDeviation || w == null || s == null) return true;
            float now = Time.unscaledTime; int frame = Time.frameCount;
            if (w != cacheWorld || cache.Count > 512) { cache.Clear(); cacheWorld = w; }
            long key = ((long)s.Id << 32) | ((long)((x >> 4) & 0xFFFF) << 16) | (long)((y >> 4) & 0xFFFF);
            if (!cache.TryGetValue(key, out var e)) { e = new Near(); cache[key] = e; }
            if (e.state != 0 && now - e.at >= OzShuttleOrderAim.CacheSec) { e.state = 0; e.k = 0; e.held = -1; }                                                      
            if (e.state == 0)
            {
                if (frame != frameAt) { frameAt = frame; sw.Restart(); }
                while (e.state == 0 && sw.Elapsed.TotalMilliseconds < BudgetMs)
                {
                    int r = w.ShuttleNearestStep(x, y, s, false, ref e.k, ref e.held, 1, out _, out _);
                    if (r != 0) { e.state = r; e.has = true; e.none = r == 2; e.at = now; }
                }
            }
            return e.has && e.none;
        }

        /// <summary>OzShuttleOrderAim.Filter, right after ZWorld.ShuttleOrdersFilter (r0 = ZWorld.ShuttleNearestRedirects before it, refused =
        /// the ships it took out of the click).</summary>
        public static void Clicked(int r0, int refused)
        {
            if (!ZWorld.ShuttleNearestLandingDeviation) return;
            int d = ZWorld.ShuttleNearestRedirects - r0;
            if (d > 0)
            {
                Redirected += d;
                Debug.Log($"[OpenZ Orders] shuttle: it cannot land at ({ZWorld.ShuttleNearestLastFromX},{ZWorld.ShuttleNearestLastFromY}) ({ZWorld.ShuttleNearestLastWhy}): {d} ship(s) sent to the nearest place where it can, ({ZWorld.ShuttleNearestLastToX},{ZWorld.ShuttleNearestLastToY}) (DV190)");
            }
            if (refused <= 0) return;
            NoPlace++;
            var hud = OpenZHud.I;
            if (hud) hud.Toast(NoPlaceText, "alert", false, null, true, 2.2f);                                   // the plate only: the refusal blip is the click's own sound
        }
    }
}
