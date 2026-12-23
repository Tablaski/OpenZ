                                                                                                                                           
                                                                                                                           
                                                                                                                   
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    public static class OzL10Shores
    {
        /// <summary>On (default): level 10's shores follow the new rounded, wandering water line and the north strip has its debris and
        /// drifts. Off: the environment kit's shore line and no debris, as after step U3.</summary>
        public static bool On = true;
        static readonly int IdOff = Shader.PropertyToID("_OzL10ShoreOff");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Apply(); }
        static void Loaded(Scene s, LoadSceneMode m) => Apply();

        /// <summary>Set the shader global and the debris root from the switch (call again after changing On).</summary>
        public static void Apply()
        {
            Shader.SetGlobalFloat(IdOff, On ? 0f : 1f);
            var root = GameObject.Find("L10_U2b");
            if (root && root.activeSelf != On) root.SetActive(On);
            OzL10Rim.Apply(On);   // 1.6 kit l10_u2 round 3: flat snow plates hidden, outer rock masses without cast shadow
        }
    }
}
