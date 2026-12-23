using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace OpenZ
{
    internal static class DesertLightingV2
    {
        static DayNight target;
        static Volume grade;
        internal static bool Active => OzDesertStyle.Visible && target;
        internal static void Apply()
        {
            target=Object.FindFirstObjectByType<DayNight>();
            if(!target || !OzDesertStyle.InScene(target)) { target=null; return; }
            var go=OzDesertStyle.Add(new GameObject("Desert V2 lighting"));
            grade=go.AddComponent<Volume>();
            grade.isGlobal=true;
            grade.priority=900;
            grade.sharedProfile=OzDesertStyle.Own(ScriptableObject.CreateInstance<VolumeProfile>());
            var ca=OzDesertStyle.Own(grade.sharedProfile.Add<ColorAdjustments>(false));
            ca.contrast.Override(14); ca.saturation.Override(-9); ca.postExposure.Override(.045f);
            var vignette=OzDesertStyle.Own(grade.sharedProfile.Add<Vignette>(false));
            vignette.intensity.Override(.16f); vignette.smoothness.Override(.36f);
            Refresh();
        }
        internal static void Release() { target=null;grade=null; }
        internal static void Refresh() { if(target)target.RefreshDesertStyle(); }
        internal static float SunOffset(DayNight d,float t) => d==target && Active ? 118f*Day(t) : 0f;
        static float Day(float t) => 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.45f,Mathf.Min(t,1-t)));
        internal static void Shade(DayNight d,float t)
        {
            if(!Active||d!=target||!grade||!d.sun)return;
            float day=Day(t);
            grade.weight=day;
            var sun=d.sun;
            sun.shadowStrength=Mathf.Lerp(sun.shadowStrength,.985f,day);
            sun.intensity*=Mathf.Lerp(1,1.26f,day);
            var shade=Color.Lerp(Color.white,new Color(.93f,.96f,1.02f)*.79f,day);
            RenderSettings.ambientSkyColor*=shade;
            RenderSettings.ambientEquatorColor*=shade;
            RenderSettings.ambientGroundColor*=shade;
        }
    }
}
