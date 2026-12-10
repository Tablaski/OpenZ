using System;
using UnityEngine;

namespace OpenZ
{
    internal static class OzBattleViewCulling
    {
        internal static readonly bool Baseline = Array.Exists(Environment.GetCommandLineArgs(),
            arg => arg.Equals("-oz-view-perf-baseline", StringComparison.OrdinalIgnoreCase));
        internal static long DeferredPoses, ReusedHoverPicks, SkippedRockSectors;

        const float UnitMargin = 25f;
        const float CameraJump = 35f;
        static readonly Plane[] unitPlanes = new Plane[6];
        static Camera[] cameras = new Camera[8];
        static int cameraFrame = -1, cameraCount;
        static int poseFrame = -1, wakeThrough;
        static Camera poseCamera;
        static ZGame poseGame;
        static Vector3 cameraPosition;
        static Quaternion cameraRotation;
        static bool poseCulling;
        static int otherPoseLayers;
        static float poseMargin;

        internal static int GetCameras(out Camera[] buffer)
        {
            int frame = Time.frameCount;
            if (frame != cameraFrame)
            {
                cameraFrame = frame;
                int count = Camera.allCamerasCount;
                if (count > cameras.Length) Array.Resize(ref cameras, Mathf.NextPowerOfTwo(count));
                int previous = cameraCount;
                cameraCount = Camera.GetAllCameras(cameras);
                if (previous > cameraCount) Array.Clear(cameras, cameraCount, previous - cameraCount);
            }
            buffer = cameras;
            return cameraCount;
        }

        static void PreparePoseCulling(ZGame game)
        {
            int frame = Time.frameCount;
            if (poseFrame == frame && poseGame == game) return;
            if (poseGame != game) { poseGame = game; poseCamera = null; }
            poseFrame = frame;
            poseCulling = false;
            if (!game || game.Replay || game.paused || game.World.GameOver || Time.timeScale <= 0f ||
                OzFpsView.On || OpenZEnding.Running || OzUeHooks.Active || NightGrade.NightK > 0.01f) return;
            var camera = Camera.main;
            if (!camera || !camera.isActiveAndEnabled || camera.targetTexture || camera.orthographic ||
                !camera.TryGetComponent<RtsCamera>(out var rig) || !rig.isActiveAndEnabled ||
                camera.transform.forward.y > -0.5f || OzWaterMirror.MayRenderObjectReflections) return;
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            if (camera != poseCamera || (position - cameraPosition).sqrMagnitude > CameraJump * CameraJump ||
                Quaternion.Angle(rotation, cameraRotation) > 15f) wakeThrough = frame + 1;
            poseCamera = camera;
            cameraPosition = position;
            cameraRotation = rotation;
            if (frame <= wakeThrough) return;
            otherPoseLayers = 0;
            int count = GetCameras(out var buffer);
            for (int i = 0; i < count; i++)
            {
                var other = buffer[i];
                if (other && other != camera && other.cameraType == CameraType.Game && other.isActiveAndEnabled)
                    otherPoseLayers |= other.cullingMask;
            }
            var sun = RenderSettings.sun;
            float vertical = sun ? -sun.transform.forward.y : 1f;
            float shadowReach = 6f / Mathf.Max(0.1f, vertical);
            poseMargin = Mathf.Max(UnitMargin, shadowReach);
            GeometryUtility.CalculateFrustumPlanes(camera, unitPlanes);
            poseCulling = true;
        }

        internal static bool CanCullPose(ZGame game, int layer)
        {
            PreparePoseCulling(game);
            return poseCulling && (otherPoseLayers & (1 << layer)) == 0;
        }

        internal static bool UnitOutside(Vector3 drawn, Vector3 simulation)
        {
            // Cover the last drawn pose, the new rules position and surrounding shadows.
            var bounds = new Bounds(drawn, Vector3.zero);
            bounds.Encapsulate(simulation);
            bounds.Expand(2f * poseMargin);
            return !GeometryUtility.TestPlanesAABB(unitPlanes, bounds);
        }
    }
}
