using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenZ.Replay;
using UnityEngine;
using UnityEngine.UI;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        enum LibraryColumn { Name, Map, Mode, Recorded, Duration, Result, Format, Viewed, Size, Notes, Sharing }

        static string DefaultLibraryTitle(string mode, DateTime recorded) => $"{mode} - {recorded:yyyy-MM-dd HH:mm:ss}";

        sealed class LibraryItem
        {
            internal ReplayEntry Replay;
            internal FileInfo File;
            internal string Title, Map, Mode, Result, Status, Notes, Format, MapId, DefaultLabel;
            internal DateTime Recorded;
            internal double Duration;
            internal long Bytes;
            internal int[] Winners;
            internal string SearchText => string.Join(" ", Title, Map, MapId, Mode, Result, Status, Notes, Format,
                Recorded.ToString("yyyy-MM-dd HH:mm:ss"));

            internal string Text(LibraryColumn column) => column switch
            {
                LibraryColumn.Name => Title,
                LibraryColumn.Map => Map,
                LibraryColumn.Mode => Mode,
                LibraryColumn.Format => Format,
                LibraryColumn.Result => Result,
                LibraryColumn.Notes => Notes,
                LibraryColumn.Viewed or LibraryColumn.Sharing => Status,
                LibraryColumn.Recorded => Recorded.ToString("yyyy-MM-dd  HH:mm"),
                LibraryColumn.Size => $"{Bytes / 1000000.0:0.00} MB",
                LibraryColumn.Duration => Replay != null ? ReplayPlayback.Clock(Replay.Duration) :
                    Duration < 0 ? "--:--" : AnalysisClock(Duration),
                _ => ""
            };
        }

        sealed class LibraryQuery
        {
            internal string Search = "", Mode = "", Status = "";
            internal LibraryColumn Sort = LibraryColumn.Recorded;
            internal bool Descending = true;

            internal void OrderBy(LibraryColumn column)
            {
                Descending = Sort == column ? !Descending :
                    column is LibraryColumn.Recorded or LibraryColumn.Duration or LibraryColumn.Size;
                Sort = column;
            }

            internal LibraryItem[] Apply(IEnumerable<LibraryItem> source)
            {
                var words = Search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                bool Include(LibraryItem item)
                {
                    if (Mode.Length > 0 && !item.Mode.StartsWith(Mode, StringComparison.OrdinalIgnoreCase)) return false;
                    if (Status.Length > 0 && item.Status != Status) return false;
                    if (words.Length == 0) return true;
                    string text = item.SearchText;
                    return words.All(word => text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
                }
                var filtered = source.Where(Include);
                IOrderedEnumerable<LibraryItem> SortBy<T>(Func<LibraryItem, T> key, IComparer<T> comparer = null) =>
                    Descending ? filtered.OrderByDescending(key, comparer) : filtered.OrderBy(key, comparer);
                var sorted = Sort switch
                {
                    LibraryColumn.Recorded => SortBy(item => item.Recorded),
                    LibraryColumn.Duration => SortBy(item => item.Duration),
                    LibraryColumn.Size => SortBy(item => item.Bytes),
                    _ => SortBy(item => item.Text(Sort), StringComparer.OrdinalIgnoreCase)
                };
                return sorted.ThenByDescending(item => item.Recorded).ToArray();
            }
        }

        readonly LibraryQuery matchQuery = new(), analysisQuery = new();
        static readonly (LibraryColumn key, string title, int width)[] MatchColumns =
        {
            (LibraryColumn.Name, "REPLAY NAME", 370), (LibraryColumn.Map, "MAP", 290),
            (LibraryColumn.Mode, "MODE", 158), (LibraryColumn.Recorded, "RECORDED", 220),
            (LibraryColumn.Duration, "DURATION", 144), (LibraryColumn.Result, "RESULT", 172),
            (LibraryColumn.Format, "FORMAT", 216), (LibraryColumn.Viewed, "VIEWED", 158)
        };
        static readonly (LibraryColumn key, string title, int width)[] AnalysisColumns =
        {
            (LibraryColumn.Name, "REPLAY NAME", 294), (LibraryColumn.Map, "MAP", 176),
            (LibraryColumn.Mode, "MODE", 135), (LibraryColumn.Recorded, "RECORDED", 194),
            (LibraryColumn.Duration, "DURATION", 125), (LibraryColumn.Result, "RESULT", 146),
            (LibraryColumn.Size, "SIZE", 101), (LibraryColumn.Notes, "AI NOTES", 150),
            (LibraryColumn.Sharing, "SHARING", 139)
        };

        static readonly Color32 LibrarySurface = new(20, 27, 35, 255), LibraryRaised = new(38, 49, 61, 255),
            LibraryMuted = new(163, 182, 199, 255), LibraryInk = new(232, 240, 247, 255);

        static OzText LibraryText(Transform parent, string value, float x, float y, float width, float height,
            float size, Color color, OzH align = OzH.L)
        {
            var cell = Hud.Node("Cell", parent).TL(x, y, width, height);
            var text = Hud.Label(cell, "Text", (value ?? "").Replace('\n', ' ').Replace('\r', ' '), size, color, 0, OzStyle.Plain)
                .At(align == OzH.C ? width / 2 : align == OzH.R ? width : 0, height / 2, align, true, width);
            text.graphic.raycastTarget = false;
            ClipReplayText(text);
            if (text.graphic is TMPro.TMP_Text tmp)
            {
                tmp.extraPadding = true;
                tmp.fontSize = size;
            }
            return text;
        }

        static RectTransform LibraryButton(Transform parent, string title, float x, float y, float width, Action action,
            bool active = false, bool enabled = true, float height = 42, Color? background = null, Color? ink = null)
        {
            var image = Hud.Img(parent, title.Length == 0 ? "Recording" : title,
                active ? OzUi.Amber : background ?? LibraryRaised);
            var rect = image.rectTransform.TL(x, y, width, height);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.interactable = enabled;
            var colors = button.colors;
            colors.colorMultiplier = 1.24f;
            colors.normalColor = colors.selectedColor = new Color(.81f,.81f,.81f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(.64f,.64f,.64f);
            colors.disabledColor = new Color(.62f,.62f,.62f);
            button.colors = colors;
            button.onClick.AddListener(() => action());
            if (title.Length > 0)
                LibraryText(rect, title, 7, 0, width - 14, height, 16,
                    !enabled ? LibraryMuted : active ? LibrarySurface : ink ?? LibraryInk, OzH.C);
            return rect;
        }

        static RectTransform LibrarySurfaceAt(Transform parent, string title, float x, float y, float width, float height)
        {
            var panel = Hud.Img(parent, title, LibrarySurface).rectTransform.TL(x, y, width, height);
            Hud.Img(panel, "Accent", OzUi.Amber).rectTransform.TL(0, 0, 4, 58);
            LibraryText(panel, title, 24, 6, 335, 48, 23, LibraryInk);
            return panel;
        }

        Action refreshLibraryRows;
        float librarySearchAt;
        InputField librarySearch;
        void ResetLibraryPosition()
        {
            if (analysisTab) analysisPage = 0;
            else replayScroll = Vector2.zero;
        }

        void BuildLibraryTable(RectTransform panel, LibraryItem[] items, Action<RectTransform, LibraryItem[]> draw)
        {
            bool analysis = analysisTab;
            var query = analysis ? analysisQuery : matchQuery;
            var columns = analysis ? AnalysisColumns : MatchColumns;
            librarySearchAt = 0;
            librarySearch = Input(panel, "", 24, 73, 438, query.Search, value =>
            {
                query.Search = value;
                ResetLibraryPosition();
                librarySearchAt = Time.unscaledTime + .12f;
            }, 100, height: 44, fontSize: 18, padding: 16);
            var placeholder = LibraryText(librarySearch.transform, "Search by name, map or date", 16, 0, 400, 44, 17, LibraryMuted);
            librarySearch.placeholder = placeholder.graphic;
            librarySearch.ForceLabelUpdate();
            Hud.Img(librarySearch.transform, "Search line", LibraryMuted).rectTransform.TL(0, 43, 438, 1);

            void FilterStrip(float x, string label, string[] options, int[] widths, string current, Action<string> set)
            {
                LibraryText(panel, label, x, 73, 78, 44, 14, LibraryMuted);
                x += 78;
                for (int i = 0; i < options.Length; i++)
                {
                    string value = options[i];
                    LibraryButton(panel, value.Length == 0 ? "ALL" : value, x, 75, widths[i], () =>
                    {
                        set(value);
                        ResetLibraryPosition();
                        dirty = true;
                    }, current == value, height: 40);
                    x += widths[i] + 3;
                }
            }
            FilterStrip(490, "MODE", new[] { "", "SOLO", "SKIRMISH", "MULTIPLAYER" },
                new[] { 57, 70, 105, 139 }, query.Mode, value => query.Mode = value);
            if (analysis)
                FilterStrip(984, "SHARING", new[] { "", "LOCAL", "PRIVATE", "QUEUED", "SENT TO VK" },
                    new[] { 56, 76, 90, 90, 118 }, query.Status, value => query.Status = value);
            else
                FilterStrip(984, "VIEWED", new[] { "", "VIEWED", "UNVIEWED" },
                    new[] { 75, 110, 125 }, query.Status, value => query.Status = value);
            LibraryButton(panel, "RESET FILTERS", 1586, 75, 166, () =>
            {
                query.Search = query.Mode = query.Status = "";
                ResetLibraryPosition();
                dirty = true;
            }, height: 40);
            Hud.Img(panel, "Header", new Color32(27, 36, 46, 255)).rectTransform.TL(24, 137, 1728, 44);
            int left = analysis ? 78 : 24;
            foreach (var column in columns)
            {
                bool active = query.Sort == column.key;
                var header = LibraryButton(panel, "", left, 137, column.width - 1, () =>
                {
                    query.OrderBy(column.key);
                    ResetLibraryPosition();
                    dirty = true;
                }, height: 44, background: active ? LibraryRaised : new Color32(27, 36, 46, 255));
                LibraryText(header, column.title, 12, 0, column.width - 38, 44, 15, active ? OzUi.Amber : LibraryMuted);
                if (active)
                {
                    Hud.Img(header, "Sorted", OzUi.Amber).rectTransform.TL(0, 42, column.width - 1, 2);
                    for (int i = 0; i < 4; i++)
                        Hud.Img(header, "Direction", OzUi.Amber).rectTransform.TL(column.width - 23 + i * 1.5f,
                            query.Descending ? 18 + i * 2 : 24 - i * 2, 12 - i * 3, 2);
                }
                left += column.width;
            }
            if (analysis) LibraryText(panel, "ACTIONS", left + 12, 137, 190, 44, 15, LibraryMuted);
            RectTransform body = null;
            refreshLibraryRows = () =>
            {
                if (!panel) return;
                if (body) { body.gameObject.SetActive(false); Destroy(body.gameObject); }
                body = Hud.Node("Results", panel);
                body.Fill();
                var visible = query.Apply(items);
                LibraryText(body, $"{visible.Length} of {items.Length}", 365, 6, 174, 48, 17, LibraryMuted);
                draw(body, visible);
                if (visible.Length == 0)
                    LibraryText(body, items.Length > 0 ? "No matches found. Try a different search or reset the filters." :
                        analysis ? "No recordings yet. Enable Game Analysis in Options or import a recording." :
                        "Record a match with REC or import a recording.", 80, 292, 1616, 50, 21, LibraryMuted, OzH.C);
            };
            refreshLibraryRows();
        }

        static RectTransform LibraryRow(Transform parent, int y, int index, LibraryItem item, bool analysis,
            bool selected, bool enabled, Action select, Action rename, Action<RectTransform> mapPreview = null)
        {
            var row = LibraryButton(parent, "", analysis ? 78 : 0, y, analysis ? 1460 : 1728, select,
                enabled: enabled, height: 50, background: selected ? new Color32(68, 51, 32, 255) :
                    index % 2 == 0 ? new Color32(30, 40, 50, 255) : new Color32(25, 34, 43, 255));
            if (selected) Hud.Img(row, "Selection", OzUi.Amber).rectTransform.TL(0, 0, 3, 50);
            int left = 0;
            foreach (var column in analysis ? AnalysisColumns : MatchColumns)
            {
                string value = item.Text(column.key);
                if (column.key == LibraryColumn.Name)
                {
                    var name = LibraryButton(row, "", left + 4, 3, column.width - 8, rename, enabled: enabled,
                        height: 44, background: Color.clear);
                    var title = LibraryText(name, value, 8, 0, column.width - 48, 44, 18, LibraryInk);
                    var pen = Hud.Img(name, "Rename", LibraryMuted).rectTransform;
                    pen.TL(column.width - 33, 20, 13, 4);
                    pen.pivot = new Vector2(.5f,.5f);
                    pen.anchoredPosition = new Vector2(column.width - 26, -21);
                    pen.localRotation = Quaternion.Euler(0, 0, 45);
                    Hud.Img(name, "Baseline", LibraryMuted).rectTransform.TL(column.width - 34, 29, 16, 1);
                    name.gameObject.AddComponent<ReplayPointerHover>().Changed = over =>
                        title.color = over ? OzUi.Amber : LibraryInk;
                    AnalysisHint(name, (value.Length <= 80 ? value : value.Substring(0, 77) + "...") + "\nClick to rename.");
                }
                else if (column.key == LibraryColumn.Result && item.Winners?.Length > 1)
                {
                    for (int i = 0; i < item.Winners.Length; i++)
                        Hud.Img(row, AnalysisRecording.Side(item.Winners[i]), AnalysisMap.Team(item.Winners[i]))
                            .rectTransform.TL(left + 12 + i * 15, 18, 12, 14);
                }
                else
                {
                    Color color = column.key switch
                    {
                        LibraryColumn.Result when item.Winners?.Length == 1 => (Color)AnalysisMap.Team(item.Winners[0]),
                        LibraryColumn.Sharing or LibraryColumn.Viewed when value is "SENT TO VK" or "VIEWED" => (Color)new Color32(112, 221, 180, 255),
                        LibraryColumn.Sharing when value == "QUEUED" => OzUi.Amber,
                        LibraryColumn.Map or LibraryColumn.Duration => (Color)LibraryInk,
                        _ => (Color)LibraryMuted
                    };
                    LibraryText(row, value, left + 12, 0, column.width - 22, 50, 16, color);
                    if (column.key == LibraryColumn.Map && mapPreview != null)
                    {
                        var hit = Hud.Img(row, "Map preview", Color.clear);
                        hit.raycastTarget = true;
                        mapPreview(hit.rectTransform.TL(left, 0, column.width, 50));
                    }
                }
                left += column.width;
            }
            return row;
        }

        Action<string> saveLibraryTitle;
        string libraryTitle, titleError;
        void RenameLibraryItem(LibraryItem item)
        {
            if (item.Replay != null) replaySelected = item.Replay;
            libraryTitle = item.Title.Length <= 80 ? item.Title : "";
            titleError = "";
            saveLibraryTitle = value =>
            {
                if (item.Replay != null)
                {
                    var entry = item.Replay;
                    string previous = entry.Details.title;
                    entry.Details.title = value;
                    try { ReplayLibrary.Save(entry); }
                    catch { entry.Details.title = previous; throw; }
                    revealReplay = true;
                }
                else
                {
                    if (!File.Exists(item.File.FullName)) throw new IOException("Recording not found. Refresh the list.");
                    AnalysisRecording.Rename(item.File.FullName, value);
                    item.Title = value;
                }
            };
            dirty = true;
        }

        void BuildLibraryRename()
        {
            var shade = Hud.Img(root, "Rename backdrop", new Color(0, 0, 0, .76f));
            shade.rectTransform.Fill();
            shade.raycastTarget = true;
            var popup = LibrarySurfaceAt(root, "RENAME REPLAY", 572, 405, 776, 270);
            LibraryText(popup, "Change the name in your library. The recording and its notes stay together.",
                24, 58, 728, 32, 17, LibraryMuted);
            var field = Input(popup, "", 24, 106, 728, libraryTitle, value => libraryTitle = value, 80, height: 48);
            field.ActivateInputField();
            Hud.Border(field.transform, OzUi.Amber, 1);
            LibraryText(popup, titleError, 24, 160, 728, 30, 16, OzUi.AlertText);
            LibraryButton(popup, "CANCEL", 466, 204, 132, () => { saveLibraryTitle = null; dirty = true; });
            LibraryButton(popup, "SAVE", 610, 204, 142, SaveLibraryTitle, true);
        }

        void SaveLibraryTitle()
        {
            if (saveLibraryTitle == null) return;
            string value = libraryTitle.Trim();
            dirty = true;
            if (value.Length == 0 || value.Length > 80)
            {
                titleError = "Enter a name between 1 and 80 characters.";
                return;
            }
            try
            {
                saveLibraryTitle(value);
                saveLibraryTitle = null;
            }
            catch (Exception ex) when (ReplayLibrary.IsFileError(ex)) { titleError = ex.Message; }
        }
    }
}
