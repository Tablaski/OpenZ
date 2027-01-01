using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ
{
    internal static class OzNightUnitGamma
    {
        internal const string Label = "NIGHT UNIT GAMMA";
        internal const string LegacyPreference = "oz_vk_night_unit_gamma";
        internal const string Preference = "oz_vk_night_unit_gamma_value";
        internal const string Tip = Label + "|Adjust unit brightness at night. 1.00 keeps the original lighting.|";
        const int Minimum = 100, Maximum = 160;
        static readonly int GammaId = Shader.PropertyToID("_OzNightUnitGammaLift");

        static int Read()
        {
            int legacy = PlayerPrefs.GetInt(LegacyPreference) switch
            {
                1 => 125,
                2 => 160,
                3 => 140,
                _ => Minimum,
            };
            float saved = PlayerPrefs.GetFloat(Preference, legacy / 100f);
            return float.IsNaN(saved) ? legacy : Mathf.RoundToInt(Mathf.Clamp(saved, 1f, 1.60f) * 100f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplySaved() => Apply(Read());

        static void Apply(int value) => Shader.SetGlobalFloat(GammaId, 1f - 100f / value);

        internal sealed class Slider
        {
            const float ThumbWidth = 12f;
            readonly RectTransform track, thumb, fill;
            readonly OzText valueText;
            int value;
            bool dragging, dirty;

            internal HudButton Row { get; }

            internal Slider(RectTransform panel, float width)
            {
                const float trackStart = 168f, valueWidth = 52f, right = 12f, gap = 12f, trackHeight = 6f;
                float trackWidth = width - trackStart - valueWidth - right - gap;
                Row = HudButton.Make(panel, "NightUnitGamma", null, new Vector2(width, OzLayout.OptToggleH), HudButtonKind.Small);
                Row.Priority = 100;
                Row.Tooltip = Tip;
                Hud.Label(Row.Content, "Label", Label, OzLayout.OptRowText, OzUi.Ink, 0.1f, OzStyle.Plain)
                    .FillParent(OzH.L, 16f, 0f, width - trackStart + gap, 0f, width);
                OzForkOptions.Highlight(Row, Label);
                valueText = Hud.Label(Row.Content, "Value", "", OzLayout.OptRowText, OzForkOptions.Accent, 0f, OzStyle.Plain)
                    .FillParent(OzH.R, width - right - valueWidth, 0f, right, 0f, width);

                track = Hud.Node("GammaTrack", Row.Content);
                track.anchorMin = track.anchorMax = new Vector2(0f, 0.5f);
                track.pivot = new Vector2(0f, 0.5f);
                track.anchoredPosition = new Vector2(trackStart, 0f);
                track.sizeDelta = new Vector2(trackWidth, trackHeight);
                var background = Hud.Kit(track, "Bg", "Bars/bar_track", new OzRect(0, 0, trackWidth, trackHeight), null);
                background.rectTransform.Fill();
                if (!OzKit.Available) background.color = OzUi.GM950;
                fill = Hud.Img(track, "Fill", OzForkOptions.Accent).rectTransform;
                fill.Fill();
                thumb = Hud.Kit(track, "Thumb", "Buttons/slider_thumb", new OzRect(0, 0, ThumbWidth, 12f),
                    OzForkOptions.Accent, Image.Type.Simple).rectTransform;
                thumb.anchorMin = thumb.anchorMax = new Vector2(0f, 0.5f);
                thumb.pivot = new Vector2(0.5f, 0.5f);
                Refresh();
            }

            internal void Refresh()
            {
                value = Read();
                UpdateDisplay();
            }

            internal void ReadPointer(Mouse mouse, bool available)
            {
                if (!available || mouse == null)
                {
                    FinishDrag();
                    return;
                }
                UpdatePointer(mouse.position.ReadValue(), mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed);
            }

            void UpdatePointer(Vector2 point, bool pressed, bool held)
            {
                if (!Row.Alive || !held)
                {
                    FinishDrag();
                    return;
                }
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(track, point, null, out var local)) return;
                Rect bounds = track.rect;
                if (!dragging)
                {
                    if (!pressed ||
                        !RectTransformUtility.RectangleContainsScreenPoint(Row.Rt, point) ||
                        local.x < bounds.xMin - ThumbWidth || local.x > bounds.xMax + ThumbWidth) return;
                    dragging = true;
                }

                int next = Mathf.RoundToInt(Mathf.Lerp(Minimum, Maximum, Mathf.InverseLerp(bounds.xMin, bounds.xMax, local.x)));
                if (next == value) return;
                value = next;
                PlayerPrefs.SetFloat(Preference, value / 100f);
                Apply(value);
                dirty = true;
                UpdateDisplay();
            }

            internal void FinishDrag()
            {
                dragging = false;
                if (!dirty) return;
                PlayerPrefs.Save();
                dirty = false;
            }

            void UpdateDisplay()
            {
                float position = Mathf.InverseLerp(Minimum, Maximum, value);
                fill.anchorMax = new Vector2(position, 1f);
                thumb.anchoredPosition = new Vector2(track.rect.width * position, 0f);
                valueText.Set((value / 100f).ToString("F2", CultureInfo.InvariantCulture));
            }
        }
    }
}
