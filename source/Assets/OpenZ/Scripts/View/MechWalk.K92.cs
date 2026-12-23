using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                                
                                                                                                                                                       
                                                                                                                                               
                                                                                                                                              
                                                                                                                                                
                                                                                                                                              
                                                                                                                                            
                                                                                                                                                   
                                                                                                                                            
                                                                                                                                                   
                                                                                                                                             
                                                                                                               
                                                                                                                                          
                                                                                                                                            
                                                                                                                                             
                                                                                                                                            
                                                                                                                                         
                                                                                        
                  
    public partial class MechWalk
    {
        /// <summary>The switch for the tilt-free ankle height and the sole resting on the ground under it (off = as before).</summary>
        public static bool SoleOnGround = true;
        /// <summary>The switch for lifting a foot about to be dragged as soon as the other foot stands (off = as before).</summary>
        public static bool DragLift = true;
        /// <summary>The sole's outline: directions sampled round it (each: its farthest bottom point and the point half-way to it from the centre).</summary>
        public static int SoleDirs = 16;
        /// <summary>Statistics (the Play checks): plants set on their sole, the largest lift over / under the ankle's plain height (m).</summary>
        public static int SolePlants;
        public static float SoleLiftMaxM;

        Vector3[][] soleOff; float[] soleDepth, soleLift, soleLiftYaw; Vector3[] soleLiftAt, soleLiftN;

        int Ix(Leg l) => legs != null && legs.Length > 0 && legs[0] == l ? 0 : 1;

        /// <summary>Start: the ankle's height over the soles' plane in the unit's own frame (with the switch off: the world height, as before).</summary>
        float K92AnkleH(Leg g)
        {
            if (!SoleOnGround || !body) return g.ankle.position.y - body.position.y;
            return body.InverseTransformPoint(g.ankle.position).y * Mathf.Abs(body.lossyScale.y);
        }

                                                                                                                                                  
                                                                                                                                   
        void K92Sole(Leg g)
        {
            if (soleOff == null) { soleOff = new Vector3[2][]; soleDepth = new float[2]; soleLift = new float[2]; soleLiftYaw = new float[2]; soleLiftAt = new Vector3[2]; soleLiftN = new Vector3[2]; }
            int i = Ix(g);
            soleOff[i] = null; soleLift[i] = 0f; soleLiftAt[i] = new Vector3(float.NaN, 0f, 0f);
            string n = "Mech_foot" + (g.left ? "L" : "R"); Transform foot = null;
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) { foot = t; break; }
            var mf = foot ? foot.GetComponent<MeshFilter>() : null;
            if (!body || !mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) return;
            var vs = mf.sharedMesh.vertices; if (vs.Length == 0) return;
            var sc = new Vector3(Mathf.Abs(body.lossyScale.x), Mathf.Abs(body.lossyScale.y), Mathf.Abs(body.lossyScale.z)); var a = g.ankle.position;
            var off = new Vector3[vs.Length]; float lo = float.MaxValue;
            for (int k = 0; k < vs.Length; k++) { off[k] = Vector3.Scale(body.InverseTransformVector(foot.TransformPoint(vs[k]) - a), sc); lo = Mathf.Min(lo, off[k].y); }
            var bottom = new List<Vector3>(); var c = Vector3.zero;
            foreach (var o in off) if (o.y < lo + 0.02f) { bottom.Add(o); c += o; }
            c /= bottom.Count;
            var pts = new List<Vector3> { c };
            for (int d = 0; d < SoleDirs; d++)
            {
                float ang = d * 2f * Mathf.PI / SoleDirs, dx = Mathf.Cos(ang), dz = Mathf.Sin(ang), best = float.NegativeInfinity; var far = c;
                foreach (var o in bottom) { float s = o.x * dx + o.z * dz; if (s > best) { best = s; far = o; } }
                pts.Add(far); pts.Add(0.5f * (c + far));
            }
            float depth = float.NegativeInfinity; foreach (var p in pts) depth = Mathf.Max(depth, -p.y);
            soleOff[i] = pts.ToArray(); soleDepth[i] = depth;
            // Keep the existing slope and swing solver. The measured winter
            // sole is above the prefab's root, so a planted leg must use the
            // actual mesh depth. Allow a few millimetres for surface relief.
            if (OzFrontier.Active && SoleOnGround && depth>.02f && g.ankleH>depth+.009f && g.ankleH-depth<.13f)
                g.ankleH=depth+.002f;
        }

        /// <summary>The ankle's extra height (m, + up) that stands the sole's lowest point at its design height over the ground under it, the plate
        /// turned to `n` and the foot's world yaw `yaw` (deg), the ankle over the ground point P.</summary>
        float LiftAt(int i, ZGame g, Vector3 P, Vector3 n, float yaw)
        {
            var pts = soleOff != null ? soleOff[i] : null;
            if (!SoleOnGround || pts == null || g == null) return 0f;
            var R = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.AngleAxis(yaw, Vector3.up);
            float best = float.NegativeInfinity;
            foreach (var o in pts) { var h = R * o; best = Mathf.Max(best, StepY(g, P.x + h.x, P.z + h.z) - P.y - h.y); }
            return best - soleDepth[i];
        }

        /// <summary>A planted foot (its plant, plate normal and yaw): the lift, worked out again only when the plant changed (a landing, a crater,
        /// a drag).</summary>
        float SoleLift(ZGame g, Leg l, Vector3 P, Vector3 n, float yaw)
        {
            if (!SoleOnGround || soleOff == null) return 0f;
            int i = Ix(l);
            if ((P - soleLiftAt[i]).sqrMagnitude < 1e-8f && Mathf.Abs(yaw - soleLiftYaw[i]) < 0.01f && n == soleLiftN[i]) return soleLift[i];
            soleLiftAt[i] = P; soleLiftYaw[i] = yaw; soleLiftN[i] = n;
            soleLift[i] = LiftAt(i, g, P, n, yaw);
            SolePlants++; SoleLiftMaxM = Mathf.Max(SoleLiftMaxM, Mathf.Abs(soleLift[i]));
            return soleLift[i];
        }

        /// <summary>A swinging foot: from the lift it stood at to the lift it will land at (its aim, the aim's normal, the yaw it lands with),
        /// eased like its path (e).</summary>
        float SwingLift(ZGame g, Leg l, float e, float yaw)
        {
            if (!SoleOnGround || soleOff == null) return 0f;
            int i = Ix(l);
            float sc = Mathf.Max(0.05f, body.lossyScale.y);
            return Mathf.Lerp(soleLift[i], LiftAt(i, g, l.aim, Normal(g, l.aim, 0.35f * sc), yaw), e);
        }

        /// <summary>The pick: a planted foot past 0.95 of its reach may lift as soon as the other foot stands (no 0.06 s landing rest for it).</summary>
        bool LiftBeforeDrag(Leg l, Leg o, float hipDist, float reachH) => DragLift && o.planted && hipDist > 0.95f * reachH && l.plantedFor > 0.06f;
    }
}
