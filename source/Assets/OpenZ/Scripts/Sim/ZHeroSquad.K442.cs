using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                      
                                                                                               
                            
                                                                                                 
                                                                                                                                           
                                                                    
                                                                                                                                             
                                                                                                                                    
               
                                                                                                                                     
                                                                                                                                        
                                                       
                                                                                                                                         
                                                                                                                                          
                                                                                                                                     
                                                                                                                                       
                                                                                                                                  
                  
    public sealed class ZHeroPlusRow
    {
        /// <summary>Per cent on top of DV112's hit points, strong shot and thrown grenades (100 = unchanged).</summary>
        public int HealthPct = 100, DamagePct = 100, GrenadePct = 100;
    }

    public static class ZHeroPlus
    {
        /// <summary>The extra step of each hero kind (kind id -> row). Both members of a kind get the same row.</summary>
        public static readonly Dictionary<string, ZHeroPlusRow> Kinds = new Dictionary<string, ZHeroPlusRow>
        {
            [ZHeroSquads.AlanBrad] = new ZHeroPlusRow { HealthPct = 115, DamagePct = 115, GrenadePct = 115 },
        };

        /// <summary>The kind's row while the switch is on (null = nothing on top). Only called from DV112's boosted branch, so DV112 is on.</summary>
        public static ZHeroPlusRow Of(ZHeroKind k) => ZWorld.HeroPlusDeviation && k != null && Kinds.TryGetValue(k.Id, out var r) ? r : null;

        static int Pct(int v, int pct) => v <= 0 || pct == 100 ? v : (int)(((long)v * Math.Max(0, pct) + 50) / 100);   // rounded half up

        /// <summary>Full health from DV112's.</summary>
        public static int Health(int hp, ZHeroKind k) { var r = Of(k); return r == null ? hp : Pct(hp, r.HealthPct); }
        /// <summary>The HP a hit removes, from DV112's strong shot.</summary>
        public static int Damage(int hit, ZHeroKind k) { var r = Of(k); return r == null ? hit : Pct(hit, r.DamagePct); }
        /// <summary>The HP a thrown grenade of theirs takes, from DV112's (a direct hit or an area hit at the centre of the blast).</summary>
        public static int Grenade(int hp, ZHeroKind k) { var r = Of(k); return r == null ? hp : Pct(hp, r.GrenadePct); }
    }

    public sealed partial class ZWorld
    {
                                                                                                                                                 
                                                                                                                                             
                                                                       
        public static bool HeroPlusDeviation = true;

        /// <summary>A hold of the switch for checks and reports (put back on Dispose).</summary>
        public sealed class HeroPlusHold : IDisposable
        {
            readonly bool was;
            internal HeroPlusHold(bool on) { was = HeroPlusDeviation; HeroPlusDeviation = on; }
            public void Dispose() { HeroPlusDeviation = was; }
        }
        public static HeroPlusHold HeroPlusOff() => new HeroPlusHold(false);
        public static HeroPlusHold HeroPlusOn() => new HeroPlusHold(true);
    }
}
