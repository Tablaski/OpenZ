using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                    
                                                                                                                                   
                                                                                                                         
                                                                                                                                       
                                                                               
                            
                                                                                                                                    
                                                                                                                                               
                                                                                                           
               
                                                                                                                                       
                                                                                                                                         
                                                                                                                                         
                                                                                                                                       
                                                                                                                              
                                                                                                                                      
                                                                                                                                          
                                                                                                                                          
                                                                                                                                        
                                                                                                                                            
                                                                                                                                          
                                                                                                                           
                                                                                                                             
                  
    public static class ZGatlingBuff
    {
        /// <summary>The one unit type this rule changes.</summary>
        public const string Type = "gatling";
        /// <summary>Range factor in tenths (11 = x 1.10), integer px so the range stays a whole number of px.</summary>
        public const int RangeTenths = 11;
        /// <summary>Damage per shot factor on the row's attack_damage.</summary>
        public const double DamageFactor = 1.15;

        /// <summary>The gatling's range under DV170 from its row's range (px): x 1.10 rounded to the nearest px (Zod's 120 -> 132).</summary>
        public static int Radius(int rowRadius) => (rowRadius * RangeTenths + 5) / 10;

        /// <summary>The gatling's attack_damage under DV170 from its row's own value: x 1.15 (Zod's 0.003976 -> 0.0045724, 39 -> 45 HP a hit).</summary>
        public static double DamagePerShot(double rowDamage) => rowDamage * DamageFactor;

        /// <summary>ZSettings.Parse, after the rows are read: the gatling's range and damage per shot while the switch is on. True when applied.</summary>
        public static bool Apply(ZSettings s)
        {
            if (!ZWorld.GatlingBuffDeviation || s == null) return false;
            var u = s.Unit(Type);
            if (u == null) return false;
            u.attack_radius = Radius(u.attack_radius);
            u.attack_damage = DamagePerShot(u.attack_damage);
            Applied++;
            return true;
        }

        /// <summary>Statistics (the counted check): parses that gave the gatling the DV170 numbers.</summary>
        public static int Applied;

                                                                                                                                     
                                                                             
        public static ZSettings ParseZod(string text)
        {
            using (ZWorld.GatlingBuffOff()) return ZMechHp.ParseZod(text);
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV170 the gatling reaches 10 % farther and hits 15 % harder per shot (Sim/ZGatlingBuff.cs). View/ZGame.cs sets it at every
        /// start (off in 'Zod exact'); off by default so headless worlds, the parity's Zod rows and the tests keep Zod's gatling.</summary>
        public static bool GatlingBuffDeviation = false;

                                                                                                                                      
        public static IDisposable GatlingBuffOff() => new GatlingBuffHold();
        sealed class GatlingBuffHold : IDisposable
        {
            readonly bool was = GatlingBuffDeviation;
            public GatlingBuffHold() { GatlingBuffDeviation = false; }
            public void Dispose() { GatlingBuffDeviation = was; }
        }
    }
}
