using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                            
                                                                                                                                             
                                                                                                                                              
                                                                                                                                            
                                                                                                                                            
                                                                                                                                      
                                          
       
                                                                                                                                             
                                                                                                                                            
                                                                                                                                             
                                                                                                                                           
                                                                 
                                                                                                                                              
                                                                                                                       
                                                                                                                                           
                                                                                                                                            
                                                                                                                                              
                                                                                                                                     
                                                                                                                       
                                                                                                                                        
                                                                                                                                           
                                                                                                                                
                                                                                                       
       
                                                                                                                                         
                                                                                                                                            
                                                                                                                           
                                                                                                                                             
                                                                                                                                        
                                                                                                                                         
                                                                                                                                     
                                                                                                   
                                                                                                                               
                                                                                                                                                 
                                                                                                                                              
                                                                                                                                           
                                                                                                                                               
                                         
                                                                                                                                                  
                                                                                                                                                
                                                               
                                                                                                                                              
                                                                                                                                           
                                                                                                  
                                                      
                                                                                                                                              
                                                                                                                                                
                  
    public sealed partial class ZWorld
    {
        public static bool IceBlastWear = true;
        public const int IceBlastWearPerDamage = 40, IceBlastWearMin = 600, IceBlastWearMax = 5000;
                                                                                                                                       
        public static bool IceBlastCalm = true;
        public const int IceBlastCalmPct = 15, IceBlastCalmMin = 150, IceBlastCalmMax = 900;
        /// <summary>Counter (checks): blasts that wore a slab.</summary>
        public int IceBlastHits;
        int[] iceBlastPend;
        readonly int[] iceBlastSeen = new int[16];

                                                                                                                                                  
                                                            
        public static bool IceBlastArms = true;
                                                                                                                                         
        public const int IceBlastGrenadeWear = 600, IceBlastRocketWear = 900, IceBlastMissileWear = 1500;
                                                                                                                                                  
                                                                                                                                                       
        public int IceBlastArmsGrenades, IceBlastArmsRockets, IceBlastArmsMissiles, IceBlastArmsEdge, IceBlastArmsSlabHits;
        public long IceBlastArmsWearSum;
                                                                                                                                            
                                                                                                                                              
                                                                                                                                                      
        public static int IceArmsLookGrenades, IceArmsLookRockets, IceArmsLookMissiles, IceArmsLookSlabHits, IceArmsLookEdge, IceArmsLookWear,
                          IceArmsLookLastSlab = -1, IceArmsLookLastStrength = -1, IceArmsLookLastStage = -1;
        readonly int[] iceArmsD2 = new int[16];

                                                                                                                                      
        public static int IceBlastCalmWear(int damage) => damage <= 0 ? 0 : (int)Math.Min(IceBlastCalmMax, Math.Max(IceBlastCalmMin, (long)damage * IceBlastCalmPct / 100));

                                                                                                                                                   
                                                                                                                 
        public static int IceBlastCalmFloor => IceRiskyV2 ? IceV2Critical + 1 : IceFull / 4;

                                                                                                                                             
        public int IceBlastArmsKind(ZMissile m)
        {
            if (m == null || m.nuke) return 0;
            if (m.grenade) return 1;                                                         // a thrown grenade (squad, hero, fort defender)
            if (m.driver) return 2;                                                          // DV87: a Tough driver's rocket from the hatch
            var a = m.attackerId >= 0 ? GetAny(m.attackerId) : null;
            if (a == null) return 0;
            if (m.debris) return a.Type == "grenades" ? 1 : 0;                               // a grenade crate's grenades going off; turret / map item debris: calm
            string t = a.Type;
            if (t == "tough") return 2;
            if (a.Kind == ZKind.Vehicle && t == "medium") return 2;                          // check round: the mech fires rockets too (two pods on screen, one rule missile)
            if (a.Kind == ZKind.Vehicle && t == "apc" && a.Drivers.Count > 0 && a.CrewWeaponType == "tough") return 2;   // an APC firing its Toughs' rockets
            if (t == "missile_launcher" || t == "missile_cannon") return 3;
            return 0;
        }

                                                                                                                                                
        public static int IceBlastArmsWear(int kind, int d2, int r)
        {
            int w = kind == 1 ? IceBlastGrenadeWear : kind == 2 ? IceBlastRocketWear : kind == 3 ? IceBlastMissileWear : 0;
            long rr = (long)r * r;
            if (w <= 0 || r <= 0 || d2 >= rr) return 0;
            return (int)((long)w * (4 * rr - 3L * d2) / (4 * rr));
        }

        void IceBlast(ZMissile m)
        {
            if (!IceBlastWear || iceSlabs.Count == 0 || m == null || m.damage <= 0) return;
            if (iceBlastPend == null || iceBlastPend.Length != iceSlabs.Count) iceBlastPend = new int[iceSlabs.Count];
            if (IceBlastCalm)
            {
                if (IceBlastArms && IceBlastArmsReach(m)) return;                                                                        
                                                                 
                int cs = IceSlabIndex(m.x >> 4, m.y >> 4);
                if (cs < 0 || iceSlabs[cs].Broken) return;
                iceBlastPend[cs] = (int)Math.Min(int.MaxValue / 2, (long)iceBlastPend[cs] + IceBlastCalmWear(m.damage));
                IceBlastHits++;
                return;
            }
            int r = Math.Max(m.radius, 8);                                                    // at least 1 m
            int tx0 = (m.x - r) >> 4, ty0 = (m.y - r) >> 4, tx1 = (m.x + r) >> 4, ty1 = (m.y + r) >> 4, seen = 0;
            int wear = Math.Min(IceBlastWearMax, Math.Max(IceBlastWearMin, m.damage * IceBlastWearPerDamage));
            for (int ty = ty0; ty <= ty1; ty++)
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    int s = IceSlabIndex(tx, ty);
                    if (s < 0 || iceSlabs[s].Broken) continue;
                    int dx = Math.Max(0, Math.Abs(m.x - (tx * 16 + 8)) - 8), dy = Math.Max(0, Math.Abs(m.y - (ty * 16 + 8)) - 8);
                    if (dx * dx + dy * dy > r * r) continue;
                    bool dup = false; for (int q = 0; q < seen; q++) if (iceBlastSeen[q] == s) { dup = true; break; }
                    if (dup) continue;
                    if (seen < iceBlastSeen.Length) iceBlastSeen[seen++] = s;
                    iceBlastPend[s] += wear;
                }
            if (seen > 0) IceBlastHits++;
        }

                                                                                                                                                   
                                                                                                                                              
                                                                              
        bool IceBlastArmsReach(ZMissile m)
        {
            int kind = IceBlastArmsKind(m);
            if (kind == 0) return false;
            if (shuttlesMade > 0 && m.targetId >= 0) { var t = GetAny(m.targetId); if (t != null && t.IsShuttle && t.ShuttleAirborne) return false; }   // up in the air with the ship
            int r = Math.Max(m.radius, 8);
            int tx0 = (m.x - r) >> 4, ty0 = (m.y - r) >> 4, tx1 = (m.x + r) >> 4, ty1 = (m.y + r) >> 4, seen = 0;
            for (int ty = ty0; ty <= ty1; ty++)
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    int s = IceSlabIndex(tx, ty);
                    if (s < 0 || iceSlabs[s].Broken) continue;
                    int dx = Math.Max(0, Math.Abs(m.x - (tx * 16 + 8)) - 8), dy = Math.Max(0, Math.Abs(m.y - (ty * 16 + 8)) - 8), d2 = dx * dx + dy * dy;
                    if (d2 >= r * r) continue;
                    int q = 0; while (q < seen && iceBlastSeen[q] != s) q++;
                    if (q < seen) { if (d2 < iceArmsD2[q]) iceArmsD2[q] = d2; continue; }
                    if (seen >= iceBlastSeen.Length) continue;
                    iceBlastSeen[seen] = s; iceArmsD2[seen] = d2; seen++;
                }
            if (seen == 0) return true;
            for (int q = 0; q < seen; q++)
            {
                int s = iceBlastSeen[q], w = IceBlastArmsWear(kind, iceArmsD2[q], r);
                if (w <= 0) continue;
                iceBlastPend[s] = (int)Math.Min(int.MaxValue / 2, (long)iceBlastPend[s] + w);
                IceBlastArmsSlabHits++; IceBlastArmsWearSum += w; IceArmsLookSlabHits++; IceArmsLookWear = (int)Math.Min(int.MaxValue, (long)IceArmsLookWear + w);
                if (iceArmsD2[q] > 0) { IceBlastArmsEdge++; IceArmsLookEdge++; }
            }
            IceBlastHits++;
            if (kind == 1) { IceBlastArmsGrenades++; IceArmsLookGrenades++; } else if (kind == 2) { IceBlastArmsRockets++; IceArmsLookRockets++; } else { IceBlastArmsMissiles++; IceArmsLookMissiles++; }
            return true;
        }

        /// <summary>IceTick, after the wear is cleared: the blasts since the last tick join the load.</summary>
        void IceBlastApply()
        {
            IceFordBurnApply();   /* 1.6 kit l10_ford_burn: the Pyros' flame wear joins the load first (Sim/ZWorld.IceFordAttack.cs) */
            if (iceBlastPend == null || iceBlastPend.Length != iceSlabs.Count) return;
            for (int k = 0; k < iceBlastPend.Length; k++)
            {
                if (iceBlastPend[k] <= 0) continue;
                var sl = iceSlabs[k];
                if (!sl.Broken)
                {
                    int add = iceBlastPend[k];
                    if (IceBlastCalm && IceStageOf(sl.Strength) < 2) add = Math.Min(add, Math.Max(0, sl.Strength - IceBlastCalmFloor));                                           
                    sl.Wear += add;
                    if (IceBlastArms) { IceArmsLookLastSlab = sl.Id; IceArmsLookLastStrength = Math.Max(0, sl.Strength - sl.Wear); IceArmsLookLastStage = IceStageOf(IceArmsLookLastStrength); }                                                             
                }
                iceBlastPend[k] = 0;
            }
        }

                                                                                                                                      
        ulong IceBlastFingerprint(ulong h)
        {
            if (!IceBlastCalm || iceBlastPend == null) return h;
            h = PerfMix(h, iceBlastPend.Length);
            for (int k = 0; k < iceBlastPend.Length; k++) h = PerfMix(h, iceBlastPend[k]);
            return h;
        }
    }
}
