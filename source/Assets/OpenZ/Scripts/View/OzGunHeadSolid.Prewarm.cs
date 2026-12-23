                                                                                                                                           
                                                                  
using System.Collections;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                                 
                                                                                                                                             
                                                                                                                                           
                                                                                                                                               
                                                                                                                                               
                                                                                                                                              
                  
    public static partial class OzGunHeadSolid
    {
        public static bool Prewarm = true;
        public static int PrewarmStartFrame = 30; public static float PrewarmRescanS = 2f;
        /// <summary>Statistics: copies made by the prewarm, its slowest step (ms), the last report; the last throw's cost (ms).</summary>
        public static int PrewarmMade; public static float PrewarmStepMaxMs, LastSwapMs, LastPlanMs;
        public static string PrewarmReport = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void HeadPrewarmBoot() { SceneManager.sceneLoaded -= HeadPrewarmOnScene; SceneManager.sceneLoaded += HeadPrewarmOnScene; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void HeadPrewarmFirst() { if (Object.FindFirstObjectByType<HeadPrewarmRunner>() == null) HeadPrewarmOnScene(SceneManager.GetActiveScene(), LoadSceneMode.Single); }

        static void HeadPrewarmOnScene(Scene s, LoadSceneMode m)
        {
            if (m != LoadSceneMode.Single) return;
            var go = new GameObject("OZ_GunHeadPrewarm");
            if (s.IsValid() && go.scene != s) SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<HeadPrewarmRunner>();
        }

        /// <summary>True: the mesh still needs its solid copy (not in the cache, not a copy itself).</summary>
        static bool Needs(Mesh m) => m && !cache.ContainsKey(m) && !IsSolid(m);

        /// <summary>The meshes a living gun's thrown head will draw (see the class notes).</summary>
        static IEnumerable<Mesh> HeadMeshes(UnitView v)
        {
            var o = v ? v.Obj : null; var t = v ? v.HeadWarmTurret : null;
            if (o == null || !t || !Applies(o)) yield break;
            var seat = t.Find("CannonGunnerSeat");
            if (OzGun.Is(o))
            {
                var surf = FindDeep(t, "CannonTurretYaw_Surface");
                if (surf && surf.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh && surf.TryGetComponent<MeshRenderer>(out var mr) && mr.enabled)
                {
                    var core = OzGunBreakup.Enabled && OzGunBreakup.V1 | OzGun.Models.IsV2(v.transform) ? OzGunBreakup.WarmCore(mf.sharedMesh, OzGun.Models.IsV2(v.transform)) : null;
                    if (!core) core = mf.sharedMesh;
                    if (!GunV2Seat.NoChair(t, o.Type)) { var rest = GunChairDebris.WarmRest(core, o.Type, seat ? surf.InverseTransformPoint(seat.position) : (Vector3?)null); if (rest) core = rest; }
                    yield return core;
                }
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                {
                    if (r.transform == surf || r.name.StartsWith("Cannon_owner_strip")) continue;
                    if (FindUp(r.transform, t, "CannonBarrelRecoil") || r.name == "CannonBarrelPitch_Surface") continue;    // these fly off at the death (OzGunBreakup)
                    if (Body(r) && r.TryGetComponent<MeshFilter>(out var f2) && f2.sharedMesh) yield return f2.sharedMesh;
                }
                yield break;
            }
            if (t.TryGetComponent<MeshFilter>(out var own) && own.sharedMesh)
            {
                var rest = GunChairDebris.WarmRest(own.sharedMesh, o.Type, seat ? t.InverseTransformPoint(seat.position) : (Vector3?)null);
                yield return rest ? rest : own.sharedMesh;
            }
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                if (r.transform != t && Body(r) && r.TryGetComponent<MeshFilter>(out var f3) && f3.sharedMesh) yield return f3.sharedMesh;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = FindDeep(c, name); if (f) return f; }
            return null;
        }
        static bool FindUp(Transform x, Transform top, string name) { for (; x && x != top; x = x.parent) if (x.name == name) return true; return false; }

        /// <summary>The runner (one per level).</summary>
        sealed class HeadPrewarmRunner : MonoBehaviour
        {
            void Start()
            {
                // In L01 the first and ninth of 12 render mesh copies consistently stall the
                // opening shot. Let the existing first-picture queue do just the initial pass
                // with its normal budget. Other maps and custom timings retain the old cadence.
                var g = ZGame.I;
                if (g && g.level == "L01" && g.World != null && Prewarm && On && SolidMesh && PrewarmStartFrame == 30)
                    OzStartAhead.Run(this, Scan(true), "debris render meshes");
                else StartCoroutine(Scan(false));
            }

            static WaitUntil ResumeAfter(float until) => new WaitUntil(() => Time.unscaledTime >= until);

            IEnumerator Scan(bool ahead)
            {
                for (int i = 0; i < 600 && !(ZGame.I && ZGame.I.World != null); i++) yield return null;
                if (!(ZGame.I && ZGame.I.World != null)) { Destroy(gameObject); yield break; }
                for (int i = 0; i < PrewarmStartFrame; i++) yield return null;
                var sw = new System.Diagnostics.Stopwatch(); bool first = true;
                while (this)
                {
                    int made = 0; float slow = 0f, total = 0f; var todo = new List<Mesh>();
                    if (Prewarm && On && SolidMesh && ZGame.I && ZGame.I.Views != null)
                    {
                        var views = new List<UnitView>(ZGame.I.Views.Values);
                        foreach (var v in views)
                        {
                            if (!v || !v.HeadWarmLive || v.Obj == null || !Applies(v.Obj)) continue;
                            sw.Restart(); foreach (var m in HeadMeshes(v)) if (Needs(m) && !todo.Contains(m)) todo.Add(m); sw.Stop();   // (the core / seat splits: their own caches)
                            float ms = (float)sw.Elapsed.TotalMilliseconds; slow = Mathf.Max(slow, ms); total += ms;
                            yield return null;
                        }
                        foreach (var m in todo)
                        {
                            if (!m || !Needs(m)) continue;
                            sw.Restart(); Get(m); sw.Stop();
                            float ms = (float)sw.Elapsed.TotalMilliseconds; slow = Mathf.Max(slow, ms); total += ms; made++; PrewarmMade++;
                            yield return null;                                                                                   // one mesh a frame
                        }
                    }
                    PrewarmStepMaxMs = Mathf.Max(PrewarmStepMaxMs, slow);
                    if (first || made > 0)
                    {
                        PrewarmReport = $"gun head prewarm ({(ZGame.I ? ZGame.I.level : "-")}): {made} solid copies made now (in all {PrewarmMade}), slowest step {slow:0.00} ms, these steps {total:0.00} ms in all, cache {cache.Count}";
                        if (LogRest) Debug.Log("[OpenZ N93] " + PrewarmReport);
                        first = false;
                    }
                    float until = Time.unscaledTime + PrewarmRescanS;
                    if (ahead)
                    {
                        // A bare frame wait would spin inside the loading pass while its clock
                        // stood still. A real wait yields to Unity for all subsequent rescans.
                        ahead = false;
                        yield return ResumeAfter(until);
                    }
                    else while (this && Time.unscaledTime < until) yield return null;
                }
            }
        }
    }

    public static partial class OzGunBreakup
    {
        /// <summary>kit fx16_gun_head_solid_fix1: the core of the gun's turret split (its own cache; made now if it is not yet), for the head prewarm.</summary>
        internal static Mesh WarmCore(Mesh src, bool v2) { if (!src) return null; var parts = Split(src, v2 ? V2Spec : V1Spec, out _); return parts != null ? parts[Core] : null; }
    }

    public static partial class GunChairDebris
    {
        /// <summary>kit fx16_gun_head_solid_fix1: the turret mesh without its seat kit (its own cache; the same mesh the throw gets), for the head prewarm.</summary>
        internal static Mesh WarmRest(Mesh src, string type, Vector3? seat) { if (!src) return null; var s = Split(src, type, seat); return s != null ? s[0] : null; }
    }

    public partial class UnitView
    {
        /// <summary>kit fx16_gun_head_solid_fix1: the head prewarm reads the living gun's turret.</summary>
        internal Transform HeadWarmTurret => turret;
        internal bool HeadWarmLive => death == Death.None;
    }
}
