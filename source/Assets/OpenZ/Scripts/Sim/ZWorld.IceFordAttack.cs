using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                           
                                                                                                                                             
                                                                                                                                           
                                                                                                                                           
                                                                                                                                                
                                                                                                              
                                                                                                                                              
                                                                                                                                           
                                                                                                                                          
                                                                                                                                       
                                                                                                                                          
                                                                                                                                           
                                                                                                                                        
                                                                                                                                            
                                                                                                                                           
                                                                                                   
                                                                                                                                           
                                                                                                                        
                                                                                                                                             
                                                                                                                                                    
       
                                                                                                                                              
                                                                                                                        
                                                                                                                      
                                                                                                                                               
                                                                                                                                             
                                                                                                                                            
                                                                                                                                         
                                                
                                                                                                                                          
                                                                                                                                            
                                                                                                                                      
                                                                                                                                              
                                                                                                                                           
                                                                                                                                        
                                                                                                                                             
                                                                                                                                             
                                                                                                                                              
                                                                                                                                           
                                                                                                                                               
                                                                                                                                             
                                                                                                        
                                                                                                                                               
                                                                                                                                         
                                                                                                  
                                                                                                                                               
                                                                                                                                             
                                                              
                  
    public sealed partial class ZWorld
    {
        /// <summary>N39 switch: Ctrl + right-click on a ford = force attack the ford (its slab wears from the blasts).</summary>
        public static bool IceFordAttack = true;

        /// <summary>The map item type of a ford target (never drawn; no view is made for an object without map source).</summary>
        public const string IceFordAttackType = "ice_ford";

        /// <summary>The item's hit points (put back every tick; x 100 stays inside an int for any percent sum).</summary>
        public const int IceFordAttackHealth = 10000000;

                                                                                                                  
        public const int IceFordAttackRefBase = -7000;
        public static int IceFordAttackRef(int k) => IceFordAttackRefBase - k;
        static int IceFordAttackSlabOfRef(int refId) => refId <= IceFordAttackRefBase && refId > IceFordAttackRefBase - 4096 ? IceFordAttackRefBase - refId : -1;

        /// <summary>Counters (checks, the view's note; never read by the rules): orders resolved, items made, attack waypoints dropped at a break.</summary>
        public int IceFordAttackOrders, IceFordAttackItemsMade, IceFordAttackStops;

        ZObject[] iceFordAttackItems;

        /// <summary>The input: the slab index under pixel (px, py) that can be attacked now (whole, not broken), -1 none or the switch off.</summary>
        public int IceFordAttackSlabAt(int px, int py)
        {
            if (!IceFordAttack || iceSlabs.Count == 0) return -1;
            int s = IceSlabIndex(px >> 4, py >> 4);
            return s < 0 || iceSlabs[s].Broken ? -1 : s;
        }

        /// <summary>Checks: slab k's target item (null: none made yet).</summary>
        public ZObject IceFordAttackItem(int k) => iceFordAttackItems == null || k < 0 || k >= iceFordAttackItems.Length ? null : iceFordAttackItems[k];

                                                                                                                                                
                                                                                                                                              
                                                                                                                                               
                                                                                                               
        void IceFordAttackOrder(ZObject o, ref ZWaypoint wp)
        {
            int k = IceFordAttackSlabOfRef(wp.refId);
            if (k < 0) return;
            wp.refId = -1;                                                               // no object: CanAttackObject refuses, Ctrl's force-fire refuses the fallback
            if (!IceFordAttack || o == null || k >= iceSlabs.Count || iceSlabs[k].Broken || !IsHumanTeam(o.Owner)) return;
            bool burn = !o.HasExplosives() && IceFordBurnOk(o, k);                       // kit l10_ford_burn: a Pyro burns it
            if (!o.CanAttack() || !(o.HasExplosives() || burn)) return;                                                                                     
            var it = IceFordAttackItemFor(k);
            wp.refId = it.Id; wp.x = it.CenterX; wp.y = it.CenterY;
            IceFordAttackOrders++;
            if (burn) IceFordBurnOrders++;
        }

        ZObject IceFordAttackItemFor(int k)
        {
            if (iceFordAttackItems == null || iceFordAttackItems.Length != iceSlabs.Count) iceFordAttackItems = new ZObject[iceSlabs.Count];
            var it = iceFordAttackItems[k];
            if (it != null && Get(it.Id) == it) return it;
            IceFordAttackAim(iceSlabs[k], out int tx, out int ty);
            it = CreateObject("map_item", IceFordAttackType, tx * 16, ty * 16, Team.Neutral);
            it.MaxHealth = it.Health = IceFordAttackHealth;
            iceFordAttackItems[k] = it; IceFordAttackItemsMade++;
            return it;
        }

        /// <summary>The item's tile: the slab tile with the most tiles of the same slab within 2 tiles; ties nearest the slab's centre, then the
        /// first in the slab's tile list (row by row).</summary>
        void IceFordAttackAim(IceSlab sl, out int bx, out int by)
        {
            int w = Map.width, best = -1; long bestD = long.MaxValue; bx = sl.TX0; by = sl.TY0;
            foreach (int t in sl.Tiles)
            {
                int tx = t % w, ty = t / w, n = 0;
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (IceSlabIndex(tx + dx, ty + dy) == sl.Index) n++;
                long ex = tx * 16 + 8 - sl.CenterPxX, ey = ty * 16 + 8 - sl.CenterPxY, d = ex * ex + ey * ey;
                if (n > best || (n == best && d < bestD)) { best = n; bestD = d; bx = tx; by = ty; }
            }
        }

        /// <summary>IceTick (after the slabs' step): the items' hit points back; a broken slab's item is no target: its attackers stop.
        /// Kit l10_ford_burn: the burn's own step first (scorch, heat, the Pyros' stop at the floor).</summary>
        void IceFordAttackTick()
        {
            if (iceFordAttackItems == null) return;
            IceFordBurnTick();
            for (int k = 0; k < iceFordAttackItems.Length; k++)
            {
                var it = iceFordAttackItems[k];
                if (it == null) continue;
                if (it.Health < it.MaxHealth) it.Health = it.MaxHealth;
                if (k >= iceSlabs.Count || !iceSlabs[k].Broken) continue;
                int n = Objects.Count;
                for (int i = 0; i < n && i < Objects.Count; i++) if (Objects[i].IceFordAttackStop(it)) IceFordAttackStops++;
            }
        }

                                                                                                                                     
        /// <summary>Kit l10_ford_burn switch: a Pyro's Ctrl attack on a ford flames it (wear down to the floor, never a break). Off = kit
        /// l10_ford_attack exactly (a Pyro is refused at a ford, no scorch, the jeep and Bizon rules never run).</summary>
        public static bool IceFordBurn = true;

        /// <summary>The wear of one flame shot (a Pyro fires every 0.1 s: a squad of four = 400 a second); the lowest strength the flame may
        /// leave (inside the critical stage 1..6500; under a light tank's entry hit 4500, so a light tank and a jeep sink there too); the burn
        /// heat of one shot and its cap (decays 1 a tick: about 5 s to die down from full).</summary>
        public const int IceFordBurnWearPerShot = 22                                                                                        , IceFordBurnFloorKept = 2500 /* 1.6 kit rules16_ford_hole_and_burn (N99): the floor is now the property IceFordBurnFloor, 0 with IceFordBurnBreaks (Sim/ZWorld.FordHoleBurn.cs) */, IceFordBurnHeatPerShot = 10, IceFordBurnHeatMax = 500;

        /// <summary>Counters (checks, the look hook and the view; never read by the rules): Pyro orders taken on a ford, flame shots that
        /// reached a slab, Pyro attacks ended at the floor, slabs burning now (heat above 0), the worst stage a flamed slab reached, the slabs
        /// scorched now, jeep entry hits and Bizon entries without a hit on a scorched slab.</summary>
        public int IceFordBurnOrders, IceFordBurnShots, IceFordBurnStops, IceFordBurnSlabsBurning, IceFordBurnStageReached, IceFordBurnScorched, IceFordBurnJeepHits, IceFordBurnBizonFree;

        int[] iceBurnPend, iceBurnScar, iceBurnHeat, iceBurnStopAt;
        int iceBurnScarCount;

        /// <summary>The view: slab k's burn heat now (0..IceFordBurnHeatMax; 0 = no fire).</summary>
        public int IceFordBurnHeat(int k) => iceBurnHeat == null || k < 0 || k >= iceBurnHeat.Length ? 0 : iceBurnHeat[k];
        /// <summary>The view and the checks: slab k was worn by flame and has not healed above the cracked border since (nor broken).</summary>
        public bool IceFordBurnIsScorched(int k) => iceBurnScar != null && k >= 0 && k < iceBurnScar.Length && iceBurnScar[k] != 0;
        /// <summary>The view: any flame shot reached a ford in this match (the arrays exist).</summary>
        public bool IceFordBurnEver => iceBurnHeat != null;

        /// <summary>The rules and the cursor: slab k can be burnt now (switch on, whole, strength above the floor) by unit o (a Pyro's weapon).</summary>
        internal bool IceFordBurnOk(ZObject o, int k) =>
            IceFordBurn && PyroForceBurnDeviation && o != null && o.PyroBurnShooter && k >= 0 && k < iceSlabs.Count && !iceSlabs[k].Broken && iceSlabs[k].Strength > IceFordBurnFloor;

        /// <summary>The cursor (View/PlayerInput.IceFordAttack.cs): slab k can still burn (switch on, whole, above the floor).</summary>
        public bool IceFordBurnable(int k) => IceFordBurn && PyroForceBurnDeviation && k >= 0 && k < iceSlabs.Count && !iceSlabs[k].Broken && iceSlabs[k].Strength > IceFordBurnFloor;

        /// <summary>DV113's Ctrl burn rule (ZObject.PyroForceBurn.cs PyroBurnUnit): o is a ford item a Pyro may flame now.</summary>
        internal bool IceFordBurnTarget(ZObject o)
        {
            if (!IceFordBurn || o == null || o.Kind != ZKind.MapItem || iceFordAttackItems == null || o.Type != IceFordAttackType) return false;
            int k = IceFordItemSlab(o);
            return k >= 0 && !iceSlabs[k].Broken && iceSlabs[k].Strength > IceFordBurnFloor;
        }

        int IceFordItemSlab(ZObject it)
        {
            if (iceFordAttackItems == null) return -1;
            for (int k = 0; k < iceFordAttackItems.Length; k++) if (iceFordAttackItems[k] == it) return k;
            return -1;
        }

        /// <summary>ZObject.ProcessAttackDamage, the hitscan branch (every shot, hit or miss): a flame shot at a ford item wears its slab.</summary>
        internal void IceFordBurnShot(ZObject shooter, ZObject t)
        {
            if (!IceFordBurn || t == null || iceFordAttackItems == null || t.Type != IceFordAttackType || shooter == null || !shooter.PyroBurnShooter) return;
            int k = IceFordItemSlab(t);
            if (k < 0 || iceSlabs[k].Broken) return;
            int ns = iceSlabs.Count;
            if (iceBurnPend == null || iceBurnPend.Length != ns) { iceBurnPend = new int[ns]; iceBurnScar = new int[ns]; iceBurnHeat = new int[ns]; iceBurnStopAt = new int[ns]; }
            iceBurnPend[k] = Math.Min(IceFull, iceBurnPend[k] + IceFordBurnWearPerShot);
            iceBurnHeat[k] = Math.Min(IceFordBurnHeatMax, iceBurnHeat[k] + IceFordBurnHeatPerShot);
            IceFordBurnShots++;
        }

        /// <summary>IceTick, first in the wear step (ZWorld.IceBlast.cs IceBlastApply): the flame since the last tick joins the load, never
        /// below the floor; the slab is scorched from now on.</summary>
        void IceFordBurnApply()
        {
            if (iceBurnPend == null || iceBurnPend.Length != iceSlabs.Count) return;
            for (int k = 0; k < iceBurnPend.Length; k++)
            {
                int p = iceBurnPend[k];
                if (p <= 0) continue;
                iceBurnPend[k] = 0;
                var sl = iceSlabs[k];
                if (sl.Broken) continue;
                int add = Math.Min(p, Math.Max(0, sl.Strength - sl.Wear - IceFordBurnFloor));
                if (add <= 0) continue;
                sl.Wear += add;
                if (iceBurnScar[k] == 0) { iceBurnScar[k] = 1; iceBurnScarCount++; }
                IceFordBurnStageReached = Math.Max(IceFordBurnStageReached, IceStageOf(sl.Strength - sl.Wear));
            }
        }

        /// <summary>IceFordAttackTick: the scorch ends (healed above cracked, or broken), the heat cools, and at the floor the Pyros' attack ends.</summary>
        void IceFordBurnTick()
        {
            if (iceBurnScar == null || iceBurnScar.Length != iceSlabs.Count) return;
            int burning = 0;
            for (int k = 0; k < iceBurnScar.Length; k++)
            {
                var sl = iceSlabs[k];
                if (iceBurnScar[k] != 0 && (sl.Broken || sl.Strength > IceV2Cracked)) { iceBurnScar[k] = 0; iceBurnScarCount--; }
                if (iceBurnHeat[k] > 0) { iceBurnHeat[k]--; burning++; }
                // the Pyros' stop: once at the floor, then every 50 ticks while the fire still burns (a squad member that was still walking)
                if (iceBurnHeat[k] <= 0 || sl.Broken || sl.Strength > IceFordBurnFloor || k >= iceFordAttackItems.Length || iceFordAttackItems[k] == null) { iceBurnStopAt[k] = 0; continue; }
                if (iceBurnStopAt[k] != 0 && IceClock < iceBurnStopAt[k]) continue;
                iceBurnStopAt[k] = IceClock + 50;
                var it = iceFordAttackItems[k];
                int n = Objects.Count;
                for (int i = 0; i < n && i < Objects.Count; i++) { var u = Objects[i]; if (u.PyroBurnShooter && !u.HasExplosives() && u.IceFordAttackStop(it)) IceFordBurnStops++; }
            }
            IceFordBurnSlabsBurning = burning; IceFordBurnScorched = iceBurnScarCount;
        }

        /// <summary>IceTickV2 (ZWorld.Ice.cs): a vehicle with no entry hit of its own (the jeep) is looked at only while a slab is scorched.</summary>
        bool IceFordBurnJeep(ZObject o) => IceFordBurn && iceBurnScarCount > 0 && o.Type == "jeep";

                                                                                                                                                    
                                                                                                                            
        int IceFordBurnHit(ZObject o, int s, int hit)
        {
            if (!IceFordBurn || iceBurnScarCount <= 0 || iceBurnScar == null || iceBurnScar[s] == 0) return hit == 0 ? -1 : hit;
            if (o.Type == "jeep") return IceHitLight;
            if (o.Type == ZBigTanks.Bizon) return 0;
            return hit == 0 ? -1 : hit;
        }

        /// <summary>IceTickV2: the standing wear on slab s (the Bizon none on a scorched slab).</summary>
        int IceFordBurnLoad(ZObject o, int s, int load) =>
            IceFordBurn && iceBurnScarCount > 0 && iceBurnScar != null && iceBurnScar[s] != 0 && o.Type == ZBigTanks.Bizon ? 0 : load;

        /// <summary>Counters at the entry (checks): called by IceTickV2 when a jeep / Bizon drives onto a scorched slab.</summary>
        void IceFordBurnEntry(ZObject o, int s)
        {
            if (iceBurnScar == null || iceBurnScar[s] == 0) return;
            if (o.Type == "jeep") IceFordBurnJeepHits++; else if (o.Type == ZBigTanks.Bizon) IceFordBurnBizonFree++;
        }

        /// <summary>The rules fingerprint (ZWorld.Ice.cs IceFingerprint): the pending flame wear and the scorch, only once a flame shot reached a
        /// ford (a match without one mixes nothing: today's fingerprint).</summary>
        ulong IceFordBurnFingerprint(ulong h)
        {
            if (iceBurnPend == null) return h;
            h = PerfMix(h, iceBurnPend.Length); h = PerfMix(h, iceBurnScarCount);
            for (int k = 0; k < iceBurnPend.Length; k++) { h = PerfMix(h, iceBurnPend[k]); h = PerfMix(h, iceBurnScar[k]); h = PerfMix(h, iceBurnStopAt[k]); h = PerfMix(h, iceBurnHeat[k]); }
            return h;
        }
    }

    public partial class ZObject
    {
        /// <summary>Kit l10_ford_attack: the ford item `it` is no target now (its slab is broken): an ATTACK on it ends (as at a destroyed bridge)
        /// and the gun leaves it. True when something changed.</summary>
        internal bool IceFordAttackStop(ZObject it)
        {
            bool did = false;
            if (Waypoints.Count > 0 && Waypoints[0].mode == WpMode.Attack && Waypoints[0].refId == it.Id) { KillWP(); did = true; }
            if (AttackObject == it) { Disengage(); did = true; }
            return did;
        }
    }
}
