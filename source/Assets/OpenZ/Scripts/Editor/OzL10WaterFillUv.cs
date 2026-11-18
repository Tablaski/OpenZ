// OpenZ (GPL-3.0)
// refs_owner\owner_30nov_water_channel_shore_sawtooth_steps.png: a darker band inside the water along one
// shore of a narrow channel, its edge running in tile steps and a row of saw teeth).
// CAUSE, read from the scene's meshes: the water is TWO sheets with one material (M_L10_IceWater, OpenZ/WaterV4): the map's own sheet
// WAT_Water (cut along the 2 m tiles of the old water, with the corner triangles of the water-corners cure = the saw teeth) and the round
// 4 filler L10_U2d_WaterFill, which covers the strip between that tile-cut border and the round 3 organic shore line. The filler was built
// with positions and normals ONLY: no UV0 and no tangents, while WAT_Water has both. Everything the water shader reads by UV is read at
// 0,0 on the filler, so the strip is drawn in another tone, and its border with WAT_Water (tile steps and saw teeth) shows in the water.
// CURE at the source, all shores (menu 17, safe twice, also in Play): the filler's own mesh asset gets WAT_Water's planar UV0 (fitted
// from WAT_Water's vertices, world x z) and its tangent. Positions, normals, triangles unchanged. Menu 17b takes them off again.
// ORDER: after ANY run of menu 6d / menu 2 (they build the filler anew without UVs): ... 13, 14, 15, 16, then 17.
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ.EditorTools
{
    public static class OzL10WaterFillUv
    {
        public static bool FillUvOn = true;
        const string Water = "WAT_Water", Fill = "L10_U2d_WaterFill";

        [MenuItem("OpenZ/L10 The Wall/17 Water: the shore filler sheet takes the water's UVs and tangents (kit l10_polish_life)")]
        public static void Menu() => Debug.Log("[OpenZ] L10 water filler UVs (kit l10_polish_life): " + Run());

        [MenuItem("OpenZ/L10 The Wall/17b Water: take the filler sheet's UVs and tangents off again (kit l10_polish_life)")]
        public static void RevertMenu() => Debug.Log("[OpenZ] L10 water filler UVs revert (kit l10_polish_life): " + Revert());

        static MeshFilter Find(string n)
        {
            return Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(f => f.gameObject.name == n && f.sharedMesh);
        }

        // least squares fit of one UV component: val = a * x + b * z + c
        static Vector3 Fit(Vector3[] w, float[] val)
        {
            double sxx = 0, sxz = 0, sx = 0, szz = 0, sz = 0, s1 = 0, sxv = 0, szv = 0, sv = 0;
            for (int i = 0; i < w.Length; i++)
            {
                double x = w[i].x, z = w[i].z, v = val[i];
                sxx += x * x; sxz += x * z; sx += x; szz += z * z; sz += z; s1 += 1; sxv += x * v; szv += z * v; sv += v;
            }
            // solve [sxx sxz sx; sxz szz sz; sx sz s1] [a b c] = [sxv szv sv]
            double det = sxx * (szz * s1 - sz * sz) - sxz * (sxz * s1 - sz * sx) + sx * (sxz * sz - szz * sx);
            if (System.Math.Abs(det) < 1e-9) return Vector3.zero;
            double a = (sxv * (szz * s1 - sz * sz) - sxz * (szv * s1 - sz * sv) + sx * (szv * sz - szz * sv)) / det;
            double b = (sxx * (szv * s1 - sz * sv) - sxv * (sxz * s1 - sz * sx) + sx * (sxz * sv - szv * sx)) / det;
            double c = (sxx * (szz * sv - sz * szv) - sxz * (sxz * sv - szv * sx) + sxv * (sxz * sz - szz * sx)) / det;
            return new Vector3((float)a, (float)b, (float)c);
        }

        public static string Run()
        {
            if (!FillUvOn) return "FillUvOn false: nothing changed";
            var wf = Find(Water); var ff = Find(Fill);
            if (!wf) return "no " + Water; if (!ff) return "no " + Fill;
            var wm = wf.sharedMesh; var fm = ff.sharedMesh;
            if (!wm.HasVertexAttribute(VertexAttribute.TexCoord0)) return Water + " has no UV0";
            var WM = wf.transform.localToWorldMatrix; var wv = wm.vertices; var wuv = wm.uv;
            var w = new Vector3[wv.Length]; var us = new float[wv.Length]; var vs = new float[wv.Length];
            for (int i = 0; i < wv.Length; i++) { w[i] = WM.MultiplyPoint3x4(wv[i]); us[i] = wuv[i].x; vs[i] = wuv[i].y; }
            Vector3 fu = Fit(w, us), fv = Fit(w, vs);
            if (fu == Vector3.zero || fv == Vector3.zero) return "the UV fit failed";
            float err = 0f;
            for (int i = 0; i < w.Length; i += 7) err = Mathf.Max(err, Mathf.Max(Mathf.Abs(fu.x * w[i].x + fu.y * w[i].z + fu.z - us[i]), Mathf.Abs(fv.x * w[i].x + fv.y * w[i].z + fv.z - vs[i])));
            if (err > 0.002f) return $"{Water}'s UV0 is not planar in world x z (worst miss {err:0.0000}): nothing changed";
            var FM = ff.transform.localToWorldMatrix; var fvx = fm.vertices; var uv = new Vector2[fvx.Length];
            for (int i = 0; i < fvx.Length; i++) { var p = FM.MultiplyPoint3x4(fvx[i]); uv[i] = new Vector2(fu.x * p.x + fu.y * p.z + fu.z, fv.x * p.x + fv.y * p.z + fv.z); }
            string tanNote = "no tangents on " + Water;
            Vector4[] tan = null;
            if (wm.HasVertexAttribute(VertexAttribute.Tangent))
            {
                var wt = wm.tangents; var t0 = wt[0]; float spread = 0f;
                for (int i = 0; i < wt.Length; i += 11) spread = Mathf.Max(spread, ((Vector3)wt[i] - (Vector3)t0).magnitude + Mathf.Abs(wt[i].w - t0.w));
                var tw = WM.MultiplyVector(new Vector3(t0.x, t0.y, t0.z)).normalized; var tl = ff.transform.worldToLocalMatrix.MultiplyVector(tw).normalized;
                float wsign = t0.w * Mathf.Sign(WM.determinant) * Mathf.Sign(FM.determinant);
                tan = Enumerable.Repeat(new Vector4(tl.x, tl.y, tl.z, wsign), fvx.Length).ToArray();
                tanNote = $"tangent world ({tw.x:0.00}, {tw.y:0.00}, {tw.z:0.00}) w {wsign:0} (spread over {Water} {spread:0.000})";
            }
            bool had = fm.HasVertexAttribute(VertexAttribute.TexCoord0);
            fm.uv = uv; if (tan != null) fm.tangents = tan;
            EditorUtility.SetDirty(fm); AssetDatabase.SaveAssetIfDirty(fm);
            string ap = AssetDatabase.GetAssetPath(fm);
            return $"{Fill} ({fm.vertexCount} vertices, asset {(string.IsNullOrEmpty(ap) ? "NONE: a scene mesh, save the scene" : ap)}): UV0 {(had ? "written again" : "added")} from {Water} (u = {fu.x:0.000000} x + {fu.y:0.000000} z + {fu.z:0.0000}, v = {fv.x:0.000000} x + {fv.y:0.000000} z + {fv.z:0.0000}, worst miss on {Water} {err:0.00000}); {tanNote}";
        }

        public static string Revert()
        {
            var ff = Find(Fill); if (!ff) return "no " + Fill;
            var fm = ff.sharedMesh; fm.uv = null; fm.tangents = null;
            EditorUtility.SetDirty(fm); AssetDatabase.SaveAssetIfDirty(fm);
            return Fill + ": UV0 and tangents taken off";
        }
    }
}
