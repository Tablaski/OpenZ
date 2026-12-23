                                                                                                                                                 
                                                                                                                                              
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                                               
                                                                                               
                                                                                                                                               
                                                                                                                                          
                                                                                                                                            
                                                                                                                                               
                                                                                                                                                
                                                                                                                                
                                                           
                  
    public static class OzLevelDust
    {
        public static bool On = true;
        /// <summary>A big-tank puff's final size (m) -> the channel's size (it grows 0.5 -> 2.3 x).</summary>
        public static float BigTankSizeK = 1f / 2.3f;
        static readonly Color Pale = new Color(0.9f, 0.86f, 0.8f);
                                                                                                       
        public static int Puffs, BigTankPuffs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Puffs = BigTankPuffs = 0; }

        static bool Ready(out OpenZFxPlayer fx)
        {
            fx = On && OpenZFxCatalog.WakeChannel ? OpenZFxPlayer.I : null;
            return fx && fx.isActiveAndEnabled && fx.HasChannel(OpenZFxPlayer.WakeChannelName);
        }

        /// <summary>DustTrails.Emit: one puff (its size and life as DustTrails reads them: the size grows 0.5 -> 2.3 x as the channel's).
        /// False = no channel here: DustTrails draws its own puff as before.</summary>
        public static bool Emit(Vector3 at, Vector3 vel, float size, float life, float alpha, Color srgb, float brightness)
        {
            if (!Ready(out var fx)) return false;
            var c = Color.Lerp(srgb, Pale, OpenZFxCatalog.WakePale) * brightness; c.a = 1f;
            fx.EmitChannel(OpenZFxPlayer.WakeChannelName, at, vel, life, size, c, alpha * OpenZFxCatalog.WakeAlphaK);
            Puffs++;
            return true;
        }

        /// <summary>OzBigTanksDust.DustPuff: one big-tank track puff (c = the ground colour and its strength in alpha). False = no channel.</summary>
        public static bool BigTankPuff(Vector3 at, Vector3 vel, float life, float finalSize, Color c)
        {
            if (!Ready(out var fx)) return false;
            float a = c.a; c.a = 1f;
            fx.EmitChannel(OpenZFxPlayer.WakeChannelName, at, vel, life, finalSize * BigTankSizeK, c, a * OpenZFxCatalog.WakeAlphaK);
            BigTankPuffs++;
            return true;
        }

        public static string Status() => $"level dust {(On ? "on" : "off")}: DustTrails puffs on the wake channel {Puffs}, big-tank puffs {BigTankPuffs}";
    }
}
