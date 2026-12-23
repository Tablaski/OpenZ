using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                  
                                                                                                                                                  
                                                                                                                                                
                                                                                                                                                  
                                                                                                                                            
                                                                                                                                                                                         
                                                                                                                                                  
                                                                                                                                       
                  
    public partial class UnitAim
    {
        int quietFrame = -1;
                                                                         
        public int QuietFrames { get; private set; }

        /// <summary>LateUpdate, right after its dying line: true = the vehicle is empty, its gun stands still this frame (the rest of the aim is skipped).</summary>
        bool QuietStep(float dt)
        {
            if (robot || obj == null || !OzVehicleQuiet.On || OzVehicleQuiet.EmptiedFrame(obj) < 0) { quietFrame = -1; return false; }
            if (quietFrame < 0)
            {
                quietFrame = Time.frameCount; OzVehicleQuiet.TurretsFrozen++;
                if (held.Count > 0)
                {                                                                                                                                 
                                                                                                                     
                    var now = held.ToArray(); held.Clear();
                    foreach (var h in now)
                    {
                        float Tn = Mathf.Max(0.05f, h.T - (Time.time - h.at) * Speed);
                        bool on = ErrorTo(h.point, h.ballistic, Tn, h.g, h.grenade) <= Mathf.Min(slew.tol, OzVehicleQuiet.QuietDrawDeg);
                        OzVehicleQuiet.NoteHeld(obj, on);
                        if (on) Replay(h); else OzVehicleQuiet.DropImpact(obj, h.e);                                                                                       
                    }
                }
                holdUntil = 0f; predicted = null; nextScan = 0.25f; lastShot = -10f;
                if (yawJ != null) yawJ.vel = 0f;
                if (pitchJ != null) pitchJ.vel = 0f;
                spinSpeed = 0f;
                OzSoundV3.BarrelSpin(obj, false, 0f, slew.spinMax > 0 ? slew.spinMax : 900f, spin ? spin.position : transform.position);   // the spin's state off, no spin-down sound
                OzSoundV3.SlewEnd(obj);                                                                         // the traverse loop off
            }
            QuietFrames++;
            var hf = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (hf.sqrMagnitude > 1e-6f) { lastHullYaw = Mathf.Atan2(hf.x, hf.z) * Mathf.Rad2Deg; hullYawInit = true; }   // no world-bearing hold: the turret stays put on the hull
            AnimateGun(dt);                                                                                    // the recoil slides home, an MLRS rack reloads; the spin stays at 0
            if (HasRig) Pose(yawJ != null ? yawJ.ang : 0f, pitchJ != null ? pitchJ.ang : 0f, 0f);
            AimError = 180f;
            return true;
        }
    }
}
