                                                                                                                                       
                                                                                                                                           
                                                                                                                                  
                                                                                                         
                                                                                                                                    
                                                                                                                                     
                                                                                                                                       
                                                                                                                                      
                                                                                                                                      
                                                                                                                                    
                                                                                                                                  
                                                                                                                                
                                                                                                                                        
                                                                                                                               
                                                                                                                                     
                                                                                                                                       
                                                                                                                                    
                                                                                                                                 
using System;
using UnityEngine;

namespace OpenZ
{
    public static class OzL10Redo
    {
        public const string Pref = "oz_l10_brief_redo";
        /// <summary>The redone film (default on). False = today's film exactly.</summary>
        public static bool Switch = true;
                                                                                                                                       
                                                                                                                                        
                                                                                          
        public static bool HomeWhoosh = true;
        public const string FlightRes = OzL10Briefing.Cut + "l10_flight", ClipRes = OzL10Briefing.Cut + "Voice/scene_L10_red_redo";

                                                                                                                                                         
        public const float PullStart = 6.53f, PullEnd = 8.02f, PullUp2 = 7.225f;
                                                                                                                                     
        public static readonly float[] Lines = { 0.00f, 2.52f, 2.87f, 5.58f, PullStart, PullEnd, 14.21f, 16.69f, 17.59f, 20.41f };
        public static readonly (string w, float t)[] PullWords = { ("pull", 0.00f), ("up", 0.22f), ("pull", 0.695f), ("up", 0.87f) };
        // </numbers>

        /// <summary>Run-time fits (m), set by the stage from the real models; 0 = the model's assumed sizes.</summary>
        public static float PassFit, WallFit;
        /// <summary>The ship's lowest point over its root with the legs folded (m): the belly. Tuning (Play): raise it if the belly is lower.</summary>
        public static float BellyLow = OzL10RedoData.BellyLowAssumed;
        /// <summary>Play checks: the data's samples, lift tables built, the last warning.</summary>
        public static int Samples, LiftBuilds; public static string LastWarning = "";
        /// <summary>In flight the ship's root keeps at least this over the real ground under it (m); the largest raise the last table needed (m).</summary>
        public static float MinOverGround = 1.2f, MaxRaise;

        [Serializable] public sealed class Shot { public string name; public float start, end, t0; public int n, rel; public float[] p, q, fov; }
        [Serializable] public sealed class Data { public int version, n, rate; public float t0; public float[] p, q, thr, fold, legs, load; public Shot[] shots; }
        static Data D; static bool tried; static int onFrame = -1; static bool onNow;

