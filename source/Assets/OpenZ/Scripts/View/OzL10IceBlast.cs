using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    /// <summary>
    /// View only (the crossings' wear from a blast is in the rules: Sim/ZWorld.IceBlast.cs).
    ///   crack   every blast (OpenZFxPlayer.Exploded) over level 10 ice that holds (the ice sheet or a crossing slab that is not broken) leaves a
    ///           crack star at that spot: the effects kit's crack stamp (T_IceCrack_Set{A,B,C}_Stage3, set and turn per blast), dark lines with a
    ///           white crushed core, revealed from the centre in 0.25 s, radius 1.6 x the blast (1.2-4.5 m), 150 s, fading over the last 30 s,
    ///           at most 48 (a blast inside a living crack grows that one). The burn decal is not drawn on ice any more (OzL10LifeR3.DentDecal).
    ///   wreck   a vehicle wreck lying on a crossing slab that is cracked (stage 2 or worse) or broken, or inside a crack star, sinks slowly:
    ///           14 s eased, 2.6 m down, tipping up to 12 degrees, a few bubbles; then hidden. A vehicle the ice itself took keeps its own sink.
    /// Switch <see cref="On"/> (off = round 3: scorch on ice, wrecks stay).
    /// </summary>
    [DefaultExecutionOrder(950)]
    public sealed class OzL10IceBlast : MonoBehaviour
    {
        public static bool On = true;
        public static int Cracks, Grown, WreckSinks;
        public static float CrackLife = 150f, SinkFor = 14f, SinkDepth = 2.6f;
        const int Max = 48;
        const string Res = "OpenZ/FX/Winter/Ice/";

        struct C { public Vector3 p; public float r, born, rot; public int set; }
        sealed class W { public Transform t; public UnitView v; public Vector3 p0; public Quaternion r0; public Vector3 axis; public float t0, lastBubble; public bool gulp; }

        static OzL10IceBlast I;
        readonly List<C> list = new List<C>();
        readonly List<W> sinking = new List<W>();
        readonly HashSet<int> taken = new HashSet<int>();
        Material mat; Mesh quad; MaterialPropertyBlock mpb; readonly Texture2D[] stamps = new Texture2D[3]; float scanT;
        static readonly int IdMain = Shader.PropertyToID("_MainTex"), IdK = Shader.PropertyToID("_K");

        static bool hooked;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (hooked) return; hooked = true;
            OpenZFxPlayer.Exploded += OnBlast;
            SceneManager.sceneLoaded += (s, m) => { if (I) Destroy(I.gameObject); };
        }

        static void OnBlast(Vector3 at, float s) { lastAt = at; lastT = Time.time; Crack(at, Mathf.Max(OpenZFxCatalog.ScorchMinRadius, OpenZFxCatalog.ScorchRadiusPerS * s)); }

        // 1.6 kit l10_ford_fx: the last blast (OzL10IceView.FordFx starts a slab's crack star at the blast that cracked it)
        static Vector3 lastAt; static float lastT = -100f;
        /// <summary>True: a blast went off within `within` seconds; p = where.</summary>
        public static bool LastAt(out Vector3 p, float within) { p = lastAt; return Time.time - lastT <= within; }

        static byte[] iceMask;

        static bool IceTile(ZGame game, Vector3 at)
        {
            var map = game.World.Map;
            int x = Mathf.FloorToInt(at.x * 0.5f), y = Mathf.FloorToInt(-at.z * 0.5f);
            if (map.ClassAt(x, y) != ZClass.Water) return false;
            if (iceMask == null)
            {
                var asset = Resources.Load<TextAsset>("OpenZ/Maps/L10_icemask");
                iceMask = asset ? asset.bytes : System.Array.Empty<byte>();
            }
            if (iceMask.Length < 4) return false;
            int width = iceMask[0] | iceMask[1] << 8, height = iceMask[2] | iceMask[3] << 8;
            if (x < 0 || y < 0 || x >= width || y >= height) return false;
            int offset = 4 + y * width + x;
            return offset >= 4 && offset < iceMask.Length && iceMask[offset] >= 77;
        }

        /// <summary>True: at is over level 10 ice that holds (sheet or an unbroken crossing slab).</summary>
        public static bool HoldingIce(Vector3 at)
        {
            var g = ZGame.I; if (!g || g.World == null || !OzWinter.Here) return false;
            if (!IceTile(g, at)) return false;
            int si = g.World.IceSlabIndex(Mathf.FloorToInt(at.x * 0.5f), Mathf.FloorToInt(-at.z * 0.5f));
            return si < 0 || si >= g.World.IceSlabs.Count || !g.World.IceSlabs[si].Broken;
        }

        /// <summary>A crack star at `at` (blast radius m). False: not level 10 ice that holds.</summary>
        public static bool Crack(Vector3 at, float radius)
        {
            if (!On || !HoldingIce(at)) return false;
            if (!I) I = new GameObject("OzL10IceBlast").AddComponent<OzL10IceBlast>();
            I.Add(at, radius);
            return true;
        }

        void Add(Vector3 at, float radius)
        {
            float r = Mathf.Clamp(radius * 1.6f, 1.2f, 4.5f);
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i]; float dx = o.p.x - at.x, dz = o.p.z - at.z;
                if (dx * dx + dz * dz < (o.r * 0.6f) * (o.r * 0.6f)) { o.r = Mathf.Min(5.5f, Mathf.Max(o.r, r) * 1.12f); o.born = Mathf.Min(o.born, Time.time - 0.25f); list[i] = o; Grown++; return; }
            }
            if (list.Count >= Max) list.RemoveAt(0);
            list.Add(new C { p = new Vector3(at.x, OzL10IceView.IceTop + 0.02f, at.z), r = r, born = Time.time, rot = Random.value * 360f, set = Random.Range(0, 3) });
            Cracks++;
        }

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        bool Ready()
        {
            if (mat) return true;
            var sh = Resources.Load<Shader>(Res + "OzL10IceBlastCrack"); if (!sh) sh = Shader.Find("OpenZ/L10IceBlastCrack");
            if (!sh) { Debug.LogWarning("[OpenZ] L10 ice blast cracks: shader OpenZ/L10IceBlastCrack missing"); enabled = false; return false; }
            mat = new Material(sh) { hideFlags = HideFlags.DontSave, name = "L10_IceBlastCrack" };
            // skeptic 28 Nov (kit l10_ford_fx): the shader's queue 2980 is drawn BEFORE the water sheet (OpenZ/WaterV4, 2990, premultiplied, alpha
            // 1 over the fords' sunk ground), so the star was painted over and never seen; with the switch on it is drawn just after the sheet
            if (OzL10IceView.FordFx) mat.renderQueue = 2995;
            string[] n = { "A", "B", "C" };
            for (int i = 0; i < 3; i++) stamps[i] = Resources.Load<Texture2D>(Res + "T_IceCrack_Set" + n[i] + "_Stage3");
            quad = new Mesh { name = "L10_IceBlastQuad", hideFlags = HideFlags.DontSave };
            quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 }; quad.RecalculateNormals(); quad.RecalculateBounds();
            mpb = new MaterialPropertyBlock();
            return true;
        }

        void LateUpdate()
        {
            if (!OzWinter.Here) return;
            float now = Time.time;
            if (list.Count > 0 && Ready())
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var c = list[i]; float age = now - c.born;
                    if (age > CrackLife || !HoldingIce(c.p)) { list.RemoveAt(i); continue; }
                    var tex = stamps[c.set] ? stamps[c.set] : stamps[0]; if (!tex) continue;
                    mpb.SetTexture(IdMain, tex);
                    mpb.SetVector(IdK, new Vector4(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.25f)), Mathf.Clamp01((CrackLife - age) / 30f), OzL10IceView.FordFx ? 1f : 0f, 0f));
                    Graphics.DrawMesh(quad, Matrix4x4.TRS(c.p, Quaternion.Euler(0f, c.rot, 0f), new Vector3(c.r * 2f, 1f, c.r * 2f)), mat, 0, null, 0, mpb, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                }
            if (now >= scanT) { scanT = now + 0.5f; Scan(); }
            SinkStep(now);
        }

        /// <summary>Weak ice at p: a crossing slab cracked (stage 2+) or broken, or inside a living crack star.</summary>
        bool Weak(Vector3 p)
        {
            var g = ZGame.I; if (!g || g.World == null) return false;
            var w = g.World;
            int si = w.IceSlabIndex(Mathf.FloorToInt(p.x * 0.5f), Mathf.FloorToInt(-p.z * 0.5f));
            if (si >= 0 && si < w.IceSlabs.Count && (w.IceSlabs[si].Broken || w.IceSlabs[si].Stage >= 2)) return true;
            if (!IceTile(g, p)) return false;
            foreach (var c in list) { float dx = c.p.x - p.x, dz = c.p.z - p.z; if (dx * dx + dz * dz < c.r * c.r * 1.2f) return true; }
            return false;
        }

        void Scan()
        {
            var g = ZGame.I; if (!g) return;
            foreach (var kv in g.Views)
            {
                var v = kv.Value; if (!v || !v.gameObject.activeInHierarchy) continue;
                var o = v.Obj; if (o == null || o.Kind != ZKind.Vehicle || !o.Destroyed || o.IceSunk || taken.Contains(o.Id)) continue;
                var p = v.transform.position;
                if (!Weak(p)) continue;
                taken.Add(o.Id); WreckSinks++;
                var ax = Random.insideUnitSphere; ax.y = 0f; if (ax.sqrMagnitude < 1e-3f) ax = Vector3.right; ax.Normalize();
                sinking.Add(new W { t = v.transform, v = v, p0 = p, r0 = v.transform.rotation, axis = ax, t0 = Time.time });
                var ad = AudioDirector.I; if (ad && AudioDirector.Has("l10_ice_crack")) ad.Play("l10_ice_crack", p, -1, 0.8f, 0.85f);
                if (OzL10IceView.FordFx && ad && AudioDirector.Has("l10_ice_creak")) ad.Play("l10_ice_creak", p, -1, 0.9f, 0.7f);   // kit l10_ford_fx: the ice giving under the dead weight
            }
        }

        void SinkStep(float now)
        {
            for (int i = sinking.Count - 1; i >= 0; i--)
            {
                var s = sinking[i];
                if (!s.t || !s.v) { sinking.RemoveAt(i); continue; }
                float t = now - s.t0;
                if (OzL10IceView.FordFx) { if (WreckSinkFx(s, t, now)) sinking.RemoveAt(i); continue; }
                if (t > SinkFor) { s.v.Hide(); sinking.RemoveAt(i); continue; }
                float k = Mathf.Clamp01(t / SinkFor), e = k * k * (3f - 2f * k);
                s.t.rotation = Quaternion.AngleAxis(12f * e, s.axis) * s.r0;
                s.t.position = s.p0 + Vector3.down * (SinkDepth * e);
                if (t < SinkFor - 2f && now - s.lastBubble > 0.6f)
                {
                    s.lastBubble = now;
                    OzWaterSplash.Drops(new Vector3(s.p0.x, OzL10IceView.IceTop + 0.02f, s.p0.z) + Random.insideUnitSphere * 0.9f, 0.14f, 3, new Color(0.7f, 0.82f, 0.88f));
                }
            }
        }

        /// <summary>
        /// 0.3 m lurch in 0.6 s), it lists slowly while the water wells up round it, the last third goes faster; bubbles thicken; a gulp and a
        /// gurgle as the top goes under; then 2.5 s more down in the dark water before its view is put away (never at the surface). True: done.</summary>
        bool WreckSinkFx(W s, float t, float now)
        {
            const float After = 2.5f;
            if (t > SinkFor + After) { s.v.Hide(); return true; }
            float k = Mathf.Clamp01(t / SinkFor), lurch = Mathf.Clamp01(t / 0.6f); lurch = lurch * lurch * (3f - 2f * lurch);
            float down = 0.3f * lurch + (SinkDepth - 0.3f) * Mathf.Pow(k, 2.2f) + 1.4f * Mathf.Clamp01((t - SinkFor) / After);
            float tilt = 16f * (k * k * (3f - 2f * k)) + 2f * Mathf.Sin(t * 1.3f) * (1f - k);
            s.t.rotation = Quaternion.AngleAxis(tilt, s.axis) * s.r0;
            s.t.position = s.p0 + Vector3.down * down;
            var top = new Vector3(s.p0.x, OzL10IceView.IceTop + 0.02f, s.p0.z);
            if (t < SinkFor && now - s.lastBubble > Mathf.Lerp(0.7f, 0.18f, k))
            {
                s.lastBubble = now;
                var q = Random.insideUnitSphere * 0.9f; q.y = 0f;
                OzWaterSplash.Drops(top + q, k < 0.1f ? 0.3f : 0.14f, 3, new Color(0.7f, 0.82f, 0.88f));
            }
            if (!s.gulp && k >= 0.88f)
            {
                s.gulp = true;
                OzWaterSplash.Drops(top, 0.9f, 10, new Color(0.8f, 0.88f, 0.92f));
                var ad = AudioDirector.I;
                if (ad) { if (AudioDirector.Has("l10_ford_gurgle")) ad.Play("l10_ford_gurgle", top, -1, 0.9f, 0.9f); else if (AudioDirector.Has("l10_ice_bubbles")) ad.Play("l10_ice_bubbles", top, -1, 0.9f, 0.7f); }
            }
            return false;
        }

        public static string Status() => $"[L10 ice blasts] cracks {Cracks} (grown {Grown}), live {(I ? I.list.Count : 0)}, wrecks sinking {WreckSinks}, rules blasts on slabs {(ZGame.I && ZGame.I.World != null ? ZGame.I.World.IceBlastHits : 0)}";
    }
}
