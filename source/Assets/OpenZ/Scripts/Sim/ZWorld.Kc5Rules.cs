using System;

namespace OpenZ.Sim
{
                 
                                                                                                                     
                            
                                                                                                                                          
                                                                                                                       
                                                                                                                                       
                                                                                                                                     
                                                                                                                                     
                                                                                        
                                                                                                                                 
                                                                                                                                  
                                                                                                                                      
                                                                                                                                      
                                                                                                                                     
                                                    
               
                                                                                                                                        
                                                                                                                                      
                                                                                                                   
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV110 switch: a crew that becomes a veteran gets VeteranHealPct % of its full health back.</summary>
        public static bool VeteranHealDeviation = true;
        /// <summary>DV110: share of the full health given back at the promotion (per cent).</summary>
        public const int VeteranHealPct = 15;
        /// <summary>DV111 switch: the fort's roof defender is a sniper (off = the grunt with the crew rifle of release 1.0).</summary>
        public static bool FortSniperDeviation = true;

        /// <summary>DV110 statistics (checks): units healed at a promotion, and the health given in all.</summary>
        public int VeteranHeals { get; private set; }
        public long VeteranHealHp { get; private set; }

        /// <summary>ZVeterancy.cs AddKill, right after the crew became a veteran: the crew's living units get their share back.</summary>
        internal void VeteranHeal(ZObject crew)
        {
            if (!VeteranHealDeviation || crew == null) return;
            VeteranHealOne(crew);
            foreach (var m in crew.Minions) VeteranHealOne(m);
        }

        void VeteranHealOne(ZObject u)
        {
            if (u == null || u.Destroyed || u.KillAt >= 0 || u.MaxHealth <= 0 || u.Health >= u.MaxHealth) return;
            int add = (int)((long)u.MaxHealth * VeteranHealPct / 100);
            int h0 = u.Health;
            u.SetHealth((int)Math.Min((long)u.MaxHealth, (long)u.Health + add));
            VeteranHeals++; VeteranHealHp += u.Health - h0;
        }

        /// <summary>A hold of both switches for checks and reports (off while held, put back on Dispose).</summary>
        public sealed class Kc5Hold : IDisposable
        {
            readonly bool heal, sniper;
            internal Kc5Hold() { heal = VeteranHealDeviation; sniper = FortSniperDeviation; VeteranHealDeviation = false; FortSniperDeviation = false; }
            public void Dispose() { VeteranHealDeviation = heal; FortSniperDeviation = sniper; }
        }
        public static Kc5Hold Kc5RulesOff() => new Kc5Hold();
    }
}
