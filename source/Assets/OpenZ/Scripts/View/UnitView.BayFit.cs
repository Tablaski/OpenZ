using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                              
                                                                                                                                            
                                                                                                                                             
                                                                                                                                 
                  
    public partial class UnitView
    {
        int bayStation = -1; float bayW, bayCrab; bool bayHolding; OzRepairBayFit.Fit bayFit; OzRepairBayFit.Shape bayShape; string bayShapeKey;
        static readonly List<Renderer> bayRends = new List<Renderer>(128);
        static readonly List<LODGroup> bayLods = new List<LODGroup>(4);
        static readonly HashSet<Renderer> bayLodSkip = new HashSet<Renderer>();

                                                                                                           
        public float BayWeight => bayW;
        internal OzRepairBayFit.Fit BayFitNow => bayFit;
        internal float BayYawNow => yaw;
        internal float BayRootLift => yOffset;
        internal Quaternion BayTiltNow => tilt;

                                                                                                                                                
                                                                                                                                            
                                                                                                                                                         
        void BaySamples(Vector3 p, Vector3 fwd, Vector3 right, ref float hc, ref float hf, ref float hb, ref float hr, ref float hl)
        {
            if (bayFit == null || !OzRepairBayFit.On || !OzRepairBayFit.DeckOn || bayFit.shape == null) return;
            if (!OzRepairBayFit.StandUnder(bayFit, p, fwd, right, out float front, out float rear)) return;
            float f = Mathf.Max(hf, front), b = Mathf.Max(hb, rear), mid = 0.5f * (f + b);
            hf = f; hb = b;
            if (mid > hc) { hc = mid; if (hr < mid) hr = mid; if (hl < mid) hl = mid; }
            OzRepairBayFit.ClimbFrames++;
        }

        /// <summary>UnitView.Sync, right after the rules' smoothed point: on a repair trip, the drawn offset of this kind's fit.</summary>
        void BayHold(ref Vector3 p, float dt)
        {
            if (!OzRepairBayFit.On || Obj == null || Obj.Kind != ZKind.Vehicle || Obj.IsShuttle || game == null || game.World == null)
            {
                bayStation = -1; bayFit = null; bayW = 0f; bayHolding = false; return;
            }
            ZObject st = null;
            if (Obj.Waypoints.Count > 0)
            {
                var w0 = Obj.Waypoints[0];
                if (w0.mode == WpMode.UnitRepair) { var t = game.World.Get(w0.refId); if (t != null && t.Kind == ZKind.Building && t.Type == "repair" && !t.Destroyed) st = t; }
            }
            if (st != null && st.Id != bayStation) { bayStation = st.Id; bayFit = null; }
            bayHolding = false; bayCrab = 0f;
            if (bayStation < 0) return;
            var b = st ?? game.World.Get(bayStation);
            if (b == null || b.Destroyed) { bayStation = -1; bayFit = null; bayW = 0f; return; }
            if (bayFit == null) bayFit = OzRepairBayFit.For(game, b, this);                             // null while the station's map is built (sliced over frames)
            if (bayFit == null) { if (st == null) bayStation = -1; return; }
            float target = 0f, dwdz = 0f;
            if (st != null) target = bayFit.Weight(p, out dwdz);
            bayW = st != null ? Mathf.MoveTowards(bayW, target, 2f * dt) : Mathf.MoveTowards(bayW, 0f, OzRepairBayFit.EaseOutPerSec * dt);
            if (st == null && bayW <= 0f) { bayStation = -1; bayFit = null; return; }
            OzRepairBayFit.KeepDeck(bayFit);                                                             // GroundY reads this station's deck meanwhile
            bayHolding = st != null && Obj.InRepairBay(st.Id);
            if (!OzRepairBayFit.FitOn) return;
            p += bayFit.offWorld * bayW;
            if (bayHolding) bayCrab = Mathf.Atan(bayFit.off.x * dwdz) * Mathf.Rad2Deg;                    // the hull follows the eased lane
        }

        /// <summary>The vehicle facing step, after the exit hold: inside the bay the hull is held on the door axis (+ the lane's ease), so it
        /// drives in nose first and backs out the same way instead of turning round between the walls.</summary>
        void BayHull(float dt)
        {
            if (!bayHolding || bayFit == null || !OzRepairBayFit.HoldOn) return;
            yaw = Mathf.MoveTowardsAngle(yaw, bayFit.doorYaw + bayCrab, OzRepairBayFit.TurnDegPerSec * dt);
            if (hullSteer != null) hullSteer.Adopt(yaw);
            if (slip != null && Mathf.Abs(Mathf.DeltaAngle(slip.Yaw, yaw)) > 0.01f) slip.Reset(slip.X, slip.Z, yaw);
            OzRepairBayFit.HeldFrames++;
        }

        /// <summary>The highest point of this vehicle's measured parts under a box (world centre, half sizes) in world height; false = none there
        /// (or no shape measured).</summary>
        internal bool BayTopUnder(Vector3 c, float rx, float rz, out float top)
        {
            top = 0f; var sh = bayFit != null ? bayFit.shape : bayShape; if (sh == null) return false;
            var q = Quaternion.Euler(0f, -yaw, 0f); var pos = transform.position; float best = -99f;
            for (int ix = -2; ix <= 2; ix++)
                for (int iz = -2; iz <= 2; iz++)
                {
                    var l = q * (c + new Vector3(rx * ix * 0.5f, 0f, rz * iz * 0.5f) - pos);
                    float t = sh.TopAt(l.x, l.z); if (t > best) best = t;
                }
            if (best < -50f) return false;
            top = pos.y - yOffset + best; return true;
        }

        /// <summary>This vehicle kind's shape (OzRepairBayFit.Shape): measured once per kind from its drawn LOD 0 renderers, turret at rest,
        /// in the heading frame; null this frame when it cannot be measured well now (growing out of a factory, tilted on a slope).</summary>
        internal OzRepairBayFit.Shape BayShape()
        {
            if (bayShape != null) return bayShape;
            bayRends.Clear(); GetComponentsInChildren(false, bayRends);
            if (bayShapeKey == null)
            {
                Mesh biggest = null; int bv = 0, n = 0;
                foreach (var r in bayRends)
                {
                    if (!(r is MeshRenderer) || !r.enabled) continue;
                    var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                    n++; if (mf.sharedMesh.vertexCount > bv) { bv = mf.sharedMesh.vertexCount; biggest = mf.sharedMesh; }
                }
                bayShapeKey = Obj.Type + "|" + (biggest ? biggest.name : "-") + "|" + n;
            }
            string key = bayShapeKey;
            if (OzRepairBayFit.ShapeKnown(key, out bayShape)) return bayShape;
            if (exitGrowing || transform.up.y < 0.995f) return null;
            bayLodSkip.Clear(); bayLods.Clear(); GetComponentsInChildren(false, bayLods);
            foreach (var lg in bayLods) { var lods = lg.GetLODs(); for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r) bayLodSkip.Add(r); }
            OzRepairBayFit.BoxMin.Clear(); OzRepairBayFit.BoxMax.Clear();
            var inv = Quaternion.Euler(0f, -yaw, 0f); var pos = transform.position; float ground = pos.y - yOffset;
            Quaternion turnBack = Quaternion.identity; bool turretBack = turret;
            if (turretBack) turnBack = transform.rotation * turretRest * Quaternion.Inverse(turret.rotation);   // the turret as it rests (it may aim now)
            foreach (var r in bayRends)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || bayLodSkip.Contains(r) || r.name.StartsWith("OZ_")) continue;
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                var mat = r.sharedMaterial; if (mat && mat.renderQueue >= 3000) continue;                // glows, lamp cones, decals: not solid
                Bounds lb; Matrix4x4 m;
                if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue; lb = mf.sharedMesh.bounds; m = r.transform.localToWorldMatrix; }
                else { lb = r.bounds; m = Matrix4x4.identity; }
                bool underTurret = turretBack && r.transform.IsChildOf(turret);
                Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), mx = -mn;
                for (int k = 0; k < 8; k++)
                {
                    var cl = new Vector3((k & 1) == 0 ? lb.min.x : lb.max.x, (k & 2) == 0 ? lb.min.y : lb.max.y, (k & 4) == 0 ? lb.min.z : lb.max.z);
                    var w = m.MultiplyPoint3x4(cl);
                    if (underTurret) w = turret.position + turnBack * (w - turret.position);
                    var l = inv * (w - pos); l.y = w.y - ground;
                    mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l);
                }
                OzRepairBayFit.BoxMin.Add(mn); OzRepairBayFit.BoxMax.Add(mx);
            }
            bayShape = OzRepairBayFit.ShapeFrom(key);
            return bayShape;
        }
    }
}
