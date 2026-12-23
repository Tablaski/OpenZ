using System;

namespace OpenZ
{
                 
                                                                                                                           
                                                                                                 
                                                                                                                                             
                                                                
                                                                                                                                              
                                                                                                       
                                                                                                                                  
                                                                                                                                  
                                                                                                                              
                                                                                                                                       
                                                                                                                                              
                  
    public static class OzExitWalkPace
    {
        /// <summary>The figure is on its robot (m, flat).</summary>
        public const double ReachM = 0.03;

        /// <summary>Before K441: the walk's speed factor after this frame (acted: its robot fired, was shot at or moved).</summary>
        public static double OldSpeedMul(double speedMul, double remaining, double catchUp, bool acted) =>
            acted && remaining > catchUp ? Math.Max(speedMul, remaining / catchUp) : speedMul;

        /// <summary>The step (m) along the walk on to the robot this frame: what arrives on time (timeLeft s of the walk's own time left),
        /// at most chaseMps x dt; never past the robot.</summary>
        public static double LastStep(double distLeft, double timeLeft, double dt, double chaseMps)
        {
            if (distLeft <= 0 || dt <= 0) return 0;
            double onTime = timeLeft > dt ? distLeft * dt / timeLeft : distLeft;
            return Math.Min(distLeft, Math.Min(onTime, Math.Max(0, chaseMps) * dt));
        }

        /// <summary>The share of its robot's facing (0..1, smoothstep) with `left` seconds of the walk to go, over the last `blendSec`.</summary>
        public static double FaceBlend(double left, double blendSec)
        {
            if (blendSec <= 0) return 1;
            double w = 1 - Math.Min(1, Math.Max(0, left / blendSec));
            return w * w * (3 - 2 * w);
        }

        /// <summary>The walk is over: on the robot, or past its own end by maxOver seconds (a safety: then it is handed over anyway).</summary>
        public static bool Reached(double distLeft, double overTime, double maxOver) => distLeft <= ReachM || overTime >= maxOver;

        /// <summary>K441b: the time of one leg of the walk from the ramp foot to the robot (lenM metres, flat) at mps, at least minSec.</summary>
        public static double LegSec(double lenM, double mps, double minSec) => Math.Max(minSec, Math.Max(0, lenM) / Math.Max(0.1, mps));

        /// <summary>K441b: the walk's speed factor so that `rest` seconds of its own time end `left` seconds from now (rule DV132's out moment
        /// less the lead): unchanged when it makes it (0.02 s of slack) or when no time is left; else rest / left, at most `max`, never below
        /// the factor it has.</summary>
        public static double DueSpeedMul(double rest, double left, double speedMul, double max)
        {
            if (rest <= 0 || left <= 0.02 || rest <= left * speedMul + 0.02) return speedMul;
            double need = Math.Min(max, rest / left);
            return need > speedMul ? need : speedMul;
        }
    }
}
