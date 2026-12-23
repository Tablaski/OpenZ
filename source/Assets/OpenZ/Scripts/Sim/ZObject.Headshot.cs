using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                      
                                                                                                                                        
                                                                                                                                     
                                                                                                            
                                                                                                                                      
                                                                                                                                        
                                                                  
                                                                                                                          
                                                                                                                                         
                                                                             
                  
    public partial class ZObject
    {
        /// <summary>DV116: the id of the sniper whose headshot destroyed this robot (-1 = none).</summary>
        public int HeadshotBy { get; internal set; } = -1;
        /// <summary>DV116: the game time of that headshot (-1 = none).</summary>
        public double HeadshotAt { get; internal set; } = -1;

                                                                                                                                             
                                                                                                                                          
        internal int HeadshotHit(ZObject t, int hit)
        {
            if (!ZWorld.SniperHeadshotDeviation || Type != "sniper" || t == null || t.Kind != ZKind.Robot || t.Health <= 0 || t.IsEvilZod) return hit;
            if (!World.HeadshotRoll(this, t)) return hit;
            t.HeadshotBy = Id; t.HeadshotAt = World.Time;
            return Math.Max(hit, t.Health);
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV116 switch: a sniper's hit on a robot is a headshot (instant kill) with HeadshotPct % chance. Off by default (headless
        /// worlds, the parity report's other rows, the counted checks); View/ZGame.cs sets it at every start, off in 'Zod exact'.</summary>
        public static bool SniperHeadshotDeviation = false;
        /// <summary>DV116: the headshot chance of one sniper hit on a robot (per cent).</summary>
        public static int HeadshotPct = 8;                                                                                                                                                     

        /// <summary>DV116 statistics (checks): sniper hits on robots that rolled, and the headshots among them.</summary>
        public int HeadshotRolls { get; private set; }
        public int Headshots { get; private set; }

        /// <summary>DV116: one roll for a sniper's hit on a robot. Its own stream (never the world's Rng): a hash of the shooter's id, the
        /// target's id, this world's roll count and the game clock (ms); true with HeadshotPct % chance.</summary>
        internal bool HeadshotRoll(ZObject shooter, ZObject target)
        {
            uint h = unchecked(HeadshotMix((uint)shooter.Id * 0x9E3779B1u ^ HeadshotMix((uint)target.Id * 0x85EBCA77u + (uint)HeadshotRolls * 0xC2B2AE3Du)
                                           ^ (uint)(long)Math.Round(Time * 1000.0)));
            HeadshotRolls++;
            bool head = h % 100u < (uint)HeadshotPct;
            if (head) Headshots++;
            return head;
        }

        static uint HeadshotMix(uint x) { unchecked { x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16; return x; } }
    }
}
