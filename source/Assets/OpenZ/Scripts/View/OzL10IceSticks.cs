                                                                                                                                               
                                                                                                                                              
                                                                                                                                               
                                                                                                                                           
                                                                                                                                        
                                                                                                                                
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                                                                 
                                                                                                                                              
                                                                                                
                            
                                                                                                                                                                                            
                                                                                                                                                     
                                                                                                                                                  
                                                           
                                                                                                                                   
                               
                                                                                                                             
               
                                                                                                                                            
                                                                                                                                          
                                                                                                                       
                  
    public sealed class OzL10IceSticks : MonoBehaviour
    {
        public static bool On = true;
        /// <summary>Round 2: 10 sticks instead of 28, 1.30 m to the bulb top instead of 2.45 m (OzL10IceView.Sticks.cs). Read when level 10 starts.</summary>
        public static bool FewLow = true;
        public static OzL10IceSticks I { get; private set; }
                                                                                                                           
        public static int Bound, Broken, ByVehicle, ByBlast, Landed;
        public static string LastBreak = "";
        /// <summary>For the checks: every stick's tile (x,y, as the look hook's cam / spawn take them), set when level 10 starts.</summary>
        public static string Spots = "";

        // the stick's sizes are read from what MakeLamps built (FewLow: pole 1.1 m, band centre 0.85 m, bulb centre 1.19 m, 0.22 m across;
        // before: 2.2 m, 1.705 m, 2.32 m, 0.26 m); these are only the fallbacks
        const float PoleH = 2.2f, PoleW = 0.09f, BandY = 1.705f, BandH = 0.066f, BulbY = 2.32f, BulbD = 0.26f;
        const float KnockRadius = 1.25f;                                                            // NightLights.knockRadius
        static readonly Color[] ChipColours = { new Color(0.16f, 0.17f, 0.18f), new Color(0.55f, 0.72f, 0.62f), new Color(0.93f, 0.95f, 0.98f) };

        sealed class Stick
        {
            public Vector3 foot; public Transform pole, bulb, top; public Renderer bulbR;
            public int st;                                                                          // 0 standing, 1 falling, 2 down
            public bool landed; public float hs, len, ang, angV, angT; public Vector3 away, axis; public System.Random rng;
            public float poleH = PoleH, poleW = PoleW, bandY = BandY, bandH = BandH, bandW = PoleW * 1.2f, bulbY = BulbY, bulbD = BulbD;   // as built
        }

        readonly List<Stick> sticks = new List<Stick>();
        readonly List<(Vector3 foot, Transform pole, Renderer bulb)> scan = new List<(Vector3, Transform, Renderer)>();
        OzL10IceView view; DetailKit.Bits bits; int upCount; float nextKnock; bool subscribed;
        int lastBlastFrame = -1; Vector3 lastBlastPos;
                                                                                                                        
        static Mesh cylMesh, sphMesh; static Material deadMat;

        // ------------------------------------------------------------------ boot (as OzL10Life)
        static bool hooked, offLogged;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => TryAttach(); }
            TryAttach();
        }
        public static void TryAttach()
        {
            if (!ZGame.I || (!OzWinter.Is(ZGame.I.level) && ZGame.I.level!="L09") || I) return;
            if (!On)
            {
                if (!offLogged) { offLogged = true; Debug.Log($"[OpenZ] L10 ice sticks (kit l10_sticks_destructible): breaking off (switch OzL10IceSticks.On); FewLow {(FewLow ? "on: 10 sticks, 1.30 m" : "off: 28 poles, 2.2 m")} (the ice view's line gives the count)"); }
                return;
            }
            new GameObject("OzL10IceSticks").AddComponent<OzL10IceSticks>();
        }

        void Awake() { I = this; }

        void Start()
        {
            FxManager.Exploded += OnBlastLegacy; OpenZFxPlayer.Exploded += OnBlastM12; subscribed = true;
        }

        void OnDestroy()
        {
            if (subscribed) { FxManager.Exploded -= OnBlastLegacy; OpenZFxPlayer.Exploded -= OnBlastM12; }
            if (deadMat) { Destroy(deadMat); deadMat = null; }
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ bind to the ice view (it is made by ZGame, its sticks in its Start)
        void Bind(OzL10IceView v)
        {
            view = v; sticks.Clear(); upCount = 0; Bound = Broken = ByVehicle = ByBlast = Landed = 0; LastBreak = Spots = "";
            if (!v) return;
            v.StickList(scan);
            int noPole = 0;
            for (int i = 0; i < scan.Count; i++)
            {
                var e = scan[i];
                if (!e.bulb) continue;
                if (!e.pole) { noPole++; continue; }
                if (!cylMesh) { var mf = e.pole.GetComponent<MeshFilter>(); if (mf) cylMesh = mf.sharedMesh; }
                if (!sphMesh) { var mf = e.bulb.GetComponent<MeshFilter>(); if (mf) sphMesh = mf.sharedMesh; }
                var st = new Stick { foot = e.foot, pole = e.pole, bulb = e.bulb.transform, bulbR = e.bulb, rng = new System.Random(1031 + 7919 * i) };
                var ps = e.pole.lossyScale; st.poleH = ps.y * 2f; st.poleW = ps.x;                    // the primitive cylinder is 2 units tall, 1 across
                st.bulbY = st.bulb.position.y - st.foot.y; st.bulbD = st.bulb.lossyScale.x;
                if (e.pole.childCount > 0) { var band = e.pole.GetChild(0); st.bandY = band.position.y - st.foot.y; st.bandH = band.lossyScale.y; st.bandW = band.lossyScale.x; }
                else { st.bandY = st.poleH * (BandY / PoleH); st.bandW = 0f; }
                sticks.Add(st);
            }
            scan.Clear();
            upCount = Bound = sticks.Count;
            var sb = new System.Text.StringBuilder();                                               // once per level start: the sticks' tiles for the checks
            for (int i = 0; i < sticks.Count; i++) sb.Append(i == 0 ? "" : " ").Append(Mathf.FloorToInt(sticks[i].foot.x / 2f)).Append(',').Append(Mathf.FloorToInt(-sticks[i].foot.z / 2f));
            Spots = sb.ToString();
            bits = new DetailKit.Bits(ChipColours);                                                 // run-time chips of this level (DetailKit cleans them up)
            if (!deadMat)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh)
                {
                    deadMat = new Material(sh) { name = "L10IceLampDead", hideFlags = HideFlags.DontSave };
                    deadMat.SetColor("_BaseColor", new Color(0.10f, 0.15f, 0.12f)); deadMat.SetFloat("_Smoothness", 0.8f);   // unlit dark glass
                }
            }
            float topM = sticks.Count > 0 ? sticks[0].bulbY + sticks[0].bulbD * 0.5f : 0f;
            Debug.Log($"[OpenZ] L10 ice sticks (kit l10_sticks_destructible): {Bound} marker sticks, {topM:F2} m to the bulb top (FewLow {(FewLow ? "on" : "off")}), breakable by vehicles and blasts (view only)" +
                      (noPole > 0 ? $"; {noPole} lamps without a pole left as before" : "") + (cylMesh && sphMesh ? "" : "; primitive meshes MISSING, broken sticks only go dark") + "; tiles " + Spots);
        }

        // ------------------------------------------------------------------ frame
        void Update()
        {
            var g = ZGame.I;
            if (!g || g.World == null) return;
            var v = OzL10IceView.I;
            if (v != view) Bind(v);
            if (!view) return;
            float dt = g.paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f) * Mathf.Clamp(g.gameSpeed, 0.25f, 2f);
            if (!g.paused && upCount > 0 && Time.time >= nextKnock) { nextKnock = Time.time + 0.03f; KnockCheck(g); }   // NightLights' pace
            if (dt > 0f) for (int i = 0; i < sticks.Count; i++) if (sticks[i].st == 1) Fall(sticks[i], g, dt);
            if (bits != null) bits.StepAndDraw(dt, g);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        /// <summary>The floor a fallen stick lies on: the ground, or the ice top where the ground lies under the lake (as OzL10LoadPics reads it).</summary>
        static float Floor(ZGame g, Vector3 p) => Mathf.Max(g.GroundY(p.x, p.z), OzL10IceView.I ? OzL10IceView.IceTop : float.NegativeInfinity);

        /// <summary>NightLights.KnockCheck: a moving vehicle's hull front (its half length + a short look-ahead along its motion) knocks the stick;
        /// it falls away from the hull along its motion. Robots on foot never knock it.</summary>
        void KnockCheck(ZGame g)
        {
            var objs = g.World.Objects;
            for (int i = 0; i < objs.Count; i++)
            {
                var o = objs[i];
                if (o == null || o.Kind != ZKind.Vehicle || o.Destroyed || !o.IsMoving) continue;
                if (o.ShuttleAirborne) continue;                                                                                                                                            
                var vel = new Vector3(o.Dx, 0f, -o.Dy) / 8f;                                        // m/s (pixel y points south)
                var w = ZGame.PxToWorld(o.CenterX, o.CenterY) + vel * 0.12f;
                float reach = (o.Type == "jeep" ? 1.5f : o.Type == "heavy" || OzBigTanks.Is(o.Type) || o.Type == "apc" || o.Type == "missile_launcher" ? 2.1f : 1.8f) + KnockRadius * 0.2f;
                for (int k = 0; k < sticks.Count; k++)
                {
                    var s = sticks[k]; if (s.st != 0) continue;
                    var away = Flat(s.foot - w);
                    if (away.sqrMagnitude > reach * reach) continue;
                    var mv = vel.sqrMagnitude > 1e-6f ? vel.normalized : Vector3.zero;
                    var dir = mv + (away.sqrMagnitude > 1e-4f ? away.normalized * 0.8f : Vector3.zero);
                    if (dir.sqrMagnitude < 1e-6f) dir = mv.sqrMagnitude > 0f ? mv : Vector3.forward;
                    Break(s, dir, 0.7f, true, o.Type);
                }
            }
        }

        void OnBlastLegacy(Vector3 at, float strength) => OnBlast(at, 1.2f + 2.4f * strength);
        void OnBlastM12(Vector3 at, float strength) => OnBlast(at, 1.0f + 1.8f * strength);

        /// <summary>NightLights.OnBlast: a blast within reach of the stick's foot snaps it (a thin pole does not bend); a blast high over it
        /// (up at a flying shuttle) does not reach it; FxManager and the fx port report one blast twice in a frame.</summary>
        void OnBlast(Vector3 at, float reach)
        {
            if (!view || upCount == 0) return;
            if (Time.frameCount == lastBlastFrame && (at - lastBlastPos).sqrMagnitude < 1f) return;
            lastBlastFrame = Time.frameCount; lastBlastPos = at;
            for (int k = 0; k < sticks.Count; k++)
            {
                var s = sticks[k]; if (s.st != 0) continue;
                if (at.y > s.foot.y + s.bulbY + s.bulbD * 0.5f + 3f) continue;
                var away = Flat(s.foot - at); float d = away.magnitude;
                if (d > reach) continue;
                Break(s, away, 1f - d / reach, false, null);
            }
        }

        // ------------------------------------------------------------------ the break
        void Break(Stick s, Vector3 dir, float sev, bool byVehicle, string type)
        {
            if (s.st != 0) return;
            s.st = 1; upCount--; Broken++; if (byVehicle) ByVehicle++; else ByBlast++;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) { float a = (float)s.rng.NextDouble() * Mathf.PI * 2f; dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
            s.away = dir.normalized; s.axis = Vector3.Cross(Vector3.up, s.away).normalized;
            if (view) view.StickRetire(s.bulbR);                                                    // the ice view no longer colours it or clicks for it
            var root = s.pole ? s.pole.parent : null;
            var bulbAt = s.bulb ? s.bulb.position : s.foot + Vector3.up * s.bulbY;
            if (s.pole) s.pole.gameObject.SetActive(false);                                         // the standing stick and its lit bulb go in this frame:
            if (s.bulb) s.bulb.gameObject.SetActive(false);                                         // the light is out from here on
            s.hs = s.poleH * (0.18f + 0.09f * (float)s.rng.NextDouble()); s.len = s.poleH - s.hs;   // 0.2 to 0.3 m on the 1.1 m pole
            if (root && cylMesh && sphMesh)
            {
                var poleMat = view ? view.StickPoleMat : null; var bandMat = view ? view.StickBandMat : null;
                // the stub stays, leaning a few degrees away from the push
                float leanDeg = 3f + 5f * (float)s.rng.NextDouble(); var lean = Quaternion.AngleAxis(leanDeg, s.axis);
                var stub = Piece("L10IceStickStub", root, cylMesh, poleMat);
                stub.SetPositionAndRotation(s.foot + lean * (Vector3.up * (s.hs * 0.5f)), lean); stub.localScale = new Vector3(s.poleW, s.hs * 0.5f, s.poleW);
                // the upper part turns about the snap
                var top = new GameObject("L10IceStickTop").transform; top.SetParent(root, false);
                top.SetPositionAndRotation(s.foot + lean * (Vector3.up * s.hs), lean); s.top = top;   // it starts in line with the stub
                var p = Piece("Pole", top, cylMesh, poleMat); p.localPosition = new Vector3(0f, s.len * 0.5f, 0f); p.localScale = new Vector3(s.poleW, s.len * 0.5f, s.poleW);
                if (s.bandW > 0f) { var b = Piece("Band", top, cylMesh, bandMat ? bandMat : poleMat); b.localPosition = new Vector3(0f, s.bandY - s.hs, 0f); b.localScale = new Vector3(s.bandW, s.bandH, s.bandW); }
                var u = Piece("Bulb", top, sphMesh, deadMat ? deadMat : poleMat); u.localPosition = new Vector3(0f, s.bulbY - s.hs, 0f); u.localScale = Vector3.one * s.bulbD;
                // where it comes to rest (80 to 115 degrees): the pole's far end or the bulb on the snow, whichever touches first
                                                                                                                                           
                var g = ZGame.I; float relE = 0f, relB = 0f, dB = Mathf.Max(0.05f, s.bulbY - s.hs);
                if (g) { float f0 = Floor(g, s.foot); relE = Floor(g, s.foot + s.away * s.len) - f0; relB = Floor(g, s.foot + s.away * dB) - f0; }
                float cosT = Mathf.Max((relE + s.poleW * 0.6f - s.hs) / s.len, (relB + s.bulbD * 0.5f - s.hs) / dB);
                s.angT = Mathf.Acos(Mathf.Clamp(cosT, -0.42f, 0.17f));
                s.ang = leanDeg * Mathf.Deg2Rad; s.angV = 0.9f + 1.6f * Mathf.Clamp01(sev);
            }
            else s.st = 2;                                                                          // no pieces to draw: the stick has only gone dark
            if (bits != null)
            {
                float k = 0.5f + 0.5f * Mathf.Clamp01(s.poleH / PoleH);                             // chips: 0.75 x on the 1.1 m pole
                bits.Burst(s.foot + Vector3.up * s.hs, 6, 0, 1.6f * k, 0.07f * k, s.rng);            // splinters of the pole at the snap
                bits.Burst(bulbAt, 5, 1, 1.3f * k, 0.06f * k, s.rng);                               // glass of the bulb
                bits.Burst(s.foot + Vector3.up * 0.1f, 6, 2, 1.1f * k, 0.08f * k, s.rng);           // snow at the foot
            }
            Fire("ngt_lamp_glass", bulbAt, 0.7f, 1.12f);
            LastBreak = $"stick at ({s.foot.x:F1}, {s.foot.z:F1}) by {(byVehicle ? "vehicle " + type : "blast")}";
            Debug.Log($"[OpenZ] L10 ice stick down: {LastBreak} (broken {Broken} of {Bound})");
        }

        static Transform Piece(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name); var t = go.transform; t.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat;   // no collider: it blocks nothing
            return t;
        }

        /// <summary>The hinge fall of the upper part (th'' = 3g / 2L sin th, as the pines), one bounce, then it lies.</summary>
        void Fall(Stick s, ZGame g, float dt)
        {
            if (!s.top) { s.st = 2; return; }
            s.angV += 1.5f * 9.81f / Mathf.Max(0.5f, s.len) * Mathf.Sin(Mathf.Max(s.ang, 0.05f)) * dt;
            s.ang += s.angV * dt;
            if (s.ang >= s.angT)
            {
                s.ang = s.angT;
                if (!s.landed) { s.landed = true; Land(s, g); s.angV = -Mathf.Abs(s.angV) * 0.22f; }
                else if (Mathf.Abs(s.angV) < 0.6f) { s.angV = 0f; s.st = 2; }
                else s.angV = -Mathf.Abs(s.angV) * 0.3f;
            }
            s.top.rotation = Quaternion.AngleAxis(s.ang * Mathf.Rad2Deg, s.axis);
        }

        void Land(Stick s, ZGame g)
        {
            Landed++;
            var hit = s.top.position + s.away * (s.len * 0.85f); hit.y = g ? Floor(g, hit) + 0.1f : s.foot.y + 0.1f;
            float k = 0.5f + 0.5f * Mathf.Clamp01(s.poleH / PoleH);
            if (bits != null) { bits.Burst(hit, 9, 2, 1.4f * k, 0.09f * k, s.rng); bits.Burst(hit, 3, 0, 1.0f * k, 0.06f * k, s.rng); }
            var fx = OpenZFxPlayer.I; if (fx) fx.Dust(hit, 0.4f * k);
            Fire("ngt_lamp_land", hit, 0.45f, 1.3f);
        }

        static void Fire(string id, Vector3 p, float vol, float pitch)
        {
            if (AudioDirector.Has(id)) AudioDirector.Fire(id, p, -1, vol, pitch);
            else OzSoundLog.Add("L10", id, null, "DROP no event", vol, p);
        }

        /// <summary>For the checks: one line with the counters.</summary>
        public static string Status() => I ? $"[L10 ice sticks] bound {Bound}, broken {Broken} (vehicle {ByVehicle}, blast {ByBlast}), landed {Landed}; last: {LastBreak}" : "L10 ice sticks not running";
    }
}
