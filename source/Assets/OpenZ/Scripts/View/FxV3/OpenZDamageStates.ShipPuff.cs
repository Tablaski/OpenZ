using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                          
                                                                                                                                             
                                                                                                                                         
                                                                         
                                                                                                                                         
                                                                                                                                            
                                                                                                                       
                                                                                                                                            
                                                                                                                                         
                                                                                                                                           
                                                                      
                  
    public partial class OpenZDamageStates
    {
        /// <summary>The ship's smoke puff against the others' (x size, x life), its opacity and rise (m/s).</summary>
        public static float ShipPuffK = 2.6f, ShipPuffLifeK = 1.45f, ShipPuffAlpha = 0.9f, ShipPuffRise = 0.75f;
        /// <summary>The battered ship's smoke (sRGB): a darker grey than the others' #343733.</summary>
        public static Color ShipSmokeBattered = new Color(0.173f, 0.180f, 0.165f);
                                                                               
        public static int ShipBigPuffs;

        /// <summary>One shuttle smoke puff of the others' damage smoke, sized to the ship.</summary>
        static void ShipPuff(OpenZFxPlayer fx, Vector3 at, float scale, bool burning)
        {
            if (!fx) return;
            float px = OpenZFxCatalog.LegPxToM, size = 7f * px * scale * OpenZFxCatalog.LegSmokeScale * ShipPuffK;
            var j = new Vector3(Random.Range(-0.2f, 0.2f), 0f, Random.Range(-0.2f, 0.2f)) * size;
            var v = new Vector3(Random.Range(-0.12f, 0.12f), ShipPuffRise * Random.Range(0.85f, 1.15f), Random.Range(-0.12f, 0.12f)) + ShipPuffCarry();   // K432: with the hull's velocity
            fx.EmitChannel("leg_smoke", at + j, v, 1.25f * ShipPuffLifeK * Random.Range(0.9f, 1.1f), size * Random.Range(0.9f, 1.1f),
                           burning ? OpenZFxCatalog.WreckSmokeDark : ShipSmokeBattered, ShipPuffAlpha);
            ShipBigPuffs++;
        }
    }
}
