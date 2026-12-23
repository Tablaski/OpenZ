                                                                                                                                                 
                                                                                            
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                     
                                                                                                                                                     
                                                                                                                                                      
                                                                                        
                                                                                                                                              
                                                                                                                                                    
                                                                                                                                              
                                                                                                                                           
                                                                                                                                            
                                                                                                                                                    
                                                                                                                                               
                                                                                                                                                    
                                    
                  
    public static partial class OzGunHeadSolid
    {
        public static bool BodyOn = true;
        public static readonly HashSet<string> BodyTypes = new HashSet<string> { "gatling", "howitzer", "missile_cannon" };
        /// <summary>A vertex this near an open edge of the source mesh is fringe (m); a body smaller than BodyMinShare of the vertices is not used.</summary>
        public static float FringeM = 0.25f, BodyMinShare = 0.2f;
        public static bool SnowPress = true, SnowDent = true;
        public static float SnowPressM = 0.04f;
        public static int BodiesMade, BodiesTooSmall, Pressed, Dents;

        internal static bool BodyFor(ZObject unit) => BodyOn && unit != null && BodyTypes.Contains(unit.Type);

                                                                                                                                            
        static void BodyOf(Solid s, Vector3[] v, List<int> T, List<bool> keep, HashSet<int> openV)
        {
            s.bodyVerts = null; s.bodyHull = null;
            if (openV == null || openV.Count == 0) return;                                                     // nothing cut: the body is all of it
            var grid = new Dictionary<Vector3Int, List<Vector3>>();
            Vector3Int C(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / FringeM), Mathf.FloorToInt(p.y / FringeM), Mathf.FloorToInt(p.z / FringeM));
            foreach (int i in openV) { var k = C(v[i]); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<Vector3>(); l.Add(v[i]); }
            var seen = new HashSet<int>(); var body = new List<Vector3>(); var bset = new HashSet<Vector3>(); int used = 0; float f2 = FringeM * FringeM;
            for (int t = 0; t < keep.Count; t++)
            {
                if (!keep[t]) continue;
                for (int j = 0; j < 3; j++)
                {
                    int i = T[3 * t + j]; if (!seen.Add(i)) continue; used++;
                    var p = v[i]; var c = C(p); bool fringe = false;
                    for (int dx = -1; dx <= 1 && !fringe; dx++) for (int dy = -1; dy <= 1 && !fringe; dy++) for (int dz = -1; dz <= 1 && !fringe; dz++)
                        if (grid.TryGetValue(new Vector3Int(c.x + dx, c.y + dy, c.z + dz), out var l)) foreach (var q in l) if ((q - p).sqrMagnitude <= f2) { fringe = true; break; }
                    if (!fringe && bset.Add(p)) body.Add(p);
                }
            }
            if (body.Count < 8 || body.Count < BodyMinShare * used) { BodiesTooSmall++; return; }
            var hl = Hull.Make(body);
            if (hl == null) { BodiesTooSmall++; return; }
            var hv = new HashSet<int>(); foreach (var f in hl) { hv.Add(f.a); hv.Add(f.b); hv.Add(f.c); }
            s.bodyHull = new Vector3[hv.Count]; int n = 0; foreach (int i in hv) s.bodyHull[n++] = body[i];
            s.bodyVerts = body.ToArray(); BodiesMade++;
        }

        /// <summary>Plan: the hull points / the vertices a part rests by (its body for the cut heads, else all of it).</summary>
        static Vector3[] RestHull(Solid s, bool body) => body && s.bodyHull != null ? s.bodyHull : s.hull;
        static Vector3[] RestVerts(Solid s, bool body) => body && s.bodyVerts != null ? s.bodyVerts : s.verts;

        /// <summary>How much more a head presses into the ground at `spot`: SnowPressM on snow, else 0.</summary>
        internal static float PressAt(Vector3 spot)
        {
            if (!SnowPress || IceHolds(spot) || LavaAt(spot) || WaterAt(spot, out _, out _)) return 0f;
            return OzSnowMarks.Snow || OzUeArctic.Snow ? SnowPressM : 0f;
        }

        static Solid SolidOf(Mesh m) { foreach (var kv in cache) if (kv.Value != null && kv.Value.mesh == m) return kv.Value; return null; }

        /// <summary>Report: the body's gap to the ground (its lowest body point, by the ground under it) and how deep the fringe goes (the lowest
        /// of all drawn points, by the ground under it; - = in the ground); m.</summary>
        internal static float BodyGap(Transform piece, RestPlan plan, out float fringe)
        {
            float body = float.MaxValue; fringe = float.MaxValue;
            float bodyLowY = float.MaxValue;                                                                    // first: the lowest body point (no ground probes)
            foreach (var r in piece.GetComponentsInChildren<MeshRenderer>())
            {
                if (!Body(r) || !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
                var s = SolidOf(mf.sharedMesh); var bv = s != null ? RestVerts(s, plan.body) : null; if (bv == null) continue;
                var M = r.localToWorldMatrix; foreach (var p in bv) bodyLowY = Mathf.Min(bodyLowY, M.MultiplyPoint3x4(p).y);
            }
            foreach (var r in piece.GetComponentsInChildren<MeshRenderer>())
            {
                if (!Body(r) || !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
                var M = r.localToWorldMatrix; var s = SolidOf(mf.sharedMesh);
                var bv = s != null ? RestVerts(s, plan.body) : null;
                if (bv != null) foreach (var p in bv) { var w = M.MultiplyPoint3x4(p); if (w.y > bodyLowY + 0.3f) continue; float g = w.y - Ground(w.x, w.z); if (g < body) body = g; }
                var all = s != null && s.verts != null ? s.verts : mf.sharedMesh.vertices;
                float lowAll = float.MaxValue; Vector3 at = Vector3.zero;
                foreach (var p in all) { var w = M.MultiplyPoint3x4(p); if (w.y < lowAll) { lowAll = w.y; at = w; } }
                if (lowAll < float.MaxValue) fringe = Mathf.Min(fringe, lowAll - Ground(at.x, at.z));
            }
            if (body == float.MaxValue) body = 0f; if (fringe == float.MaxValue) fringe = 0f;
            return body;
        }

        /// <summary>Report: the snow dent where a pressed head lies (once).</summary>
        internal static void DentUnder(Transform piece, RestPlan plan)
        {
            if (!SnowDent || plan.press <= 0f) return;
            float r = 0f; foreach (var p in plan.pts) { var w = piece.rotation * p; r = Mathf.Max(r, new Vector2(w.x, w.z).magnitude); }
            if (OzL10LifeR3.DentDecal(new Vector3(piece.position.x, Ground(piece.position.x, piece.position.z), piece.position.z), Mathf.Clamp(r * 0.6f, 0.8f, 1.5f))) Dents++;
        }
    }
}
