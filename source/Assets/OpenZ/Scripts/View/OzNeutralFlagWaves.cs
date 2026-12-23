using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    /// One draped overlay per visible neutral flag. Two soft overlapping
    /// pulses run continuously and fade out together on capture.
    public sealed class OzNeutralFlagWaves : MonoBehaviour
    {
        public static bool AutoAttach = true;
        public static OzNeutralFlagWaves I { get; private set; }

        public const float R0=.55f, R1=3.2f, Band=.32f, Lift=.04f, WaveSeconds=2.6f;
        public const float PeakDay=.32f, PeakNight=.255f, OwnedFade=.4f, StepMax=1.2f;
        public bool Steady => isActiveAndEnabled && mat;
        public static readonly Color Tint = new Color(1f, 0.95f, 0.82f, 1f);
        const int Seg = 48; const float Cell = 0.2f;

        /// <summary>For the checks: waves started since the level began, waves started on a flag that was not neutral or not on
        /// camera (must stay 0), and the last wave's flag and peak opacity.</summary>
        public static int Started, StartedWrong, LastFlagId = -1;
        public static float LastPeak;

        sealed class Wave
        {
            public int id; public Vector3 foot; public Mesh mesh;
            public Vector3[] v; public Vector2[] uv; public bool[] skip; public float[] r;
            public float t0=-1f, kill=1f, refresh;
        }
        readonly Dictionary<int, Wave> waves = new Dictionary<int, Wave>();
        Material mat; ZGame game; Camera cam;
        MaterialPropertyBlock block;
        static readonly int ContrastId=Shader.PropertyToID("_Frost");
        static readonly int TintId=Shader.PropertyToID("_Color");
        static readonly Color Slate=new Color(.13f,.20f,.265f,1f);
        static readonly int Pulse=Shader.PropertyToID("_Pulse");

        // ------------------------------------------------------------------ install (as the other view layers: on the game object, every level)
        static bool hooked;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => Attach(); }
            Attach();
        }
        public static void Attach()
        {
            if (!AutoAttach || !ZGame.I || ZGame.I.GetComponent<OzNeutralFlagWaves>()) return;
            ZGame.I.gameObject.AddComponent<OzNeutralFlagWaves>();
        }

        void Awake() { I = this; Started = StartedWrong = 0; LastFlagId = -1; LastPeak = 0f; }

        void Start()
        {
            game = GetComponent<ZGame>();
            var sh=Resources.Load<Shader>("OpenZ/FX/OzFlagWave");
            if(!sh || !game){enabled=false;Debug.LogError("[OpenZ] No neutral flag overlay");return;}
            mat=new Material(sh){name="OZ_NeutralFlagWave"};
            mat.SetColor(TintId,Tint);
            mat.SetFloat("_InvBand",1f/Band);
            block=new MaterialPropertyBlock();
            Debug.Log("[OpenZ] Continuous neutral flag rings, day and night.");
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            foreach (var w in waves.Values) if (w.mesh) Destroy(w.mesh);
            if (mat) Destroy(mat);
        }

        // Clip the previous ring gently into the new one. The second crest
        // is already visible on the first frame, even after a camera jump.
        internal static Vector4 Pulses(float t,float peak)
        {
            float a=Mathf.Repeat(t,1f), b=Mathf.Repeat(a+.5f,1f);
            float Radius(float x) => Mathf.Lerp(R0,R1,x*(1.46f-.46f*x));
            float Gain(float x) => peak*Mathf.SmoothStep(0f,1f,x/.14f)*
                (1f-Mathf.SmoothStep(0f,1f,(x-.28f)/.72f));
            return new Vector4(Radius(a),Radius(b),Gain(a),Gain(b));
        }

        void LateUpdate()
        {
            if (!game || game.World==null || !mat) return;
            if (!cam || !cam.isActiveAndEnabled) cam=Camera.main;
            if (!cam) return;
            float now=Time.time, dt=Time.deltaTime;
            float night=Mathf.Clamp01(NightGrade.NightK);
            float peak=Mathf.Lerp(PeakDay,PeakNight,night);
            // An ivory pulse over sunlit snow washes out. Use an ink edge on
            // reflective ground, fading into the moonlit ivory core at dusk.
            bool polar=OzSnowMarks.Snow;
            block.SetColor(TintId,polar?Color.Lerp(Slate,Tint,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.21f,.76f,night))):Tint);
            block.SetFloat(ContrastId,polar?1f-.76f*night:0f);
            foreach(var f in game.World.Flags)
            {
                if (f==null || f.Destroyed) continue;
                bool neutral=f.Owner==Team.Neutral;
                if(!waves.TryGetValue(f.Id,out var w))
                {
                    if(!neutral)continue;
                    w=waves[f.Id]=new Wave{id=f.Id,foot=game.CenterWorld(f)};
                }
                if(!neutral)
                {
                    if(w.t0<0f) continue;
                    w.kill=Mathf.MoveTowards(w.kill,0f,dt/OwnedFade);
                    if(w.kill<=0f){w.t0=-1f;continue;}
                }
                if(!OnCamera(w.foot))continue;
                if(w.t0<0f)StartWave(w,f,now,true,true);
                else if(neutral) w.kill=1f;
                if(now>=w.refresh)
                {
                    // Follow new craters and broken decks without uploading a
                    // fresh colour stream or rebuilding the mesh every frame.
                    Drape(w);
                    w.refresh=now+WaveSeconds;
                }
                var bands=Pulses((now-w.t0)/WaveSeconds+Mathf.Repeat(f.Id*.173f,.5f),peak*w.kill);
                LastPeak=Mathf.Max(LastPeak,Mathf.Max(bands.z,bands.w));
                block.SetVector(Pulse,bands);
                Graphics.DrawMesh(w.mesh,Matrix4x4.identity,mat,0,null,0,block,ShadowCastingMode.Off,false);
            }
        }

        bool OnCamera(Vector3 p)
        {
            var v = cam.WorldToViewportPoint(p);
            return v.z > 0f && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
        }

        void StartWave(Wave w, ZObject f, float now, bool onCam, bool neutral)
        {
            if (!w.mesh) Build(w); else Drape(w);
            w.t0=now; w.kill=1f; w.refresh=now+WaveSeconds*(.5f+Mathf.Repeat(f.Id*.173f,.5f));
            Started++; LastFlagId = f.Id; if (!onCam || !neutral) StartedWrong++;
        }

        // ------------------------------------------------------------------ the draped polar grid
        void Build(Wave w)
        {
            int rings = Mathf.CeilToInt((R1 + 2f * Band - (R0 - 2f * Band)) / Cell) + 1, n = (Seg + 1) * rings;
            w.v = new Vector3[n]; w.uv = new Vector2[n]; w.skip = new bool[n]; w.r = new float[n];
            var tri = new List<int>(Seg * (rings - 1) * 6);
            for (int i = 0; i <= Seg; i++)
                for (int k = 0; k < rings; k++)
                {
                    int q = i * rings + k; w.r[q] = Mathf.Max(0.05f, R0 - 2f * Band) + k * Cell;
                    if (i < Seg && k < rings - 1) tri.AddRange(new[] { q, q + 1, q + rings + 1, q, q + rings + 1, q + rings });
                }
            w.mesh = new Mesh { name = "OZ_NeutralFlagWave_" + w.id };
            w.mesh.MarkDynamic();
            Drape(w);
            w.mesh.SetTriangles(tri, 0);
            w.mesh.RecalculateBounds();
        }

        /// <summary>Every vertex on the rendered ground (sampled now: craters change it), cells over water or down a step left out.</summary>
        void Drape(Wave w)
        {
            int rings = w.v.Length / (Seg + 1);
            float footY = Ground(w.foot.x, w.foot.z);
            for (int i = 0; i <= Seg; i++)
            {
                float a = i * Mathf.PI * 2f / Seg, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                for (int k = 0; k < rings; k++)
                {
                    int q = i * rings + k; float x = w.foot.x + ca * w.r[q], z = w.foot.z + sa * w.r[q];
                    float y = Ground(x, z, out bool deck);
                    w.v[q] = new Vector3(x, y + Lift, z);
                    w.skip[q] = Mathf.Abs(y - footY) > StepMax || (!deck && Water(x, z));
                    w.uv[q]=new Vector2(w.r[q],w.skip[q]?0f:Mathf.Clamp01(w.r[q]/R0));
                }
            }
            w.mesh.vertices = w.v; w.mesh.uv=w.uv;
            w.mesh.RecalculateBounds();
        }


        // ------------------------------------------------------------------ the ground (the burn marks' rule, ScorchDecals.Ground)
        public static float Ground(float x, float z) => Ground(x, z, out _);
        public static float Ground(float x, float z, out bool deck)
        {
            deck = false;
            var s = TrackMarks.I ? TrackMarks.I.Surface : null;
            if (s != null && s.Sample(x, z, out float y, out deck)) return y + (deck ? 0f : CraterField.FinalMissing(x, z));
            return (ZGame.I ? ZGame.I.GroundY(x, z) : 0f) + CraterField.FinalMissing(x, z);
        }

        static bool Water(float x, float z)
        {
            var g = ZGame.I; if (g == null || g.World == null) return false;
            var p = ZGame.WorldToPx(new Vector3(x, 0, z));
            var c = g.World.Map.ClassAt(p.x >> 4, p.y >> 4);
            return c == ZClass.Water || c == ZClass.DeepWater;
        }

        // ------------------------------------------------------------------ for the checks and the pictures
        /// <summary>Starts a wave on flag id now (a neutral flag; the pictures). False if it is not a neutral flag of this level.</summary>
        public bool Force(int id)
        {
            if (!game || game.World == null || !mat) return false;
            foreach (var f in game.World.Flags)
                if (f != null && f.Id == id && f.Owner == Team.Neutral)
                {
                    if (!waves.TryGetValue(id, out var w)) w = waves[id] = new Wave { id = id, foot = game.CenterWorld(f) };
                    if (!cam) cam = Camera.main;
                    StartWave(w, f, Time.time, cam && OnCamera(w.foot), true);
                    return true;
                }
            return false;
        }

        /// <summary>The flags with a built ring: id, foot, whether a wave runs now.</summary>
        public IEnumerable<(int id, Vector3 foot, bool running)> Rings() { foreach (var w in waves.Values) if (w.mesh) yield return (w.id, w.foot, w.t0 >= 0f); }

        /// <summary>1.5 ue_flag_anywhere: flag id's wave forgets its foot and its draped ring (the flag came down from a destroyed ramp platform,
        /// View/FlagView.Deck.cs); its next wave is draped where it stands now. Nothing in a level calls it.</summary>
        public static void Forget(int id)
        {
            if (!I || !I.waves.TryGetValue(id, out var w)) return;
            if (w.mesh) Destroy(w.mesh);
            I.waves.Remove(id);
        }

        /// <summary>How far the drawn ring of flag id lies under the ground, worst over every cell centre and edge middle that is
        /// drawn (m; 0 or less = never under it), and how far above at most: the ring sampled against the ground again now.</summary>
        public bool Clearance(int id, out float under, out float over, out int samples)
        {
            under = float.NegativeInfinity; over = 0f; samples = 0;
            if (!waves.TryGetValue(id, out var w) || !w.mesh) return false;
            int rings = w.v.Length / (Seg + 1);
            for (int i = 0; i < Seg; i++)
                for (int k = 0; k < rings - 1; k++)
                {
                    int q = i * rings + k;
                    if (w.skip[q] || w.skip[q + 1] || w.skip[q + rings] || w.skip[q + rings + 1]) continue;
                    foreach (var p in new[] { (w.v[q] + w.v[q + 1] + w.v[q + rings] + w.v[q + rings + 1]) * 0.25f, (w.v[q] + w.v[q + 1]) * 0.5f, (w.v[q] + w.v[q + rings]) * 0.5f, w.v[q] })
                    {
                        float gy = Ground(p.x, p.z), d = gy - p.y;                                  // > 0: the ring is under the ground there
                        under = Mathf.Max(under, d); over = Mathf.Max(over, -d); samples++;
                    }
                }
            return samples > 0;
        }
    }
}
