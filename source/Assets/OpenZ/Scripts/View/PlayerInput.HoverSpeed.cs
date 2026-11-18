using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// OpenZ 1.6 task 1 (deep optimisation), kit perf16_hover. Two cures of the mouse hover pass, each behind one switch:
    ///
    ///  1. <see cref="HoverBuildingBoxOn"/>: the hover pre-cull (View/PlayerInput.HoverCull.cs) asked EVERY building for its outline
    ///     rectangle every frame (silhouette points projected), wherever the pointer was. Now a building whose model is measured is first
    ///     tested against a box that holds every point its rectangle is made of (the silhouette points' own box, or the model box on the
    ///     box path), projected once with interval arithmetic (OffScreenBox, the same conservative test the units use). Skipped only when
    ///     the whole box is in front of the camera and the pointer is outside its screen reach plus the margin; then MeshRect would have
    ///     returned a rectangle inside that reach (all points in front: ok), which cannot hold the pointer, so the hovered object is
    ///     unchanged. The HUD readers (brackets, bars, production window) still call MeshRect themselves and get the exact same rectangle.
    ///  2. <see cref="OutlineCacheOn"/>: MeshRect's building rectangle (silhouette projection) is kept while the camera (view, lens,
    ///     pixel rect), the building's matrix, its silhouette array and OzSilhouetteHull.On are all bit-equal to the last time; then the
    ///     stored rectangle is the one the projection would give again (same inputs, same arithmetic).
    /// Both false: 1.5's code path exactly. View only: no rule, no picture, no cursor or click change.
    /// </summary>
    public partial class PlayerInput
    {
        /// <summary>On (default): buildings far from the pointer are skipped by the hover pre-cull. Off: every building asked, as before.</summary>
        public static bool HoverBuildingBoxOn = true;
        /// <summary>On (default): a building's outline rectangle is reused while camera and building stand still. Off: projected every frame.</summary>
        public static bool OutlineCacheOn = true;
        /// <summary>Checks: buildings skipped by cure 1; outline rectangles reused / projected by cure 2 (since start).</summary>
        public static int HoverBuildingsSkipped, OutlineHits, OutlineMisses;

        readonly Dictionary<int, (Vector3[] sil, Bounds b)> buildingReach = new Dictionary<int, (Vector3[], Bounds)>();
        readonly Dictionary<int, (Vector3[] sil, int ver, Matrix4x4 l2w, Rect r, bool ok)> outlineRects = new Dictionary<int, (Vector3[], int, Matrix4x4, Rect, bool)>();
        Camera ocCam; Matrix4x4 ocView, ocLens; Rect ocPix; bool ocHull; int ocVer; ZWorld ocWorld;

        /// <summary>Cure 1: true = this building's MeshRect cannot hold mp (skip it). Not measured yet, a shuttle, or any part near or
        /// behind the camera: false (asked as before).</summary>
        bool BuildingFar(ZObject o, Vector2 mp)
        {
            if (o.IsShuttle || !meshBox.TryGetValue(o.Id, out var mb) || !mb.t) return false;
            meshPts.TryGetValue(o.Id, out var sil);
            Bounds b;
            if (sil == null || sil.Length == 0) b = mb.local;                                                  // MeshRect's box path: the 8 corners of this box
            else if (buildingReach.TryGetValue(o.Id, out var e) && ReferenceEquals(e.sil, sil)) b = e.b;
            else
            {
                b = new Bounds(sil[0], Vector3.zero);
                for (int i = 1; i < sil.Length; i++) b.Encapsulate(sil[i]);
                buildingReach[o.Id] = (sil, b);
            }
            Matrix4x4 l2w = mb.t.localToWorldMatrix; Vector3 x = b.extents;                                    // = OzPlayableShuttle.FrameL2W for a non-shuttle
            bool skip = OffScreenBox(l2w.MultiplyPoint3x4(b.center), (Vector3)l2w.GetColumn(0) * x.x, (Vector3)l2w.GetColumn(1) * x.y, (Vector3)l2w.GetColumn(2) * x.z, mp);
            if (skip) HoverBuildingsSkipped++;
            return skip;
        }

        /// <summary>Cure 2: the camera state's version (bumped when view, lens, pixel rect, camera, hull switch or world differ).</summary>
        int OutlineVersion(Camera c)
        {
            if (ocWorld != W) { outlineRects.Clear(); buildingReach.Clear(); ocWorld = W; ocVer++; }
            Matrix4x4 v = c.worldToCameraMatrix, p = c.projectionMatrix; Rect px = c.pixelRect; bool hull = OzSilhouetteHull.On;
            if (c != ocCam || hull != ocHull || !v.Equals(ocView) || !p.Equals(ocLens) || px != ocPix) { ocCam = c; ocView = v; ocLens = p; ocPix = px; ocHull = hull; ocVer++; }
            return ocVer;
        }

        /// <summary>Cure 2: the stored rectangle when every input is bit-equal; false = project as before (then <see cref="OutlineStore"/>).</summary>
        bool OutlineCached(int id, Vector3[] sil, Camera c, Matrix4x4 l2w, out Rect r, out bool ok)
        {
            int ver = OutlineVersion(c);
            if (outlineRects.TryGetValue(id, out var e) && ReferenceEquals(e.sil, sil) && e.ver == ver && e.l2w.Equals(l2w)) { r = e.r; ok = e.ok; OutlineHits++; return true; }
            r = default; ok = false; OutlineMisses++; return false;
        }

        void OutlineStore(int id, Vector3[] sil, Matrix4x4 l2w, Rect r, bool ok) => outlineRects[id] = (sil, ocVer, l2w, r, ok);
    }
}
