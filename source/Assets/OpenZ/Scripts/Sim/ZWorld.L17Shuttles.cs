using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                      
                                                                                                                    
                                                                                                                          
                                                                                                                                        
                                                                                                                                              
                                                                                                                                         
                                                                                                                                           
                                                                                                                                           
                                                                                                                                            
                                                                                                                                          
                                                                                                                                      
                                                                                       
                                                                                                                                          
                                                                                                                                              
                                                                                                                                            
                                                                                                                                      
                                                                                                                                          
                                                                                                                                            
                                                                                                                 
                                                                                                                                           
                                                                                                                                         
                                                                                                                                              
                                                                                                                                           
                                                                                                                                           
                                                                                  
                                                                                                                                            
                                                                                                                                       
                                                                                                                          
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV134 switch (off = level 17 as before: no shuttle of its own).</summary>
        public static bool L17ShuttlesDeviation = false;
        /// <summary>DV134: the SHUTTLE box's answer for this level start (level 17, EASY / MEDIUM, the box on): the fort shuttle is made.</summary>
        public static bool L17StartShuttle = false;
        /// <summary>The fort shuttle's place: tile x, tile y (its middle on that tile's middle), heading (deg; 0 = east, 90 = south).</summary>
        public static readonly int[] L17FortShuttleSpot = { 100, 35, 45 };
        /// <summary>The car-park shuttle's place: tile x, tile y, heading (nose south, the ramp toward the car park's north entry).</summary>
        public static readonly int[] L17CarParkShuttleSpot = { 82, 92, 90 };
        /// <summary>How far (tiles) a spot is looked for when its own place does not take the ship (the map changed).</summary>
        public const int L17SpotSearchTiles = 3;

        /// <summary>The fort shuttle made at map load (null: another level, HARD, the box off, the switch off).</summary>
        public ZObject L17FortShuttle { get; private set; }
        /// <summary>The empty car-park shuttle made at map load (null: another level or the switch off).</summary>
        public ZObject L17CarParkShuttle { get; private set; }
        /// <summary>Shuttles this rule made at map load, and those that could not stand on their own place (0 on the map as it is).</summary>
        public int L17ShuttlesMade { get; private set; }
        public int L17ShuttlesMoved { get; private set; }
                                                                             
        public string L17ShuttleWhy { get; private set; } = "";

        /// <summary>The view (OzPlayableShuttle.Spawn): this level's shuttles are drawn from the unit prefab (there is no scene ship).</summary>
        public static bool L17DrawnFromPrefab(ZWorld w) => w != null && (w.L17ShuttlesMade > 0 || w.L18ShuttlesMade > 0);   // 1.5 DV200 (kit level18_rules): level 18's ship too (Sim/ZWorld.L18Rules.cs)

        /// <summary>ZWorld.Create hook, right after ClearExitLanes (DV66): the car-park shuttle, then the fort shuttle when the box asks.</summary>
        void AddL17Shuttles()
        {
            L17FortShuttle = L17CarParkShuttle = null; L17ShuttlesMade = L17ShuttlesMoved = 0; L17ShuttleWhy = "";
            if (!L17ShuttlesDeviation || !ShuttlePlayableDeviation || !ShuttleOn || !CarParkMap) return;
            var keep = PlayableShuttle;
            L17CarParkShuttle = L17Place(L17CarParkShuttleSpot, Team.Neutral, "car park");
            if (keep == null && L17CarParkShuttle != null && PlayableShuttle == L17CarParkShuttle) PlayableShuttle = null;   // the empty one is never the level's own playable ship
            if (!L17StartShuttle) return;
            if (ShuttleTeam != Team.Red) { L17ShuttleWhy += "fort: the player is not red (the spot is the red fort's); "; return; }
            L17FortShuttle = L17Place(L17FortShuttleSpot, ShuttleTeam, "fort");
            if (L17FortShuttle != null) PlayableShuttle = L17FortShuttle;
        }

        /// <summary>One shuttle on its spot (tile x, y, heading), the landing spot rule on that exact heading; else the nearest tile ring by
        /// ring within L17SpotSearchTiles (the heading turned to a free side, ZWorld.ShuttleLandSpot), else none (why kept).</summary>
        ZObject L17Place(int[] spot, Team team, string what)
        {
            int tx0 = spot[0], ty0 = spot[1]; double hd = spot[2];
            int cx = tx0 * 16 + 8, cy = ty0 * 16 + 8;
            if (!ShuttlePadFreeAt(cx, cy, null, hd, out string why))
            {
                bool found = false;
                for (int r = 1; r <= L17SpotSearchTiles && !found; r++)
                    for (int dy = -r; dy <= r && !found; dy++)
                        for (int dx = -r; dx <= r && !found; dx++)
                        {
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                            int x = (tx0 + dx) * 16 + 8, y = (ty0 + dy) * 16 + 8;
                            if (Map == null || tx0 + dx < ShuttleEdgeTiles || ty0 + dy < ShuttleEdgeTiles || tx0 + dx >= Map.width - ShuttleEdgeTiles || ty0 + dy >= Map.height - ShuttleEdgeTiles) continue;
                            if (!ShuttleLandSpot(x, y, null, spot[2], out double h2, out _)) continue;
                            cx = x; cy = y; hd = h2; found = true;
                        }
                if (!found) { L17ShuttleWhy += what + ": " + why + "; "; return null; }
                L17ShuttlesMoved++;
                L17ShuttleWhy += what + ": its spot took no ship (" + why + "), the nearest free tile is used; ";
            }
            var s = CreatePlayableShuttle(cx, cy, team, (float)ZObject.ShuttleNormDeg(hd));
            L17ShuttlesMade++;
            return s;
        }
    }
}
