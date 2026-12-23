using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                          
                                                                                                                                          
                                                                                                                                        
                                                                                                                                            
                                                                                                                                           
                                
                                                                                                                                         
                                                                                                                                         
                                                                                                                                    
                                                                                                                                            
                                                                                                                                         
                                                                                                                                          
                                                                
                                                                                                                                           
                                                                                                                                   
                                                
                  
    public sealed partial class ZBot
    {
        /// <summary>DV148 statistics (the counted check): mech-tier choices made (mechs / medium tanks), those a coin decided, and the team's
        /// finished mechs / medium tanks this game (counted whatever the switch).</summary>
        public int MechMixMechs { get; private set; }
        public int MechMixTanks { get; private set; }
        public int MechMixCoins { get; private set; }
        public int BuiltMechs { get; private set; }
        public int BuiltTanks { get; private set; }
                                                                                                                 
        public string MechMixOrder => mixOrder.ToString();

        ZRng mixRng;                                                                                 // DV148: the bot's own stream for the coin (ZBot constructor)
        readonly Dictionary<int, (int built, string type)> mixChoice = new Dictionary<int, (int built, string type)>();
        readonly System.Text.StringBuilder mixOrder = new System.Text.StringBuilder();

        /// <summary>The ZBot constructor: the coin's stream from the bot's seed (its own, apart from the bot's rand()).</summary>
        static ZRng MixRng(int seed, Team team) => new ZRng(unchecked(seed * 6007 + (int)team * 131 + 17));

                                                                                                                                                 
        internal void NoteMechTierBuilt(string type)
        {
            if (type == ZMTank.Mech) BuiltMechs++; else if (type == ZMTank.Type) BuiltTanks++;
        }

                                                                                                                                                              
        public string MechMixPick(ZObject b, string zodPick, string pick)
        {
            if (!ZWorld.MechMixDeviation) return MTankPick(b, zodPick, pick);
            if (!ZWorld.MTankDeviation || b == null || !ZBuildLists.InList(b, ZMTank.Type)) return pick;
            if (zodPick == ZMTank.Mech && pick != zodPick && b.Building && b.CurUnit == ZMTank.Type && b.BInit + TIME_EPS < HEAVY_FROM) return ZMTank.Type;   // DV115: the one in the making at 8:00 is finished first
            if (pick != ZMTank.Mech) return pick;
            if (b.Building && (b.CurUnit == ZMTank.Mech || b.CurUnit == ZMTank.Type) && W.Time - b.BInit > MTANK_KEEP_S) return b.CurUnit;   // DV145: a build under way is finished
            if (mixChoice.TryGetValue(b.Id, out var c) && c.built == b.BuiltCount) return c.type;      // this producer's choice holds until it finishes a unit
            int mechs = BuiltMechs, tanks = BuiltTanks;
            foreach (var p in W.Objects)                                                             // what the team's other producers make or are about to make
            {
                if (p == b || p.Owner != Team || p.Kind != ZKind.Building || !p.IsProducer || p.Destroyed) continue;
                string pt = p.Building ? p.CurUnit : mixChoice.TryGetValue(p.Id, out var pc) && pc.built == p.BuiltCount ? pc.type : null;
                if (pt == ZMTank.Mech) mechs++; else if (pt == ZMTank.Type) tanks++;
            }
            string t;
            if (mechs != tanks) t = mechs < tanks ? ZMTank.Mech : ZMTank.Type;
            else
            {
                if (mixRng == null) mixRng = new ZRng(unchecked((int)Team * 7919 + 104729));          // only when the constructor hook is missing (never in the game)
                t = mixRng.Next(2) == 0 ? ZMTank.Mech : ZMTank.Type;
                MechMixCoins++;
            }
            mixChoice[b.Id] = (b.BuiltCount, t);
            if (t == ZMTank.Type) MechMixTanks++; else MechMixMechs++;
            mixOrder.Append(t == ZMTank.Type ? 'T' : 'M');
            return t;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV148 the computer's mech / medium tank mix (Sim/ZBot.MechMix.cs). View/ZGame.cs sets it at every start (off in 'Zod
        /// exact'); headless default off (DV145's own rule).</summary>
        public static bool MechMixDeviation = false;

                                                                                                                                                 
        void MechMixNoteBuilt(ZObject b, string type)
        {
            if (b == null || (type != ZMTank.Mech && type != ZMTank.Type)) return;
            foreach (var bot in Bots) if (bot.Team == b.Owner) bot.NoteMechTierBuilt(type);
        }

                                                                                                                                                     
        public static IDisposable MechMixOff() => new MechMixHold();
        sealed class MechMixHold : IDisposable
        {
            readonly bool was = MechMixDeviation;
            public MechMixHold() { MechMixDeviation = false; }
            public void Dispose() { MechMixDeviation = was; }
        }
    }
}
