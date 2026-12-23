using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                              
                                                                        
                            
                                                                                                                                         
                                                          
                                                                                                                      
                                                                                                                                     
                                                                                                                             
                                                                                                                                       
                                                                                                                        
                                                                                                                                           
                                                                                                                                 
                                                                                                                                            
                                                                                                                                       
                                                                                                                    
                                                                                                                                           
                                                                                                                                      
                                                                                                                                  
                                                                                                                                         
                                                                                                                               
               
                                                                                                                                
                                                                                                                                    
                                                                                                                                            
                                                                                                                             
                  
    public sealed class ZHeroBoostRow
    {
        /// <summary>Per cent of the kind's own hit points, range, strong shot and thrown grenades (100 = unchanged).</summary>
        public int HealthPct = 100, RangePct = 100, DamagePct = 100, GrenadePct = 100;
        /// <summary>Self-repair: per cent of his full health per minute of the game clock (0 = none).</summary>
        public int RegenPctPerMin;
    }

    public static class ZHeroBoost
    {
        /// <summary>The boost of each hero kind (kind id -> row). Both members of a kind get the same row.</summary>
        public static readonly Dictionary<string, ZHeroBoostRow> Kinds = new Dictionary<string, ZHeroBoostRow>
        {
            [ZHeroSquads.AlanBrad] = new ZHeroBoostRow { HealthPct = 120, RangePct = 115, DamagePct = 120, GrenadePct = 120, RegenPctPerMin = 20 },
        };

        /// <summary>The kind's row while the switch is on (null = no boost: a normal robot, another kind, the switch off).</summary>
        public static ZHeroBoostRow Of(ZHeroKind k) => ZWorld.HeroBoostDeviation && k != null && Kinds.TryGetValue(k.Id, out var r) ? r : null;

        static int Pct(int v, int pct) => v <= 0 || pct == 100 ? v : (int)(((long)v * Math.Max(0, pct) + 50) / 100);   // rounded half up

        /// <summary>Full health from the kind's own (HealthMul x the base type's).</summary>
        public static int Health(int hp, ZHeroKind k) { var r = Of(k); return r == null ? hp : ZHeroPlus.Health(Pct(hp, r.HealthPct), k); }   // DV133 (item 444): x 1.15 on top (Sim/ZHeroSquad.K442.cs)
        /// <summary>The attack radius (px) from the member's own (KH2).</summary>
        public static int Range(int px, ZHeroKind k) { var r = Of(k); return r == null ? px : Pct(px, r.RangePct); }
        /// <summary>The HP a hit removes, from the strong shot (DamageMul x the base type's hit).</summary>
        public static int Damage(int hit, ZHeroKind k) { var r = Of(k); return r == null ? hit : ZHeroPlus.Damage(Pct(hit, r.DamagePct), k); }   // DV133 (item 444): x 1.15 on top (Sim/ZHeroSquad.K442.cs)
        /// <summary>The HP a thrown grenade of theirs takes, from the game's grenade (a direct hit or an area hit at the centre of the blast).</summary>
        public static int Grenade(int hp, ZHeroKind k) { var r = Of(k); return r == null ? hp : ZHeroPlus.Grenade(Pct(hp, r.GrenadePct), k); }   // DV133 (item 444): x 1.15 on top (Sim/ZHeroSquad.K442.cs)
        /// <summary>Self-repair per cent of full health per minute (0 = none).</summary>
        public static int RegenPct(ZHeroKind k) { var r = Of(k); return r == null ? 0 : Math.Max(0, r.RegenPctPerMin); }
    }

    public partial class ZObject
    {
        /// <summary>DV112: the self-repair's rest below one hit point (full health x per cent x milliseconds).</summary>
        internal long HeroRegenCarry;
        /// <summary>DV112: this robot repairs himself now (a hero of a kind with self-repair, alive, below full health). View: the unit panel.</summary>
        public bool HeroRepairing => Kind == ZKind.Robot && ZHeroBoost.RegenPct(Hero) > 0 && MaxHealth > 0 && !Destroyed && KillAt < 0 && Health < MaxHealth;

                                                                                                                                              
                                                                                                                                           
                                                                                       
        void HeroGrenade(ZMissile m)
        {
            if (m == null || ZHeroBoost.Of(Hero) == null) return;
            m.damage = ZHeroBoost.Grenade(m.damage, Hero);
            m.areaDamage = ZHeroBoost.Grenade(World.ThrownGrenadeAreaDamage, Hero);
            World.HeroGrenadesThrown++;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV112 switch: hero squads stronger (hit points, range, strong shot) and their self-repair. The game sets it at every start
        /// (off in 'Zod exact'); off by default so every headless world keeps the numbers before DV112.</summary>
        public static bool HeroBoostDeviation = false;
        /// <summary>DV112 statistics (checks): hit points given back by the self-repair in this world.</summary>
        public long HeroRegenHp { get; private set; }
        /// <summary>DV112 statistics (checks): thrown grenades of a hero that carried the boost in this world.</summary>
        public int HeroGrenadesThrown { get; internal set; }

        /// <summary>Per cent x seconds of a minute x milliseconds: one hit point of the carry.</summary>
        const long HeroRegenUnit = 100L * 60 * 1000;

        /// <summary>ZWorld.Tick hook (once a tick, after the objects ran and the blasts, run-overs and crocodiles hit): every hero on foot
        /// below full health gets his share of the minute's self-repair.</summary>
        void HeroRegenTick(double dt)
        {
            if (!HeroBoostDeviation || dt <= 0) return;
            long ms = (long)Math.Round(dt * 1000);
            for (int i = 0; i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (o.Hero == null) continue;
                int pct = ZHeroBoost.RegenPct(o.Hero);
                if (pct <= 0 || o.Kind != ZKind.Robot || o.MaxHealth <= 0 || o.Destroyed || o.KillAt >= 0 || o.Health >= o.MaxHealth) { o.HeroRegenCarry = 0; continue; }
                o.HeroRegenCarry += ms * o.MaxHealth * pct;
                long add = o.HeroRegenCarry / HeroRegenUnit;
                if (add <= 0) continue;
                o.HeroRegenCarry -= add * HeroRegenUnit;
                int h0 = o.Health;
                o.SetHealth((int)Math.Min(o.MaxHealth, o.Health + add));
                HeroRegenHp += o.Health - h0;
            }
        }

        /// <summary>A hold of the switch for checks and reports (off while held, put back on Dispose).</summary>
        public sealed class HeroBoostHold : IDisposable
        {
            readonly bool was;
            internal HeroBoostHold(bool on) { was = HeroBoostDeviation; HeroBoostDeviation = on; }
            public void Dispose() { HeroBoostDeviation = was; }
        }
        public static HeroBoostHold HeroBoostOff() => new HeroBoostHold(false);
        public static HeroBoostHold HeroBoostOn() => new HeroBoostHold(true);
    }
}
