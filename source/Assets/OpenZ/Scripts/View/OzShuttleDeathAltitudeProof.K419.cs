namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                                     
                                                                                                                                           
                                                                                                                                             
                                                                                                                                           
                                                                                               
                  
    public sealed partial class OzShuttleDeathAltitudeProof
    {
        /// <summary>A body flagged landed higher than this (hips over the ground, m) must be held by something: air kills, ground breaks.</summary>
        public const float LandHighAirM = 1.5f, LandHighGroundM = 3.0f;
        static float K419LandHighM => OzShuttleBreakup.LastInAir ? LandHighAirM : LandHighGroundM;
        static string K419LandWhy => OzShuttleBreakup.LastInAir ? "an air kill" : "a ground break: K396's crew throw onto the settling heap";
    }
}
