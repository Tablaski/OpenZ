using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using OpenZ.Replay;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        enum ReplayDialog { None, Rename, Import, Export, Bookmark, Comment, Notes }
        ReplayEntry[] replayRecordings = Array.Empty<ReplayEntry>();
        ReplayEntry replaySelected;
        ReplayDialog replayDialog;
        string replayText = "", replayStatus = "";
        Task<(Guid[] Imported, string[] Errors)> replayImport;
        readonly Dictionary<Guid, int> recentReplayImports = new();
        long replayNoteTick;
        ReplayNote replayEditing;
        Vector2 replayScroll;
        ZGame liveReplayGame;
        bool liveReplayWasPaused;

        internal void ShowReplayLibrary()
        {
            analysisTab = false;
            page = Page.ReplayLibrary;
            replayDialog = ReplayDialog.None;
            ReloadReplayEntries();
            dirty = true;
        }

        void ReloadReplayEntries(Guid? imported = null)
        {
            try
            {
                replayRecordings = ReplayLibrary.Entries()
                    .OrderBy(entry => recentReplayImports.TryGetValue(entry.Header.MatchId, out int index) ? index : int.MaxValue)
                    .ThenByDescending(entry => entry.Header.CreatedUtc).ToArray();
                Guid? selectedId = imported ?? replaySelected?.Header.MatchId;
                replaySelected = replayRecordings.FirstOrDefault(entry => entry.Header.MatchId == selectedId) ?? replayRecordings.FirstOrDefault();
            }
            catch (Exception ex) when (ReplayLibrary.IsFileError(ex)) { replayStatus = ex.Message; }
        }

        bool openingReplay;

        Image analysisLoadFill;

        void BuildReplayLoading()
        {
            analysisLoadFill = null;
            var header = openingReplay ? replaySelected?.Header : null;
            string world = header != null ? OzAiMapCatalog.FindSkirmishMap(header.MapId)?.World : matchAnalysis?.Map?.planet;
            string name = header?.MapName ?? matchAnalysis?.Info.map;
            var art = string.IsNullOrEmpty(world) ? null : Resources.Load<Texture2D>("OpenZ/AiMaps/Loading/" + world);
            var background = Hud.Img(overlayRoot, "Loading replay", OzUi.GM950);
            background.rectTransform.Fill();
            background.rectTransform.SetAsFirstSibling();
            background.raycastTarget = true;
            if (art)
            {
                var planet = Hud.Node("Planet", background.transform).gameObject.AddComponent<RawImage>();
                planet.texture = art;
                planet.rectTransform.Fill();
                planet.raycastTarget = false;
                var size = overlayRoot.rect.size;
                planet.uvRect = OzLevelPreview.Cover((float)art.width / art.height, size.x / Mathf.Max(1, size.y));
                var shade = Hud.Img(background.transform, "Planet shade", new Color(0, 0, 0, .32f));
                shade.rectTransform.Fill();
            }
            float x = OzMenuLayout.LoadX, width = OzMenuLayout.LoadW;
            Hud.Label(root, "Mode", openingReplay ? "REPLAY" : "GAME ANALYSIS", 20, OzUi.Amber, .15f)
                .At(x, OzMenuLayout.LoadTop);
            Hud.Label(root, "Map", string.IsNullOrEmpty(name) ? "OPENZ-VK" : name.ToUpperInvariant(), 84, OzUi.Ink)
                .At(x, OzMenuLayout.LoadWordY + 13, width: 1410);
            if (!string.IsNullOrEmpty(world))
                Label(root, world.ToUpperInvariant() + " PLANET", x, OzMenuLayout.LoadGoalY, width, 19, OzUi.Ink);
            Label(root, openingReplay ? "Loading replay..." : overviewWork != null ? "Building 3D map..." :
                "Reading recording...", x, OzMenuLayout.LoadMeterY, width, 20, OzUi.Ink);
            if (overviewWork == null) return;
            var track = new OzRect(x, OzMenuLayout.LoadBarY + 4, width, OzMenuLayout.LoadBarH);
            Hud.Img(root, "Loading track", OzUi.GM700).rectTransform.Place(track);
            analysisLoadFill = OzKit.FillBar(root, "Loading fill", "amber");
            analysisLoadFill.rectTransform.Place(track);
            analysisLoadFill.fillAmount = overview?.ConversionProgress ?? 0;
        }

        void BuildReplayLibrary()
        {
            Button(root, "MAIN MENU", 1610, 37, 238, () => { replayStatus = ""; CloseOverlay(); });
            Button(root, "REPLAYS", 640, 37, 196, () => { CloseAnalysis(); analysisTab = false; dirty = true; }, !analysisTab);
            Button(root, "ANALYSIS", 840, 37, 220, () => { analysisTab = true; ShowAnalysisFiles(); }, analysisTab);
            if (analysisTab) { BuildAnalysis(); return; }
            var library = Panel("RECORDED MATCHES", 72, 131, 1776, 810);
            var recordings = replayRecordings;
            Label(library, "REPLAY NAME", 44, 70, 410, 16, OzUi.Muted);
            Label(library, "FORMAT", 490, 70, 154, 16, OzUi.Muted);
            Label(library, "MAP", 651, 70, 275, 16, OzUi.Muted);
            Label(library, "MODE", 942, 70, 131, 16, OzUi.Muted);
            Label(library, "RESULT", 1082, 70, 135, 16, OzUi.Muted);
            Label(library, "RECORDED", 1231, 70, 214, 16, OzUi.Muted);
            Label(library, "DURATION", 1454, 70, 131, 16, OzUi.Muted);
            Label(library, "VIEWED", 1611, 70, 101, 16, OzUi.Muted);
            var list = Scroll(library, 24, 105, 1728, 460, false, Mathf.Max(460, 58 * recordings.Length));
            var scroll = list.parent.GetComponent<ScrollRect>();
            list.anchoredPosition = replayScroll;
            scroll.onValueChanged.AddListener(_ => replayScroll = list.anchoredPosition);

            var hoverPreview = Hud.Node("Replay map preview", overlayRoot);
            var previewBackground = Hud.Img(hoverPreview, "Preview backing", OzUi.GM950);
            previewBackground.rectTransform.Fill();
            var preview = Hud.Node("Minimap", hoverPreview).gameObject.AddComponent<RawImage>();
            preview.raycastTarget = false;
            var missing = Label(hoverPreview, "Minimap unavailable", 12, 104, 284, 16, OzUi.Muted);
            hoverPreview.gameObject.SetActive(false);

            for (int i = 0; i < recordings.Length; i++)
            {
                var entry = recordings[i];
                int y = i * 58;
                Action select = () => { replaySelected = entry; replayStatus = ""; dirty = true; };
                var row = Button(list, "", 0, y, 1728, select, entry == replaySelected, height: 54);
                ClipReplayText(Label(row, entry.Title, 20, 15, 433, 19, OzUi.Ink));
                ClipReplayText(Label(row, entry.SourceLabel, 466, 17, 151, 16, OzUi.Ink));
                var map = Hud.Img(row, "Map hover area", Color.clear);
                map.rectTransform.TL(622, 0, 286, 54);
                map.raycastTarget = true;
                ClipReplayText(Label(row, entry.Header.MapName, 627, 17, 277, 17, OzUi.Ink));
                var hover = map.gameObject.AddComponent<ReplayPointerHover>();
                hover.Moved = screenPoint =>
                {
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(overlayRoot, screenPoint, null, out var point)) return;
                    Rect bounds = overlayRoot.rect;
                    float scale = Mathf.Min(root.localScale.x, 1f);
                    Vector2 size = new Vector2(308, 224) * scale;
                    const float gap = 16;
                    float x = point.x + gap + size.x <= bounds.xMax ? point.x + gap : point.x - gap - size.x;
                    float y = point.y - gap - size.y >= bounds.yMin ? point.y - gap : point.y + gap + size.y;
                    hoverPreview.localScale = Vector3.one * scale;
                    hoverPreview.TL(Mathf.Clamp(x, bounds.xMin, bounds.xMax - size.x) - bounds.xMin,
                        bounds.yMax - Mathf.Clamp(y, bounds.yMin + size.y, bounds.yMax), 308, 224);
                };
                hover.Changed = inside =>
                {
                    if (!inside) { hoverPreview.gameObject.SetActive(false); return; }
                    string id = entry.Header.MapId;
                    Texture texture = ResolveReplayMinimap(id);
                    preview.texture = texture;
                    preview.enabled = texture;
                    missing.gameObject.SetActive(!texture);
                    if (texture)
                    {
                        float width = Mathf.Min(284, 200f * texture.width / texture.height);
                        float height = width * texture.height / texture.width;
                        preview.rectTransform.TL((308 - width) / 2, (224 - height) / 2, width, height);
                    }
                    hoverPreview.gameObject.SetActive(true);
                };
                ClipReplayText(Label(row, entry.Mode, 918, 17, 132, 16, OzUi.Ink));
                ClipReplayText(Label(row, entry.Complete ? entry.Outcome.ToString() : "Incomplete", 1058, 17, 135, 16, OzUi.Ink));
                Label(row, entry.Header.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), 1207, 17, 214, 16, OzUi.Ink);
                Label(row, ReplayPlayback.Clock(entry.Duration), 1430, 17, 127, 16, OzUi.Ink);
                if (entry.Details.viewed) ReplayViewedCheck(list, y);
            }

            var selected = replaySelected;
            bool available = selected != null;
            var resolved = available ? ReplayLibrary.Resolve(selected.Header) : default;
            if (available)
            {
                ClipReplayText(Label(library, selected.Title, 32, 588, 875, 27, OzUi.Ink));
                string capture = $"{selected.Segments} recorded segment(s)";
                Label(library, $"{capture}  |  OpenZ-VK {selected.Header.Build}  |  {PerspectiveSummary(selected)}",
                    32, 630, 975, 17, OzUi.Muted);
                if (resolved.Error != null) Label(library, resolved.Error, 32, 667, 980, 17, OzUi.AlertText);
            }
            else Label(library, "Record a match with REC or import a recording.", 54, 185, 910, 22, OzUi.Muted);
            Button(library, "PLAY REPLAY", 32, 727, 245, () =>
            {
                ReplayPlayback.Open(selected, resolved.Scene, resolved.Map);
                openingReplay = true; dirty = true;
            }, primary: true, enabled: available && resolved.Error == null);
            Button(library, "RENAME", 290, 727, 175, () => OpenReplayDialog(ReplayDialog.Rename, selected.Title), enabled: available);
            Button(library, "IMPORT FILES", 478, 727, 175, PickReplayToImport, enabled: replayImport == null);
            Button(library, "EXPORT", 666, 727, 175, () => PickReplayExportPath(selected), enabled: available && selected.Complete);
            ClipReplayText(Label(root, replayStatus, 74, 975, 1760, 19, OzUi.Amber));
            if (replayDialog != ReplayDialog.None) BuildReplayDialog();
        }

        static void ReplayViewedCheck(RectTransform list, int y)
        {
            var check = Hud.Node("Viewed check mark", list);
            check.TL(1611, y + 16, 25, 22);
            Stroke(3, 10, 9, -42);
            Stroke(8, 16, 19, 47);

            void Stroke(float x, float top, float length, float angle)
            {
                var line = Hud.Img(check, "Check stroke", OzUi.AmberHi);
                line.rectTransform.TL(x, top, length, 3);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
                line.raycastTarget = false;
            }
        }

        string PerspectiveSummary(ReplayEntry entry) =>
            entry.HasPerspective ? "Recorder perspective available" : "Free Cam";

        Texture ResolveReplayMinimap(string id)
        {
            if (OzPortfolioLibrary.Find(id) is OzPortfolioMap saved) return PortfolioCandidateImage(saved);
            if (OzAiMapGallery.Definition(id) == null) return null;
            if (!replayMinimaps.TryGetValue(id, out var texture))
                replayMinimaps[id] = texture = OzLevelInfo.Load(id,target:540).Mini;
            return texture ? texture : Resources.Load<Texture2D>("OpenZ/AiMaps/Previews/" + id);
        }

        readonly System.Collections.Generic.Dictionary<string, Texture2D> replayMinimaps =
            new System.Collections.Generic.Dictionary<string, Texture2D>(StringComparer.Ordinal);

        internal void ReplayFailed(string error)
        {
            openingReplay = false;
            replayStatus = "Playback failed: " + error;
            StartCoroutine(ReturnToReplayLibrary());
        }

        System.Collections.IEnumerator ReturnToReplayLibrary()
        {
            yield return null;
            OzScenes.MainMenu();
            ShowReplayLibrary();
        }

        static void ClipReplayText(OzText text)
        {
            if (text.graphic is TMPro.TMP_Text tmp)
            {
                tmp.richText = false;
                tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                tmp.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            }
            if (text.graphic is Text legacy)
            {
                legacy.supportRichText = false;
                legacy.horizontalOverflow = HorizontalWrapMode.Wrap;
                legacy.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        void OpenReplayDialog(ReplayDialog dialog, string value = "", ReplayNote note = null)
        {
            replayDialog = dialog;
            replayText = value;
            replayEditing = note;
            if (ZGame.I && ZGame.I.Replay)
            {
                var viewer = ZGame.I.Replay;
                viewer.Pause();
                replayNoteTick = note?.tick ?? viewer.Tick;
            }
            dirty = true;
        }

        void BuildReplayDialog()
        {
            bool path = replayDialog is ReplayDialog.Import or ReplayDialog.Export;
            bool annotation = replayDialog is ReplayDialog.Comment or ReplayDialog.Bookmark;
            string title = replayDialog.ToString().ToUpperInvariant();
            if (annotation)
            {
                BuildNoteEditor(title, () => { replayDialog = ReplayDialog.None; dirty = true; });
                return;
            }
            var dialog = Panel(title, 410, page == Page.ReplayViewer ? 242 : 349, 1100, 255);
            var field = Input(dialog, path ? "FILE PATH" : "REPLAY NAME",
                30, 96, 1040, replayText, value => replayText = value, path ? 1000 : 80);
            AnalysisHint(field.transform,path ? "Enter the full file path." : annotation ?
                "Enter the text to save at this playback position." : "Enter a title for the replay library.");
            Button(dialog, "CANCEL", 650, 182, 191, () => { replayDialog = ReplayDialog.None; dirty = true; });
            Button(dialog, path ? title : "SAVE", 850, 182, 220, SaveReplayDialog, true);
        }

        void PickReplayToImport()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                string[] paths = WindowsImportPicker.Open("Import replays",
                    "OpenZ-VK recordings\0*.ozreplay;*.ozreplay.partial;*.obz\0All files\0*.*\0", multiple: true);
                if (paths.Length > 0) BeginReplayImport(paths);
            }
            catch (IOException error) { replayStatus = error.Message; dirty = true; }
#else
            OpenReplayDialog(ReplayDialog.Import);
#endif
        }

        void PickReplayExportPath(ReplayEntry entry)
        {
            string filename = entry.Header.MatchId.ToString("N") + "-export.ozreplay";
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                string destination = WindowsImportPicker.Save("Export replay", "OpenZ-VK recordings (*.ozreplay)\0*.ozreplay\0",
                    ReplayRecorder.DirectoryPath, filename, "ozreplay");
                if (destination == null) return;
                ReplayLibrary.Export(entry, destination);
                replayStatus = "Recording exported.";
            }
            catch (Exception ex) when (ReplayLibrary.IsFileError(ex)) { replayStatus = ex.Message; }
            dirty = true;
