// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall", kit l10_u2 round 2 (U2b): the switch of the organic shores (Shaders/OzL10Snow.shader
// reads the global _OzL10ShoreOff) and of the north strip's rock-foot debris and drifts (scene root L10_U2b, built by menu
// OpenZ/L10 The Wall/6). The land round the map is bent in the scene itself (menu 6); off for that = menu 4 again.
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
        static void Boot()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
            Apply();
        }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == OzWinter.Scene) Apply();
        }

        /// <summary>Set the shader global and the debris root from the switch (call again after changing On).</summary>
        public static void Apply()
        {
            if (SceneManager.GetActiveScene().name != OzWinter.Scene) return;
            Shader.SetGlobalFloat(IdOff, On ? 0f : 1f);
            var root = GameObject.Find("L10_U2b");
            if (root && root.activeSelf != On) root.SetActive(On);
            OzL10Rim.Apply(On);   // 1.6 kit l10_u2 round 3: flat snow plates hidden, outer rock masses without cast shadow
        }
    }
}
