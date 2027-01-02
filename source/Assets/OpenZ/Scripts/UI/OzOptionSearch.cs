using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{
    // One search controller for both VK tab strips. Navigate to the live controls
    // so compound controls, bindings, sliders and tooltips keep their owners.
    internal sealed class OzOptionSearch
    {
        readonly List<(int Tab, RectTransform Control, string Label, string Text)> entries = new();
        readonly List<int> results = new();
        readonly Action<int> showTab;
        readonly HudButton field, clear;
        readonly OzText caption;
        readonly RectTransform marker;
        Keyboard keyboard;
        string query = "";
        bool focused, replace;
        float eraseAt;
        int current;
        bool navigating;

        internal OzOptionSearch(RectTransform panel, float right, Action<int> show, Action<HudButton, Action> bind)
        {
            showTab = show;
            const float left = 134, clearWidth = 30;
            float width = right - left - clearWidth;
            HudButton Make(string name, string label, float x, float w, Action click)
            {
                var b = HudButton.Make(panel, name, label, new Vector2(w, 30), HudButtonKind.Small, 12, 0);
                b.Rt.Place(new OzRect(x, 8, w, 30));
                b.Priority = 100;
                bind(b, click);
                return b;
            }
            field = Make("SearchSettings", null, left, width, () => Focus(false));
            field.Tooltip = "Search all settings. Enter or F3 moves to the next match. Esc clears the search.";
            caption = Hud.Label(field.Content, "Query", "", 11, OzUi.Ink, .035f, OzStyle.Plain)
                .At(8, 15, OzH.L, true, width - 16);
            clear = Make("ClearSearch", "×", right - clearWidth, clearWidth, Clear);
            clear.Tooltip = "Clear search";
            var img = Hud.Img(panel, "Setting match", OzUi.Amber);
            img.raycastTarget = false;
            marker = img.rectTransform;
            marker.gameObject.SetActive(false);
            Refresh();
        }

        internal void Add(int tab, RectTransform control, string label, string hint = null)
        {
            string section = tab < OzSettingTips.TabNames.Length ? OzSettingTips.TabNames[tab] : "REPLAYS";
            entries.Add((tab, control, label, Fold(section + " " + label + " " + hint)));
        }

        static string Fold(string text)
        {
            var result = new StringBuilder(text.Length);
            bool gap = true;
            foreach (char c in text)
            {
                if (char.IsLetterOrDigit(c)) { result.Append(char.ToUpperInvariant(c)); gap = false; }
                else if (!gap) { result.Append(' '); gap = true; }
            }
            return result.ToString().TrimEnd();
        }

        void Filter()
        {
            results.Clear();
            current = 0;
            string folded = Fold(query);
            if (folded.Length > 0)
            {
                string[] words = folded.Split(' ');
                for (int i = 0; i < entries.Count; i++)
                {
                    var item = entries[i];
                    if (!item.Control || !OzSettingTips.Visible(item.Label)) continue;
                    bool match = true;
                    foreach (var word in words)
                        if (item.Text.IndexOf(word, StringComparison.Ordinal) < 0) { match = false; break; }
                    if (match) results.Add(i);
                }
                // A match in a label takes precedence over a mention in a tooltip.
                results.Sort((a, b) =>
                {
                    int Rank(int i) => Fold(entries[i].Label).Contains(folded) ? 0 : 1;
                    int order = Rank(a).CompareTo(Rank(b));
                    return order != 0 ? order : a.CompareTo(b);
                });
            }
            Move(0);
        }

        void Move(int step)
        {
            marker.gameObject.SetActive(false);
            if (results.Count != 0)
            {
                current = (current + step + results.Count) % results.Count;
                var entry = entries[results[current]];
                navigating = true;
                try { showTab(entry.Tab); }
                finally { navigating = false; }
                marker.SetParent(entry.Control, false);
                marker.anchorMin = new Vector2(0, .5f);
                marker.anchorMax = marker.anchorMin;
                marker.pivot = new Vector2(1, .5f);
                marker.sizeDelta = new Vector2(5, 18);
                marker.anchoredPosition = new Vector2(-3, 0);
                marker.gameObject.SetActive(true);
            }
            Refresh();
        }

        void Focus(bool select)
        {
            focused = true;
            replace = select;
            Refresh();
        }

        void Refresh()
        {
            field.Selected = focused;
            field.Refresh();
            string tail = query.Length > 17 ? "…" + query.Substring(query.Length - 16) : query;
            caption.color = replace && query.Length != 0 ? OzUi.Amber : OzUi.Ink;
            clear.Rt.gameObject.SetActive(query.Length != 0);
            caption.Set(query.Length == 0 ? "Search here" :
                tail + (focused && !replace ? "|" : "") + "   " +
                (results.Count == 0 ? "0" : (current + 1) + "/" + results.Count));
        }

        void Type(char c)
        {
            if (keyboard == null || !field.Rt || !field.Rt.gameObject.activeInHierarchy ||
                keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed || OzConfirm.Blocks ||
                OzControlsTable.Capturing || (!char.IsLetterOrDigit(c) && c != ' ' && c != '-' && c != '.')) return;
            if (replace) query = "";
            if (query.Length >= 48 || (!char.IsLetterOrDigit(c) &&
                (query.Length == 0 || !char.IsLetterOrDigit(query[query.Length - 1])))) return;
            focused = true;
            replace = false;
            query += char.ToUpperInvariant(c);
            Filter();
        }

        internal bool Tick(bool active)
        {
            var kb = active ? Keyboard.current : null;
            if (kb != keyboard)
            {
                if (keyboard != null) keyboard.onTextInput -= Type;
                keyboard = kb;
                if (kb != null) kb.onTextInput += Type;
            }
            if (!active) { Reset(); return false; }
            if (kb == null) return false;
            if (kb.ctrlKey.isPressed && kb.fKey.wasPressedThisFrame) { Focus(true); return true; }
            if (!focused && query.Length == 0) return false;
            if (kb.escapeKey.wasPressedThisFrame) { Reset(); return true; }
            if (kb.backspaceKey.wasPressedThisFrame || kb.backspaceKey.isPressed && Time.unscaledTime >= eraseAt)
            {
                eraseAt = Time.unscaledTime + (kb.backspaceKey.wasPressedThisFrame ? .4f : .06f);
                query = replace || kb.ctrlKey.isPressed || query.Length == 0 ? "" : query.Substring(0, query.Length - 1);
                replace = false;
                Filter();
            }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.f3Key.wasPressedThisFrame)
                Move(kb.shiftKey.isPressed ? -1 : 1);
            else if (kb.pageUpKey.wasPressedThisFrame) Move(-1);
            else if (kb.pageDownKey.wasPressedThisFrame) Move(1);
            return true;
        }

        internal void Reset()
        {
            if (navigating || (!focused && query.Length == 0)) return;
            Clear();
        }

        void Clear()
        {
            focused = replace = false;
            query = "";
            current = 0;
            eraseAt = 0;
            results.Clear();
            if (marker) marker.gameObject.SetActive(false);
            if (field.Rt) Refresh();
        }

        internal void Detach()
        {
            if (keyboard != null) keyboard.onTextInput -= Type;
            keyboard = null;
        }
    }
}
