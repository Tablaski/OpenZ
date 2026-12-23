using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                           
                            
                                                                                                                                      
                                                                                                                                     
                                                                                                                                      
                                                                                                                                      
                                                                                                                                  
                                                                                                   
                                                                                                                                           
                                                                                                                                  
                                                                                                                                     
                                                                                                                                       
                                                                                                                    
                                                                                                                             
                                                                                                                                  
                                                                                                                                    
                                                                                        
               
                                            
                  
    public static class ZHeroGrenades
    {
        /// <summary>Grenades each member of a kind starts with (kind id -> per member, leader first).</summary>
        public static readonly Dictionary<string, int[]> Start = new Dictionary<string, int[]>
        {
            [ZHeroSquads.AlanBrad] = new[] { 0, 5 },                                                   // Brad none, Alan 5
        };

        /// <summary>The robot type whose grenade rule (DV40) a member's throws follow (null = his own type's).</summary>
        public static readonly Dictionary<string, string[]> RuleAs = new Dictionary<string, string[]>
        {
            [ZHeroSquads.AlanBrad] = new[] { null, "sniper" },                                         // Alan: the sniper's rule
        };

        public static int StartOf(ZHeroKind k, int member) =>
            k != null && Start.TryGetValue(k.Id, out var a) && member >= 0 && member < a.Length ? Math.Max(0, a[member]) : 0;

        public static string RuleOf(ZHeroKind k, int member) =>
            k != null && RuleAs.TryGetValue(k.Id, out var a) && member >= 0 && member < a.Length ? a[member] : null;

        /// <summary>ZWorld.RemoveObjectFromGroup hook: the new leader's grenades when the old leader's pool passes to him. A hero keeps
        /// his own on top of the pool; any other robot gets the pool as before (the rules' hand-over).</summary>
        public static int Merge(ZObject newLeader, int pool) =>
            newLeader != null && newLeader.IsHero ? Math.Max(0, newLeader.Grenades) + Math.Max(0, pool) : pool;

        /// <summary>The grenades a hero carries as his own through a crew list (only a member that starts with his own).</summary>
        internal static int Carried(ZObject o) => o != null && StartOf(o.Hero, o.HeroMember) > 0 ? Math.Max(0, o.Grenades) : 0;
    }

    public partial class ZObject
    {
        /// <summary>KH: this robot (a hero, or the leader of a squad with a hero in it) boards only on the player's order.</summary>
        public bool HeroNoAutoBoard
        {
            get
            {
                if (!ZWorld.HeroOrderedBoardingDeviation || Kind != ZKind.Robot) return false;
                if (IsHero) return true;
                foreach (var m in Minions) if (m != null && m.IsHero) return true;
                return false;
            }
        }

        /// <summary>KH: the robot type whose grenade rule (DV40) this robot's throws follow: a hero member's own (Alan: the sniper's),
        /// else its type.</summary>
        public string GrenadeRuleType => (Hero != null ? ZHeroGrenades.RuleOf(Hero, HeroMember) : null) ?? Type;

        /// <summary>KH: the grenades the unit panel shows for this squad: the leader's pool + the hero members' own.</summary>
        public int SquadGrenades
        {
            get
            {
                int n = Math.Max(0, Grenades);
                foreach (var m in Minions) if (m != null && m.IsHero && !m.Destroyed && m.KillAt < 0) n += Math.Max(0, m.Grenades);
                return n;
            }
        }
    }

    public sealed partial class ZWorld
    {
                                                                                                                                         
                                                                                                  
        public static bool HeroOrderedBoardingDeviation = true;
        /// <summary>KH statistics (checks): grenades handed out at a hero squad's start, and given back to a hero getting out.</summary>
        public int HeroStartGrenades { get; private set; }
        public int HeroGrenadesCarriedOut { get; private set; }

        /// <summary>CreateHeroSquad hook, right after MakeHero (the squad's start only, never on getting out): the member's own grenades.</summary>
        internal void HeroStartKit(ZObject m)
        {
            int n = m != null ? ZHeroGrenades.StartOf(m.Hero, m.HeroMember) : 0;
            if (n <= 0) return;
            m.Grenades = n; HeroStartGrenades += n;
        }

        /// <summary>HeroCrewOut hook, right after MakeHero: the hero's own grenades back from his seat.</summary>
        internal void HeroGrenadesBack(ZObject m, ZHeroSeat s)
        {
            if (m == null || s == null || s.Grenades <= 0) return;
            m.Grenades = s.Grenades; HeroGrenadesCarriedOut += s.Grenades;
        }
    }
}
