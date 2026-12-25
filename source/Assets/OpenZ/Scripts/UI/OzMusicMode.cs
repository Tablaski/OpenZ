using System;
using UnityEngine;

namespace OpenZ
{
    /// <summary>Local soundtrack choice; never changes the existing music enable or volume keys.</summary>
    public static class OzAdaptiveMusic
    {
        public const string Preference = "oz_vk_adaptive_music";
        public static bool Enabled => PlayerPrefs.GetInt(Preference, 1) != 0;
        public static void SetEnabled(bool value)
        {
            PlayerPrefs.SetInt(Preference, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    sealed class OzMusicMode
    {
        internal const string Label = "MUSIC MODE";
        internal const string Tip = "MUSIC MODE|Adaptative music follows combat intensity with the Reinstrumented soundtrack for this biome. OpenZ music uses the original music player and its playlists.|";
        readonly HudButton adaptive, original;
        internal HudButton Row { get; }

        internal OzMusicMode(RectTransform panel, float width, Action<HudButton, Action> bind, Action<string> play)
        {
            Row = HudButton.Make(panel, "MusicMode", null, new Vector2(width, OzLayout.OptToggleH), HudButtonKind.Small);
            Row.Tooltip = Tip;
            Row.Priority = 100;
            Hud.Label(Row.Content, "Label", Label, OzLayout.OptRowText, OzUi.Ink, 0.1f, OzStyle.Plain)
                .At(16, OzLayout.OptToggleH * .5f, OzH.L, true, width - 288f);
            OzForkOptions.Highlight(Row, Label);
            adaptive = Button("Adaptative music", width - 272f, 148f, true);
            original = Button("OpenZ music", width - 122f, 110f, false);
            Refresh();

            HudButton Button(string text, float x, float size, bool value)
            {
                var button = HudButton.Make(Row.Rt, text, text, new Vector2(size, 22f), HudButtonKind.Small, 11f, .03f);
                button.Rt.anchorMin = Vector2.zero;
                button.Rt.anchorMax = Vector2.up;
                button.Rt.offsetMin = new Vector2(x, 5f);
                button.Rt.offsetMax = new Vector2(x + size, -5f);
                button.Priority = 101;
                button.LabelColor = OzForkOptions.Accent;
                button.SelectedColor = OzForkOptions.Accent;
                button.SelectedLabelColor = OzForkOptions.Accent;
                button.Tooltip = Tip;
                bind(button, () =>
                {
                    if (value == OzAdaptiveMusic.Enabled) return;
                    OzAdaptiveMusic.SetEnabled(value);
                    Refresh();
                    play(value ? "ui_toggle_on" : "ui_toggle_off");
                });
                return button;
            }
        }

        internal void Refresh()
        {
            adaptive.Selected = OzAdaptiveMusic.Enabled;
            original.Selected = !adaptive.Selected;
            adaptive.Refresh();
            original.Refresh();
        }
    }
}
