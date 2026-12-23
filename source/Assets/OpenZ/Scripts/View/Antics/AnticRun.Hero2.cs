using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                                         
                                                                                                                                           
                                                                                                                                            
                                                                                                                                            
                  
    public sealed partial class AnticRun
    {
        public static float HeroFadeIn = 0.3f;

        float FirstFade(float fade) =>
            View && View.Obj != null && View.Obj.IsHero && RobotLegIK.HeroHoldsFeet(Kind) && RobotLegIK.HeroAnticFeet ? Mathf.Max(fade, HeroFadeIn) : fade;
    }
}