#else
            OpenReplayDialog(ReplayDialog.Export, Path.Combine(ReplayRecorder.DirectoryPath, filename));
#endif
        }

        void BeginReplayImport(params string[] paths)
        {
            replayStatus = $"Validating {paths.Length} file(s)...";
            string brotliDirectory = ReplayRecorder.BrotliDirectory;
            replayImport = Task.Run(() =>
            {
                var imported = new List<Guid>();
                var errors = new List<string>();
                foreach (string path in paths)
                {
                    try { imported.Add(ReplayLibrary.Import(path, brotliDirectory)); }
                    catch (Exception ex) when (ReplayLibrary.IsFileError(ex))
                    { errors.Add(Path.GetFileName(path) + ": " + ex.Message); }
                }
                return (imported.ToArray(), errors.ToArray());
            });
            dirty = true;
        }

        void SaveReplayDialog()
        {
            string value = replayText.Trim();
            if (replayDialog is ReplayDialog.Import or ReplayDialog.Export) value = value.Trim('"');
            if (value.Length == 0) return;
            try
            {
                switch (replayDialog)
                {
                    case ReplayDialog.Rename:
                        var selected = replaySelected;
                        selected.Details.title = value;
                        ReplayLibrary.Save(selected);
                        break;
                    case ReplayDialog.Export:
                        ReplayLibrary.Export(replaySelected, value);
                        replayStatus = "Recording exported.";
                        break;
                    case ReplayDialog.Import:
                        BeginReplayImport(value);
                        break;
                    case ReplayDialog.Bookmark:
                    case ReplayDialog.Comment:
                        if (page == Page.ReplayLiveNote)
                        {
                            ReplayRecorder.AddLiveNote(liveReplayGame, replayNoteTick, value, replayDialog == ReplayDialog.Comment);
                            CloseLiveReplayNotes();
                            break;
                        }
                        var entry = ZGame.I.Replay.Entry;
                        if (replayEditing == null)
                        {
                            if (entry.Details.notes.Count >= 1000) throw new InvalidDataException("This recording has reached its note limit.");
                            entry.Details.notes.Add(new ReplayNote { text = value, tick = replayNoteTick, comment = replayDialog == ReplayDialog.Comment });
                        }
                        else replayEditing.text = value;
                        ReplayLibrary.Save(entry);
                        break;
                }
                replayDialog = ReplayDialog.None;
            }
            catch (Exception ex) when (ReplayLibrary.IsFileError(ex)) { replayStatus = ex.Message; }
            dirty = true;
        }

        internal void ShowLiveReplayNotes(ZGame game)
        {
            liveReplayGame = game;
            liveReplayWasPaused = game.paused;
            replayNoteTick = ReplayRecorder.NoteTick(game);
            replayDialog = ReplayDialog.None;
            replayStatus = "";
            if (!DuelRuntime.Active) game.paused = true;
            page = Page.ReplayLiveNote;
            dirty = true;
        }

        void CloseLiveReplayNotes()
        {
            if (liveReplayGame && !DuelRuntime.Active) liveReplayGame.paused = liveReplayWasPaused;
            liveReplayGame = null;
            page = Page.Entry;
            dirty = true;
        }

        void BuildLiveReplayNotes()
        {
            if (!liveReplayGame) return;
            if (replayDialog != ReplayDialog.None)
            {
                BuildNoteEditor("RECORDING NOTES", CloseLiveReplayNotes);
                return;
            }
            var panel = Panel("RECORDING NOTES", 455, 390, 1010, 300);
            Label(panel, "Match time " + ReplayPlayback.Clock(replayNoteTick), 25, 61, 930, 17, OzUi.Muted);
            Button(panel, "ADD BOOKMARK", 25, 112, 288, () => OpenReplayDialog(ReplayDialog.Bookmark));
            Button(panel, "ADD COMMENT", 331, 112, 288, () => OpenReplayDialog(ReplayDialog.Comment));
            Button(panel, "CANCEL", 25, 221, 239, CloseLiveReplayNotes);
        }

        void BuildNoteEditor(string title, Action cancel)
        {
            var panel = Panel(title, 280, 200, 1360, 640);
            string kind = replayDialog == ReplayDialog.Comment ? "COMMENT" : "BOOKMARK";
            var field = Input(panel, kind + " AT " + ReplayPlayback.Clock(replayNoteTick), 32, 118, 1296,
                "", value => replayText = value, 400, height: 372, fontSize: 26, padding: 18);
            field.lineType = InputField.LineType.MultiLineNewline;
            field.textComponent.alignment = TextAnchor.UpperLeft;
            field.textComponent.horizontalOverflow = HorizontalWrapMode.Wrap;
            field.textComponent.rectTransform.Fill(18, 14, 18, 14);
            field.SetTextWithoutNotify(replayText);
            field.ActivateInputField();
            Label(panel, "Enter starts a new line. Up to 400 characters.", 32, 508, 1296, 18, OzUi.Muted);
            ClipReplayText(Label(panel, replayStatus, 290, 565, 780, 17, OzUi.Amber));
            Button(panel, "CANCEL", 32, 552, 230, cancel);
            Button(panel, "SAVE", 1098, 552, 230, SaveReplayDialog, true);
        }

        void TickReplayPage()
        {
            if (openingReplay) return;
            if (analysisTab && page == Page.ReplayLibrary)
            {
                TickAnalysis();
                return;
            }
            if (replayImport?.IsCompleted == true)
            {
                if (replayImport.IsCompletedSuccessfully)
                {
                    var result = replayImport.Result;
                    if (result.Imported.Length > 0)
                    {
                        recentReplayImports.Clear();
                        foreach (Guid id in result.Imported) recentReplayImports.Add(id, recentReplayImports.Count);
                        replayScroll = Vector2.zero;
                        ReloadReplayEntries(result.Imported[0]);
                    }
                    replayStatus = $"{result.Imported.Length} imported.";
                    if (result.Errors.Length > 0) replayStatus += $" {result.Errors.Length} failed. {result.Errors[0]}";
                }
                else replayStatus = replayImport.Exception?.GetBaseException().Message ?? "Import cancelled.";
                replayImport = null;
                if (page == Page.ReplayLibrary) dirty = true;
            }
            if (page == Page.ReplayLiveNote)
            {
                if (!liveReplayGame || !ReplayRecorder.Recording(liveReplayGame) || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                    CloseLiveReplayNotes();
                return;
            }
            if (findClosedFrame == Time.frameCount || page != Page.ReplayLibrary && page != Page.ReplayViewer && !FindReplayStatus) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (replayDialog != ReplayDialog.None) { replayDialog = ReplayDialog.None; dirty = true; }
                else if (page == Page.ReplayLibrary) CloseOverlay();
                else if (replayControls) ToggleReplayControls();
                else if (replayViewer) ExitReplayPlayback();
            }
            if (page == Page.ReplayViewer || FindReplayStatus) TickReplayViewer();
        }
    }

    internal sealed class ReplayPointerHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
    {
        internal Action<bool> Changed;
        internal Action<Vector2> Moved;
        internal RectTransform HelpRightOf;
        internal bool ClearOnDisable;
        void OnDisable() { if (ClearOnDisable) Changed?.Invoke(false); }
        public void OnPointerEnter(PointerEventData pointer) { Changed?.Invoke(true); Moved?.Invoke(pointer.position); }
        public void OnPointerExit(PointerEventData _) => Changed?.Invoke(false);
        public void OnPointerMove(PointerEventData pointer) => Moved?.Invoke(pointer.position);
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    internal static class WindowsImportPicker
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        sealed class OpenFileName
        {
            public int Size;
            public IntPtr Owner, Instance, Filter, CustomFilter;
            public int MaxCustomFilter, FilterIndex;
            public IntPtr File;
            public int MaxFile;
            public IntPtr FileTitle;
            public int MaxFileTitle;
            public string InitialDirectory, Title;
            public uint Flags;
            public ushort FileOffset, FileExtension;
            public string DefaultExtension;
            public IntPtr CustomData, Hook, Template, Reserved;
            public uint ReservedFlags, ExtendedFlags;
        }

        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();

        [DllImport("comdlg32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetOpenFileNameW([In, Out] OpenFileName dialog);

        [DllImport("comdlg32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetSaveFileNameW([In, Out] OpenFileName dialog);

        [DllImport("comdlg32.dll")]
        static extern uint CommDlgExtendedError();

        internal static string[] Open(string title, string filter, bool multiple = false)
            => Pick(title, filter, multiple);

        internal static string Save(string title, string filter, string directory, string filename, string extension)
            => Pick(title, filter, false, filename, directory, extension).FirstOrDefault();

        static string[] Pick(string title, string filter, bool multiple, string filename = null,
            string directory = null, string extension = null)
        {
            const int capacity = 32768;
            const uint noChangeDirectory = 0x8, allowMultiSelect = 0x200, pathMustExist = 0x800, fileMustExist = 0x1000, explorer = 0x80000;
            bool save = filename != null;
            var dialog = new OpenFileName
            {
                Size = Marshal.SizeOf<OpenFileName>(), Owner = GetActiveWindow(), FilterIndex = 1,
                MaxFile = capacity, Title = title, InitialDirectory = directory, DefaultExtension = extension,
                Flags = explorer | noChangeDirectory | pathMustExist | (save ? 0u : fileMustExist) | (multiple ? allowMultiSelect : 0u)
            };
            try
            {
                dialog.Filter = Marshal.StringToHGlobalUni(filter);
                dialog.File = Marshal.AllocHGlobal(capacity * sizeof(char));
                var buffer = new char[capacity];
                filename?.CopyTo(0, buffer, 0, filename.Length);
                Marshal.Copy(buffer, 0, dialog.File, capacity);
                if (save ? GetSaveFileNameW(dialog) : GetOpenFileNameW(dialog))
                {
                    if (!multiple) return new[] { Marshal.PtrToStringUni(dialog.File) };
                    Marshal.Copy(dialog.File, buffer, 0, capacity);
                    return ReadSelection(buffer);
                }
                uint error = CommDlgExtendedError();
                if (error != 0) throw new IOException($"Windows could not open the file picker (0x{error:X}).");
                return Array.Empty<string>();
            }
            finally
            {
                Marshal.FreeHGlobal(dialog.File);
                Marshal.FreeHGlobal(dialog.Filter);
            }
        }

        static string[] ReadSelection(char[] buffer)
        {
            int firstEnd = Array.IndexOf(buffer, '\0');
            string first = new string(buffer, 0, firstEnd);
            if (buffer[firstEnd + 1] == '\0') return new[] { first };
            var files = new System.Collections.Generic.List<string>();
            for (int start = firstEnd + 1; buffer[start] != '\0';)
            {
                int end = Array.IndexOf(buffer, '\0', start);
                files.Add(Path.Combine(first, new string(buffer, start, end - start)));
                start = end + 1;
            }
            return files.ToArray();
        }
    }
#endif
}
