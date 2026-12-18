using UnityEngine;
using UnityEngine.UI;

namespace OpenZ.Replay
{
    internal sealed class DebugUploadIndicator
    {
        internal const float Width = 288f, Height = 44f;
        const float Inset = 13f;
        readonly RectTransform root, fill;
        readonly OzText counter;
        int confirmed = -1, total = -1, filled = -1;
        Vector2 anchor, position;
        float scale;

        internal DebugUploadIndicator(Transform parent)
        {
            root = Hud.Node("DebugUploadIndicator", parent);
            Hud.Img(root, "Background", OzUi.A(OzUi.GM950, 0.96f)).rectTransform.Fill();
            Hud.Border(root, OzUi.A(OzUi.AmberLo, 0.95f));
            Hud.Label(root, "Sending", "Sending bug reports", 17f, OzUi.Ink)
                .At(Inset, 17f, OzH.L, true, 180f);
            counter = Hud.Label(root, "Confirmed", "", 16f, OzUi.Amber)
                .At(Width - Inset, 17f, OzH.R, true, 80f);
            Hud.Img(root, "Track", OzUi.GM600).rectTransform.TL(Inset, 31f, Width - 2f * Inset, 4f);
            fill = Hud.Img(root, "Progress", OzUi.Amber).rectTransform.TL(Inset, 31f, 0f, 4f);
        }

        internal void Place(Vector2 anchor, Vector2 position, float scale = 1f)
        {
            if (this.anchor == anchor && this.position == position && Mathf.Approximately(this.scale, scale)) return;
            this.anchor = anchor;
            this.position = position;
            this.scale = scale;
            root.Anchor(anchor, new Vector2(0.5f, 1f), position, new Vector2(Width, Height));
            root.localScale = new Vector3(scale, scale, 1f);
        }

        internal void Show((int confirmed, int total, int percent) progress)
        {
            bool visible = progress.total > 0;
            root.gameObject.SetActiveFast(visible);
            if (!visible) return;
            if (confirmed != progress.confirmed || total != progress.total)
            {
                confirmed = progress.confirmed;
                total = progress.total;
                counter.Set($"{confirmed} / {total}");
            }
            int width = Mathf.FloorToInt((Width - 2f * Inset) * Mathf.Clamp01((confirmed + progress.percent * 0.01f) / total));
            if (filled == width) return;
            filled = width;
            fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, filled);
        }

        internal static DebugUploadIndicator CreateMenuOverlay(Transform owner)
        {
            var container = Hud.Node("DebugUploadCanvas", owner);
            var canvas = container.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1100;
            var scaler = container.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(OzLayout.RefW, OzLayout.RefH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            return new DebugUploadIndicator(container);
        }
    }
}
