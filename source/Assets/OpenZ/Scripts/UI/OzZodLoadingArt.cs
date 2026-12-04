using UnityEngine;
using UnityEngine.UI;

namespace OpenZ
{
    internal static class OzZodLoadingArt
    {
        internal static Texture2D Load(bool zodOpponent) =>
            zodOpponent ? Resources.Load<Texture2D>("OpenZ/Loading/ZodPortrait4K") : null;

        internal static void Add(RectTransform parent, Texture2D texture)
        {
            var area = Hud.Node("ZOD portrait area", parent).Fill();
            AddFitted(area, texture);
        }

        internal static void AddFitted(RectTransform area, Texture2D texture)
        {
            var portrait = Hud.Node("ZOD artwork", area).gameObject.AddComponent<RawImage>();
            portrait.texture = texture;
            portrait.raycastTarget = false;
            var fit = portrait.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = (float)texture.width / texture.height;
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        }
    }
}
