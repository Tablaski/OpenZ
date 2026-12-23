using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                   
                            
                                                                                                                                           
                                                                                                                                        
                                                                                                                                            
                                                                                                                                        
                                                                                                                                       
                                                                                                                                     
                                                                                                                        
                                                                                                                                                      
                                                                                                                                      
                                                                                                                                         
                                                                                                                                         
                                                                                              
                                                                                                                         
               
                                                                                                                                     
                                                                                                                
                  
    public partial class OpenZDamageStates
    {
        /// <summary>On: the ship's puffs leave with the hull's velocity. Off: the old puffs (a test switch).</summary>
        public static bool ShipCarryOn = true;
        /// <summary>The share of the hull's velocity a smoke puff (small, big, trail) and an ember leave with.</summary>
        public static float ShipSmokeCarry = 1f, ShipEmberCarry = 1f;
        /// <summary>Under this hull speed (m/s) the ship counts as standing: the old calls exactly. Above this the velocity is capped.</summary>
        public const float ShipCarryMinMps = 0.25f, ShipCarryMaxMps = 40f;
        /// <summary>This tick's hull velocity (m/s, world; zero standing or with the switch off) and what a smoke puff / an ember takes.</summary>
        public static Vector3 ShipHullVel { get; private set; }
        public static Vector3 ShipCarryVel { get; private set; }
        public static Vector3 ShipEmberCarryVel { get; private set; }
                                                                                                                                                                   
        public static int ShipCarriedPuffs, ShipCarriedSmallPuffs, ShipCarriedEmbers, ShipHullFlames;
        public static float ShipCarrySpeedMax;
        public static void ShipCarryProofReset() { ShipCarriedPuffs = ShipCarriedSmallPuffs = ShipCarriedEmbers = ShipHullFlames = 0; ShipCarrySpeedMax = 0f; }
        static int shipWreckSerial;

        /// <summary>ShipTick, first: the hull's drawn velocity for this ship's puffs in this tick.</summary>
        static void ShipCarryBegin(int id)
        {
            var v = Vector3.zero;
            if (ShipCarryOn) { var s = OzPlayableShuttle.OfId(id); if (s) v = s.Velocity; }
            if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || v.sqrMagnitude < ShipCarryMinMps * ShipCarryMinMps) v = Vector3.zero;
            v = Vector3.ClampMagnitude(v, ShipCarryMaxMps);
            ShipHullVel = v; ShipCarryVel = v * ShipSmokeCarry; ShipEmberCarryVel = v * ShipEmberCarry;
            if (v.sqrMagnitude > 0f) ShipCarrySpeedMax = Mathf.Max(ShipCarrySpeedMax, v.magnitude);
        }

        /// <summary>ShipPuff: the velocity its big puff takes (counted when it moves).</summary>
        static Vector3 ShipPuffCarry() { if (ShipCarryVel.sqrMagnitude > 0f) ShipCarriedPuffs++; return ShipCarryVel; }

        /// <summary>The embers: the velocity they take (counted when it moves).</summary>
        static Vector3 ShipEmberVel() { if (ShipEmberCarryVel.sqrMagnitude > 0f) ShipCarriedEmbers++; return ShipEmberCarryVel; }

        /// <summary>The flame tongue's speed (and the standing / flying choice): the hull's velocity, never the pod's frame-to-frame speed
        /// (a spin is not a flight). The switch off: the pod's, as before.</summary>
        static Vector3 ShipFlameVel(Vector3 podVel)
        {
            if (!ShipCarryOn) return podVel;
            if (ShipHullVel.sqrMagnitude >= 2.25f) ShipHullFlames++;
            return ShipHullVel;
        }

        /// <summary>The beat's small puff: standing, or with the fire (the slow path), the others' own call; moving, the same puff
        /// (OpenZFxPlayer.WreckSmoke's leg_smoke: +-0.18 m, up 0.62 m/s, 1.25 s, 7 effect px x the scale, the wreck smoke colour, 0.9)
        /// leaving with the hull's velocity.</summary>
        static void ShipWreckSmoke(OpenZFxPlayer fx, Vector3 at, float scale, bool burning)
        {
            if (burning || ShipCarryVel.sqrMagnitude <= 0f) { fx.WreckSmoke(at, scale, burning); return; }
            float px = OpenZFxCatalog.LegPxToM, t = Time.time, ph = Mathf.Sin(shipWreckSerial * 1.91f + t * 3.7f);
            fx.EmitChannel("leg_smoke", at + new Vector3(ph * 0.18f, 0f, Mathf.Cos(shipWreckSerial * 2.17f + t * 3.1f) * 0.18f),
                           new Vector3(ph * 0.08f, 0.62f, -ph * 0.06f) + ShipCarryVel, 1.25f, 7f * px * scale * OpenZFxCatalog.LegSmokeScale,
                           OpenZFxCatalog.WreckBurnSmoke, 0.9f);
            shipWreckSerial++; ShipCarriedSmallPuffs++;
        }
    }
}
