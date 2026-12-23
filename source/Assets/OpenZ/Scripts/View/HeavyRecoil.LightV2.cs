namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                       
                                                                                                                                        
                                                                                                                                        
                                                                                                                                            
                                                                                             
                  
    public partial class HeavyRecoil
    {
        /// <summary>The light tank v2's rock pivot behind the turn axis, as a share of the turret mesh's rear (every other head: 0.5).</summary>
        public static float LightPivotShareV2 = 1f;

        /// <summary>Attach: the share of the head mesh's rear where its rock pivot sits.</summary>
        static float PivotShare(string type, int model) => type == OzLightTank.Type && model == 2 ? LightPivotShareV2 : 0.5f;
    }
}