        /// <summary>The redone film plays (switch on and its baked flight there).</summary>
        public static bool On
        {
            get
            {
                int f = Time.frameCount; if (f == onFrame) return onNow;
                onFrame = f; onNow = Switch && PlayerPrefs.GetInt(Pref, 1) == 1 && Load();
                return onNow;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { D = null; tried = false; onFrame = -1; lift = null; liftFor = 0; PassFit = WallFit = 0f; LastWarning = ""; Samples = LiftBuilds = 0; }

        static void Warn(string s) { if (LastWarning == s) return; LastWarning = s; Debug.LogWarning("[OpenZ L10 briefing redo] " + s); }

        static bool Load()
        {
            if (D != null) return true;
            if (tried) return false;
            tried = true;
            try
            {
                var ta = Resources.Load<TextAsset>(FlightRes);
                if (!ta) { Warn("Resources/" + FlightRes + ".json is missing: today's film plays"); return false; }
                var d = JsonUtility.FromJson<Data>(ta.text);
                bool ok = d != null && d.n > 8 && d.rate > 0 && d.p != null && d.p.Length == d.n * 3 && d.q != null && d.q.Length == d.n * 4 && d.thr != null && d.thr.Length == d.n
                          && d.fold != null && d.fold.Length == d.n && d.legs != null && d.legs.Length == d.n * 4 && d.load != null && d.load.Length == d.n && d.shots != null;
                if (ok) foreach (var s in d.shots) ok &= s != null && s.n > 4 && s.p != null && s.p.Length == s.n * 3 && s.q != null && s.q.Length == s.n * 4 && s.fov != null && s.fov.Length == s.n;
                if (!ok) { Warn("Resources/" + FlightRes + ".json is not the baked flight this code reads: today's film plays"); return false; }
                D = d; Samples = d.n;
                return true;
            }
            catch (Exception e) { Debug.LogException(e); Warn("the baked flight could not be read: today's film plays"); return false; }
        }

        // ================================================================================================ the clock
        /// <summary>The voice clock of a redo shot at `into` of its `dur` seconds; NaN = not a shot of the redone list.</summary>
        public static float Clock(string shot, float into, float dur)
        {
            int i = Array.IndexOf(OzL10RedoData.Shots, shot);
            if (i < 0) return float.NaN;
            return OzL10RedoData.ShotEnds[i] - Mathf.Max(0f, dur - into);
        }

        static float S01(float a, float b, float t) { float x = Mathf.InverseLerp(a, b, t); return x * x * (3f - 2f * x); }
        /// <summary>0 before a, 1 from b to c, 0 after d (eased).</summary>
        static float Bump(float t, float a, float b, float c, float d) => S01(a, b, t) * (1f - S01(c, d, t));

        static void Index(float t, float t0, int rate, int n, out int i, out float u)
        {
            float f = (t - t0) * rate; i = Mathf.Clamp(Mathf.FloorToInt(f), 1, n - 3); u = Mathf.Clamp01(f - i);
        }
        static Vector3 V3(float[] a, int i) => new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]);
        static Quaternion Q4(float[] a, int i) => new Quaternion(a[i * 4], a[i * 4 + 1], a[i * 4 + 2], a[i * 4 + 3]);
        static Vector3 Spline(float[] a, int i, float u, out Vector3 slope)
        {   // uniform Catmull-Rom through the samples: position and its slope (per sample) continuous
            Vector3 p0 = V3(a, i - 1), p1 = V3(a, i), p2 = V3(a, i + 1), p3 = V3(a, i + 2); float u2 = u * u, u3 = u2 * u;
            slope = 0.5f * ((p2 - p0) + 2f * u * (2f * p0 - 5f * p1 + 4f * p2 - p3) + 3f * u2 * (3f * p1 - p0 - 3f * p2 + p3));
            return 0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (3f * p1 - p0 - 3f * p2 + p3) * u3);
        }
        static Quaternion Turn(float[] a, int i, float u)
        {   // neighbours are baked on the same hemisphere: a normalised lerp between two samples 1/60 s apart
            Quaternion q0 = Q4(a, i), q1 = Q4(a, i + 1);
            var q = new Quaternion(Mathf.Lerp(q0.x, q1.x, u), Mathf.Lerp(q0.y, q1.y, u), Mathf.Lerp(q0.z, q1.z, u), Mathf.Lerp(q0.w, q1.w, u));
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m > 1e-6f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : q0;
        }
        static float Chan(float[] a, float t)
        {
            float f = Mathf.Clamp((t - D.t0) * D.rate, 0f, D.n - 1.001f); int i = Mathf.FloorToInt(f);
            return Mathf.Lerp(a[i], a[i + 1], f - i);
        }

        // ================================================================================================ the ground under the model
        static float[] lift; static int liftFor; static float gColony, gRock, liftPass, liftWall;

        /// <summary>The stage measured the models: the tables are built again with the fits (the next frame flies them).</summary>
        public static void Refit(float passFit, float wallFit) { PassFit = passFit; WallFit = wallFit; lift = null; }

