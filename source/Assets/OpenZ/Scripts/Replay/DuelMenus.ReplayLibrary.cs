using System;
using System.IO;
using System.Linq;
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
        ReplayEntry[] replayEntries = Array.Empty<ReplayEntry>();
        ReplayEntry replaySelected;
        ReplayDialog replayDialog;
        string replayText = "", replayStatus = "";
        Task<Guid> replayImport;
        long replayNoteTick;
        ReplayNote replayEditing;
        Vector2 replayScroll;
        ZGame liveReplayGame;
        bool liveReplayWasPaused;

        internal void ShowReplayLibrary()
        {
            page = Page.ReplayLibrary;
            replayDialog = ReplayDialog.None;
            ReloadReplayEntries(replaySelected?.Header.MatchId);
            dirty = true;
        }

        void ReloadReplayEntries(Guid? select)
        {
            try
            {
                replayEntries = ReplayLibrary.Entries().OrderByDescending(entry => entry.Header.CreatedUtc).ToArray();
                replaySelected = replayEntries.FirstOrDefault(entry => entry.Header.MatchId == select) ?? replayEntries.FirstOrDefault();
            }
            catch (Exception ex) when (ReplayLibrary.IsFileError(ex)) { replayStatus = ex.Message; }
        }

        void BuildReplayLibrary()
        {
            Button(root, "MAIN MENU", 1610, 37, 238, () => { replayStatus = ""; CloseOverlay(); });
            var library = Panel("RECORDED MATCHES", 72, 131, 1776, 810);
            Label(library, "REPLAY NAME", 45, 70, 510, 16, OzUi.Muted);
            Label(library, "MAP", 600, 70, 365, 16, OzUi.Muted);
            Label(library, "MODE", 990, 70, 155, 16, OzUi.Muted);
            Label(library, "RESULT", 1163, 70, 155, 16, OzUi.Muted);
            Label(library, "RECORDED", 1335, 70, 225, 16, OzUi.Muted);
            Label(library, "DURATION", 1581, 70, 150, 16, OzUi.Muted);
            var list = Scroll(library, 24, 105, 1728, 460, false, Mathf.Max(460, 58 * replayEntries.Length));
            var scroll = list.parent.GetComponent<ScrollRect>();
            list.anchoredPosition = replayScroll;
            scroll.onValueChanged.AddListener(_ => replayScroll = list.anchoredPosition);

            var hoverPreview = Hud.Node("Replay map preview", library); hoverPreview.TL(1015, 570, 308, 224);
            var previewBackground = Hud.Img(hoverPreview, "Preview backing", OzUi.GM950);
            previewBackground.rectTransform.Fill();
            var preview = Hud.Node("Minimap", hoverPreview).gameObject.AddComponent<RawImage>();
            preview.raycastTarget = false;
            var missing = Label(hoverPreview, "Minimap unavailable", 12, 104, 284, 16, OzUi.Muted);
            hoverPreview.gameObject.SetActive(false);

            for (int i = 0; i < replayEntries.Length; i++)
            {
                var entry = replayEntries[i];
                int y = i * 58;
                Action select = () => { replaySelected = entry; replayStatus = ""; dirty = true; };
                var row = Button(list, "", 0, y, 1728, select, entry == replaySelected, height: 54);
                ClipReplayText(Label(row, entry.Title, 20, 15, 530, 20, OzUi.Ink));
                var map = Hud.Img(row, "Map hover area", Color.clear);
                map.rectTransform.TL(568, 0, 390, 54);
                map.raycastTarget = true;
                ClipReplayText(Label(row, entry.Header.MapName, 576, 17, 369, 17, OzUi.Ink));
                map.gameObject.AddComponent<ReplayMapHover>().Changed = inside =>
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
                Label(row, entry.Mode, 966, 17, 161, 17, OzUi.Ink);
                Label(row, entry.Complete ? entry.Outcome.ToString() : "Incomplete", 1139, 17, 161, 17, OzUi.Ink);
                Label(row, entry.Header.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), 1311, 17, 220, 17, OzUi.Ink);
                Label(row, ReplayPlayback.Clock(entry.Duration), 1557, 17, 143, 17, OzUi.Ink);
            }

            var selected = replaySelected;
            bool available = selected != null;
            var resolved = available ? ReplayLibrary.Resolve(selected.Header) : default;
            if (available)
            {
                ClipReplayText(Label(library, selected.Title, 32, 588, 875, 27, OzUi.Ink));
                Label(library, $"{selected.Segments} recorded segment(s)  |  OpenZ-VK {selected.Header.Build}  |  {PerspectiveSummary(selected)}",
                    32, 630, 975, 17, OzUi.Muted);
                if (resolved.Error != null) Label(library, resolved.Error, 32, 667, 980, 17, OzUi.AlertText);
            }
            else Label(library, "Record a match with REC or import an .ozreplay file.", 54, 185, 910, 22, OzUi.Muted);
            Button(library, "PLAY REPLAY", 32, 727, 245, () =>
            {
                ReplayPlayback.Open(selected, resolved.Scene, resolved.Map);
                page = Page.Entry; dirty = true;
            }, primary: true, enabled: available && resolved.Error == null);
            Button(library, "RENAME", 290, 727, 175, () => OpenReplayDialog(ReplayDialog.Rename, selected.Title), enabled: available);
            Button(library, "IMPORT", 478, 727, 175, () => OpenReplayDialog(ReplayDialog.Import), enabled: replayImport == null);
            Button(library, "EXPORT", 666, 727, 175, () =>
                OpenReplayDialog(ReplayDialog.Export, Path.Combine(ReplayRecorder.DirectoryPath, selected.Header.MatchId.ToString("N") + "-export.ozreplay")),
                enabled: available && selected.Complete);
            Label(root, replayStatus, 74, 975, 1760, 19, OzUi.Amber);
            if (replayDialog != ReplayDialog.None) BuildReplayDialog();
        }

        string PerspectiveSummary(ReplayEntry entry) =>
            entry.HasPerspective ? "Recorder perspective available" : "Free Cam and team views";

        Texture ResolveReplayMinimap(string id)
        {
            if (OzPortfolioLibrary.Find(id) != null) return PortfolioPreview(id);
            if (OzAiMapGallery.Definition(id) == null) return null;
            var texture = Resources.Load<Texture2D>("OpenZ/AiMaps/Previews/" + id);
            if (texture) return texture;
            if (!replayMinimaps.TryGetValue(id, out texture))
                replayMinimaps[id] = texture = OzLevelInfo.Load(id).Mini;
            return texture;
        }

        readonly System.Collections.Generic.Dictionary<string, Texture2D> replayMinimaps =
            new System.Collections.Generic.Dictionary<string, Texture2D>(StringComparer.Ordinal);

        internal void ReplayFailed(string error)
        {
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
            if (text.graphic is Text legacy) legacy.supportRichText = false;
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
            var dialog = Panel(title, 410, page == Page.ReplayViewer ? 242 : 349, 1100, 255);
            Input(dialog, path ? "FILE PATH" : annotation ? "AT " + ReplayPlayback.Clock(replayNoteTick) : "REPLAY NAME",
                30, 96, 1040, replayText, value => replayText = value, path ? 1000 : annotation ? 400 : 80);
            Button(dialog, "CANCEL", 650, 182, 191, () => { replayDialog = ReplayDialog.None; dirty = true; });
            Button(dialog, path ? title : "SAVE", 850, 182, 220, SaveReplayDialog, true);
        }

        void SaveReplayDialog()
        {
            string value = replayText.Trim().Trim('"');
            if (value.Length == 0) return;
            try
            {
                switch (replayDialog)
                {
                    case ReplayDialog.Rename:
                        replaySelected.Details.title = value;
                        ReplayLibrary.Save(replaySelected);
                        break;
                    case ReplayDialog.Export:
                        ReplayLibrary.Export(replaySelected, value);
                        replayStatus = "Recording exported.";
                        break;
                    case ReplayDialog.Import:
                        replayStatus = "Validating recording...";
                        replayImport = Task.Run(() => ReplayLibrary.Import(value));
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
            replayNoteTick = game.World.TickIndex;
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
            var panel = Panel("RECORDING NOTES", 455, 315, 1010, 318);
            Label(panel, "Match time " + ReplayPlayback.Clock(replayNoteTick), 25, 61, 930, 17, OzUi.Muted);
            if (replayDialog == ReplayDialog.None)
            {
                Button(panel, "ADD BOOKMARK", 25, 112, 288, () => OpenReplayDialog(ReplayDialog.Bookmark));
                Button(panel, "ADD COMMENT", 331, 112, 288, () => OpenReplayDialog(ReplayDialog.Comment));
            }
            else
            {
                Input(panel, replayDialog == ReplayDialog.Comment ? "COMMENT" : "BOOKMARK NAME", 25, 125, 958,
                    replayText, value => replayText = value, 400);
                Button(panel, "SAVE", 740, 221, 243, SaveReplayDialog, true);
            }
            Label(panel, replayStatus, 25, 180, 680, 17, OzUi.Amber);
            Button(panel, "CANCEL", 25, 221, 239, CloseLiveReplayNotes);
        }

        void TickReplayPage()
        {
            if (replayImport?.IsCompleted == true)
            {
                if (replayImport.IsCompletedSuccessfully)
                {
                    ReloadReplayEntries(replayImport.Result);
                    replayStatus = "Recording imported.";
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
            if (page != Page.ReplayLibrary && page != Page.ReplayViewer) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (replayDialog != ReplayDialog.None) { replayDialog = ReplayDialog.None; dirty = true; }
                else if (page == Page.ReplayLibrary) CloseOverlay();
                else { replayControls = !replayControls; dirty = true; }
            }
            if (page == Page.ReplayViewer) TickReplayViewer();
        }
    }

    internal sealed class ReplayMapHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Action<bool> Changed;
        public void OnPointerEnter(PointerEventData _) => Changed?.Invoke(true);
        public void OnPointerExit(PointerEventData _) => Changed?.Invoke(false);
    }
}
