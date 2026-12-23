using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    // At night, clear gaps in the city's moving fog banks reveal a very dark
    // canal. Keep the existing moon, fog, reflections, ripples and lights.
    // Only the three L20 water surfaces share this temporary material.
    [DefaultExecutionOrder(110)]
    public sealed class OzL20MoonWater : MonoBehaviour
    {
        static readonly string[] Surfaces = { "WAT_Water", "OUT3_SeaWater", "SKIRT" };
        static readonly int Deep = Shader.PropertyToID("_DeepColor");
        static readonly int Mid = Shader.PropertyToID("_MidColor");
        static readonly int Shore = Shader.PropertyToID("_ShallowColor");
        static readonly int Darken = Shader.PropertyToID("_NightDarken");
        static readonly int Desaturate = Shader.PropertyToID("_NightDesaturate");

        readonly MeshRenderer[] water = new MeshRenderer[3];
        Material day, moon;
        float last;
        float strength = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "L20_Z") return;
            var game = ZGame.I;
            if (!game || game.gameObject.scene != scene || game.level != OzCity.Finale ||
                game.GetComponent<OzL20MoonWater>()) return;
            game.gameObject.AddComponent<OzL20MoonWater>();
        }

        void Start()
        {
            if (strength <= 0f) { enabled = false; return; }
            for (int i = 0; i < water.Length; ++i)
            {
                var obj = GameObject.Find(Surfaces[i]);
                var r = obj && obj.scene == gameObject.scene ? obj.GetComponent<MeshRenderer>() : null;
                var m = r ? r.sharedMaterial : null;
                if (!m || !m.shader || m.shader.name != "OpenZ/WaterStylized" ||
                    m.name != "M_Water_L18" || (i != 0 && m != day))
                {
                    Debug.LogWarning("[OpenZ L20 Water] Unexpected surface " + Surfaces[i] + ", leaving the original water intact.");
                    enabled = false;
                    return;
                }
                day = m;
                water[i] = r;
            }
        }

        // Interpolate in linear light. SetColor takes an sRGB colour for these
        // shader properties. No emissive term and no changes to specular peaks.
        void Body(int id, Color target, float t)
        {
            moon.SetColor(id, Color.LerpUnclamped(day.GetColor(id).linear, target.linear, t).gamma);
        }

        void LateUpdate()
        {
            if (!day) return;
            float t = Mathf.Clamp01(NightGrade.NightK);
            if (t == last) return;
            if (t <= 0f) { Restore(); return; }
            if (!moon)
                moon = new Material(day) { name = "L20 Canal moonlight", hideFlags = HideFlags.DontSave };

            float w = strength * t;
            Body(Deep,  new Color(.175f, .231f, .262f), w);
            Body(Mid,   new Color(.206f, .276f, .300f), w);
            Body(Shore, new Color(.267f, .331f, .350f), w);
            moon.SetFloat(Darken, Mathf.LerpUnclamped(day.GetFloat(Darken), .25f, w));
            moon.SetFloat(Desaturate, Mathf.LerpUnclamped(day.GetFloat(Desaturate), .30f, w));
            if (last == 0f)
            {
                foreach (var r in water)
                    if (r && r.sharedMaterial == day) r.sharedMaterial = moon;
            }
            last = t;
        }

        void Restore()
        {
            if (moon)
                foreach (var r in water) if (r && r.sharedMaterial == moon) r.sharedMaterial = day;
            last = 0f;
        }

        void OnDisable() => Restore();

        void OnDestroy()
        {
            Restore();
            if (moon) Destroy(moon);
        }
    }
}
