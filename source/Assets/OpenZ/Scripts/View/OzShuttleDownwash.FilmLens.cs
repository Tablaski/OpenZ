                                                                                                                                     
// The level 10 shuttle film has a camera on the snow 7 m from the point the ship roars over (the penguins' take). The game's own shuttle
// throws its own downwash dust there (this class: soft camera-facing puffs up to 10 m wide, rolling out at 6 to 9 m/s), and the puffs
// roll THROUGH that lens. A puff's quad faces the camera: it veils the whole frame as it comes close and is gone in ONE frame when its
// middle passes behind the lens, then the next one veils the frame (seen in the first take with the real ship: the frame's haze on,
                                                                                                                                       
// This NEW part of the class (no existing file is changed; a match never calls it) lets a film thin the puffs out smoothly as they
// come to its lens: a puff's opacity is capped by its distance in front of the lens (full from clearM, none at goneM), so it has
// faded away before it reaches the lens. Nothing else of the dust changes: its number, size, colour, light and motion are the game's.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzShuttleDownwash
    {
        ParticleSystem.Particle[] filmBuf;
                                                                                    
        public static int FilmLensFaded;

        /// <summary>Caps each living puff's opacity by its distance in front of the lens (m along the lens' view): 1 x the game's most
        /// from clearM, 0 at goneM. Only ever lowers a puff's opacity (a puff that has come close stays thin). Call once a frame.</summary>
        public void FilmLensFade(Camera cam, float goneM, float clearM)
        {
            if (!ps || !cam) return;
            int n = ps.particleCount; if (n == 0) return;
            if (filmBuf == null || filmBuf.Length < ps.main.maxParticles) filmBuf = new ParticleSystem.Particle[Mathf.Max(64, ps.main.maxParticles)];
            n = ps.GetParticles(filmBuf);
            Vector3 eye = cam.transform.position, fwd = cam.transform.forward; bool any = false;
            for (int i = 0; i < n; i++)
            {
                float d = Vector3.Dot(filmBuf[i].position - eye, fwd);
                if (d >= clearM || d < -2f) continue;                                                     // far in front, or well behind the lens
                float side = (filmBuf[i].position - eye - fwd * d).magnitude - filmBuf[i].GetCurrentSize(ps) * 0.5f;
                if (side > clearM) continue;                                                               // off to the side of the view's axis by more than its own half width
                float cap = 255f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(goneM, clearM, d));
                Color32 c = filmBuf[i].startColor;
                if (c.a <= cap) continue;
                c.a = (byte)cap; filmBuf[i].startColor = c; any = true; FilmLensFaded++;
            }
            if (any) ps.SetParticles(filmBuf, n);
        }
    }
}
