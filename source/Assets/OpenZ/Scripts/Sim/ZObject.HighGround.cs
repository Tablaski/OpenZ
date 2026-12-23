using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                     
                                                                                                            
                                                                                                                                                             
                                                                                                                                                        
                                                                                                                                                            
                                                                                                                                                               
                                                                                                                                    
                                                                                                                                    
                                                                                                                                                   
                                                                                                                                                            
                                                                                                                                                              
                                                                                                                                                       
                                                                                                                                     
                                                                                                                                                         
                                                                                            
                                                                                                                                                            
                                                                                                                                                    
                                                                                                                                                       
                                                                                                               
                                                                                                                                                      
                                                                                                                                                            
                                                                                                                                                            
                                                                                                                                                           
                                                                                                                                               
                  
    public partial class ZObject
    {
        /// <summary>The level this object fires from (ZWorld.HighLevel...): a fort tower gun, a deck, else the ground.</summary>
        public int StandLevel => IsTowerGun ? ZWorld.HighLevelTop : World != null ? World.PlatformDeckLevel(CenterX >> 4, CenterY >> 4) : ZWorld.HighLevelGround;

                                                                                                                                                                
        public int TargetLevel => ShuttleAirborne ? ZWorld.HighLevelAir : IsFortDefender ? ZWorld.HighLevelTop : StandLevel;

        /// <summary>The range `radius` (px) of one of this unit's weapons at t: longer when t stands below it. t null: `radius`.</summary>
        public int HighRange(int radius, ZObject t) => HighRangeFlat(radius, t) + TowerBodyPad(radius, t) + TowerDrawnPad(radius, t);   // 1.5 DV204 (kit fort_gun_target_r3): the range to an enemy fort tower gun is measured to the body of its tower (Sim/ZObject.FortGunAnswer.cs); 1.5 DV208 (kit tower_reach_dv208): to where its tower is drawn (Sim/ZObject.TowerDrawnReach.cs)

        /// <summary>DV162: the range of one weapon at t (to the centre of t).</summary>
        int HighRangeFlat(int radius, ZObject t)
        {
            if (!ZWorld.HighGroundDeviation || t == null) return radius;
            int s = StandLevel;
            return s > ZWorld.HighLevelGround && s > t.TargetLevel ? ZWorld.HighGroundRange(radius) : radius;
        }

        /// <summary>This unit's attack range at t, px.</summary>
        public int RangeTo(ZObject t) => HighRange(AttackRadius, t);

        /// <summary>The range the view draws: at something below it.</summary>
        public int RingRadius => ZWorld.HighGroundDeviation && StandLevel > ZWorld.HighLevelGround ? ZWorld.HighGroundRange(AttackRadius) : AttackRadius;

        /// <summary>Zod's agro reach (range + agro_distance), stretched to the range at t if that is longer.</summary>
        internal int AgroReachTo(ZObject t)
        {
            int radius = Math.Max(AttackRadius + World.S.agro_distance, RangeTo(t));
            return MayPursueRam(t) ? RamAggroReach(radius) : radius;
        }
    }

    public sealed partial class ZWorld
    {
                                                                                                                                                                  
        public static bool HighGroundDeviation = false;
        /// <summary>The range from high ground at a target below, per cent of the plain range.</summary>
        public const int HighGroundRangePct = 110;
        /// <summary>Levels: 0 ground and ramps; 1 a medium deck (4.5 m); 2 a high deck or a fort tower (9.25 m, the same height); 3 the flying shuttle.</summary>
        public const int HighLevelGround = 0, HighLevelMid = 1, HighLevelTop = 2, HighLevelAir = 3;

        /// <summary>A range from high ground, whole pixels, rounded to the nearest.</summary>
        public static int HighGroundRange(int radiusPx) => (radiusPx * HighGroundRangePct + 50) / 100;

        /// <summary>The level of a tile: a platform's deck, else the ground. (0 in every level: the table is null.) The deck only: rails and ramps are not ground to stand on.</summary>
        public int PlatformDeckLevel(int tx, int ty)
        {
            if (platPart == null || PlatformPartAt(tx, ty) != PlatPartDeck) return HighLevelGround;
            var p = PlatformOf(PlatformAtTile(tx, ty));
            return p == null ? HighLevelGround : p.Kind == PlatformHigh ? HighLevelTop : HighLevelMid;
        }

        /// <summary>The Unit editor's preview: a unit dropped at this point (px) would stand high.</summary>
        public bool HighGroundAt(int px, int py) => HighGroundDeviation && PlatformDeckLevel(px >> 4, py >> 4) > HighLevelGround;

        /// <summary>The gun being placed: this spot (tiles) is a fort tower pad.</summary>
        public bool HighGroundPad(int tx, int ty) => HighGroundDeviation && GunSpotOnFortPad(tx, ty);

                                                                                                                  
        public static IDisposable HighGroundOff() => new HighGroundHold();
        sealed class HighGroundHold : IDisposable
        {
            readonly bool was = HighGroundDeviation;
            public HighGroundHold() { HighGroundDeviation = false; }
            public void Dispose() { HighGroundDeviation = was; }
        }
    }
}
