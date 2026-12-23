namespace OpenZ
{
                 
                                                                                                                                       
                                                                                                                                       
                                                                                                                                   
                                                                                                                          
                  
    public partial class UnitView
    {
        /// <summary>Degrees of the heavy tank's per-barrel hull roll / pitch kick (VehicleMotion spring; MLRS uses 1.6 / -1.2).</summary>
        public static float HeavyRollDeg = 1.6f, HeavyPitchDeg = -0.8f;

        void HeavyBarrelKick()
        {
            HeavyRecoilKick();                                                                       // 1.2 items 132 / 132b: the head kick and the body rock (View/HeavyRecoil.cs)
            if (Obj == null || (Obj.Type != "heavy" && Obj.Type != OzBigTanks.Mammoth) /* 1.5 DV180 / DV181 */ || !motion || !gunAim) return;
            motion.Kick(gunAim.FiredSide * HeavyRollDeg, HeavyPitchDeg);
        }
    }
}
