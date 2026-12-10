using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    static class OzL10Rendering
    {
        const string WinterKeyword = "OZ_L10_WINTER";
        const string ScenePath = "Assets/OpenZ/Scenes/L10_TheWall.unity";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.activeSceneChanged -= ActiveSceneChanged;
            SceneManager.activeSceneChanged += ActiveSceneChanged;
            Apply(SceneManager.GetActiveScene());
        }

        static void ActiveSceneChanged(Scene previous, Scene current) => Apply(current);

        static void Apply(Scene scene)
        {
            if (scene.path == ScenePath) Shader.EnableKeyword(WinterKeyword);
            else Shader.DisableKeyword(WinterKeyword);
        }
    }
}
