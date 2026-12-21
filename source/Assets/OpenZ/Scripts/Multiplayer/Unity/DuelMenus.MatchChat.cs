using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        const float MatchChatWidth = 500, MatchChatHeight = 170, ChatGap = 8;
        const float ChatPadding = 6, ChatButtonHeight = 22;
        const float ChatGripWidth = 18, ChatSendWidth = 54;
        const int ChatFontSize = 14;
        static readonly Vector2 MatchChatMinSize = new Vector2(300, 112);
        readonly List<RectTransform> matchChatObstacles = new List<RectTransform>();
        readonly List<Rect> chatOccupied = new List<Rect>();
        readonly List<float> chatCandidateX = new List<float>(), chatCandidateY = new List<float>();
        RectTransform matchChatPanel, chatNotices;
        InputField matchChatField;
        ScrollRect matchChatScroll;
        Text matchChatLog;
        Image chatTeamFace, chatAllFace;
        Vector2 matchChatPreferredSize = new Vector2(MatchChatWidth, MatchChatHeight);
        Vector2? matchChatPreferredPosition;
        Vector2? requestedChatPosition, requestedChatSize;

        internal bool MatchChatOpen => matchChatPanel;
        internal bool MatchChatOwnsPointer(Vector2 pointer) =>
            OpenZHud.Contains(matchChatPanel, pointer) || OpenZHud.Contains(chatNotices, pointer);

        bool MatchChatAllowed(OpenZHud hud) =>
            page == Page.Entry && R.InMatch && !R.EndLobbyOpen && !R.MatchMenusBlocked && !R.DebugPaused &&
            !(R.Game && R.Game.World.GameOver) && !OzConfirm.Blocks && !OzBehaviorOptions.CapturesInput &&
            !(hud && (hud.Modal || hud.TouchHelpShown || (hud.Help && hud.Help.IsOpen)));

        public void OpenChat()
        {
            var hud = OpenZHud.I;
            if (!canvas || !MatchChatAllowed(hud)) return;
            if (matchChatPanel)
            {
                if (matchChatPanel.gameObject.activeSelf) FocusMatchChat();
                return;
            }

            var background = Hud.Img(canvas.transform, "Match chat", OzUi.GM900);
            matchChatPanel = background.rectTransform.TL(0, 0, matchChatPreferredSize.x, matchChatPreferredSize.y);
            background.raycastTarget = true;
            Hud.Border(matchChatPanel, OzForkOptions.Accent);
            var title = Hud.Img(matchChatPanel, "Drag chat", OzUi.GM850);
            title.rectTransform.anchorMin = Vector2.up;
            title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(1, -ChatPadding - ChatButtonHeight - 3);
            title.rectTransform.offsetMax = new Vector2(-1, -1);
            title.raycastTarget = true;
            title.gameObject.AddComponent<MatchChatDragHandle>().Bind(this, matchChatPanel, false);
            Label(title.transform, "TEXT CHAT", 20, 7, 79, 13, OzForkOptions.Accent).graphic.raycastTarget = false;
            for (int i = 0; i < 3; i++)
                Hud.Img(title.transform, "Grip line", OzUi.Muted).rectTransform.TL(7, 10 + 3 * i, 8, 1);
            if (R.CanChooseChatAudience)
            {
                chatTeamFace = MatchChatButton(matchChatPanel, "TO TEAM", 104, ChatPadding, 68, () => SetChatAudience(false));
                chatAllFace = MatchChatButton(matchChatPanel, "TO ALL", 176, ChatPadding, 68, () => SetChatAudience(true));
                RefreshChatAudience();
            }
            var close = MatchChatButton(matchChatPanel, "X", 0, 0, 24, CloseMatchChat);
            close.rectTransform.Anchor(Vector2.one, Vector2.one, new Vector2(-ChatPadding, -ChatPadding),
                new Vector2(24, ChatButtonHeight));
            close.gameObject.name = "Close chat";

            float historyY = ChatPadding + ChatButtonHeight + 4;
            float composerTop = ChatPadding + ChatButtonHeight;
            var content = Scroll(matchChatPanel, 0, 0, 0, 0, false, 0);
            matchChatScroll = content.parent.GetComponent<ScrollRect>();
            matchChatScroll.viewport.Fill(ChatPadding, composerTop + 4, ChatPadding, historyY);
            content.anchorMin = Vector2.up;
            content.anchorMax = Vector2.one;
            content.anchoredPosition = Vector2.zero;
            matchChatLog = Hud.Node("Chat history", content).gameObject.AddComponent<Text>();
            matchChatLog.rectTransform.Fill(4, 2, 4, 2);
            matchChatLog.font = HudFonts.Body;
            ConfigureChatLog(matchChatLog, 12);
            matchChatLog.color = OzUi.Ink;
            matchChatLog.supportRichText = false;
            matchChatLog.raycastTarget = false;
            matchChatLog.verticalOverflow = VerticalWrapMode.Overflow;

            float sendRight = ChatGripWidth + 3;
            matchChatField = Input(matchChatPanel, "", 0, 0, 0, chat,
                value => chat = value, 240, ChatButtonHeight, ChatFontSize, ChatPadding);
            var field = (RectTransform)matchChatField.transform;
            field.anchorMin = Vector2.zero;
            field.anchorMax = Vector2.right;
            field.offsetMin = new Vector2(ChatPadding, ChatPadding);
            field.offsetMax = new Vector2(-sendRight - ChatSendWidth - 4, composerTop);
            matchChatField.onSubmit.AddListener(_ => SendMatchChat());

            var send = MatchChatButton(matchChatPanel, "SEND", 0, 0, ChatSendWidth, SendMatchChat);
            send.rectTransform.Anchor(Vector2.right, Vector2.right, new Vector2(-sendRight, ChatPadding),
                new Vector2(ChatSendWidth, ChatButtonHeight));
            var grip = Hud.Img(matchChatPanel, "Resize chat", Color.clear);
            grip.rectTransform.Anchor(Vector2.right, Vector2.right, new Vector2(-1, 1),
                new Vector2(ChatGripWidth, ChatButtonHeight));
            grip.raycastTarget = true;
            grip.gameObject.AddComponent<MatchChatDragHandle>().Bind(this, matchChatPanel, true);
            for (int i = 0; i < 3; i++)
            {
                var line = Hud.Img(grip.transform, "Grip line", OzUi.Muted);
                line.rectTransform.Anchor(Vector2.right, new Vector2(.5f, .5f),
                    new Vector2(-5 - 2 * i, 5 + 2 * i), new Vector2(3 + 5 * i, 1));
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            }
            RefreshMatchChatHistory();
            matchChatPanel.gameObject.SetActive(false);
        }

        void CloseMatchChat()
        {
            if (!matchChatPanel) return;
            matchChatPanel.gameObject.SetActive(false);
            Destroy(matchChatPanel.gameObject);
            matchChatPanel = null;
            matchChatField = null;
            matchChatScroll = null;
            matchChatLog = null;
            chatTeamFace = chatAllFace = null;
            requestedChatPosition = requestedChatSize = null;
        }

        void FocusMatchChat()
        {
            if (!EventSystem.current) return;
            EventSystem.current.SetSelectedGameObject(matchChatField.gameObject);
            matchChatField.ActivateInputField();
        }

        void SendMatchChat()
        {
            SendChat(matchChatField);
            FocusMatchChat();
        }

        void SetChatAudience(bool toAll)
        {
            R.ChatToAll = toAll;
            RefreshChatAudience();
            FocusMatchChat();
        }

        void RefreshChatAudience()
        {
            Color selected = Color.Lerp(OzUi.GM800, OzForkOptions.Accent, .45f);
            chatTeamFace.color = R.ChatToAll ? (Color)OzUi.GM800 : selected;
            chatAllFace.color = R.ChatToAll ? selected : (Color)OzUi.GM800;
        }

        void RefreshMatchChatHistory()
        {
            if (!matchChatLog) return;
            string messageHistory = string.Join("\n", R.Chat);
            ResizeMatchChatHistory(matchChatPanel.sizeDelta, messageHistory);
        }

        void ResizeMatchChatHistory(Vector2 size, string messageHistory = null)
        {
            var content = matchChatScroll.content;
            float viewport = matchChatScroll.viewport.rect.height;
            float position = matchChatScroll.verticalNormalizedPosition;
            bool follow = content.rect.height <= viewport || position <= .02f;
            matchChatPanel.sizeDelta = size;
            if (messageHistory != null) matchChatLog.text = messageHistory;
            viewport = matchChatScroll.viewport.rect.height;
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(viewport, matchChatLog.preferredHeight * .5f + 4));
            matchChatScroll.verticalNormalizedPosition = follow ? 0f : position;
        }

        static Image MatchChatButton(Transform parent, string caption, float x, float y, float width, Action action)
        {
            var face = Hud.Img(parent, caption, OzUi.GM800);
            face.rectTransform.TL(x, y, width, ChatButtonHeight);
            face.raycastTarget = true;
            Hud.Border(face.transform, OzUi.Ink2);
            var label = Hud.Label(face.transform, "Label", caption, 12, OzUi.Ink).FillParent(OzH.C, 4, 2, 4, 2);
            label.graphic.raycastTarget = false;
            FitButtonLabel(label);
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.onClick.AddListener(() => action());
            return face;
        }

        void BuildMatchNotices()
        {
            int incomingCount = 0;
            for (int i = 0; i < notices.Count; i++)
            {
                var entry = notices[i];
                if (entry.chat)
                {
                    if (!chatNotices)
                    {
                        chatNotices = Hud.Node("Incoming chat", root);
                        if (OpenZHud.I) OpenZHud.I.AddBlocker(chatNotices);
                    }
                    MatchChatButton(chatNotices, entry.text, 0, incomingCount * (ChatButtonHeight + 2), MatchChatWidth, OpenChat);
                    incomingCount++;
                    continue;
                }

                float y = 922 - (notices.Count - 1 - i) * 78;
                var notice = Panel("", 24, y, 1040, 74);
                notice.name = "Match notice";
                Label(notice, entry.text, 14, 10, 1010, 17, OzUi.Ink).Body(14, 10, 1010);
                matchChatObstacles.Add(notice);
            }
            if (!chatNotices) return;
            chatNotices.TL(0, 0, MatchChatWidth, incomingCount * (ChatButtonHeight + 2) - 2);
            chatNotices.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!matchChatPanel && !chatNotices) return;
            var hud = OpenZHud.I;
            bool allowed = MatchChatAllowed(hud);
            if (matchChatPanel && (!allowed || Keyboard.current?.escapeKey.wasPressedThisFrame == true))
                CloseMatchChat();

            if (chatNotices && (!allowed || matchChatPanel)) chatNotices.gameObject.SetActiveFast(false);
            var panel = matchChatPanel ? matchChatPanel : allowed ? chatNotices : null;
            if (!panel) return;

            float canvasScale = canvas.scaleFactor;
            var viewport = new Vector2(Screen.width / canvasScale, Screen.height / canvasScale);
            chatOccupied.Clear();
            if (hud) hud.CollectMatchChatObstacles(chatOccupied, canvasScale, chatNotices);
            foreach (var obstacle in matchChatObstacles) AddObstacle(obstacle);
            AddObstacle(ghostBand);

            bool wasVisible = panel.gameObject.activeSelf;
            bool fits = panel == matchChatPanel ? PlaceMatchChat(viewport) : PlaceChatNotices(viewport);
            panel.gameObject.SetActiveFast(fits);
            if (panel == matchChatPanel)
            {
                if (!fits) CloseMatchChat();
                else if (!wasVisible) FocusMatchChat();
            }

            void AddObstacle(RectTransform obstacle)
            {
                if (obstacle && obstacle.gameObject.activeInHierarchy)
                    chatOccupied.Add(OpenZHud.OverlayRect(obstacle, canvasScale));
            }
        }

        internal void DragMatchChat(RectTransform panel, Vector2 start, Vector2 screenDelta, bool resize)
        {
            if (panel != matchChatPanel) return;
            var delta = new Vector2(screenDelta.x, -screenDelta.y) / canvas.scaleFactor;
            if (resize) requestedChatSize = start + delta;
            else requestedChatPosition = start + delta;
        }

        internal void FinishMatchChatDrag(RectTransform panel)
        {
            if (panel == matchChatPanel && panel.gameObject.activeSelf) FocusMatchChat();
        }

        bool PlaceMatchChat(Vector2 viewport)
        {
            var current = ChatRect(matchChatPanel);
            if (requestedChatPosition is Vector2 destination)
            {
                requestedChatPosition = null;
                if (FindChatSlot(current.size, viewport, destination, out var position))
                {
                    matchChatPreferredPosition = position;
                    SetChatPosition(matchChatPanel, position);
                    return true;
                }
            }

            bool currentFits = matchChatPanel.gameObject.activeSelf && MatchChatFits(current, viewport);
            if (requestedChatSize is Vector2 requestedSize)
            {
                requestedChatSize = null;
                if (currentFits)
                {
                    var size = ConstrainChatSize(current, requestedSize, viewport);
                    matchChatPreferredPosition = current.position;
                    matchChatPreferredSize = size;
                    if (current.size != size) ResizeMatchChatHistory(size);
                    return true;
                }
            }

            // Keep the chat stationary unless its current space or its preferred size changes.
            if (currentFits && current.size == matchChatPreferredSize) return true;
            foreach (float scale in MatchChatScales)
            {
                var size = Vector2.Max(MatchChatMinSize, matchChatPreferredSize * scale);
                if (currentFits && size == current.size) return true;
                if (!FindChatSlot(size, viewport, matchChatPreferredPosition, out var position)) continue;
                SetChatPosition(matchChatPanel, position);
                if (size != current.size) ResizeMatchChatHistory(size);
                return true;
            }
            if (currentFits) return true;
            if (!FindChatSlot(MatchChatMinSize, viewport, matchChatPreferredPosition, out var minimumPosition)) return false;
            SetChatPosition(matchChatPanel, minimumPosition);
            if (current.size != MatchChatMinSize) ResizeMatchChatHistory(MatchChatMinSize);
            return true;
        }

        Vector2 ConstrainChatSize(Rect current, Vector2 requested, Vector2 viewport)
        {
            var available = viewport - current.position - Vector2.one * ChatGap;
            var target = Vector2.Min(available, Vector2.Max(MatchChatMinSize, requested));
            if (MatchChatFits(new Rect(current.position, target), viewport)) return target;
            chatCandidateX.Clear();
            chatCandidateX.Add(target.x);
            foreach (var obstacle in chatOccupied)
            {
                float width = obstacle.xMin - ChatGap - current.xMin;
                if (width >= MatchChatMinSize.x && width < target.x) chatCandidateX.Add(width);
            }

            var best = current.size;
            float bestDistance = float.PositiveInfinity;
            foreach (float width in chatCandidateX)
            {
                float height = target.y;
                foreach (var obstacle in chatOccupied)
                {
                    if (obstacle.xMax + ChatGap <= current.xMin || obstacle.xMin - ChatGap >= current.xMin + width ||
                        obstacle.yMax + ChatGap <= current.yMin) continue;
                    height = Mathf.Min(height, obstacle.yMin - ChatGap - current.yMin);
                }
                if (height < MatchChatMinSize.y) continue;
                var size = new Vector2(width, height);
                float distance = (target - size).sqrMagnitude;
                if (distance >= bestDistance || !MatchChatFits(new Rect(current.position, size), viewport)) continue;
                best = size;
                bestDistance = distance;
            }
            return best;
        }

        bool PlaceChatNotices(Vector2 viewport)
        {
            var current = ChatRect(chatNotices);
            if (chatNotices.gameObject.activeSelf && chatNotices.localScale.x == 1f && MatchChatFits(current, viewport))
                return true;
            foreach (float scale in MatchChatScales)
            {
                if (!FindChatSlot(chatNotices.sizeDelta * scale, viewport, null, out var position)) continue;
                SetChatPosition(chatNotices, position);
                chatNotices.localScale = Vector3.one * scale;
                return true;
            }
            return false;
        }

        static Rect ChatRect(RectTransform panel) => new Rect(panel.anchoredPosition.x, -panel.anchoredPosition.y,
            panel.sizeDelta.x * panel.localScale.x, panel.sizeDelta.y * panel.localScale.y);

        static void SetChatPosition(RectTransform panel, Vector2 position) =>
            panel.anchoredPosition = new Vector2(position.x, -position.y);

        bool FindChatSlot(Vector2 size, Vector2 viewport, Vector2? desiredPosition, out Vector2 position)
        {
            position = default;
            float right = viewport.x - ChatGap - size.x, bottom = viewport.y - ChatGap - size.y;
            if (right < ChatGap || bottom < ChatGap) return false;
            var desired = desiredPosition ?? new Vector2(ChatGap, bottom);
            desired.x = Mathf.Clamp(desired.x, ChatGap, right);
            desired.y = Mathf.Clamp(desired.y, ChatGap, bottom);
            if (MatchChatFits(new Rect(desired, size), viewport))
            {
                position = desired;
                return true;
            }

            // Edge candidates also find clear positions when the requested point is over a menu.
            chatCandidateX.Clear();
            chatCandidateY.Clear();
            chatCandidateX.Add(desired.x);
            chatCandidateX.Add(ChatGap);
            chatCandidateX.Add(right);
            chatCandidateY.Add(desired.y);
            chatCandidateY.Add(bottom);
            chatCandidateY.Add(ChatGap);
            foreach (var obstacle in chatOccupied)
            {
                chatCandidateX.Add(Mathf.Clamp(obstacle.xMin - ChatGap - size.x, ChatGap, right));
                chatCandidateX.Add(Mathf.Clamp(obstacle.xMax + ChatGap, ChatGap, right));
                chatCandidateY.Add(Mathf.Clamp(obstacle.yMin - ChatGap - size.y, ChatGap, bottom));
                chatCandidateY.Add(Mathf.Clamp(obstacle.yMax + ChatGap, ChatGap, bottom));
            }

            float bestDistance = float.PositiveInfinity;
            foreach (float y in chatCandidateY)
            foreach (float x in chatCandidateX)
            {
                var candidate = new Vector2(x, y);
                float distance = (candidate - desired).sqrMagnitude;
                if (distance >= bestDistance || !MatchChatFits(new Rect(candidate, size), viewport)) continue;
                bestDistance = distance;
                position = candidate;
            }
            return !float.IsPositiveInfinity(bestDistance);
        }

        static readonly float[] MatchChatScales = { 1f, .85f, .7f };

        bool MatchChatFits(Rect box, Vector2 viewport)
        {
            const float rounding = .001f;
            if (box.xMin < ChatGap - rounding || box.yMin < ChatGap - rounding ||
                box.xMax > viewport.x - ChatGap + rounding || box.yMax > viewport.y - ChatGap + rounding) return false;
            box.xMin -= ChatGap - rounding;
            box.xMax += ChatGap - rounding;
            box.yMin -= ChatGap - rounding;
            box.yMax += ChatGap - rounding;
            foreach (var obstacle in chatOccupied)
                if (box.Overlaps(obstacle)) return false;
            return true;
        }
    }

    internal sealed class MatchChatDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        DuelMenus menus;
        RectTransform panel;
        bool resize;
        Vector2 start;

        internal void Bind(DuelMenus owner, RectTransform target, bool resizePanel)
        {
            menus = owner;
            panel = target;
            resize = resizePanel;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            start = resize ? panel.sizeDelta : new Vector2(panel.anchoredPosition.x, -panel.anchoredPosition.y);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                menus.DragMatchChat(panel, start, eventData.position - eventData.pressPosition, resize);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) menus.FinishMatchChatDrag(panel);
        }
    }
}
