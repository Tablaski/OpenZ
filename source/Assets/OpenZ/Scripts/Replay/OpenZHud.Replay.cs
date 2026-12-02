using OpenZ.Replay;
using UnityEngine;
using UnityEngine.UI;

namespace OpenZ
{
    public partial class OpenZHud
    {
        static Sprite replayRecordCircle, replayRecordRing;
        HudButton replayRecordButton;
        Image replayRecordDot;
        bool replayRecordActive;

        void BuildReplayRecordButton()
        {
            if (IsReplayViewer) return;
            replayRecordButton = HudButton.Make(cmdBar, "RecordReplay", null, new Vector2(42, OzLayout.KeyH), HudButtonKind.Key);
            replayRecordButton.Rt.Place(new OzRect(OzLayout.CommandBar.w + 6, OzLayout.KeyY, 42, OzLayout.KeyH));
            replayRecordButton.OnClick = _ =>
            {
                ReplayRecorder.Toggle(game);
                RefreshReplayRecordButton();
            };
            replayRecordButton.OnRightClick = _ =>
            {
                if (ReplayRecorder.Recording(game)) Multiplayer.DuelRuntime.I?.Menus.ShowLiveReplayNotes(game);
            };
            Hud.Label(replayRecordButton.Content, "Label", "REC", 12, OzUi.Ink).At(21, 6, OzH.C, false, 42);
            replayRecordDot = Hud.Img(replayRecordButton.Content, "Recording status", Color.white);
            replayRecordDot.rectTransform.TL(14, 24, 14, 14);
            replayRecordDot.raycastTarget = false;
            AddBlocker(replayRecordButton.Rt);
            RefreshReplayRecordButton();
        }

        void RefreshReplayRecordButton()
        {
            if (replayRecordButton == null) return;
            replayRecordButton.Rt.gameObject.SetActiveFast(ReplayRecorder.CanRecord(game));
            bool recording = ReplayRecorder.Recording(game);
            if (recording == replayRecordActive && replayRecordButton.Tooltip != null) return;
            replayRecordActive = recording;
            replayRecordButton.Tooltip = recording ? "STOP RECORDING REPLAY|Right click to add a bookmark or comment." : "START RECORDING REPLAY";
            replayRecordDot.color = recording ? new Color32(245, 65, 65, 255) : new Color32(153, 62, 62, 255);
            if (recording && !replayRecordCircle) replayRecordCircle = BuildReplayRecordDot(false);
            if (!recording && !replayRecordRing) replayRecordRing = BuildReplayRecordDot(true);
            replayRecordDot.sprite = recording ? replayRecordCircle : replayRecordRing;
        }

        static Sprite BuildReplayRecordDot(bool ring)
        {
            const int size = 24;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Replay recording indicator" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float radius = Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * (size * .5f));
                float alpha = Mathf.Clamp01(size * .5f - radius);
                if (ring) alpha *= Mathf.Clamp01(radius - (size * .5f - 4));
                pixels[y * size + x] = new Color(1, 1, 1, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f);
        }
    }
}
