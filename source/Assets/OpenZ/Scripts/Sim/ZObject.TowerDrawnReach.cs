using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                              
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                                                 
                                                                                                                                             
                                                                                                                                           
                                                                                                                                                
                                                                                                                                              
                                                                                                                                          
                                                                                                                                        
                                                  
                                                                                                                               
                                                                                                                                          
                                                                                                                                              
                                                                                                                                               
                                                                                                                                             
                                                                                                                                              
                                                                                                                                           
                                                                                                                                              
                              
                                                                                                                                          
                                                                                                                                               
                                                                                                                                              
                                                                                                                                           
                                                                                                                                              
                                                                                                                                              
                                                                                                                                         
                                                                                                                                         
                                                                                                                                         
                                                                                                                                                                     
                                                                                                                                            
                                                                                                                                          
                                                                                                                                            
                                                                                                            
                                                                                                                                         
                                                                                                                                           
                                                            
                  
    public partial class ZObject
    {
        /// <summary>DV208: the drawn tower point of this fort tower gun (px), worked out once; int.MinValue = not yet, int.MaxValue = none.</summary>
        int towerDrawnX = int.MinValue, towerDrawnY;

        /// <summary>DV208: where this fort tower gun is drawn (px, whole): the pad of its fort's corner tower (View/TowerMounts.PadLocal
        /// and PadForSpot, the fort model as OpenZSetup places it: centre of the fort's rectangle, fort_front turned 180 deg, fort_back 0).
        /// false (x, y = the rule centre): no fort tower gun, or not on a fort's turret spot.</summary>
        public bool TowerDrawnAt(out int x, out int y)
        {
            x = CenterX; y = CenterY;
            if (!IsTowerGun || World == null) return false;
            if (towerDrawnX == int.MinValue)
            {
                towerDrawnX = int.MaxValue;
                foreach (var f in World.Objects)
                {
                    if (!f.IsFort) continue;
                    int lx = LocX - f.LocX, ly = LocY - f.LocY;
                    if ((lx != 16 && lx != 112) || (ly != 0 && ly != 48)) continue;   // the four turret spots (bfort.cpp:534-548; ZWorld.MarkFortTurretCannons)
                    bool front = f.Type == "fort_front", north = ly < 24;
                    towerDrawnX = f.LocX + (f.WidthPix >> 1) + (lx < 64 ? -ZWorld.TowerDrawnSidePx : ZWorld.TowerDrawnSidePx);
                    towerDrawnY = f.LocY + (f.HeightPix >> 1) + (north ? -(front ? ZWorld.TowerDrawnFarPx : ZWorld.TowerDrawnNearPx) : (front ? ZWorld.TowerDrawnNearPx : ZWorld.TowerDrawnFarPx));
                    break;
                }
            }
            if (towerDrawnX == int.MaxValue) return false;
            x = towerDrawnX; y = towerDrawnY;
            return true;
        }

                                                                                                                                         
                                                                                                                                        
                                                                                                                                        
                                                                                                                                           
                                                                                                                                     
                                                                                                                                   
                                                                                                                    
        internal int TowerDrawnPad(int radius, ZObject t)
        {
            if (!ZWorld.TowerDrawnReachDeviation || radius <= 0 || t == null || t == this) return 0;
            bool theirs = t.IsTowerGun;
            if (!theirs && (!IsTowerGun || !t.IsUnit)) return 0;
            int pad = TowerPairPad(t);
            return theirs ? pad - TowerBodyOver(radius, t) : pad;
        }

                                                                                                                                           
                                                                                                                                             
                                                                                                                                       
                                                                                                                                   
                                                                                                            
        internal int TowerPairPad(ZObject t)
        {
            bool a = TowerDrawnAt(out int ax, out int ay), b = t.TowerDrawnAt(out int bx, out int by);
            if (!a && !b) return 0;
            long best = long.MaxValue;
            if (b) best = Math.Min(best, TowerSq(bx - CenterX, by - CenterY));                                                                    
            if (a) best = Math.Min(best, TowerSq(t.CenterX - ax, t.CenterY - ay));             // this drawn tower to t's centre (round 6: the tower's own side)
            if (a && b) best = Math.Min(best, TowerSq(bx - ax, by - ay));                      // two tower guns: drawn tower to drawn tower
            long pad = ZWorld.TowerSqrtUp(TowerSq(t.CenterX - CenterX, t.CenterY - CenterY)) - ZWorld.TowerSqrtDown(best);
            return pad > 0 ? (int)pad : 0;
        }

        static long TowerSq(long dx, long dy) => dx * dx + dy * dy;

        /// <summary>DV208 round 6: how far (px) DV204's tower body would carry a weapon of this unit (range `radius`) past the reach of fort
        /// tower gun t back at it, when the weapon's table range is shorter than the gun's: cut off, so a shorter gun never outreaches the
        /// tower (on the default table: a laser at a missile tower 2 px, a 120 px unit at a 'gun' tower 3 px; everything else 0). The
        /// body stays for an equal or longer table range. 0 otherwise.</summary>
        int TowerBodyOver(int radius, ZObject t)
        {
            if (radius > t.AttackRadius) return 0;                                                                                                                                                      
            int mine = HighRangeFlat(radius, t) + TowerBodyPad(radius, t), back = t.HighRangeFlat(t.AttackRadius, this) + t.TowerBodyPad(t.AttackRadius, this);
            return mine > back ? mine - back : 0;
        }

                                                                                                                                        
                                                                                                                                       
                                                                         
        internal int TowerScanPad()
        {
            if (!ZWorld.TowerDrawnReachDeviation || !TowerDrawnAt(out int x, out int y)) return 0;
            return (int)ZWorld.TowerSqrtUp(TowerSq(x - CenterX, y - CenterY)) + 1;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV208 switch (code switch; View/ZGame.cs: on at every start, off in 'Zod exact'; headless default off).</summary>
        public static bool TowerDrawnReachDeviation = false;

                                                                                                                                            
                                                                                                                                          
                                                                                                                                           
                                                            
        public const int TowerDrawnSidePx = 56, TowerDrawnFarPx = 53, TowerDrawnNearPx = 43;

        /// <summary>DV208 round 6 (kit tower_reach_fair_r6): how much farther (px) DV204's look square (FortGunLookPx, Sim/ZObject.FortGunAnswer.cs:
        /// the fort tower guns a unit looks for, the ones shooting at it and the ones it can hit) reaches while the switch is on. A fort tower gun's
        /// reach both ways is padded by at most its drawn-tower distance + 1 (77.4 px on a back fort's south row: 79), so the square must grow by
        /// that much or a unit shelled by a south-row howitzer tower from 220 px of its drawn tower (297 px of its rule centre) would not see it.</summary>
        public static int TowerDrawnLookPad => TowerDrawnReachDeviation ? TowerDrawnLookPx : 0;
        public const int TowerDrawnLookPx = 80;

        /// <summary>DV208: whole-pixel square root, rounded down (exact: corrected in integers after the double estimate).</summary>
        public static long TowerSqrtDown(long v)
        {
            if (v <= 0) return 0;
            long r = (long)Math.Sqrt(v);
            while (r > 0 && r * r > v) r--;
            while ((r + 1) * (r + 1) <= v) r++;
            return r;
        }

        /// <summary>DV208: whole-pixel square root, rounded up.</summary>
        public static long TowerSqrtUp(long v) { long r = TowerSqrtDown(v); return r * r == v ? r : r + 1; }

                                                                                                                                               
        public static IDisposable TowerDrawnReachOff() => new TowerDrawnReachHold();
        sealed class TowerDrawnReachHold : IDisposable
        {
            readonly bool was = TowerDrawnReachDeviation;
            public TowerDrawnReachHold() { TowerDrawnReachDeviation = false; }
            public void Dispose() { TowerDrawnReachDeviation = was; }
        }
    }
}
