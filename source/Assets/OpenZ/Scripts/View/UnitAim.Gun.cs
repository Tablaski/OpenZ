using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                          
                                                                                                                                             
                                                                                                                                         
                                                                                                                                              
                                                                                                                                           
                                                                                                                                         
                                                                                                                       
                                                                                                                                           
                                                                                                                                             
                                                                         
                                                                                                                               
                  
    public partial class UnitAim
    {
        /// <summary>The switch for the gun's world-heading slew (off = the gun's turret code before this kit, k81b's steady solve only).</summary>
        public static bool CombatGun = true;

        /// <summary>CombatOn: this gun is a gun cannon (v1 or v2) and the switch is on.</summary>
        bool CombatGunOn => CombatGun && obj != null && obj.Kind == ZKind.Cannon && obj.Type == OzGun.Type;

                                                                                                                                                  
                                                                                                                                                  
                                                                                                                                                          
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void K88GunTypes() { ShotSettleTypes.Add(OzGun.Type); TurnRestTypes.Add(OzGun.Type); }

        /// <summary>Bind: the slew with the drawn gun model's own elevation stop (v2); every other unit and model as it was.</summary>
        static Slew GunSlew(Slew s, ZObject o, UnitView v)
        {
            if (o == null || !v || o.Kind != ZKind.Cannon || o.Type != OzGun.Type || !OzGun.Models.IsV2(v.transform)) return s;
            s.pitchMax = OzGun.PitchMaxV2;
            return s;
        }
    }
}
