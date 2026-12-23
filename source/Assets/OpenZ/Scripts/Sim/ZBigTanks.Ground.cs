using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                                
                                                             
                                                                                                                                                   
                                                                                                                             
                                                                                                                                                  
                                                                                       
                                                                                                                                                
                                                                                                                                                     
                                                                                                                                                      
                                                                                                                                                   
                                                                                                                                            
                                                                                                                                                  
                                                                                                                                            
                                                                                                                                                   
                                                                                                                                                   
                                                                                                                                                    
                                                                                                                                                    
                                                                                                                                               
                                                                  
                                                                                                                                                
                                                                                                                                                   
                                                                                                                                                
                                                                                                                                                
                                                                                                                                                
                                                                                        
                                                                                                                                                     
                                                                                                                                                   
                                                                                                                              
                  
    public sealed partial class ZPathFinder
    {
        /// <summary>The grid kinds: Zod's vehicle grid, the heavy tanks' (wrecks open), the Bizon's (water, lava and wrecks open).</summary>
        public const int GridZod = 0, GridHeavy = 1, GridAmphib = 2, GridHeavyIce = 3, GridZodIce = 4;   // 1.6 kit l10_polish_ice: GridZodIce = Zod's vehicle grid with every crossing closed (the computer's vehicles without a ford permit, Sim/ZWorld.Ice.cs)   // 1.6 DV213 (kit l10_ice): GridHeavyIce = the heavy grid with every ice crossing closed (the computer's heavy tanks, Sim/ZWorld.Ice.cs)
        /// <summary>A water tile's weight in the Bizon's grid (one tile, before the 2x2 sum): 100 / 0.6 like Zod's 100 / 0.7 for water.</summary>
        public const int AmphibSide = 166, AmphibDiag = 235;
        /// <summary>DV192 amended (N12b): a LAVA tile's weight in the Bizon's grid (one tile, before the 2x2 sum): 8 x a dry tile's 100, so lava
        /// costs the path as it costs HP: a crossing of n lava tiles is taken only where the way round is more than about 7 n tiles longer.</summary>
        public const int AmphibLavaSide = 800, AmphibLavaDiag = 1131;

        Info[,] heavyG, heavyNR, amphG, amphNR;
        int[,] heavyRegion, amphRegion, baseSide, baseDiag;
        bool[,] waterT, lavaT, basePass, objBlocked, objDestroyable, wreckOpen;
        int gridKind, landWreckTiles;
        bool anyLava;

        /// <summary>The grid kind the vehicle reads go to now (GridZod outside every scope).</summary>
        public int GridKind => IceObeyBase(gridKind);   // 1.6 kit l10_ice_orders: a player-order grid reads as its base kind (Sim/ZWorld.IceObey.cs)
        /// <summary>A crushable wreck stands on land (the heavy tanks' grid differs from Zod's only then).</summary>
        public bool HeavyGridDiffers => landWreckTiles > 0;

        Info[,] VG => gridKind == GridHover ? hoverG : gridKind >= GridZodOrder ? IceObeyGrid(false) : gridKind == GridAmphib ? amphG : gridKind == GridHeavy ? heavyG : gridKind == GridHeavyIce && hiceG != null ? hiceG : gridKind == GridZodIce && ziceG != null ? ziceG : vehicle;   // 1.6 DV213 (kit l10_ice): + GridHeavyIce; kit l10_polish_ice: + GridZodIce
        Info[,] VGN => gridKind == GridHover ? hoverG : gridKind >= GridZodOrder ? IceObeyGrid(true) : gridKind == GridAmphib ? amphNR : gridKind == GridHeavy ? heavyNR : gridKind == GridHeavyIce && hiceNR != null ? hiceNR : gridKind == GridZodIce && ziceNR != null ? ziceNR : vehicleNoRocks;
        int[,] VR => gridKind == GridHover ? hoverRegion : gridKind >= GridZodOrder ? IceObeyRegion() : gridKind == GridAmphib ? amphRegion : gridKind == GridHeavy ? heavyRegion : gridKind == GridHeavyIce && hiceRegion != null ? hiceRegion : gridKind == GridZodIce && ziceRegion != null ? ziceRegion : vehicleRegion;

                                                                                                                                         
        public KindScope Kind(int kind)
        {
            var s = new KindScope(this, gridKind);
            gridKind = heavyG == null || kind < GridZod || (kind > GridZodIce && !(kind==GridHover && hoverG!=null) && !IceObeyKindOk(kind)) || (kind == GridHeavyIce && hiceG == null) || (kind == GridZodIce && ziceG == null) ? GridZod : kind;   // 1.6 DV213 (kit l10_ice): GridHeavyIce only on a map with crossings; kit l10_polish_ice: + GridZodIce
            return s;
        }

        public readonly struct KindScope : IDisposable
        {
            readonly ZPathFinder pf; readonly int was;
            internal KindScope(ZPathFinder p, int w) { pf = p; was = w; }
            public void Dispose() { if (pf != null) pf.gridKind = was; }
        }

        bool AmphT(int x, int y) => waterT[x, y] || lavaT[x, y];
                                                                                                                                                       
                                                                                                                         
        bool LavaLine(int tx, int ty) => gridKind == GridAmphib && lavaT != null && lavaT[tx, ty];

        /// <summary>A* hook (N12b): in the Bizon's grid on a map with lava, a start / end tile whose 2 x 2 footprint is not open moves to the nearest
        /// open one (rings 1 and 2, a fixed order), so the search runs and weighs the lava; Zod's answer there (no search, the straight line) would
        /// drive the Bizon straight through it. The path still ends at the order's own point. Every other grid kind and map: Zod's as it was.</summary>
        void AmphEnds(ref int sx, ref int sy, ref int ex, ref int ey, bool isRobot, Info[,] t)
        {
            if (isRobot || gridKind != GridAmphib || !anyLava) return;
            OpenNear(ref sx, ref sy, t); OpenNear(ref ex, ref ey, t);
        }

        void OpenNear(ref int x, ref int y, Info[,] t)
        {
            if (TileOk(x, y, x, y, false, t)) return;
            for (int r = 1; r <= 2; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        int nx = x + dx, ny = y + dy;
                        if (TileOk(nx, ny, nx, ny, false, t)) { x = nx; y = ny; AmphEndMoves++; return; }
                    }
        }

        /// <summary>Statistics (the counted check): A* ends the Bizon's grid moved to an open footprint.</summary>
        public static int AmphEndMoves;

        /// <summary>Reset hook.</summary>
        void KindReset(int w, int h)
        {
            heavyG = new Info[w, h]; heavyNR = new Info[w, h]; amphG = new Info[w, h]; amphNR = new Info[w, h];
            heavyRegion = new int[w, h]; amphRegion = new int[w, h]; baseSide = new int[w, h]; baseDiag = new int[w, h];
            waterT = new bool[w, h]; lavaT = new bool[w, h]; basePass = new bool[w, h]; objBlocked = new bool[w, h]; objDestroyable = new bool[w, h]; wreckOpen = new bool[w, h];
            HoverReset(); gridKind = GridZod; landWreckTiles = 0; anyLava = false;
        }

        /// <summary>SetTileInfo hook: the tile's terrain again (no object, no open wreck), the kinds' copies from Zod's tile.</summary>
        void KindTileInfo(int x, int y, PfTile t)
        {
            if (heavyG == null) return;
            baseSide[x, y] = vehicle[x, y].side; baseDiag[x, y] = vehicle[x, y].diag; basePass[x, y] = vehicle[x, y].passable;
            waterT[x, y] = t == PfTile.Water;
            objBlocked[x, y] = objDestroyable[x, y] = false;
            if (wreckOpen[x, y]) { wreckOpen[x, y] = false; if (!AmphT(x, y)) landWreckTiles--; }
            heavyG[x, y] = vehicle[x, y]; heavyNR[x, y] = vehicleNoRocks[x, y];
            amphG[x, y] = new Info { side = BS1(x, y, vehicle[x, y].side), diag = BD1(x, y, vehicle[x, y].diag) };
            amphNR[x, y] = amphG[x, y];
            KindPass(x, y);
        }

        /// <summary>SetImpassable hook: an object blocks (or no longer blocks) the tile.</summary>
        void KindImpass(int x, int y, bool impassable, bool destroyable)
        {
            if (heavyG == null) return;
            objBlocked[x, y] = impassable; objDestroyable[x, y] = impassable && destroyable;
            KindPass(x, y);
        }

        void KindPass(int x, int y)
        {
            ForgetRoutes();
            bool wo = wreckOpen[x, y];
            heavyG[x, y].passable = vehicle[x, y].passable || (wreckOpen[x, y] && basePass[x, y]);
            heavyNR[x, y].passable = vehicleNoRocks[x, y].passable || (wreckOpen[x, y] && basePass[x, y]);
            if (AmphT(x, y))
            {
                amphG[x, y].passable = !objBlocked[x, y] || wo;
                amphNR[x, y].passable = !objBlocked[x, y] || objDestroyable[x, y] || wo;
            }
            else
            {
                amphG[x, y].passable = heavyG[x, y].passable;
                amphNR[x, y].passable = heavyNR[x, y].passable;
            }
            IceMirror(x, y);
            HoverUpdate(x,y);   // 1.6 DV213 (kit l10_ice): GridHeavyIce follows the heavy grid (Sim/ZWorld.Ice.cs)
        }

        /// <summary>The world's map-load hook: tile (x, y) is lava (open in the Bizon's grid).</summary>
        public void KindMarkLava(int x, int y)
        {
            if (heavyG == null || !TileOnMap(x, y)) return;
            lavaT[x, y] = true; anyLava = true;
            amphG[x, y].side = amphNR[x, y].side = AmphibLavaSide; amphG[x, y].diag = amphNR[x, y].diag = AmphibLavaDiag;
            KindPass(x, y);
        }

        /// <summary>The world's map-load hook, after Zod's SetTileWideWeights: the heavy grid takes Zod's 2x2 sums, the Bizon's grid sums its own
        /// tile weights over the same 2x2 (zpath_finding.cpp:473-546).</summary>
        public void KindWide()
        {
            ForgetRoutes();
            if (heavyG == null) return;
            for (int i = 0; i < W; i++)
                for (int j = 0; j < H; j++)
                {
                    heavyG[i, j].side = heavyNR[i, j].side = vehicle[i, j].side; heavyG[i, j].diag = heavyNR[i, j].diag = vehicle[i, j].diag;
                    int s = BS(i, j), d = BD(i, j);
                    if (i + 1 < W) { s += BS(i + 1, j); d += BD(i + 1, j); }
                    if (j + 1 < H) { s += BS(i, j + 1); d += BD(i, j + 1); }
                    if (i + 1 < W && j + 1 < H) { s += BS(i + 1, j + 1); d += BD(i + 1, j + 1); }
                    amphG[i, j].side = amphNR[i, j].side = s; amphG[i, j].diag = amphNR[i, j].diag = d;
                }
        }

        int BS(int i, int j) => BS1(i, j, baseSide[i, j]);
        int BD(int i, int j) => BD1(i, j, baseDiag[i, j]);
        /// <summary>One tile's weight in the Bizon's grid: lava (N12b), water, else the terrain's own.</summary>
        int BS1(int i, int j, int dry) => lavaT[i, j] ? AmphibLavaSide : waterT[i, j] ? AmphibSide : dry;
        int BD1(int i, int j, int dry) => lavaT[i, j] ? AmphibLavaDiag : waterT[i, j] ? AmphibDiag : dry;

        /// <summary>A crushable wreck's footprint tile: open for the heavy tanks (on land) and the Bizon (land and water) until SetTileInfo
        /// gives the tile its terrain back (the wreck destroyed).</summary>
        public void KindOpenWreckTile(int x, int y)
        {
            if (heavyG == null || !TileOnMap(x, y) || wreckOpen[x, y]) return;
            wreckOpen[x, y] = true;
            if (!AmphT(x, y)) landWreckTiles++;
            KindPass(x, y);
        }

                                                                                                  
        void KindRegions()
        {
            if (heavyG == null) return;
            BuildRegions(heavyG, heavyRegion); BuildRegions(amphG, amphRegion); IceRegions();
            if(hoverG!=null) BuildRegions(hoverG,hoverRegion);   // 1.6 DV213 (kit l10_ice)
        }

        /// <summary>Checks: tile passable for a vehicle on grid kind k (no scope needed).</summary>
        public bool TilePassableKind(int tx, int ty, int k)
        {
            if (!TileOnMap(tx, ty)) return false;
            var g = k == GridHover && hoverG!=null ? hoverG : k == GridAmphib && amphG != null ? amphG : k == GridHeavy && heavyG != null ? heavyG : k == GridHeavyIce && hiceG != null ? hiceG : k == GridZodIce && ziceG != null ? ziceG : vehicle;   // 1.6 DV213 (kit l10_ice); kit l10_polish_ice: + GridZodIce
            return g[tx, ty].passable;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV192 the Bizon is amphibious (ZGame: on at every start, off in 'Zod exact'; headless default off).</summary>
        public static bool BizonAmphibDeviation = false;
        /// <summary>DV193 the heavy tank, the Bizon and the Mammoth crush vehicle wrecks (ZGame: on at every start, off in 'Zod exact'; headless default off).</summary>
        public static bool BigTankWreckDeviation = false;
        /// <summary>DV192: the Bizon's pace on a water or lava tile (x its move speed; Zod's robots wade at 0.7).</summary>
        public const double BizonWadePace = 0.6;
                                                                                                                                                        
                                                                                                                                                        
                                                                                                                                                     
                                                                                                                          
        public const int BizonLavaDieTicks = 2700;
        /// <summary>Statistics (the counted check): HP lava took from Bizons, Bizons lava destroyed.</summary>
        public static int BizonLavaDealt, BizonLavaBurns;

        /// <summary>DV192 amended (N12b): once a tick after the robots' lava (ZWorld.Tick): every live Bizon whose centre is on a lava tile loses its heat
        /// damage; off the lava it stops at once. Whole numbers only (a long remainder per hull), object order, no random draw, no clock.</summary>
        void BizonHeatTick()
        {
            if (!BizonAmphibDeviation || !BizonDeviation || !Map.HasLava || GameOver) return;    // (like the robots' lava: nothing bites after the game is over)
            int n = Objects.Count;
            for (int i = 0; i < n && i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (o.Kind != ZKind.Vehicle || o.Type != ZBigTanks.Bizon || o.Destroyed || o.KillAt >= 0 || o.MaxHealth <= 0) continue;
                if (!InLavaNow(o)) { o.BizonLavaTicks = 0; o.BizonHeatAcc = 0; continue; }      // out: the burn stops at once
                o.BizonLavaTicks++;
                o.BizonHeatAcc += o.MaxHealth;
                long d = o.BizonHeatAcc / BizonLavaDieTicks;
                if (d <= 0) continue;
                o.BizonHeatAcc -= d * BizonLavaDieTicks;
                int hp0 = o.Health;
                o.DamageHealth(d >= int.MaxValue ? int.MaxValue : (int)d);                       // heat: no attacker, no fire hit, no event of its own
                int took = hp0 - o.Health; o.BizonLavaTaken += took; BizonLavaDealt += took;
                if (o.Destroyed) { BizonLavaBurns++; UpdateObjectHealth(o); }                    // the usual vehicle death, no killer
            }
        }

                                                                                                                                                        
                                                                                                                                                       
                                                                                                                                                
                                                                                           
        internal Func<int, int, bool> BizonDrySkip(int x, int y, Func<int, int, bool> skip)
        {
            if (Path.GridKind != ZPathFinder.GridAmphib || !Map.HasLava || x < 0 || y < 0 || Map.LavaAt(x >> 4, y >> 4)) return null;
            BizonDryGoals++;
            return (px, py) => (skip != null && skip(px, py)) || FootLava(px, py);
        }

        /// <summary>A vehicle footprint centred on (px, py) (ZReach.FootCentre: the corner of its 2 x 2 tiles) touches a lava tile.</summary>
        bool FootLava(int px, int py)
        {
            int tx = (px - 16) >> 4, ty = (py - 16) >> 4;
            return Map.LavaAt(tx, ty) || Map.LavaAt(tx + 1, ty) || Map.LavaAt(tx, ty + 1) || Map.LavaAt(tx + 1, ty + 1);
        }

        /// <summary>Statistics (the counted check): nearest-point searches held off the lava for a Bizon.</summary>
        public static int BizonDryGoals;

        /// <summary>The parity report and the older counted checks: both off while this lives.</summary>
        public static IDisposable BigTankGroundOff() => new BigTankGroundOffHold();
        sealed class BigTankGroundOffHold : IDisposable
        {
            readonly bool a = BizonAmphibDeviation, b = BigTankWreckDeviation;
            public BigTankGroundOffHold() { BizonAmphibDeviation = false; BigTankWreckDeviation = false; }
            public void Dispose() { BizonAmphibDeviation = a; BigTankWreckDeviation = b; }
        }

        /// <summary>Statistics (the counted check): ticks a Bizon drove on water / lava, rams refused for a wet tank or target, wrecks crushed.</summary>
        public static int BizonWadeTicks, BizonWetRamRefused, BigTankWreckCrushes;

        readonly List<ZObject> crushWrecks = new List<ZObject>();
        /// <summary>The vehicle wrecks the big tanks may crush (read only, checks).</summary>
        public IReadOnlyList<ZObject> CrushableWrecks => crushWrecks;

        /// <summary>The grid kind the rules read for unit o: GridAmphib for a Bizon (DV192 + DV181), GridHeavy for a heavy tank / Mammoth / Bizon
        /// while a crushable wreck stands on land (DV193), else Zod's.</summary>
        public int GridKindOf(ZObject o)
        {
            if (o == null || o.Kind != ZKind.Vehicle) return ZPathFinder.GridZod;
            if (o.IsHovercraft) return ZPathFinder.GridHover;
            if (BizonAmphibDeviation && o.Type == ZBigTanks.Bizon && BizonDeviation) return ZPathFinder.GridAmphib;
            { int ik = IceCpuKind(o); if (ik >= 0) return ik; }   // 1.6 kit l10_polish_ice (IceCpuFordGate): the computer's vehicles see the crossings closed without a ford permit (Sim/ZWorld.Ice.cs)
            if (IceDeviation && iceSlabs.Count > 0 && (o.Type == ZBigTanks.Heavy || o.Type == ZBigTanks.Mammoth)) return IsHumanTeam(o.Owner) ? IceObeyKind(o, ZPathFinder.GridHeavy) : ZPathFinder.GridHeavyIce;   // 1.6 DV213 (kit l10_ice): a player's: crossings x8; the computer's: closed (Sim/ZWorld.Ice.cs)
            if (BigTankWreckDeviation && Path.HeavyGridDiffers && WreckCrusherType(o.Type)) return IceObeyKind(o, ZPathFinder.GridHeavy);
            return IceObeyKind(o, ZPathFinder.GridZod);   /* 1.6 kit l10_ice_orders (N36): Sim/ZWorld.IceObey.cs */
        }

        /// <summary>DV193: the heavy tank (v1 / v2) and the two big tanks with their own switch on.</summary>
        public static bool WreckCrusherType(string type) => type == ZBigTanks.Heavy || (ZBigTanks.Is(type) && ZBigTanks.On(type));

        /// <summary>Tick hook (the objects' loop): o's ProcessServer, inside its grid kind; then a wreck its box touches is crushed.</summary>
        void ProcessServerKind(ZObject o)
        {
            int k = GridKindOf(o);
            if (k == ZPathFinder.GridZod) { o.ProcessServer(Time); return; }
            using (Path.Kind(k)) o.ProcessServer(Time);
            if (BigTankWreckDeviation && crushWrecks.Count > 0 && WreckCrusherType(o.Type)) BigTankWreckContact(o);
        }

        /// <summary>InitPathfinding hook, after Zod's wide weights: the lava tiles open in the Bizon's grid, its 2x2 weights.</summary>
        void BigTankGridsInit()
        {
            if (Map.HasLava)
                for (int j = 0; j < Map.height; j++)
                    for (int i = 0; i < Map.width; i++)
                        if (Map.LavaAt(i, j)) Path.KindMarkLava(i, j);
            Path.KindWide();
        }

        /// <summary>WreckImpassables hook: a vehicle wreck's footprint opens for the crushing tanks (DV193); cleared, it leaves the list (its tiles
        /// get their terrain back through SetTileInfo).</summary>
        void BigTankWreckTiles(ZObject o, bool set)
        {
            if (o == null || !o.VehicleWreck) return;
            if (!set) { crushWrecks.Remove(o); return; }
            if (!BigTankWreckDeviation) return;
            int tx = o.LocX / 16, ty = o.LocY / 16, w = Math.Max(1, o.WidthPix / 16), h = Math.Max(1, o.HeightPix / 16);
            for (int i = tx; i < tx + w; i++)
                for (int j = ty; j < ty + h; j++) Path.KindOpenWreckTile(i, j);
            if (!crushWrecks.Contains(o)) crushWrecks.Add(o);
        }

        /// <summary>DV193: every live crushable wreck under the tank's box (shrunk by 1 px) is crushed now: destroyed by the game's death path,
        /// the tank as the attacker (no kill credit: the wreck is neutral; no debris shell: not a map object).</summary>
        void BigTankWreckContact(ZObject o)
        {
            if (o.Destroyed || o.KillAt >= 0) return;
            int x0 = o.LocX + 1, y0 = o.LocY + 1, x1 = o.LocX + o.WidthPix - 1, y1 = o.LocY + o.HeightPix - 1;
            for (int k = 0; k < crushWrecks.Count; k++)
            {
                var w = crushWrecks[k];
                if (w.Destroyed || w.KillAt >= 0) continue;
                if (x1 <= w.LocX || y1 <= w.LocY || x0 >= w.LocX + w.WidthPix || y0 >= w.LocY + w.HeightPix) continue;
                w.SetHealth(0); BigTankWreckCrushes++;
                UpdateObjectHealth(w, o.Id);
            }
        }

        /// <summary>DV192: water (any class of it) or lava under the pixel.</summary>
        public bool WetTile(int px, int py)
        {
            if (px < 0 || py < 0) return false;
            int tx = px >> 4, ty = py >> 4;
            var c = Map.ClassAt(tx, ty);
            return c == ZClass.Water || c == ZClass.DeepWater || Map.LavaAt(tx, ty);
        }

        /// <summary>DV192: a water or lava tile under the unit's box (shrunk by 1 px).</summary>
        public bool WetBox(ZObject o)
        {
            if (o == null) return false;
            int x0 = (o.LocX + 1) >> 4, y0 = (o.LocY + 1) >> 4, x1 = (o.LocX + o.WidthPix - 2) >> 4, y1 = (o.LocY + o.HeightPix - 2) >> 4;
            for (int j = y0; j <= y1; j++)
                for (int i = x0; i <= x1; i++)
                {
                    var c = Map.ClassAt(i, j);
                    if (c == ZClass.Water || c == ZClass.DeepWater || Map.LavaAt(i, j)) return true;
                }
            return false;
        }
    }

    public partial class ZObject
    {
        /// <summary>DV193: a vehicle wreck (DV39's harbour car wrecks, the checks' test wreck) the heavy tank, the Bizon and the Mammoth crush.
        /// Never set on the Unit editor's holo obstacle.</summary>
        public bool VehicleWreck;
        /// <summary>DV192 amended (N12b): ticks this Bizon has been in lava without a break (0 off it; the view's glow), the HP lava has taken from it in
        /// all (never goes down: the view's char), the burn's fixed-point remainder (x BizonLavaDieTicks).</summary>
        public int BizonLavaTicks, BizonLavaTaken;
        internal long BizonHeatAcc;

        /// <summary>ProcessMoveCore hook (the tile pace): a Bizon in its own grid on a water / lava tile drives at ZWorld.BizonWadePace.</summary>
        internal double BizonWadePace(double tile)
        {
            if (World == null || World.Path.GridKind != ZPathFinder.GridAmphib || Type != ZBigTanks.Bizon || !World.WetTile(CenterX, CenterY)) return tile;
            ZWorld.BizonWadeTicks++;
            return ZWorld.BizonWadePace;
        }

        /// <summary>RamTargetOk hook (DV192): no ram / crush start or drive while this tank or its target stands in water or lava.</summary>
        bool RamWet(ZObject t)
        {
            if (!ZWorld.BizonAmphibDeviation || World == null || t == null) return false;
            if (!World.WetBox(this) && !World.WetBox(t)) return false;
            ZWorld.BizonWetRamRefused++;
            return true;
        }
    }
}
