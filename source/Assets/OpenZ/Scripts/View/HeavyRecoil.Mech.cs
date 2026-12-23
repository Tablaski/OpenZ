namespace OpenZ
{
                 
                                                                                                                                                 
                                                                                                                                             
                                                                                                                                          
                                                                                                              
                                                                                                                                           
                                                                                                                                            
                                                                                                                                             
                                                                                                                                                
                                                                                                                                
                                                                                                                                              
                                                                                                                                               
                                                                                                                                                                  
                                                                                                                                              
                                                                                                                                              
                                                                                                                     
                  
    public partial class HeavyRecoil
    {
        /// <summary>The mech: the body's slide back (m) and rock back (deg) at the peak before RecoilFeel's gains (x1.55 / x1.5: 0.020 m,
        /// 1.2 deg); the upper body's slide back per model (in its parent's units, MechPelvis: x the Model node's 0.87356 drawn) and its rock
        /// back (deg, its front up).</summary>
        public static float MechBodyPushM = 0.013f, MechBodyRockDeg = 0.8f, MechHeadSlideV1 = 0.06f, MechHeadSlideV2 = 0.06f, MechHeadRockDeg = 1.5f;
    }
}
