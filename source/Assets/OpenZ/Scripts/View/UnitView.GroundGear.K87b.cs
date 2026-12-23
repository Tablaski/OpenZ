namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                            
                                                                                                                                            
                                                                                                                                             
                                                                                                                                           
                                                            
                  
    public static class TrackGroundAir
    {
        /// <summary>The switch (off = every belt exactly on its lowest sample, as before).</summary>
        public static bool On = true;
        /// <summary>The heavy tank's air margin under its planted belts (m).</summary>
        public static float HeavyAirM = 0.015f;
        /// <summary>The air under a planted belt of this vehicle type (m).</summary>
        public static float For(string type) => On && type == OzHeavyTank.Type ? HeavyAirM : 0f;
    }
}
