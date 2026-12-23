using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                            
                                                                                                                                               
                                                                                            
                                                                                                                                            
                                                                                                                                    
                                                                                                                                            
                                                                                                                                              
                                                                                                                                          
                                                  
                                                                                                                                       
                                                                                                                                      
                                                                                                                                             
                                                                                                                                                
                                                                                                                                   
                                                                                                                                          
                                                                                                                                    
                                                                                                                                                                                                                                                           
                                                                                                                                            
                                                                   
                                                                                                                                               
                                                                                                                                             
                                                                                                                                          
                                                                              
                  
    public partial class ZObject
    {
        /// <summary>DV177: the one cannon type this rule slows when it stands on a fort's tower.</summary>
        public const string FortTurretRofType = "missile_cannon";
        /// <summary>DV177: the pause between two shots of a fort-mounted missile cannon, in whole multiples of its row's attack_speed.</summary>
        public const int FortTurretReloadFactor = 2;

        /// <summary>DV177: this object is a missile cannon on a fort's tower spot and the rule is on.</summary>
        public bool FortTurretRofSlow => ZWorld.FortTurretRofDeviation && IsTowerGun && Type == FortTurretRofType;

                                                                                                                                                   
                                                                                                                                                           
        public double ReloadSeconds => FortTurretRofSlow ? AttackSpeed * FortTurretReloadFactor : AttackSpeed;

        /// <summary>DV177 hook in ProcessAttackDamage, after Zod's <c>nextDamageTime = time + AttackSpeed;</c> and its two no-shot exits
        /// (right after <c>if (LosHoldShot(t)) return;</c>, so only on a real shot): a fort-mounted missile
        /// cannon waits its reload (factor - 1) more times. Anything else: returns at once, nothing changes.</summary>
        void FortTurretRofReload()
        {
            if (!FortTurretRofSlow) return;
            for (int k = 1; k < FortTurretReloadFactor; k++) nextDamageTime += AttackSpeed;
            ZWorld.FortTurretRofReloads++;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV177 a missile cannon on a fort's tower reloads twice as long (Sim/ZObject.FortTurretRof.cs). View/ZGame.cs sets it at every
        /// start (off in 'Zod exact'); off by default so headless worlds, the parity's Zod rows and the tests keep Zod's reload.</summary>
        public static bool FortTurretRofDeviation = false;

        /// <summary>Statistics (the counted check; no rule reads it): reloads DV177 made longer.</summary>
        public static int FortTurretRofReloads;

                                                                                                                                                         
        public static IDisposable FortTurretRofOff() => new FortTurretRofHold();
        sealed class FortTurretRofHold : IDisposable
        {
            readonly bool was = FortTurretRofDeviation;
            public FortTurretRofHold() { FortTurretRofDeviation = false; }
            public void Dispose() { FortTurretRofDeviation = was; }
        }
    }
}
