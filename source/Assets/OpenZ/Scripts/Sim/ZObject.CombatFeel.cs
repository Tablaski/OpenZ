using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                       
                                                                                                                                           
                                                                                                                                       
                                                                                                                                         
                                                                                                                                                                                                                                 
                                                                                                                                                    
                                                                                                                                       
                                                                                                                                      
                                                                                                                                       
                                                                                                                                                
                                                                                                                                        
                                                                                                                                           
                                                                                                                                      
                                                                                                                               
                                                                                                                                 
                                                                                                                                  
                  
    public partial class ZObject
    {
        /// <summary>DV51: sim time of the knockdown's blast and of the get-up (-1 = never knocked).</summary>
        public double KnockAt = -1, KnockUntil = -1;
        /// <summary>DV51 statistics (checks): attack ticks held while down.</summary>
        public int KnockHeldTicks { get; private set; }
        /// <summary>task_knockdown_balance: set by a knockdown, cleared by the next knock-worthy hit, which cannot knock (never twice in a row).</summary>
        public bool KnockSkipNext;

        /// <summary>DV51: down at `time` (the switch on).</summary>
        public bool KnockedDown(double time) => ZWorld.KnockHoldDeviation && KnockUntil > time + 1e-9;

        /// <summary>ProcessAttackDamage, before DV11's prepare and the cooldown: true = still down (no shot, no cooldown used, nothing
        /// drawn from Zod's rand()).</summary>
        bool KnockHold(double time)
        {
            if (!KnockedDown(time) || Kind != ZKind.Robot) return false;
            KnockHeldTicks++;
            return true;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV51 (see ZObject.CombatFeel.cs). PlayerPrefs oz_knock_hold; ZGame sets it at every start.</summary>
        public static bool KnockHoldDeviation = true;
        /// <summary>DV51: the knockdown ring (fraction of the splash radius), the most robots down at once, the hold length.</summary>
        public const float KnockFrac = 0.75f;
        public const int KnockMaxDown = 24;
        public const double KnockBaseSec = 1.9, KnockSpreadSec = 0.4;
                                                                                                                                              
                                                                                                                                     
                                                                                                                                        
                                                                                                                                       
                                                                                                                                        
                                                                                               
        public const float KnockDirectFrac = 0.35f, KnockTargetFrac = 0.5f;
        public const double KnockChance = 0.20, KnockChanceHowitzer = 0.60;
        /// <summary>Probes only: &gt;= 0 replaces both chances (1 = every knock-worthy hit knocks).</summary>
        public static double KnockChanceForTest = -1;
        /// <summary>DV51 statistics (checks): knockdowns marked; knock-worthy hits rolled; hits skipped by the never-twice rule.</summary>
        public int KnockCount { get; private set; }
        public int KnockRolls { get; private set; }
        public int KnockSkips { get; private set; }
        static readonly HashSet<string> KnockHeavy = new HashSet<string> { "tough", "light", "medium", ZMTank.Type, "heavy", "howitzer", "gun", "missile_cannon", "missile_launcher", ZBigTanks.Mammoth, ZBigTanks.Bizon };   // 1.5 DV180 / DV181   // DV145 the medium tank (Sim/ZMTank.cs)

        /// <summary>DV51, ProcessMissileDamage after a robot took the splash: knocked down when it survived a strong direct heavy blast and won the roll (task_knockdown_balance).</summary>
        void KnockOnBlast(ZObject o, ZMissile m, float ratio)
        {
            if (!KnockHoldDeviation || o.Kind != ZKind.Robot || o.Destroyed || o.KillAt >= 0 || o.Health <= 0 || o.IsFortDefender || o.IsEvilZod) return;
            if (m.debris || m.grenade) return;
            if (!(ratio < KnockDirectFrac || (m.targetId == o.Id && ratio < KnockTargetFrac))) return;   // task_knockdown_balance: strong direct hits only
            var a = GetAny(m.attackerId);
            string type = a == null ? null : a.IsFort ? "howitzer" : a.Type;
            if (type == null || !KnockHeavy.Contains(type)) return;
            if (o.KnockUntil > Time + 1e-9) return;                                            // already down: no refresh
            if (o.KnockSkipNext) { o.KnockSkipNext = false; KnockSkips++; return; }              // never twice in a row
            uint h = unchecked((uint)o.Id * 2654435761u ^ (uint)m.x * 40503u ^ (uint)m.y * 2246822519u ^ (uint)(long)System.Math.Round(Time * 1000.0) * 374761393u);
            h ^= h >> 15; h = unchecked(h * 2246822519u); h ^= h >> 13;
            KnockRolls++;
            double chance = KnockChanceForTest >= 0 ? KnockChanceForTest : type == "howitzer" ? KnockChanceHowitzer : KnockChance;
            uint r2 = unchecked(h * 668265263u); r2 ^= r2 >> 16;
            if ((r2 % 10000u) / 10000.0 >= chance) return;                                     // the roll: most direct hits are a flinch only
            int down = 0;
            foreach (var x in Objects) if (x.Kind == ZKind.Robot && !x.Destroyed && x.KnockUntil > Time + 1e-9) down++;
            if (down >= KnockMaxDown) return;
            o.KnockAt = Time; o.KnockUntil = Time + KnockBaseSec + KnockSpreadSec * (h % 1000u) / 1000.0;
            o.KnockSkipNext = true;
            KnockCount++;
        }

        /// <summary>DV52 (see ZObject.CombatFeel.cs). PlayerPrefs oz_rocket_speed; ZGame sets it at every start. Read when a unit's
        /// weapon stats are set (creation, an APC crew change), so a world keeps the speeds it was created with.</summary>
        public static bool RocketSpeedDeviation = true;
        public const double RocketSpeedFactor = 0.88;
        /// <summary>DV52: the missile speed a unit of `type` fires at (Zod's `zod` px/s unless the switch is on for a Tough / missile cannon).</summary>
        public static int RocketSpeed(string type, int zod) =>
            RocketSpeedDeviation && zod > 0 && (type == "tough" || type == "missile_cannon") ? (int)System.Math.Round(zod * RocketSpeedFactor) : zod;
    }
}
