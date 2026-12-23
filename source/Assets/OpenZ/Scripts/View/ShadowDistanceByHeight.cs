using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
                 
                                                                                                                                       
                                                                                                                                     
                                                                                                                                   
                                                                                                                                   
                                                                                                                         
                  
    [DefaultExecutionOrder(900)]
    public class ShadowDistanceByHeight : MonoBehaviour
    {
        public static bool On = true;
        public static float Min = 110f, Max = 480f, Margin = 1.08f, Step = 20f;
        public static float Current { get; private set; }
        UniversalRenderPipelineAsset urp; float original = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (!FindFirstObjectByType<ShadowDistanceByHeight>()) { var go = new GameObject("OZ_ShadowDistance"); DontDestroyOnLoad(go); go.AddComponent<ShadowDistanceByHeight>(); } }

        void OnEnable() { urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (urp) original = urp.shadowDistance; }
        void OnDisable() { if (urp && original > 0f) urp.shadowDistance = original; }
        void OnApplicationQuit() => OnDisable();

        void LateUpdate()
        {
            var cam = Camera.main;
            if (!On || !urp || !cam || ZGame.I == null) return;
            float far = 0f; var plane = new Plane(Vector3.up, Vector3.zero);
            foreach (var vp in OzGcCache.ShadowCorners)   // 1.4 speed-up 2 (perf_garbage): the same three points, one array
            {
                var ray = cam.ViewportPointToRay(vp);
                far = Mathf.Max(far, plane.Raycast(ray, out float d) && d > 0f ? d : cam.farClipPlane * 0.3f);
            }
            float want = Mathf.Clamp(far * Margin, Min, Max);
            float snapped = Mathf.Ceil(want / Step) * Step;
            if (Current <= 0f || snapped > Current || snapped < Current - Step * 1.5f) Current = snapped;   // grow at once, shrink with hysteresis
            if (Mathf.Abs(urp.shadowDistance - Current) > 0.5f) urp.shadowDistance = Current;
        }
    }
}
