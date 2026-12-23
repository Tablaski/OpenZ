                                                                                                                                   
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                                
                                                                                                                                              
                                                                                                                                           
                                                                                                                                              
                                                                                                                                            
                                                                                                                                                
                                                                                                                                              
                                                                                                  
                                                                                                                                     
                  
    [DisallowMultipleComponent]
    public sealed class OzUePauseLook : MonoBehaviour
    {
        public const string VolumeName = "OZ_UePause";
        const int VolumePriority = 54;                                                                   // = OzTacticalPause's (under the pause menu's 55)

        public static OzUePauseLook I { get; private set; }
        /// <summary>Checks: the pauses and resumes the look followed since the editor opened.</summary>
        public static int PauseIns, PauseOuts;

        float k; bool pausedShown; OzPost post;

        /// <summary>0 = running, 1 = paused (the ease's own value, before the SmoothStep).</summary>
        public static float Amount => I ? I.k : 0f;
        /// <summary>The volume's weight now (0 = no look).</summary>
        public static float Weight => I && I.post != null ? I.post.Weight : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { I = null; PauseIns = PauseOuts = 0; }

        void Awake() { I = this; PauseIns = PauseOuts = 0; }

        void Update()
        {
            bool paused = !OzUeControls.Playing;
            if (paused != pausedShown) { pausedShown = paused; if (paused) PauseIns++; else PauseOuts++; }
            float d = OzTacticalPause.EaseSec > 0.001f ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) / OzTacticalPause.EaseSec : 1f;
            k = paused ? Mathf.Min(1f, k + d) : Mathf.Max(0f, k - d);
            float w = Mathf.SmoothStep(0f, 1f, k);
            if (w <= 0.0001f) { if (post != null) post.Weight = 0f; return; }
            post ??= new OzPost(VolumeName, OzTacticalPause.VignetteSaturation, OzTacticalPause.VignetteExposure, OzTacticalPause.VignetteIntensity, VolumePriority);
            post.Weight = w;
        }

        void OnDestroy()
        {
            post?.Destroy(); post = null;
            if (I == this) I = null;
        }

                                                                                                                                               
                                                                                                                                           
                                                                                                                                         
                                               
        public static bool BaseGrade(VolumeStack into, Transform trigger, LayerMask mask)
        {
            if (!I || I.post == null || into == null) return false;
            float w = I.post.Weight; if (w <= 0f) return false;
            I.post.Weight = 0f;
            try { VolumeManager.instance.Update(into, trigger, mask); }
            finally { I.post.Weight = w; }
            return true;
        }

        /// <summary>One line for the checks.</summary>
        public static string Report() =>
            $"ue pause look: {(I ? "present" : "absent")}, playing {OzUeControls.Playing}, amount {Amount:0.00}, weight {Weight:0.00}, pauses {PauseIns}, resumes {PauseOuts}, " +
            $"look {OzTacticalPause.VignetteIntensity:0.##} / {OzTacticalPause.VignetteSaturation:0.#} / {OzTacticalPause.VignetteExposure:0.##} over {OzTacticalPause.EaseSec:0.##} s";
    }
}
