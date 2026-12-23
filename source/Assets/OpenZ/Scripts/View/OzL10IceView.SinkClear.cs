using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                            
                                                                                                                                              
                                                                                                                                               
                                                                                                                                             
                                                             
                                                                                         
                  
    public sealed partial class OzL10IceView
    {
                                                                                                                                                     
                                                                                                                                                                               
        public static bool SinkClear = false;                                                                                                                                                                                                                                                                                       
        /// <summary>TUNING 1, how see-through: the share of the water's opacity taken away over a hull right under the surface (0 = as before).</summary>
        public static float SinkSee = 0.65f;
        /// <summary>TUNING 2a, how deep it is seen: metres under the surface at which the hull shows 1 / e (37 %) as well as right under it.</summary>
        public static float SinkDepthM = 1.2f;
        /// <summary>TUNING 2b, how wide: the place's radius = the hull's half length x this + 0.5 m (clear to 45 % of it, soft to none at it).</summary>
        public static float SinkWidth = 1.0f;
        /// <summary>TUNING 3, fade time: seconds the place fades out after the hull is put away (it fades in over 0.4 s).</summary>
        public static float SinkFadeS = 2.5f;
        /// <summary>The share of the hole's dark well that clears over the hull (0 = the well as before).</summary>
        public static float SinkWellClear = 0.9f;
                                                                                                                         
        public static int SinkClearPeak, SinkClearFrames;
                                                                                                                                               
                                                                    
        public static float SinkClearLastR, SinkClearLastCap;

        const int SinkSlots = 4;
        sealed class SinkSlot
        {
            public SinkFx s; public float r, w, reach, cap; public Vector2 xz; public bool live;
            public readonly List<Renderer> rend = new List<Renderer>();   // the hull's drawn meshes (filled at the sinking's start; the list is reused)
        }
        readonly SinkSlot[] sinkSlots = { new SinkSlot(), new SinkSlot(), new SinkSlot(), new SinkSlot() };
        readonly Vector4[] sinkPts = new Vector4[SinkSlots];
        readonly Vector4[] sinkHull = new Vector4[SinkSlots];   // x = the depth (m under the water line) down to which the place lets anything show (the hull's lowest drawn point + 0.3 m)
        static readonly List<Renderer> sinkRend = new List<Renderer>();
        static readonly int IdSinkPts = Shader.PropertyToID("_OzL10SinkPts"), IdSinkN = Shader.PropertyToID("_OzL10SinkN"), IdSinkLook = Shader.PropertyToID("_OzL10SinkLook"),
            IdSinkHull = Shader.PropertyToID("_OzL10SinkHull");
        bool sinkLooked, sinkOn; int sinkLastN = -1;

        /// <summary>Once a frame from LateUpdate, after the sinking hulls are placed.</summary>
        void SinkClearStep()
        {
            if (!sinkLooked)
            {
                sinkLooked = true; sinkOn = SinkClear && fx; SinkClearPeak = 0; SinkClearFrames = 0; SinkClearLastR = 0f; SinkClearLastCap = 0f;
                Shader.SetGlobalFloat(IdSinkN, 0f); sinkLastN = 0;
                Debug.Log(sinkOn
                    ? $"[OpenZ] L10 sink clear: on (see {SinkSee:F2}, depth {SinkDepthM:F2} m, width x{SinkWidth:F2}, fade {SinkFadeS:F1} s, well {SinkWellClear:F2})"
                    : $"[OpenZ] L10 sink clear: off ({(SinkClear ? "ford look off" : "switch")})");
            }
            if (!sinkOn) return;
            float dt = Time.deltaTime;
            for (int k = 0; k < SinkSlots; k++) sinkSlots[k].live = false;
            for (int i = 0; i < fxSinkers.Count; i++)
            {
                var s = fxSinkers[i];
                if (s == null || !s.t || !s.v) continue;
                int k = SinkSlotOf(s);
                if (k < 0) { k = SinkSlotFree(); if (k < 0) continue; SinkSlotStart(sinkSlots[k], s); }
                var slot = sinkSlots[k];
                slot.live = true;
                var p = s.t.position; slot.xz = new Vector2(p.x, p.z);
                // nothing deeper than the hull's lowest drawn point + 0.3 m shows (a river bed under the cut ground stays hidden); kept as it
                // is while the place fades out after the hull is put away
                slot.cap = Mathf.Clamp(iceY - SinkLowest(slot, p.y) + 0.3f, 0.3f, 20f); SinkClearLastCap = slot.cap;
            }
            int n = 0;
            for (int k = 0; k < SinkSlots; k++)
            {
                var slot = sinkSlots[k];
                if (slot.s == null && slot.w <= 0f) continue;
                slot.w = slot.live ? Mathf.MoveTowards(slot.w, 1f, dt / 0.4f) : Mathf.MoveTowards(slot.w, 0f, dt / Mathf.Max(0.05f, SinkFadeS));
                if (!slot.live && slot.w <= 0f) { slot.s = null; slot.rend.Clear(); continue; }
                sinkHull[n] = new Vector4(slot.cap, 0f, 0f, 0f);
                sinkPts[n++] = new Vector4(slot.xz.x, slot.xz.y, slot.r, slot.w);
            }
            for (int k = n; k < SinkSlots; k++) { sinkPts[k] = Vector4.zero; sinkHull[k] = Vector4.zero; }
            if (n > 0)
            {
                Shader.SetGlobalVectorArray(IdSinkPts, sinkPts);
                Shader.SetGlobalVectorArray(IdSinkHull, sinkHull);
                Shader.SetGlobalVector(IdSinkLook, new Vector4(Mathf.Clamp01(SinkSee), Mathf.Max(0.05f, SinkDepthM), iceY, Mathf.Clamp01(SinkWellClear)));
                SinkClearFrames++; if (n > SinkClearPeak) SinkClearPeak = n;
            }
            if (n != sinkLastN) { Shader.SetGlobalFloat(IdSinkN, n); sinkLastN = n; }
        }

        int SinkSlotOf(SinkFx s)
        {
            for (int k = 0; k < SinkSlots; k++) if (sinkSlots[k].s == s) return k;
            return -1;
        }

        /// <summary>A free place; all four taken: the one fading out furthest (a live one is never taken).</summary>
        int SinkSlotFree()
        {
            int best = -1; float bw = 2f;
            for (int k = 0; k < SinkSlots; k++)
            {
                var slot = sinkSlots[k];
                if (slot.s == null && slot.w <= 0f) return k;
                if (!slot.live && slot.w < bw && !fxSinkers.Contains(slot.s)) { bw = slot.w; best = k; }
            }
            return best;
        }

        /// <summary>The lowest point (world y) of the hull's drawn meshes now; with none left, the pivot minus its reach.</summary>
        static float SinkLowest(SinkSlot slot, float pivotY)
        {
            float lo = float.MaxValue;
            for (int i = 0; i < slot.rend.Count; i++)
            {
                var r = slot.rend[i];
                if (!r || !r.enabled) continue;
                float y = r.bounds.min.y; if (y < lo) lo = y;
            }
            return lo == float.MaxValue ? pivotY - slot.reach : lo;
        }

        /// <summary>A new place: its radius and the hull's reach from its pivot (any turn) from the hull's drawn size, and the list of its
        /// drawn meshes (measured once, at the sinking's first frame).</summary>
        void SinkSlotStart(SinkSlot slot, SinkFx s)
        {
            slot.s = s; slot.w = 0f; slot.rend.Clear();
            float half = 1.5f, reach = 3f; bool any = false; Bounds b = default;
            s.v.GetComponentsInChildren(false, sinkRend);
            for (int i = 0; i < sinkRend.Count; i++)
            {
                var r = sinkRend[i];
                if (!r || !r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                slot.rend.Add(r);
            }
            sinkRend.Clear();
            if (any) { half = Mathf.Max(b.extents.x, b.extents.z); reach = Vector3.Distance(b.center, s.t.position) + b.extents.magnitude; }
            slot.r = Mathf.Clamp(half * Mathf.Max(0.1f, SinkWidth) + 0.5f, 1.2f, 7f); SinkClearLastR = slot.r;
            slot.reach = Mathf.Clamp(reach, 1f, 12f);
            slot.cap = Mathf.Clamp(iceY - SinkLowest(slot, s.t.position.y) + 0.3f, 0.3f, 20f);
        }

        /// <summary>From OnDestroy: no place left behind for the next level.</summary>
        void SinkClearOff()
        {
            if (sinkOn || sinkLastN > 0) Shader.SetGlobalFloat(IdSinkN, 0f);
            sinkLastN = 0;
        }
    }
}
