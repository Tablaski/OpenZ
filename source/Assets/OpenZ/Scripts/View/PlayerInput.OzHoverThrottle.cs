// OpenZ (GPL-3.0) - version 1.6 task 1 (deep optimisation), kit perf16_hover: the mouse hover pick (PlayerInput.HoverAt: every object of
// the map and its screen box) costs most while the view moves, and the player scrolls most of the time. While the camera is moving the
// pick is now made on one frame of OzHoverEvery (default 3, about 50 ms at 60 fps) and the frames between keep the last answer.
// WHAT A CLICK PICKS IS NOT CHANGED: the pick is made fresh on every frame on which any mouse button goes down, is held or comes up,
// on which Ctrl / Alt / Shift goes down or up (Ctrl makes a bridge a target), on which the selection changed (a crane or robot
// selection widens the targets), whenever the camera stands still, whenever the last answer was destroyed, is leaving or is a fort (its
// gate-zone parts are frame-stamped) and on the first frame after a pause. View / input only: the rules are untouched.
// Switch: PlayerInput.OzHoverThrottleOn (true = the throttle; false = the pick every frame, exactly as 1.5).
// Test builds only: -ozhover 0|1 sets this switch and the two of View/PlayerInput.HoverSpeed.cs; -ozperfold = all three off.
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{
    public partial class PlayerInput
    {
        /// <summary>true = while the camera moves, the hover pick runs on one frame of <see cref="OzHoverEvery"/>; false = every frame,
        /// exactly as 1.5.</summary>
        public static bool OzHoverThrottleOn = true;
        /// <summary>While the camera moves, at most this many frames share one hover pick (3 = a fresh pick every third frame, about
        /// 50 ms at 60 fps: the cursor follows a scroll without a visible lag).</summary>
        public static int OzHoverEvery = 3;
        /// <summary>Frames on which the pick was skipped since the start (for the checks).</summary>
        public static int OzHoverSkipped;
        /// <summary>Checks (the bench): Stopwatch ticks spent in the hover pass and the frames it ran on, since the start.</summary>
        public static long OzHoverTicks; public static int OzHoverFrames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OzHoverBoot()
        {
            OzHoverThrottleOn = HoverBuildingBoxOn = OutlineCacheOn = true; OzHoverSkipped = HoverBuildingsSkipped = OutlineHits = OutlineMisses = 0;
            if (!OzRelease.IsRelease)
            {
                try
                {
                    var a = Environment.GetCommandLineArgs();
                    for (int i = 0; i < a.Length; i++)
                    {
                        bool old = string.Equals(a[i], "-ozperfold", StringComparison.OrdinalIgnoreCase);
                        if (old || (string.Equals(a[i], "-ozhover", StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length))
                        { bool on = !old && a[i + 1].Trim() != "0"; OzHoverThrottleOn = HoverBuildingBoxOn = OutlineCacheOn = on; }
                    }
                }
                catch { }
            }
            Debug.Log("[OpenZ Perf] hover speed-ups " + (OzHoverThrottleOn ? "on" : "OFF (as 1.5)") + " (throttle every " + OzHoverEvery + " while the view moves, building box, outline cache)");
        }

        Vector3 ozHovCamPos; Quaternion ozHovCamRot; float ozHovCamFov; bool ozHovCamInit;
        int ozHovAge, ozHovSelCount = -1, ozHovLastFrame = -10;

        /// <summary>True = keep last frame's Hover (no pick this frame). Called once a frame from Update, before the pick.</summary>
        bool OzHoverSkip(Mouse mouse, Keyboard kb)
        {
            var c = Cam;
            bool moved = true;
            if (c)
            {
                var t = c.transform;
                Vector3 p = t.position; Quaternion r = t.rotation; float f = c.orthographic ? c.orthographicSize : c.fieldOfView;
                moved = !ozHovCamInit || (p - ozHovCamPos).sqrMagnitude > 1e-6f || Quaternion.Angle(r, ozHovCamRot) > 0.01f || Mathf.Abs(f - ozHovCamFov) > 1e-4f;
                ozHovCamPos = p; ozHovCamRot = r; ozHovCamFov = f; ozHovCamInit = true;
            }
            int frame = Time.frameCount;
            bool gap = frame != ozHovLastFrame + 1;                                   // a pause, a menu or the first frame: pick
            ozHovLastFrame = frame;
            int sel = Selection.Count;
            bool selChanged = sel != ozHovSelCount;
            ozHovSelCount = sel;

            bool skip = OzHoverThrottleOn && c && moved && !gap && !selChanged && ozHovAge + 1 < Mathf.Max(1, OzHoverEvery);
            if (skip && mouse != null && (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame ||
                                          mouse.rightButton.isPressed || mouse.rightButton.wasReleasedThisFrame ||
                                          mouse.middleButton.isPressed || mouse.middleButton.wasReleasedThisFrame)) skip = false;
            if (skip && kb != null && (kb.ctrlKey.wasPressedThisFrame || kb.ctrlKey.wasReleasedThisFrame ||
                                       kb.altKey.wasPressedThisFrame || kb.altKey.wasReleasedThisFrame ||
                                       kb.shiftKey.wasPressedThisFrame || kb.shiftKey.wasReleasedThisFrame)) skip = false;
            var h = Hover;
            if (skip && h != null && (h.Destroyed || h.KillAt >= 0 || h.IsFort)) skip = false;

            if (skip) { ozHovAge++; OzHoverSkipped++; return true; }
            ozHovAge = 0;
            return false;
        }
    }
}