        static void BuildLift(Func<Vector3, float> ground)
        {
            int n = D.n; var raw = new float[n]; var sm = new float[n]; lift = new float[n];
            for (int i = 0; i < n; i++) raw[i] = ground != null ? ground(new Vector3(D.p[i * 3], 0f, D.p[i * 3 + 2])) : 0f;
            float s = 0.45f * D.rate; int r = Mathf.CeilToInt(s * 3f);
            for (int i = 0; i < n; i++)
            {
                float sum = 0f, ws = 0f;
                for (int k = -r; k <= r; k++) { float w = Mathf.Exp(-0.5f * k * k / (s * s)); sum += w * raw[Mathf.Clamp(i + k, 0, n - 1)]; ws += w; }
                sm[i] = sum / ws;
            }
            var col = OzL10Briefing.Colony; var rock = OzL10RedoData.Boulder;
            gColony = ground != null ? ground(new Vector3(col.x, 0f, col.z)) : 0f; gRock = ground != null ? ground(new Vector3(rock.x, 0f, rock.z)) : 0f;
            for (int i = 0; i < n; i++)
            {
                float t = D.t0 + i / (float)D.rate, g = sm[i];
                g = Mathf.Lerp(g, gColony, Bump(t, OzL10RedoData.Pass - 1.3f, OzL10RedoData.Pass - 0.5f, OzL10RedoData.Pass + 0.5f, OzL10RedoData.Pass + 1.3f));   // the pass: over the penguins' own ground
                g = Mathf.Lerp(g, gRock, S01(OzL10RedoData.Rock - 1.2f, OzL10RedoData.Rock - 0.4f, t));                                                          // the hit: over the boulder's own ground
                g = Mathf.Lerp(g, raw[i], S01(OzL10RedoData.Rock + 0.05f, OzL10RedoData.Touch, t));                                                              // from the first touch: the real ground under it
                g += PassFit * Bump(t, OzL10RedoData.Pass - 1.1f, OzL10RedoData.Pass - 0.25f, OzL10RedoData.Pass + 0.25f, OzL10RedoData.Pass + 1.1f);
                g += WallFit * WallShare(t);
                lift[i] = g;
            }
            // never into a rise of the real ground: in flight the root keeps MinOverGround over the ground right under it. The raise
            // is spread 0.3 s to each side and eased, so the ship rides over a mound instead of stepping up at it
            var need = new float[n]; int w3 = Mathf.CeilToInt(0.3f * D.rate); float s2 = 0.18f * D.rate; int r2 = Mathf.CeilToInt(s2 * 3f); MaxRaise = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = D.t0 + i / (float)D.rate; if (t > OzL10RedoData.Rock) continue;
                need[i] = Mathf.Max(0f, raw[i] + MinOverGround - (lift[i] + D.p[i * 3 + 1]));
            }
            for (int i = 0; i < n; i++)
            {
                float m = 0f; for (int k = -w3; k <= w3; k++) m = Mathf.Max(m, need[Mathf.Clamp(i + k, 0, n - 1)]);
                sm[i] = m;
            }
            for (int i = 0; i < n; i++)
            {
                float sum = 0f, ws = 0f;
                for (int k = -r2; k <= r2; k++) { float w = Mathf.Exp(-0.5f * k * k / (s2 * s2)); sum += w * sm[Mathf.Clamp(i + k, 0, n - 1)]; ws += w; }
                float add = Mathf.Max(need[i], sum / ws); lift[i] += add; if (add > MaxRaise) MaxRaise = add;
            }
            liftPass = PassFit; liftWall = WallFit; LiftBuilds++;
        }

        /// <summary>The share of the wall fit flown at second t (1 over the blocks, eased in from 1.5 s before the crest, out by 0.9 s after it).</summary>
        public static float WallShare(float t) => Bump(t, OzL10RedoData.Crest - 1.5f, OzL10RedoData.Crest - 0.3f, OzL10RedoData.Crest + 0.15f, OzL10RedoData.Crest + 0.9f);

        static float Lift(float t, Func<Vector3, float> ground)
        {
            int key = ZGame.I ? ZGame.I.GetInstanceID() : 1;
            if (lift == null || liftFor != key || liftPass != PassFit || liftWall != WallFit) { BuildLift(ground); liftFor = key; }
            return Chan(lift, t);
        }

        // ================================================================================================ the ship
        /// <summary>The ship's pose at voice second t: place, rotation (nose = +Z of the root), velocity (m/s). A pure function of t.</summary>
        public static void ShuttlePose(float t, Func<Vector3, float> ground, out Vector3 pos, out Quaternion rot, out Vector3 vel)
        {
            Index(t, D.t0, D.rate, D.n, out int i, out float u);
            pos = Spline(D.p, i, u, out var slope); vel = slope * D.rate;
            rot = Turn(D.q, i, u);
            pos.y += Lift(t, ground);
        }

        /// <summary>The baked root height over the model's flat ground (m): the checks' number, without the real ground.</summary>
        public static float ModelHeight(float t) { Index(t, D.t0, D.rate, D.n, out int i, out float u); return Spline(D.p, i, u, out _).y; }
        /// <summary>The engines' thrust 0..1 (flight about 0.8, full on the yank and over the penguins, out on the boulder, then a flickering idle that dies down).</summary>
        public static float Thrust(float t) => Chan(D.thr, t);
        /// <summary>The legs' fold 1 = folded flat under the belly (flight), 0 = down.</summary>
        public static float Fold(float t) => Chan(D.fold, t);
        /// <summary>The ship's load on legs and snow in g (0 in the air; 4 to 5 at the slam; about 1 at rest).</summary>
        public static float Load(float t) => Chan(D.load, t);
        /// <summary>Leg i's foot under its parked place (m; FL FR BL BR as the game's legs: + = hanging out, - = pushed up into its pod).</summary>
        public static float Leg(float t, int leg)
        {
            float f = Mathf.Clamp((t - D.t0) * D.rate, 0f, D.n - 1.001f); int i = Mathf.FloorToInt(f);
            return Mathf.Lerp(D.legs[i * 4 + leg], D.legs[(i + 1) * 4 + leg], f - i);
        }

        // ================================================================================================ the cameras
        /// <summary>A redo shot's camera at voice second t. False = not a baked shot (slow_orbit, red_home: today's code flies them).</summary>
        public static bool Camera(string shot, float t, Func<Vector3, float> ground, out Vector3 P, out Quaternion R, out float F)
        {
            P = default; R = Quaternion.identity; F = 60f;
            if (D == null) return false;
            Shot s = null; foreach (var x in D.shots) if (x.name == shot) { s = x; break; }
            if (s == null) return false;
            Index(t, s.t0, D.rate, s.n, out int i, out float u);
            P = Spline(s.p, i, u, out _); R = Turn(s.q, i, u); F = Mathf.Lerp(s.fov[i], s.fov[Mathf.Min(i + 1, s.n - 1)], u);
            float l = Lift(t, ground);                                                                    // (also builds the tables)
            float own = ground != null ? ground(P) : 0f;
            if (s.rel == 1) P.y += l;                                                                     // the drone flies with the ship's ground
            else P.y = Mathf.Max(P.y + (shot == "r_penguins" ? gColony : gRock), own + 0.3f);             // a ground camera: on its subject's ground, never under its own
            if (P.y < own + (s.rel == 1 ? 1.2f : 0.4f)) P.y = own + (s.rel == 1 ? 1.2f : 0.4f);                 // never under the ground it is over
            if (OzMotion.Reduced) R = Quaternion.LookRotation(R * Vector3.forward, Vector3.up);          // CALM SCREEN: no camera roll
            return true;
        }

        /// <summary>Play check: the redone film in one line.</summary>
        public static string Status() =>
            $"L10 briefing redo: {(On ? "ON" : "off")} (switch {Switch}, pref {PlayerPrefs.GetInt(Pref, 1)}, data {(D != null ? D.n + " samples, " + D.shots.Length + " baked shots" : "none")}), "
            + $"pass fit {PassFit:F2} m, wall fit {WallFit:F2} m, belly {BellyLow:F2} m, lift tables {LiftBuilds}, largest raise over a ground rise {MaxRaise:F2} m" + (LastWarning.Length > 0 ? ", last warning: " + LastWarning : "");
    }

    public sealed partial class ZodShotList
    {
        /// <summary>Level 10 red, the redone film: the cuts of OzL10RedoData (voice seconds). The slow orbit and the crane home are today's shots.</summary>
        public static ZodShotList L10R = BuildL10R();

        static ZodShotList BuildL10R()
        {
            var names = OzL10RedoData.Shots; var st = OzL10RedoData.ShotStarts; var en = OzL10RedoData.ShotEnds; var shots = new ZodCineShotDef[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] == "red_home")
                    shots[i] = new ZodCineShotDef { name = "red_home", whoosh = OzL10Redo.HomeWhoosh, subject = ZodCineSubject.OwnBaseHome, seconds = en[i] - st[i], yawA = 10f, pitchA = 38f, distA = 80f, fovA = 30f, aimUp = 3f, ease = ZodCineEase.InOut,
                        cutCue = 1, cutOffset = st[i] + ZodFlyover.CutLead };
                else shots[i] = L10Cut(names[i], en[i] - st[i], i == 0 ? float.NaN : st[i]);
            }
            return new ZodShotList { level = "L10", open = OzL10Briefing.RedOpen, lastMin = OzL10Briefing.RedHandBack - 20.41f, maxTotal = 24f, shots = shots };
        }
    }
}
