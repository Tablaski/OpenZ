namespace OpenZ.Sim
{
                 
                                                                                                                                            
                                                                                                                                            
                                                                                                                                  
                                                                                                                                              
                                                                                                      
                                                                                                                                                   
                            
                                                                                                                                                  
                                                                                                                                                
                                                                                                                                                     
                                                                                                                                              
                                                                                                                                                   
                                                                                                                                               
                                                                                                                                 
                                                                                       
                                                                                                                                                 
                                                                                      
               
                                                                                                                                                   
                                                                                                            
                  
    public partial class ZObject
    {
                                                                                                                                                
                                                                               
        bool pdBoosted; double pdBase;

        /// <summary>DV173, for the checks (no rule reads them): the factor is in RealMoveSpeed now; the plain speed it was put on.</summary>
        public bool PremiumDodgeBoosted => pdBoosted;
        public double PremiumDodgeBaseSpeed => pdBase;

        /// <summary>DV173: a tank or the mech of a team with a non-grunt driver (the rule's switch on).</summary>
        public bool PremiumDriven => ZWorld.PremiumDodgeDeviation && IsHatchVehicle && Owner != Team.Neutral && Drivers.Count > 0 && DriverType != "grunt";

        /// <summary>DV173: a premium-driven tank / mech in Zod's step aside right now (the view's quicker hull turn reads it too).</summary>
        public bool PremiumDodgeNow => PremiumDriven && Waypoints.Count > 0 && Waypoints[0].mode == WpMode.Dodge;

        /// <summary>ProcessMoveCore, right after every other factor of RealMoveSpeed: the dodge factor while a premium step aside runs.</summary>
        void PremiumDodgePace()
        {
            if (!PremiumDodgeNow) { pdBoosted = false; return; }
            pdBase = RealMoveSpeed;
            RealMoveSpeed *= ZWorld.PremiumDodgeSpeedMul;
            pdBoosted = true;
            World.PremiumDodgeTicks++;
        }

        /// <summary>Every tick before the waypoint step (only while the factor is in RealMoveSpeed): the step aside is over (or the tank is no
        /// longer premium-driven): the plain speed back, exactly, and the velocity with it (as ProcessMoveCore re-scales it).</summary>
        void PremiumDodgeSettle()
        {
            if (PremiumDodgeNow) return;
            double prev = RealMoveSpeed;
            RealMoveSpeed = pdBase; pdBoosted = false;
            if ((!IsZ(Dx) || !IsZ(Dy)) && prev > 0)
            {
                Dx = (float)(Dx / prev); Dy = (float)(Dy / prev);
                Dx = (float)(Dx * RealMoveSpeed); Dy = (float)(Dy * RealMoveSpeed);
                UpdatedVelocity = true;
            }
            World.PremiumDodgeSettles++;
        }

        /// <summary>DodgeMissile's speed for the step's length: RealMoveSpeed; for a premium-driven tank / mech its dodge speed (the factor once,
        /// also while a step aside already runs).</summary>
        double DodgePlanSpeed
        {
            get
            {
                                                                                                                                            
                // PremiumDodgeSettle comes on its own next tick): the plain speed, as Zod. A unit that never had the factor: RealMoveSpeed as before.
                if (!PremiumDriven) return pdBoosted ? pdBase : RealMoveSpeed;
                World.PremiumDodgePlans++;
                return pdBoosted ? RealMoveSpeed : RealMoveSpeed * ZWorld.PremiumDodgeSpeedMul;
            }
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV173 PREMIUM DRIVER DODGE (Sim/ZObject.PremiumDodge.cs). View/ZGame.cs: on at every start, off in 'Zod exact'; headless
        /// default off (every Zod row, every older counted check and the bot tools as before).</summary>
        public static bool PremiumDodgeDeviation = false;
                                                                                                                                                    
                                                                                                                                                 
                                                                                                                                   
        public static double PremiumDodgeSpeedMul = 1.08;
        /// <summary>DV173 statistics (checks; no rule reads them): ticks moved with the factor, plans made with it, factors taken off.</summary>
        public int PremiumDodgeTicks, PremiumDodgePlans, PremiumDodgeSettles;
    }
}
