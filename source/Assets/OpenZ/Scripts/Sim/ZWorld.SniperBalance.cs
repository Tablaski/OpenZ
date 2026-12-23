namespace OpenZ.Sim
{
                 
                                                                                                                                    
                                                                                                                                 
                                                                                                                                 
                                                                                                                                    
                                                                                                                                                                 
                                                                                                                                              
                                                                                                                                             
                                                                                                             
                  
    public sealed partial class ZWorld
    {
        /// <summary>The 1.2 sniper balance switch. Static like SnipeDeviation: View/ZGame.cs sets it at every start (off in 'Zod exact');
        /// off by default so headless worlds (parity rows, tests) keep Zod's numbers.</summary>
        public static bool SniperBalanceDeviation = false;
        public static double SniperHitChance = 0.75, SniperReload = 0.45;

        static void SniperBalance(ZObject o)
        {
            o.DamageChance = SniperHitChance; o.AttackSpeed = SniperReload;
        }

        /// <summary>The hit chance and the reload of a robot type's weapon wherever a row is read after creation (an APC's sniper
        /// crew, a tank's hatch driver, DV15 / DV87): the 1.2 numbers for a sniper while the switch is on, else the row's own.</summary>
        public static double HitChanceOf(string type, ZUnitSettings u) => SniperBalanceDeviation && type == "sniper" ? SniperHitChance : u.attack_damage_chance;
        public static double ReloadOf(string type, ZUnitSettings u) => SniperBalanceDeviation && type == "sniper" ? SniperReload : u.attack_speed;

                                                                                                                                                  
        public static SniperBalanceHold SniperBalanceOff() => new SniperBalanceHold();
        public sealed class SniperBalanceHold : System.IDisposable
        {
            readonly bool was;
            internal SniperBalanceHold() { was = SniperBalanceDeviation; SniperBalanceDeviation = false; }
            public void Dispose() { SniperBalanceDeviation = was; }
        }
    }
}
