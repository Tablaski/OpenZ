using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                        
                                                                                                     
                            
                                                                                                                                          
                                                                                                                                         
                                                                                                                                         
                                                                                                                                       
                                                                                         
                                                                                                                                        
                                                                                                                 
                                                                                                                                    
                                                                                                                                           
                                                                                                                                       
                                      
               
                                                                                                                                            
                                                                                                                                
                                                                                                           
                  
    public partial class ZObject
    {
        bool repairGunLost; double repairGunLostAt = -100; int repairGunFromX, repairGunFromY;   // station side of Zod's repair swap

        /// <summary>DV149: this mech's hand gun was knocked off (for good).</summary>
        public bool HandGunLost { get; private set; }
        /// <summary>DV149: sim time of the loss (-100 = never; the fresh vehicle of Zod's repair swap keeps the old time) and the map point
        /// of the blast that did it.</summary>
        public double HandGunLostAt { get; private set; } = -100;
        public int HandGunLostFromX { get; private set; }
        public int HandGunLostFromY { get; private set; }
        /// <summary>DV149 counter (checks): the draws made for this unit (heavy blasts that left it under the health line).</summary>
        public int GunLossRolls { get; private set; }

        /// <summary>ZWorld.ProcessMissileDamage, right after the blast m hit this object (hp0 = its health before the hit).</summary>
        internal void GunLossBlast(int hp0, ZMissile m)
        {
            if (!ZWorld.MechGunLossDeviation || !HasHandGun || World == null || m == null) return;   // HasHandGun: the mech, DV146 on, the gun still there
            if (Destroyed || KillAt >= 0 || MaxHealth <= 0) return;                                  // a killed mech falls apart as a whole
            if (hp0 - Health < World.GunLossHeavyHp) return;                                         // not a heavy hit
            if (Health >= MaxHealth * ZWorld.GunLossHpShare) return;                                 // still 20 % or more left
            GunLossRolls++; if (ZWorld.GunLossRollsAll < int.MaxValue) ZWorld.GunLossRollsAll++;
            if (World.Rng.Roll() >= ZWorld.GunLossChance) return;                                    // Zod's rand() stream, one draw (Roll: 0 .. 0.9999)
            HandGunLost = true; HandGunLostAt = World.Time; HandGunLostFromX = m.x; HandGunLostFromY = m.y;
            HandGunDropAim();
            if (ZWorld.GunLossLostAll < int.MaxValue) ZWorld.GunLossLostAll++;
        }

        /// <summary>The hand gun's target and arm let go (nothing aims or waits for a gun that is gone).</summary>
        void HandGunDropAim() { hgTarget = null; hgAimFor = null; hgShotAt = null; hgOnSince = -1; hgArmHdg = double.NaN; }

        /// <summary>SetRepairUnit (on the station, Zod's repair swap): the loss rides along with the vehicle's crew.</summary>
        internal void GunLossStore(ZObject unit)
        {
            repairGunLost = unit != null && unit.HandGunLost;
            repairGunLostAt = repairGunLost ? unit.HandGunLostAt : -100; repairGunFromX = repairGunLost ? unit.HandGunLostFromX : 0; repairGunFromY = repairGunLost ? unit.HandGunLostFromY : 0;
        }

                                                                                                                                             
        internal void GunLossRestore(ZObject u)
        {
            if (!repairGunLost || u == null) return;
            u.HandGunLost = true; u.HandGunLostAt = repairGunLostAt; u.HandGunLostFromX = repairGunFromX; u.HandGunLostFromY = repairGunFromY;
            u.HandGunDropAim();
            repairGunLost = false;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV149 the mech loses its hand gun (ZObject.MechGunLoss.cs). The game sets it with DV146 (off in 'Zod exact'); headless default off.</summary>
        public static bool MechGunLossDeviation = false;
                                                                                                                                             
                                                                                                                 
        public static double GunLossHpShare = 0.20, GunLossChance = 0.5, GunLossHeavyShare = 0.25;
                                                                                                                                                              
        public const string GunLossHeavyRef = "light";
        public const int GunLossHeavyFallback = 521;
        /// <summary>DV149 statistics (checks, all worlds): draws made, guns lost.</summary>
        public static int GunLossRollsAll, GunLossLostAll;

                                                                                                                                              
                                                                                                          
        public int GunLossHeavyHp
        {
            get
            {
                var u = S == null ? null : S.Unit(GunLossHeavyRef);
                int d = u == null ? 0 : u.Damage;
                return d > 0 ? Math.Max(1, (int)Math.Round(d * GunLossHeavyShare)) : GunLossHeavyFallback;
            }
        }

                                                                                                                                                            
        public static IDisposable GunLossOff() => new GunLossOffHold();
        sealed class GunLossOffHold : IDisposable
        {
            readonly bool was = MechGunLossDeviation;
            public GunLossOffHold() { MechGunLossDeviation = false; }
            public void Dispose() { MechGunLossDeviation = was; }
        }
    }
}
