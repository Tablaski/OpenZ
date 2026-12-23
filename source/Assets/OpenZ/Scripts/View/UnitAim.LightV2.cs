using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                                                               
                                                                                                                                        
                                                                                                                                            
                                                                                                                                             
                                                                                                                                            
                                                                                                                               
                                                                  
                  
    public partial class UnitAim
    {
        /// <summary>The light tank v2's barrel slide factor (the light type and v1: 0.66).</summary>
        public static float LightRecoilKV2 = 0.34f;

        /// <summary>Bind: the slew with the drawn light tank v2's own barrel slide; every other unit and model as it was.</summary>
        static Slew LightSlew(Slew s, ZObject o, UnitView v)
        {
            if (o == null || !v || o.Kind != ZKind.Vehicle || o.Type != OzLightTank.Type || !OzLightTank.Models.IsV2(v.transform)) return s;
            s.recoilK = LightRecoilKV2;
            return s;
        }
    }
}
