using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                        
                                                                                                                                       
                                                                                                                                       
                                                                                                                                     
                                                                                                                                    
                                                                                                                                    
                                                                                                                                   
                                                                                                              
                                                                                                                                       
                                                                                                                                         
                                                                                                                                           
                                                                                                                                            
                                                                                                                                      
                                                                                               
                  
    public static class WreckGroundRest
    {
        public static bool Enabled = true;
        /// <summary>A hull box corner this far under the ground is still lying on it (the box is 0.9 x the drawn hull).</summary>
        public static float SinkTolM = 0.12f;
        /// <summary>A resting wreck piece is lifted when more than this and more than half of its height is in the ground.</summary>
        public static float PieceMinM = 0.3f, PieceShare = 0.5f, PieceKeepM = 0.03f;
        /// <summary>A lift deeper than this is only made when the hull's middle is under its ground too (else a corner reaches under a cliff).</summary>
        public static float CliffM = 2f;
        static readonly Vector3[] corners = new Vector3[8];
        /// <summary>The Unit editor's ground box depth (m).</summary>
        public static float PlaygroundDepthM = 12f;

                                                                                                                                                   
        public static int HullsLifted, PiecesLifted, GroundDeepened;
        public static float DeepestHullM;

        /// <summary>WreckContact's freeze: the flipped wreck `root` with its hull box (OZ_WreckHull) lies on the ground, not in it.</summary>
        internal static float LiftDistance(Transform root, BoxCollider hull)
        {
            var g = ZGame.I;
            if (!Enabled || !root || !hull || !g) return 0f;
            if (OzWaterLanding.InWater(root)) return 0f;                                                     // the water rule holds it partly under the surface
            var t = hull.transform; var c = hull.center; var e = hull.size * 0.5f;
            for (int i = 0; i < 8; i++) corners[i] = t.TransformPoint(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
            System.Array.Sort(corners, (a, b) => a.y.CompareTo(b.y));
            float deep = float.MinValue;
            for (int i = 0; i < 4; i++) deep = Mathf.Max(deep, g.GroundY(corners[i].x, corners[i].z) - corners[i].y);   // its 4 lowest corners: the side it lies on
            if (deep <= SinkTolM) return 0f;
            var mid = t.TransformPoint(c);
            if (deep > CliffM && mid.y > g.GroundY(mid.x, mid.z)) return 0f;                                // a corner under a cliff or wall beside it, the hull itself above its ground: not sunk
            return deep;
        }

        public static void Lift(Transform root, BoxCollider hull)
        {
            float deep = LiftDistance(root, hull);
            if (deep <= 0f) return;
            root.position += Vector3.up * deep;
            HullsLifted++; DeepestHullM = Mathf.Max(DeepestHullM, deep);
        }

        /// <summary>DebrisAudit's settle guard: a resting vehicle wreck piece (bounds b, ground gy under its middle) deep in the ground is
        /// lifted to lie on it. True = it was lifted.</summary>
        public static bool LiftPiece(Rigidbody rb, Bounds b, float gy)
        {
            if (!Enabled || !rb) return false;
            var wp = rb.GetComponent<WreckPieces>(); if (!wp || wp.Fading) return false;                // vehicle wreck pieces only; one sinking away on purpose is left alone
            if (OzWaterLanding.InWater(rb.transform)) return false;
            float deep = gy - b.min.y;
            if (deep <= PieceMinM || deep <= b.size.y * PieceShare) return false;
            rb.transform.position += Vector3.up * (deep - PieceKeepM);
            if (!rb.isKinematic) rb.WakeUp();
            PiecesLifted++;
            return true;
        }

        /// <summary>OzUnitEditor.Awake: the playground's ground box (COL_Terrain, 1 m deep in the scene) deeper, its top where it was.</summary>
        public static void DeepenPlaygroundGround()
        {
            if (!Enabled) return;
            var col = GameObject.Find("COL_Terrain");
            if (!col || !col.TryGetComponent<BoxCollider>(out var bc) || bc.size.y >= PlaygroundDepthM) return;
            float top = bc.center.y + bc.size.y * 0.5f;
            bc.size = new Vector3(bc.size.x, PlaygroundDepthM, bc.size.z);
            bc.center = new Vector3(bc.center.x, top - PlaygroundDepthM * 0.5f, bc.center.z);
            GroundDeepened++;
        }
    }
}
