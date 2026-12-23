
// OpenZ (GPL-3.0) - version 1.6, kit l10_shuttle_prints (6 Dec 2026). View only: no rule reads this file.
// A NEW part of the playable shuttle's class: nothing of the ship's own pose, legs, flight, look or sounds is changed here. It only lets
// the prints' watcher (View/OzShuttleSnowPrints.cs) READ two things that are private to the class: where each pad stands on the ground
// now (the visible suspension's planted foot, else the model's pad), and the shape of each pad's sole as the model has it (the leg's own
// mesh in its rest pose, the vertices within PrintSoleBandM of the lowest one, seen from above).
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzPlayableShuttle
    {
        /// <summary>Kit l10_shuttle_prints: the sole is every vertex of the foot this far (m) over its lowest one (the pad's disc and its
        /// bevel; the collar and the strut start higher).</summary>
        public static float PrintSoleBandM = 0.22f;

        /// <summary>Kit l10_shuttle_prints: a stage copy (the briefing's ship of round 3: no rules object). The prints never come from it.</summary>
        internal bool PrintStageShip => stageShip;

        /// <summary>Kit l10_shuttle_prints: pad i's sole middle where it is drawn now (world; on the planted foot when the visible suspension
        /// is fitted, else on the model's pad under the root).</summary>
        internal Vector3 PrintPadWorld(int i)
        {
            if (i < 0 || i > 3) return transform.position;
            if (susRig != null && susRig[i] != null && susRig[i].leg) return susRig[i].leg.TransformPoint(susRig[i].padLocal);
            return transform.TransformPoint(new Vector3(PadSoles[i].x, 0f, PadSoles[i].z));
        }

        /// <summary>Kit l10_shuttle_prints: the model's pad i sole middle in the root's space (y 0).</summary>
        internal static Vector3 PrintPadRoot(int i) => i >= 0 && i < 4 ? new Vector3(PadSoles[i].x, 0f, PadSoles[i].z) : Vector3.zero;

        /// <summary>Kit l10_shuttle_prints: the points of pad i's sole seen from above, in the root's x / z (metres) relative to
        /// <see cref="PrintPadRoot"/>, taken from the leg's own mesh in its rest pose (so the legs' fold or a spring cannot bend the measure).
        /// False (pts empty) when the leg or a readable mesh is missing.</summary>
        internal bool PrintSole(int i, List<Vector2> pts)
        {
            pts.Clear();
            if (i < 0 || i > 3 || !legs[i] || !legs[i].parent) return false;
            var lg = legs[i]; var mf = lg.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) return false;
            var rr = susRig != null && susRig[i] != null ? susRig[i].restRot : legRotSet ? legRestRot[i] : lg.localRotation;
            var toRoot = transform.worldToLocalMatrix * lg.parent.localToWorldMatrix * Matrix4x4.TRS(legRest[i], rr, lg.localScale);
            var vs = mf.sharedMesh.vertices;
            float minY = float.MaxValue;
            for (int k = 0; k < vs.Length; k++) minY = Mathf.Min(minY, toRoot.MultiplyPoint3x4(vs[k]).y);
            if (minY > 0.6f || minY < -0.6f) return false;                                                // not a foot on the ground plane
            float top = minY + PrintSoleBandM; var c = PadSoles[i];
            for (int k = 0; k < vs.Length; k++)
            {
                var p = toRoot.MultiplyPoint3x4(vs[k]);
                if (p.y <= top) pts.Add(new Vector2(p.x - c.x, p.z - c.z));
            }
            return pts.Count >= 3;
        }
    }
}
