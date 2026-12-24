using System.Linq;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using SetupPanel = OpenZ.Multiplayer.DuelRuntime.SetupPanel;
using SetupView = OpenZ.Multiplayer.DuelRuntime.RoomSetupView;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        bool LocalLobbyOverlay => onlinePopup is OnlinePopup.Connection or OnlinePopup.Versions || onlinePlayerMenu == "self";
        float onlineProfileScroll = 1;
        float onlinePresetScroll = 1;
        float onlineRosterPosition = 1;
        string[] setupProfileNames, setupPresetNames, setupPresetFormations;
        string[] setupWindowNames, setupWindowFormations;
        SetupView setupChoiceWindow;
        ScrollRect setupProfileViewport, setupPresetViewport;
        int setupClick, observedSetupClick;
        SetupView displayedSetup;
        InputField retainedLobbyChatInput;
        RectTransform setupMarker;
        RawImage setupPulse;
        float setupPulseUntil;
        bool setupPointerVisible;
        Vector2 setupMarkerPosition;
        static Texture2D setupRing;

        bool FollowingHost => OnlineRoomPage && R.HostedRoom == null && !R.EndLobbyOpen;

        void ResetSetupFollow()
        {
            onlineProfileScroll = onlinePresetScroll = onlineRosterPosition = 1;
            displayedSetup = null;
            setupChoiceWindow = null;
            setupWindowNames = setupWindowFormations = null;
            observedSetupClick = setupClick = 0;
            setupPulseUntil = 0;
            setupPointerVisible = false;
        }

        void LockGuestSetup(int first)
        {
            if (R.HostedRoom != null || !OnlineRoomPage) return;
            for (int i = first; i < root.childCount; i++)
            {
                var node = root.GetChild(i);
                var group = node.GetComponent<CanvasGroup>() ?? node.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                group.blocksRaycasts = false;
            }
        }

        void SelectOnlineSetupTab(int tab)
        {
            if (FollowingHost) return;
            roomTab = tab;
            CloseOnlinePlayerMenu();
            combatDropdown = roomPresets = false;
            OpenOnlinePopup(OnlinePopup.None);
        }

        void FollowSetupNavigation()
        {
            if (!FollowingHost) return;
            if (LocalLobbyOverlay) { displayedSetup = null; return; }
            var view = R.HostSetup;
            if (view == null)
            {
                displayedSetup = null;
                return;
            }
            if (view.SameNavigation(displayedSetup)) return;
            roomTab = view.Panel == SetupPanel.AllowedUnits ? AllowedUnitsTab : view.Tab;
            // Keep the original wire indices. The retired Match tab occupied slot zero.
            commonSection = view.CommonTab == 0 && view.CombatRules ? CommonSection.UnitBehavior :
                (CommonSection)Mathf.Clamp(view.CommonTab - 1, 0, CommonTabs.Length - 1);
            onlinePlayerSeat = view.Seat;
            onlinePopup = view.Panel switch
            {
                SetupPanel.Maps => OnlinePopup.Maps,
                SetupPanel.ActivePlayers => OnlinePopup.ActivePlayers,
                SetupPanel.Units => OnlinePopup.Units,
                SetupPanel.AiHelp => OnlinePopup.AiHelp,
                _ => OnlinePopup.None
            };
            roomPresets = view.Panel == SetupPanel.Presets;
            combatDropdown = view.Panel == SetupPanel.CombatProfiles;
            if (view.Panel != displayedSetup?.Panel || view.ChoiceStart != displayedSetup?.ChoiceStart)
            {
                if (combatDropdown) onlineProfileScroll = view.Scroll / SetupView.ScrollScale;
                if (roomPresets) onlinePresetScroll = view.Scroll / SetupView.ScrollScale;
            }
            if (view.Panel == SetupPanel.Position)
            {
                onlinePlayerMenu = "seat:" + view.PositionSeat;
                onlineBotModern = view.BotGeneration == 0 ? null : view.BotGeneration == 2;
                if (displayedSetup?.Panel != SetupPanel.Position)
                    onlineRosterPosition = view.Scroll / SetupView.ScrollScale;
            }
            else if (IsPositionSetupMenu(out _)) CloseOnlinePlayerMenu();
            onlineUnitFort = view.Fort;
            onlineUnitSlot = view.Slot;
            onlineUnitSelected = view.Unit;
            if (view.Panel is SetupPanel.Maps or SetupPanel.ActivePlayers)
            {
                onlineMapPage = view.MapPage;
                onlineMapSize = view.MapSize;
                onlineOfficial = view.Official;
                onlineWorld = view.World ?? "";
                onlineSource = (MapSource)view.MapSource;
                onlineProposedMap = view.Map;
            }
            if (view.Panel == SetupPanel.AiHelp)
            {
                onlineAiIdle = view.AiIdle;
                onlineAiCapture = view.AiCapture;
            }
            if (displayedSetup == null) observedSetupClick = view.Click;
            displayedSetup = view;
            dirty = true;
        }

        void UpdateHostSetup()
        {
            if (!OnlineRoomPage || !root || R.EndLobbyOpen) return;
            if (R.HostedRoom != null)
            {
                ShareHostSetup();
                return;
            }
            var view = FollowingHost && !LocalLobbyOverlay ? R.HostSetup : null;
            if (view != null)
            {
                float scroll = view.Scroll / SetupView.ScrollScale;
                switch (view.Panel)
                {
                    case SetupPanel.CombatProfiles: FollowSetupScroll(setupProfileViewport, scroll, ref onlineProfileScroll); break;
                    case SetupPanel.Presets: FollowSetupScroll(setupPresetViewport, scroll, ref onlinePresetScroll); break;
                    case SetupPanel.Position: FollowSetupScroll(skirmishTeamViewport, scroll, ref onlineRosterPosition); break;
                }
            }
            if (!setupMarker)
            {
                setupPointerVisible = false;
                return;
            }
            if (view?.Pointer != true)
            {
                setupPointerVisible = false;
                setupMarker.gameObject.SetActive(false);
                if (view != null) observedSetupClick = view.Click;
                return;
            }
            var target = new Vector2(view.X, -Mathf.Max(view.Y,view.DialogY));
            setupMarkerPosition = setupPointerVisible
                ? Vector2.Lerp(setupMarkerPosition, target, SetupFollowBlend) : target;
            setupMarker.anchoredPosition = setupMarkerPosition;
            setupMarker.gameObject.SetActive(true);
            setupPointerVisible = true;
            if (observedSetupClick != view.Click)
            {
                observedSetupClick = view.Click;
                setupPulseUntil = Time.unscaledTime + .28f;
            }
            float pulse = Mathf.Clamp01((setupPulseUntil - Time.unscaledTime) / .28f);
            setupPulse.color = new Color(.42f, .92f, .97f, pulse * .8f);
            setupPulse.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.95f, 1f, pulse);
        }

        static float SetupFollowBlend => 1f - Mathf.Exp(-Time.unscaledDeltaTime * 40f);

        static void FollowSetupScroll(ScrollRect viewport, float target, ref float position)
        {
            if (!viewport || position == target || viewport.content.rect.height <= viewport.viewport.rect.height) return;
            position = Mathf.Abs(target - position) < .0001f ? target : Mathf.Lerp(position, target, SetupFollowBlend);
            viewport.StopMovement();
            viewport.verticalNormalizedPosition = position;
        }

        void ShareHostSetup()
        {
            bool positionMenu = IsPositionSetupMenu(out int setupSeat);
            var panel = onlinePopup switch
            {
                OnlinePopup.Maps => SetupPanel.Maps,
                OnlinePopup.ActivePlayers => SetupPanel.ActivePlayers,
                OnlinePopup.Units => SetupPanel.Units,
                OnlinePopup.AiHelp => SetupPanel.AiHelp,
                _ => roomTab == AllowedUnitsTab ? SetupPanel.AllowedUnits : roomPresets ? SetupPanel.Presets :
                    combatDropdown ? SetupPanel.CombatProfiles :
                    positionMenu ? SetupPanel.Position : SetupPanel.Rules
            };
            var mouse = Mouse.current;
            Vector2 point = default;
            bool privatePanel = onlinePlayerMenu != null && !positionMenu || roomModeration != null || OzConfirm.Blocks ||
                onlinePopup is OnlinePopup.Bans or OnlinePopup.InvitationLink or OnlinePopup.InvitePlayers or OnlinePopup.Connection or
                    OnlinePopup.Versions or OnlinePopup.GhostsNotice;
            bool pointer = Application.isFocused && !privatePanel && mouse != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, mouse.position.ReadValue(), null, out point);
            point -= new Vector2(root.rect.xMin, root.rect.yMax);
            point.y = -point.y;
            bool tabs = point.y >= 125 && point.y < 172 && point.x >= 60 && point.x <= 1860;
            bool dialog = panel is SetupPanel.Maps or SetupPanel.ActivePlayers or SetupPanel.Units or SetupPanel.AllowedUnits
                or SetupPanel.AiHelp or SetupPanel.Presets;
            bool setupArea = point.y >= (dialog ? 80 : 185) && point.y < (dialog ? 990 : 766) &&
                point.x >= 60 && point.x <= 1860;
            pointer &= tabs || setupArea;
            if (pointer && mouse.leftButton.wasPressedThisFrame) setupClick = setupClick == int.MaxValue ? 1 : setupClick + 1;
            if (!R.SampleRoomSetup()) return;
            var view = new SetupView
            {
                AllowGhosts = R.AllowFindPlayersLiveObservers,
                Tab = roomTab == AllowedUnitsTab ? 0 : roomTab, CommonTab = (int)commonSection + 1, Panel = panel, Seat = roomTab == 3 ? onlinePlayerSeat : 0, Pointer = pointer, CombatRules = roomTab == 4,
                X = pointer ? Mathf.Clamp(Mathf.RoundToInt(point.x), 0, 1920) : 0,
                Y = pointer ? Mathf.Clamp(Mathf.RoundToInt(point.y), 0, 765) : 0,
                DialogY = pointer && dialog ? Mathf.Clamp(Mathf.RoundToInt(point.y),0,990) : 0,
                Click = setupClick
            };
            if (panel is SetupPanel.Maps or SetupPanel.ActivePlayers)
            {
                view.MapPage = onlineMapPage;
                view.MapSize = onlineMapSize;
                view.Official = onlineOfficial;
                view.World = onlineWorld;
                view.MapSource = (int)onlineSource;
                view.Map = onlineProposedMap;
                if (panel == SetupPanel.ActivePlayers)
                {
                    var members = R.HostedRoom.Members;
                    for (int i = 0; i < members.Length && i < 32; i++)
                        if (onlineActives.Contains(members[i].Id)) view.ActivePlayers |= 1 << i;
                }
            }
            else if (panel == SetupPanel.Units)
            {
                view.Fort = onlineUnitFort;
                view.Slot = onlineUnitSlot;
                view.Unit = onlineUnitSelected;
            }
            else if (panel == SetupPanel.AiHelp)
            {
                view.AiIdle = onlineAiIdle;
                view.AiCapture = onlineAiCapture;
            }
            else if (panel == SetupPanel.CombatProfiles)
                ShareSetupChoices(view, setupProfileNames, null, onlineProfileScroll, 42, 222, 10);
            else if (panel == SetupPanel.Presets)
                ShareSetupChoices(view, setupPresetNames, setupPresetFormations, onlinePresetScroll, 64, 490, 0);
            else if (panel == SetupPanel.Position)
            {
                view.PositionSeat = setupSeat;
                view.BotGeneration = onlineBotModern == null ? 0 : onlineBotModern.Value ? 2 : 1;
                view.Scroll = QuantizeSetupScroll(onlineRosterPosition);
            }
            R.PublishRoomSetup(view);
        }

        static string SetupChoiceLabel(string value, int length) =>
            new string((value ?? "").Where(c => !char.IsControl(c) && c != '<' && c != '>').Take(length).ToArray());

        static int QuantizeSetupScroll(float scroll) => Mathf.RoundToInt(Mathf.Clamp01(scroll) * SetupView.ScrollScale);

        void ShareSetupChoices(SetupView view, string[] choices, string[] formations, float scroll, int row, int viewport, int padding)
        {
            view.Scroll = QuantizeSetupScroll(scroll);
            if (choices == null) return;
            view.ChoiceCount = choices.Length;
            float offset = Mathf.Max(0, choices.Length * row + padding - viewport) * (1 - scroll);
            view.ChoiceStart = Mathf.Max(0, Mathf.FloorToInt(offset / row) - 1);
            if (setupChoiceWindow?.ChoiceStart != view.ChoiceStart || setupWindowNames != choices || setupWindowFormations != formations)
            {
                int count = Math.Min(12, choices.Length - view.ChoiceStart);
                view.Choices = new string[count];
                Array.Copy(choices, view.ChoiceStart, view.Choices, 0, count);
                if (formations != null)
                {
                    view.Formations = new string[count];
                    Array.Copy(formations, view.ChoiceStart, view.Formations, 0, count);
                }
                setupChoiceWindow = view;
                setupWindowNames = choices;
                setupWindowFormations = formations;
            }
            else
            {
                view.Choices = setupChoiceWindow.Choices;
                view.Formations = setupChoiceWindow.Formations;
            }
        }

        bool IsPositionSetupMenu(out int seat)
        {
            seat = -1;
            return onlinePlayerMenu != null && onlinePlayerMenu.StartsWith("seat:", StringComparison.Ordinal) &&
                int.TryParse(onlinePlayerMenu.Substring(5), out seat);
        }

        void DrawSetupMarker()
        {
            if (!FollowingHost) return;
            setupMarker = Hud.Node("Host setup pointer", root);
            setupMarker.TL(0, 0, 0, 0);
            setupMarker.gameObject.AddComponent<Canvas>();
            var group = setupMarker.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            if (!setupRing)
            {
                const int size = 40;
                setupRing = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Host pointer ring" };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float radius = Vector2.Distance(new Vector2(x, y), new Vector2(19.5f, 19.5f));
                        float opacity = Mathf.Clamp01(1.5f - Mathf.Abs(radius - 16f));
                        pixels[y * size + x] = new Color(1, 1, 1, opacity);
                    }
                setupRing.SetPixels32(pixels);
                setupRing.Apply(false, true);
            }
            setupPulse = Ring(34, new Color(.42f, .92f, .97f, 0));
            Ring(27, new Color(.42f, .92f, .97f));
            var badge = Hud.Img(setupMarker, "Host label", new Color(.07f, .12f, .11f, .96f));
            badge.rectTransform.TL(16, -31, 57, 23);
            Hud.Label(badge.transform, "Host", "HOST", 13, new Color(.54f, .95f, .98f)).FillParent(OzH.C);
            setupMarker.gameObject.SetActive(false);

            RawImage Ring(float size, Color color)
            {
                var ring = Hud.Node("Ring", setupMarker).gameObject.AddComponent<RawImage>();
                ring.texture = setupRing;
                ring.color = color;
                ring.raycastTarget = false;
                ring.rectTransform.TL(-size / 2, -size / 2, size, size);
                ring.rectTransform.pivot = new Vector2(.5f, .5f);
                ring.rectTransform.anchoredPosition = Vector2.zero;
                return ring;
            }
        }

        void FitSetupDialog(RectTransform shade, RectTransform panel, float width, float height)
        {
            shade.TL(0, 117, 1920, 649);
            float scale = Mathf.Min(1, 603 / height);
            panel.TL((1920 - width * scale) / 2, 151, width, height);
            panel.localScale = Vector3.one * scale;
        }
    }
}
