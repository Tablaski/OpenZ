using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                           
                                                                                                                                        
                                                                                                                           
                                                                                                                                             
                                                                                                              
                                                                                                                            
                                                                                                                                             
                                                                                                                                           
                                                                                                                    
                                                                                                                            
                                                                                                                              
                  
    public partial class ZObject
    {
        double hgArmHdg = double.NaN, hgArmAt = -100, hgOnSince = -1; ZObject hgShotAt, hgAimFor;

        /// <summary>DV146: the hand gun's arm, its heading on the map (deg, atan2 of map y down / x, seen from the gun's place); NaN = at rest
        /// with no rocket target to rest on.</summary>
        public double HandGunArmHeading => hgArmHdg;
                                                                                                                                              
                                                                                                                                              
        public int HandGunAimWaitTicks { get; private set; }
        public int HandGunTargetSwitches { get; private set; }
        public double HandGunLastTurnDeg { get; private set; }
        public ZObject HandGunAimTarget => hgAimFor;

        /// <summary>DV146: the point the upper body looks at (the rocket target's centre); false = none (public for the checks).</summary>
        public bool HandGunLookAt(out int lx, out int ly) => HandGunLook(out lx, out ly);

                                                                                                                                          
                                                                                                                         
        public bool HandGunGunPoint(int lx, int ly, out double gx, out double gy)
        {
            double fx = lx - CenterX, fy = ly - CenterY, fl = Math.Sqrt(fx * fx + fy * fy);
            gx = CenterX; gy = CenterY;
            if (fl < 1.0) return false;
            fx /= fl; fy /= fl;
            gx = CenterX - fy * ZWorld.HandGunSidePx; gy = CenterY + fx * ZWorld.HandGunSidePx;
            return true;
        }

        /// <summary>DV146: the map heading (deg) from the gun's place to the point (px, py); NaN = too close to measure.</summary>
        public double HandGunHeadingTo(int lx, int ly, double px, double py)
        {
            if (!HandGunGunPoint(lx, ly, out double gx, out double gy)) return double.NaN;
            double dx = px - gx, dy = py - gy;
            if (dx * dx + dy * dy < 1.0) return double.NaN;
            return Math.Atan2(dy, dx) * (180.0 / Math.PI);
        }

        /// <summary>DV146: b - a in degrees, wrapped to -180 .. 180 (+ = clockwise on the map = to the mech's right, as HandGunArcDeg).</summary>
        public static double HandGunDeltaDeg(double a, double b)
        {
            double d = (b - a) % 360.0;
            if (d > 180.0) d -= 360.0; else if (d < -180.0) d += 360.0;
            return d;
        }

                                                                                                                                           
                                                                                                                                              
        void HandGunArmStep(double time)
        {
            double dt = time - hgArmAt; hgArmAt = time;
            if (!(dt > 0)) dt = 0; else if (dt > 0.1) dt = 0.1;                                              // the first tick / a gap (the tick is 0.01 s)
            bool held = time - HandGunLastShot < ZWorld.HandGunHoldS;
            double look = HandGunLook(out int lx, out int ly) ? HandGunHeadingTo(lx, ly, lx, ly) : double.NaN;
            if (double.IsNaN(look)) { if (!held) hgArmHdg = double.NaN; return; }                           // nothing to rest on: at rest (or held where it is)
            if (double.IsNaN(hgArmHdg)) hgArmHdg = look;                                                      // from rest: on the line to the look point
            double want = look;
            var t = HandGunTarget;
            if (t != null) { double b = HandGunHeadingTo(lx, ly, t.CenterX, t.CenterY); if (!double.IsNaN(b)) want = b; }
            else if (held) want = hgArmHdg;                                                                   // holds on the robot it shot last
            double hi = ZWorld.HandGunOutDeg + ZWorld.HandGunArmSlackDeg, lo = -ZWorld.HandGunInDeg - ZWorld.HandGunArmSlackDeg;
            double armRel = Math.Max(lo, Math.Min(hi, HandGunDeltaDeg(look, hgArmHdg)));                    // never out of the forward arc (the upper body turned)
            double wantRel = Math.Max(lo, Math.Min(hi, HandGunDeltaDeg(look, want)));
            double step = ZWorld.HandGunTurnDegS * dt, d = wantRel - armRel;
            armRel += Math.Max(-step, Math.Min(step, d));
            hgArmHdg = look + armRel;
            if (hgArmHdg > 180.0) hgArmHdg -= 360.0; else if (hgArmHdg <= -180.0) hgArmHdg += 360.0;
        }

                                                                                                                                              
                                                                                                                                      
        bool HandGunAimed(double time, ZObject t, int lx, int ly)
        {
            double b = HandGunHeadingTo(lx, ly, t.CenterX, t.CenterY);
            if (double.IsNaN(b) || double.IsNaN(hgArmHdg)) { hgOnSince = -1; HandGunAimWaitTicks++; return false; }
            double off = Math.Abs(HandGunDeltaDeg(hgArmHdg, b));
            if (t != hgAimFor)
            {   // a robot the arm was not on: the turn starts now
                hgAimFor = t; hgOnSince = -1;
                if (t != hgShotAt) { HandGunTargetSwitches++; HandGunLastTurnDeg = off; }
            }
            if (off > ZWorld.HandGunAimTolDeg) { hgOnSince = -1; HandGunAimWaitTicks++; return false; }
            if (hgOnSince < 0) hgOnSince = time;
            if (t != hgShotAt && time + 1e-9 < hgOnSince + ZWorld.HandGunSettleS) { HandGunAimWaitTicks++; return false; }
            hgShotAt = t;
            return true;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV146, the hand gun's aim (ZObject.MechHandGunAim.cs): the arm's turn rate (deg per second; the gun arm of the mech, a
        /// little slower than its upper body's 260), how close (deg) it must be to its robot for a shot, the settle (s) at a new robot after
        /// it got there, how long (s) it holds on the last robot after a shot before it goes back to rest, and how far (deg) it may turn
        /// past the forward arc (the upper body slews, it does not snap).</summary>
        public static double HandGunTurnDegS = 200, HandGunAimTolDeg = 1.0, HandGunSettleS = 0.12, HandGunHoldS = 0.6, HandGunArmSlackDeg = 3;
    }
}
