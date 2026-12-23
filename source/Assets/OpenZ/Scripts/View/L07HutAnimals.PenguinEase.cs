                                                                                                                                            
                                                                                                                                         
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                          
                                                                                                                                                   
                                                                                                                                                 
                                                                                                                                              
                                                                                                                                      
                                                                                     
                                                                                                                                          
                                                                                                                                                
                                                                                                   
                                                                                                                                          
                                                                             
                  
    public sealed partial class L07HutAnimals
    {
        public static bool PenguinEase = true;
                                                                                                                                                      
        public static int PenShoreDropped, PenShoreKept, PenSnaps, PenRunToWater;
        float[] penYawV, penPitchV, penY, penYV;
        float[] shoreD; int shoreW, shoreH; Vector4 shoreRect, shoreEnc; bool shoreTried;

        void PenArrays()
        {
            int n = all.Count; if (penYawV != null && penYawV.Length == n) return;
            penYawV = new float[n]; penPitchV = new float[n]; penY = new float[n]; penYV = new float[n];
            for (int i = 0; i < n; i++) penY[i] = float.NaN;
        }

        /// <summary>Pose: the eased heading.</summary>
        void PenTurn(Animal a, float dt)
        {
            PenArrays();
            if (a.st == St.Dizzy) { penYawV[a.idx] = 0f; return; }                                 // the spin is drawn by PenguinStep
            if (PenFleeTurn(a, dt)) return;   // kit l10_penguin_flee_speed: a fleeing penguin turns eased at up to 180 deg/s
            float tau = PenguinSimple ? 0.45f : a.st == St.Slide ? 0.35f : a.st == St.Run ? 0.22f : 0.3f;
            a.drawYaw = Mathf.SmoothDampAngle(a.drawYaw, a.yaw, ref penYawV[a.idx], tau, PenguinSimple ? 90f : 240f, Mathf.Max(dt, 1e-4f));   // kit l10_owner28b: simple = at most 90 deg/s, eased
        }

        /// <summary>Pose: the drawn place (damped height).</summary>
        Vector3 PenDrawPos(Animal a, float dt)
        {
            PenArrays();
            float y = PenSurf(a.pos.x, a.pos.z, a.pos.y); int i = a.idx;
            if (float.IsNaN(penY[i]) || Mathf.Abs(penY[i] - y) > 1.2f || dt <= 0f) { penY[i] = y; penYV[i] = 0f; PenSnaps++; }
            else penY[i] = Mathf.SmoothDamp(penY[i], y, ref penYV[i], 0.15f, 4f, dt);
            return new Vector3(a.pos.x, penY[i], a.pos.z);
        }

        /// <summary>Pose: the damped slope tilt.</summary>
        float PenPitch(Animal a, float dt)
        {
            PenArrays();
            var f = Quaternion.Euler(0f, a.drawYaw, 0f) * Vector3.forward * 1.1f * a.s.scale;
            float hb = PenSurf(a.pos.x - f.x, a.pos.z - f.z, Ground(a.pos.x - f.x, a.pos.z - f.z));
            float hf = PenSurf(a.pos.x + f.x, a.pos.z + f.z, Ground(a.pos.x + f.x, a.pos.z + f.z));
            float target = Mathf.Clamp(Mathf.Atan2(hb - hf, 2.2f * a.s.scale) * Mathf.Rad2Deg, -12f, 12f);
            return Mathf.SmoothDamp(a.pitch, target, ref penPitchV[a.idx], 0.3f, 40f, Mathf.Max(dt, 1e-4f));
        }

        void PenSnapY(Animal a) { PenArrays(); penY[a.idx] = float.NaN; }

        float PenSurf(float x, float z, float ground)
        {
            var fx = OpenZFxPlayer.I;
            return fx ? Mathf.Max(ground, fx.SurfaceY(new Vector3(x, 0f, z))) : ground;
        }

        /// <summary>The belly slide: downhill (0.35 m to the goal) or on ice only.</summary>
        bool PenSlideOk(Animal a, Vector3 goal)
        {
            if (OzL10Life.IceTile(game, a.pos.x, a.pos.z) || OzL10Life.IceTile(game, goal.x, goal.z)) return true;
            return a.pos.y - Ground(goal.x, goal.z) > 0.35f;
        }

        // ------------------------------------------------------------------ the shore seen as water
        /// <summary>Reads the map ground's shore picture back once (the same texture and decode the snow shader draws the shore line from).</summary>
        bool PenShoreLoad()
        {
            if (OzFrontier.Active && OzFrontier.Polar(game.level))return true;
            if (shoreTried) return shoreD != null; shoreTried = true;
            Material m = null;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var sm = r ? r.sharedMaterial : null;
                if (sm && sm.HasProperty("_ShoreNew") && sm.HasProperty("_Role") && sm.HasProperty("_ShoreEnc") && sm.GetFloat("_Role") < 0.5f && sm.GetTexture("_ShoreNew")) { m = sm; break; }
            }
            if (!m) { Debug.LogWarning("[OpenZ] L10 penguins (kit l10_owner28): no map ground material with _ShoreNew; shore places by the rules tiles only"); return false; }
            var tex = m.GetTexture("_ShoreNew"); shoreRect = m.GetVector("_EnvRect"); shoreEnc = m.GetVector("_ShoreEnc");
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t2 = new Texture2D(tex.width, tex.height, TextureFormat.RGBAFloat, false, true);
            t2.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0); t2.Apply(false);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            var px = t2.GetPixels(); Destroy(t2);
            shoreW = tex.width; shoreH = tex.height; shoreD = new float[px.Length];
            for (int i = 0; i < px.Length; i++) shoreD[i] = Mathf.Clamp(px[i].r * shoreEnc.x + shoreEnc.y, -2f, 2f);
            return true;
        }

        /// <summary>Signed distance to the drawn water line (m, + land); NaN unknown.</summary>
        float ShoreNew(float x, float z)
        {
            if (OzFrontier.Active && OzFrontier.Polar(game.level))return OzFrontier.Active.DistanceToWater(x,z);
            if (shoreD == null) return float.NaN;
            float u = (x - shoreRect.x) * shoreRect.z, v = (z - shoreRect.y) * shoreRect.w;
            if (u < 0f || v < 0f || u > 1f || v > 1f) return float.NaN;
            int ix = Mathf.Clamp((int)(u * shoreW), 0, shoreW - 1), iy = Mathf.Clamp((int)(v * shoreH), 0, shoreH - 1);
            return shoreD[iy * shoreW + ix];
        }

        bool SeenWater(Vector3 p, float under) { float d = ShoreNew(p.x, p.z); return OzL10Life.OpenWater(game, p.x, p.z) && (float.IsNaN(d) || d < under); }

        /// <summary>A shore place: the stand point (moved back onto drawn land if the water line came inland) and the dive point 3 m out,
        /// with open water seen 1.6 m and 3 m out. False = not a place to dive from.</summary>
        bool PenShorePlace(ref Vector3 p, Vector3 face, out Vector3 water)
        {
            water = p + face * 3f;
            if (shoreD != null)
            {
                float d = ShoreNew(p.x, p.z);
                if (!float.IsNaN(d) && d < 0.3f)
                {
                    bool ok = false;
                    for (float s = 0.25f; s <= 1.75f; s += 0.25f) { var q = p - face * s; float dq = ShoreNew(q.x, q.z); if (!float.IsNaN(dq) && dq >= 0.3f) { p = q; ok = true; break; } }
                    if (!ok) return false;
                    water = p + face * 3f;
                }
            }
            if (!SeenWater(p + face * 1.6f, -0.4f) || !SeenWater(water, -1.0f)) return false;
            p.y = game.GroundY(p.x, p.z); water.y = 0f; PenShoreKept++;
            return true;
        }

        public static string PenguinEaseStatus() => $"[L10 penguins eased] shore kept {PenShoreKept}, dropped {PenShoreDropped}, height snaps {PenSnaps}, run-to-water {PenRunToWater}";
    }
}
