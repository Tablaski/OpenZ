using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                          
       
                                                                                                                                     
                                                                                                                                          
                                                                                                                                         
                                                                                                                                          
                                                                                                                                         
                                                                                                                                     
                                                                                                                                           
                                                                                                                                     
                                                                                                                                         
                                                                                                       
                                                                                                       
                  
    public partial class PlayerInput
    {
                                                                                                                                                    
        public static bool HoverBuildingBoxOn = true;
                                                                                                                                                        
        public static bool OutlineCacheOn = true;
                                                                                                                                  
        public static int HoverBuildingsSkipped, OutlineHits, OutlineMisses;

        readonly Dictionary<int, (Vector3[] sil, Bounds b)> buildingReach = new Dictionary<int, (Vector3[], Bounds)>();
        readonly Dictionary<int, (Vector3[] sil, int ver, Matrix4x4 l2w, Rect r, bool ok)> outlineRects = new Dictionary<int, (Vector3[], int, Matrix4x4, Rect, bool)>();
        Camera ocCam; Matrix4x4 ocView, ocLens; Rect ocPix; bool ocHull; int ocVer; ZWorld ocWorld;

                                                                                                                                       
                                                                 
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

                                                                                                                                                       
        bool OutlineCached(int id, Vector3[] sil, Camera c, Matrix4x4 l2w, out Rect r, out bool ok)
        {
            int ver = OutlineVersion(c);
            if (outlineRects.TryGetValue(id, out var e) && ReferenceEquals(e.sil, sil) && e.ver == ver && e.l2w.Equals(l2w)) { r = e.r; ok = e.ok; OutlineHits++; return true; }
            r = default; ok = false; OutlineMisses++; return false;
        }

        void OutlineStore(int id, Vector3[] sil, Matrix4x4 l2w, Rect r, bool ok) => outlineRects[id] = (sil, ocVer, l2w, r, ok);
    }
}
