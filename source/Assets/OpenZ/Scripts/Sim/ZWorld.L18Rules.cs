using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                               
                                                                                                                                              
                                                                                                                                                 
                                                                                                                                        
                            
                                                                                                                                               
                                                                                                                                          
                                                                                                                                                
                                                                                                                                              
                                                                                                                                            
                                                                                                                                                 
                                                                                                                                              
                                                                                                                                           
                                                                               
                                                                                                                                                  
                                                                                                                                            
                                                                                                                                         
                                                                                                                                                   
                                                                                                                                                  
                                                                                                                                                
                                                                                                                                               
                                                                                                                                                
                                                                                                                                          
                                                                                                                                              
                                                                                                                                               
                                                                                                                                                      
                                                                                                                                                
                                                                                                                                            
                                                                                                                                               
                                                                                                                     
                                                                                                                                               
                                                                                                                                             
                                                                                                                                                 
                                                                                                    
               
                                                                          
                  
    public sealed partial class ZWorld
    {
                                                                                                         
        public const string L18MapFile = "p02_bb_orig18.map";
        /// <summary>This world plays level 18's map.</summary>
        public bool L18Map => Map != null && string.Equals(Map.file, L18MapFile, StringComparison.OrdinalIgnoreCase);

        // ------------------------------------------------------------------ DV197 the two river stumps
        /// <summary>DV197 switch (off = Zod: the pools are open water everywhere).</summary>
        public static bool L18StumpsDeviation = false;
                                                                                                                                                 
                                                                                                                                                
                                                                                                                                                       
        public static readonly int[] L18StumpTiles = { };
        public static readonly string[] L18StumpIds = { "R1", "R2" };
        /// <summary>The footprints made at map load (tile x, y, w, h; read only for the view and the checks).</summary>
        public readonly List<int[]> L18Stumps = new List<int[]>();
        public int L18StumpsRefused { get; private set; }

        /// <summary>ZWorld.Create hook, right after the harbour wrecks (DV39): no object is made, only tiles are closed.</summary>
        void AddL18Stumps()
        {
            L18Stumps.Clear(); L18StumpsRefused = 0;
            if (!L18StumpsDeviation || !L18Map) return;
            var t = L18StumpTiles;
            for (int k = 0; k + 3 < t.Length; k += 4)
            {
                int tx = t[k], ty = t[k + 1], w = t[k + 2], h = t[k + 3];
                if (!L18StumpSpotFree(tx, ty, w, h)) { L18StumpsRefused++; continue; }
                for (int i = tx; i < tx + w; i++)
                    for (int j = ty; j < ty + h; j++) Path.SetImpassable(i, j, true, false);
                L18Stumps.Add(new[] { tx, ty, w, h });
            }
        }

        /// <summary>DV197: every footprint tile is shallow water and passable, and no object stands on it.</summary>
        public bool L18StumpSpotFree(int tx, int ty, int w, int h)
        {
            for (int i = tx; i < tx + w; i++)
                for (int j = ty; j < ty + h; j++)
                    if (Map.ClassAt(i, j) != ZClass.Water || !Path.TilePassable(i, j, true)) return false;
            var probe = new ZObject { WidthPix = w * 16, HeightPix = h * 16 }; probe.SetCords(tx * 16, ty * 16);
            foreach (var o in Objects) if (!o.Destroyed && probe.IntersectsObject(o)) return false;
            return true;
        }

        /// <summary>DV197: tile (tx, ty) is under a stump made at map load (the view and the checks).</summary>
        public bool L18StumpAt(int tx, int ty)
        {
            foreach (var r in L18Stumps) if (tx >= r[0] && tx < r[0] + r[2] && ty >= r[1] && ty < r[1] + r[3]) return true;
            return false;
        }

        // ------------------------------------------------------------------ DV198 the big tanks in the start set
        /// <summary>DV198 switch (off = Zod: the map's heavy and medium tank).</summary>
        public static bool L18BigTanksDeviation = false;
                                                                                                                                                  
                                                                                                                                                    
                                                                                                                                                   
                                                                                                                                      
        public static bool L18BigTanksEmpty = true;
                                                                                                                                             
                                                                                                                                                 
                                                                                                                                                  
                                                                                                                                                       
                                                                                                                                             
                                                                                                                                
                                                                                                                                                     
                                                                                                                                                    
                                                                                                                                                 
                                                                                                                                                  
                                                                                                 
        public static readonly (int tx, int ty, string from, string to, int dtx, int dty, string side)[] L18BigTankSpots =
        {
            (8, 20, "medium", ZBigTanks.Mammoth, 74, 33, ""),                                                                                                                                                                                                                                                                                                                                                                                                                                                   
            (83, 110, "crane", ZBigTanks.Bizon, 51, 88, "red"),                                                                                                                                                                                                                                                                                                                                                                                                  
        };
                                                                                                                                                 
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                                       
        public static readonly (int tx, int ty, int mtx, int mty, float fx, float fy)[] L18BigTankMoves =
        {
            (83, 110, 78, 110, 9f, 0f),   // the EMPTY Bizon: tile (78, 110) (Unity x 158, z -222), his red box: on the bottom road below the factory, 5 tiles left of the crossing, front to the east
        };
                                                                                                                                                                                   
        public static (int x, int y) L18BigTankTile(int tx, int ty)
        {
            foreach (var m in L18BigTankMoves) if (m.tx == tx && m.ty == ty) return (m.mtx, m.mty);
            return (tx, ty);
        }
                                                                                                                                                    
                                                           
        void L18BigTankMove(ZObject made, ZMapData.Obj o)
        {
            foreach (var m in L18BigTankMoves)
                if (m.tx == o.x && m.ty == o.y)
                {
                    made.SetCords(m.mtx * 16, m.mty * 16);
                    made.ZoneIndex = GetZoneIndex(made.LocX, made.LocY);
                    made.InitRealMoveSpeed(Map);
                    made.FaceX = m.fx; made.FaceY = m.fy;
                }
        }
        /// <summary>The big tanks made at map load (read only for the view and the checks).</summary>
        public readonly List<ZObject> L18BigTanks = new List<ZObject>();
        /// <summary>EMPTY start: the robot standing beside each empty big tank (the replaced tank's driver: one robot of his side, no squad); read
        /// only for the view (its view is made at the start: View/OzL18Rules.cs) and the checks.</summary>
        public readonly List<ZObject> L18BigTankDrivers = new List<ZObject>();
        /// <summary>EMPTY start: drivers that found no free tile beside their tank (none made).</summary>
        public int L18BigTankDriversRefused { get; private set; }

        /// <summary>ZWorld.CreateFromMap hook: the type a map vehicle is made as (the big tank on its spot, else the map's own type).</summary>
        string L18BigTankTypeAt(ZMapData.Obj o, string type)
        {
            if (!L18BigTanksDeviation || o == null || o.Category != "vehicle" || !L18Map) return type;
            foreach (var s in L18BigTankSpots)
                if (s.tx == o.x && s.ty == o.y && s.from == type && ZBigTanks.On(s.to)) return s.to;
            return type;
        }

                                                                                                                                                        
        Team L18BigTankOwner(ZMapData.Obj o, string type, Team owner) =>
            L18BigTanksEmpty && L18BigTanksDeviation && type != o.Type && ZBigTanks.Is(type) ? Team.Neutral : owner;

        /// <summary>ZWorld.CreateFromMap hook, after the object is made: the list for the view and the checks.</summary>
        void L18BigTankMade(ZObject made, ZMapData.Obj o)
        {
            if (made != null && L18BigTanksDeviation && made.Kind == ZKind.Vehicle && ZBigTanks.Is(made.Type) && o != null && o.Type != made.Type) L18BigTanks.Add(made);
        }

                                                                                                                                                  
                                                                                                                                                     
                                                                                                                                                 
                                                                                   
        void AddL18BigTankDrivers()
        {
            L18BigTankDrivers.Clear(); L18BigTankDriversRefused = 0;
            if (L18BigTanksDeviation && L18Map) foreach (var t in L18BigTanks) if (!t.Destroyed && t.Source != null) L18BigTankMove(t, t.Source);                                                                                        
            if (!L18BigTanksDeviation || !L18BigTanksEmpty || !L18Map) return;
            foreach (var t in L18BigTanks)
            {
                if (t.Destroyed || t.Owner != Team.Neutral || t.Drivers.Count > 0 || t.Source == null) continue;
                var side = ParseOwner(t.Source.owner);
                int dtx = -1, dty = -1; bool fixedTile = false;
                foreach (var s in L18BigTankSpots)
                    if (s.tx == t.Source.x && s.ty == t.Source.y)
                    {
                        if (side == Team.Neutral && !string.IsNullOrEmpty(s.side)) { side = ParseOwner(s.side); dtx = s.dtx; dty = s.dty; fixedTile = true; }   // bizon_far_r3: a NEUTRAL entry's big tank: the spot's driver on his own fixed tile by his fort
                        else { dtx = s.dtx + (t.LocX / 16 - s.tx); dty = s.dty + (t.LocY / 16 - s.ty); }   // a tank DV66 moved keeps its driver on the same side
                    }
                if (side == Team.Neutral) continue;
                if (!L18DriverTileFree(dtx, dty))
                {
                    bool found = false; int tx0 = fixedTile ? dtx : t.LocX / 16, ty0 = fixedTile ? dty : t.LocY / 16;   // bizon_far_r3: a fixed driver tile is searched round itself
                    for (int r = 2; r <= 5 && !found; r++)
                        for (int j = ty0 - r; j <= ty0 + 1 + r && !found; j++)
                            for (int i = tx0 - r; i <= tx0 + 1 + r && !found; i++)
                            {
                                if (Math.Max(Math.Max(tx0 - i, i - tx0 - 1), Math.Max(ty0 - j, j - ty0 - 1)) != r) continue;   // this ring only
                                if (L18DriverTileFree(i, j)) { dtx = i; dty = j; found = true; }
                            }
                    if (!found) { L18BigTankDriversRefused++; continue; }
                }
                L18BigTankDrivers.Add(CreateRobotGroup(ZBigTanks.FirstDriver(t.Source.Type), dtx * 16, dty * 16, side, 1));
            }
        }

                                                                                                                                                
                                                                                                                        
                                                                                                                                                
        bool L18DriverTileFree(int tx, int ty)
        {
            if (tx < 1 || ty < 1 || tx >= Map.width - 1 || ty >= Map.height - 1) return false;
            var c = Map.ClassAt(tx, ty);
            if ((c != ZClass.Ground && c != ZClass.Road) || !Path.TilePassable(tx, ty, true)) return false;
            int cx = tx * 16 + 8, cy = ty * 16 + 8;
            var probe = new ZObject { WidthPix = 32, HeightPix = 32 }; probe.SetCords(tx * 16 - 8, ty * 16 - 8);
            foreach (var o in Objects)
            {
                if (o.Destroyed || (o.Kind == ZKind.MapItem && o.Type == "flag")) continue;
                if (probe.IntersectsObject(o)) return false;
                if (o.Kind == ZKind.Vehicle || o.Kind == ZKind.Cannon)
                {
                    long dx = o.CenterX - cx, dy = o.CenterY - cy;
                    if (dx * dx + dy * dy < (long)L18DriverClearPx * L18DriverClearPx) return false;
                }
            }
            if (InExitLane(cx, cy, ZPathing.RobotRadius)) return false;
            if (ParkingKeepOut.Count > 0 && ParkingKeepOutMap == Map.file)
                foreach (var k in ParkingKeepOut) { long dx = k.x - cx, dy = k.y - cy; if (dx * dx + dy * dy <= (long)(k.r + 8) * (k.r + 8)) return false; }
            return true;
        }
        /// <summary>EMPTY start: the driver's least middle-to-middle distance to any vehicle or cannon (px; 36 px = 4.5 m).</summary>
        public const int L18DriverClearPx = 36;

        // ------------------------------------------------------------------ DV200 the optional shuttle
        /// <summary>DV200 switch (off = level 18 has no shuttle of its own).</summary>
        public static bool L18ShuttleDeviation = false;
        /// <summary>DV200: the SHUTTLE box's answer for this level start (level 18, EASY / MEDIUM, the box on).</summary>
        public static bool L18StartShuttle = false;
        /// <summary>The red player's start shuttle: tile x, tile y (its middle on that tile's middle), heading (deg; 0 = east, 90 = south).</summary>
        public static readonly int[] L18RedFortShuttleSpot = { 75, 76, 0 };
        /// <summary>The blue player's start shuttle.</summary>
        public static readonly int[] L18BlueFortShuttleSpot = { 54, 41, -90 };
                                                                                                                                                      
                                                                                                                                                         
                                                                                                                                                  
                                                                                                                                                                                       
                                                                                                    
        public static readonly string[] L18HeadStartTypes = { "jeep", "jeep", "light" };
        /// <summary>The shuttle made at map load (null: another level, HARD, the box off, a switch off).</summary>
        public ZObject L18FortShuttle { get; private set; }
        public int L18ShuttlesMade { get; private set; }
                                                                                 
        public string L18ShuttleWhy { get; private set; } = "";

        /// <summary>ZWorld.Create hook, right after DV144's side shuttles: the player's ship by his fort when the box asks.</summary>
        void AddL18Shuttle()
        {
            L18FortShuttle = null; L18ShuttlesMade = 0; L18ShuttleWhy = "";
            if (!L18ShuttleDeviation || !ShuttlePlayableDeviation || !ShuttleOn || !L18Map) return;
            if (!L18StartShuttle) { L18ShuttleWhy = "the box did not ask for one"; return; }
            var spot = ShuttleTeam == Team.Blue ? L18BlueFortShuttleSpot : ShuttleTeam == Team.Red ? L18RedFortShuttleSpot : null;
            if (spot == null) { L18ShuttleWhy = "no player team"; return; }
            int movedBefore = SideShuttlesMoved;
            L18FortShuttle = SidePlace(spot, ShuttleTeam, "level 18 fort");
            L18ShuttleWhy = SideShuttlesMoved != movedBefore ? "moved: its spot took no ship" : L18FortShuttle == null ? "no free spot" : "";
            if (L18FortShuttle == null) return;
            L18ShuttlesMade++;
            PlayableShuttle = L18FortShuttle;
        }

                                                                                                                                                
        public static IDisposable L18RulesOff() => new L18RulesOffHold();
        sealed class L18RulesOffHold : IDisposable
        {
            readonly bool a = L18StumpsDeviation, b = L18BigTanksDeviation, c = L18ShuttleDeviation, d = L18StartShuttle;
            public L18RulesOffHold() { L18StumpsDeviation = false; L18BigTanksDeviation = false; L18ShuttleDeviation = false; L18StartShuttle = false; }
            public void Dispose() { L18StumpsDeviation = a; L18BigTanksDeviation = b; L18ShuttleDeviation = c; L18StartShuttle = d; }
        }
    }
}
