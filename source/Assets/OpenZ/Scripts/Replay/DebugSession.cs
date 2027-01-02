using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpenZ.Multiplayer;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ.Replay
{
    [DefaultExecutionOrder(-50)]
    internal sealed partial class DebugSession : MonoBehaviour
    {
        static DebugSession active;
        readonly List<DebugMark> marks = new List<DebugMark>();
        readonly List<int> selectedUnits = new List<int>();
        readonly Dictionary<int, DebugUnit> inspectedUnits = new();
        long inspectionRequestTick = -1, inspectedTick = -1;
        int inspectionSelection, requestedSelection;
        double nextInspectionRequest;
        ZGame game;
        OpenZHud hud;
        ZWorld world;
        DebugCapture capture;
        Task<string> finishedAnalysis;
        DebugClip clip;
        byte[] incidentImage;
        bool incidentDuringPlacement;
        bool capturingIncidentImage, capturingHighlights;
        readonly Dictionary<DebugMark, (Vector3 focus, float height, Vector3 position, Quaternion rotation, float fov, bool fog)> views = new();
        RtsCamera cameraView;
        Camera lens;
        DebugReport report;
        Task<(string path, string notice)> saving;
        bool armed, pending, reading, oldPaused, analysis;
        readonly List<Task> reportWrites = new();
        internal bool HasRecording => capture != null;
        float oldScale;
        const double DoubleTabInterval = .40;
        double pressedAt = double.NegativeInfinity, noticeUntil, playTick, nextNetworkSample;
        long firstTick, selectedTick;
        int nextMark, selectedUnit, releasedFrame = -1;
        string description = "", status, savedPath;

        internal static DebugSession For(ZGame game) => active && active.game == game ? active : null;
        internal static bool ControlsInput(ZGame game) => For(game) is DebugSession debug &&
            (debug.clip != null || debug.pending || debug.releasedFrame == Time.frameCount);
        internal static bool SuppressAutomaticCapture { get; set; }
        internal bool Armed => armed;
        internal bool Reviewing => clip != null;
        bool CanReviewHistory => clip?.Visuals?.Frames.Length > 0 && FirstReplayTick < report.triggerTick;
        long FirstReplayTick => clip?.Visuals?.Frames.Length > 0 ? Math.Max(firstTick, clip.Visuals.Frames[0].Tick) : firstTick;
        internal bool CanScrollReviewCamera => clip != null && !pending && !capturingIncidentImage && !capturingHighlights;
        internal bool CapturingIncidentImage => capturingIncidentImage;
        internal DebugFrame RecordedSelectionFrame => !pending && !capturingIncidentImage && !capturingHighlights &&
            (selectedUnits.Count > 0 || marks.Count > 0) ? clip?.At(selectedTick) : null;
        internal bool IsRecordedSelected(int id) => selectedUnits.Contains(id);
        readonly Dictionary<int, DebugMark> routeMarks = new();
        long routeMarkTick = -1;

        internal bool ShowRecordedRoute(DebugUnit unit)
        {
            if (IsRecordedSelected(unit.id)) return true;
            if (marks.Count == 0) return false;
            if (!reviewFogHidden && world.Get(unit.id) is ZObject live && OzFogOfWar.Covers(live)) return false;
            if (routeMarkTick != selectedTick)
            {
                routeMarks.Clear();
                foreach (var mark in marks)
                    if (mark.tick <= selectedTick && (!routeMarks.TryGetValue(mark.number, out var previous) ||
                        previous.tick < mark.tick)) routeMarks[mark.number] = mark;
                routeMarkTick = selectedTick;
            }
            foreach (var mark in routeMarks.Values)
                if (!mark.removed && (mark.unit == unit.id || mark.unit < 0 &&
                    unit.x >= mark.x && unit.x <= mark.endX && unit.y >= mark.y && unit.y <= mark.endY))
                    return true;
            return false;
        }
        internal DebugUnit InspectedUnit(DebugFrame frame, DebugUnit unit) =>
            inspectedTick == frame.tick && inspectedUnits.TryGetValue(unit.id, out var detail) ? detail : unit;
        internal const string ShowIntentsKey = "oz_vk_debug_show_intents";
        bool showIntents;
        internal bool CanOpen => armed && capture != null && clip == null && !pending && saving == null && game.World != null &&
            !game.World.GameOver && (!DuelRuntime.Active || DuelRuntime.I.CanStartDebugPause);

        internal void Initialize(ZGame owner, OpenZHud ownerHud)
        {
            active = this;
            game = owner;
            hud = ownerHud;
            showIntents = PlayerPrefs.GetInt(ShowIntentsKey, 1) != 0;
        }

        void Update()
        {
            if (!game || game.World == null) return;
            if (world != game.World)
            {
                Close(false);
                ClearModels();
                FinishRecording();
                finishedAnalysis = null;
                world = game.World;
                armed = !SuppressAutomaticCapture && OzBattleOptions.AutoDebug;
                pressedAt = double.NegativeInfinity;
                analysis = !SuppressAutomaticCapture && OzBattleOptions.RecordAnalysis;
                capture = armed || analysis ? BeginCapture(game, review: armed) : null;
                DuelRuntime.I?.DebugArmChanged();
            }
            if (capture != null && world.GameOver && clip == null)
            {
                FinishRecording();
                armed = false;
                DuelRuntime.I?.DebugArmChanged();
                ClearModels();
            }
            if (!cameraView)
            {
                cameraView = FindFirstObjectByType<RtsCamera>();
                lens = cameraView ? cameraView.GetComponent<Camera>() : null;
            }
            var kb = Keyboard.current;
            if (pending)
            {
                if (DuelRuntime.Active && DuelRuntime.I.DebugOwnsPause)
                {
                    if (world.TickIndex >= DuelRuntime.I.DebugPauseTick)
                    {
                        pending = false;
                        report.pauseTick = DuelRuntime.I.DebugPauseTick;
                        report.match = DuelRuntime.I.DebugMatchId;
                    }
                }
                else if (!DuelRuntime.Active || DuelRuntime.I.DebugPaused)
                {
                    pending = false;
                    Close(false);
                    status = "Debug pause was not acknowledged.";
                    noticeUntil = Time.unscaledTimeAsDouble + 3;
                }
            }
            if (armed && DuelRuntime.Active && capture != null && Time.unscaledTimeAsDouble >= nextNetworkSample)
            {
                nextNetworkSample = Time.unscaledTimeAsDouble + 1;
                var network = DuelRuntime.I;
                capture.NetworkSample(network.DebugTransport, network.Connected, network.PingMs);
            }
            if (clip != null && DoubleTabPressed(kb, !pending && !capturingIncidentImage && !capturingHighlights && Application.isFocused))
                Close(true);
            if (reading && CanReviewHistory && !pending)
            {
                playTick = Math.Min(report.triggerTick,
                    playTick + Time.unscaledDeltaTime * ReplayPlayback.Speeds[speedIndex] / ZConst.TICK);
                selectedTick = ReviewTick((long)playTick);
                if (selectedTick >= report.triggerTick) reading = false;
            }
            RequestSelectedUnitDetails();
            if (clip != null && !pending && !capturingIncidentImage && !capturingHighlights && saving == null && battlefieldControl == 0 &&
                Application.isFocused && !EditingText && kb?.spaceKey.wasPressedThisFrame == true)
                TogglePlayback();
            if (saving?.IsCompleted == true)
            {
                if (saving.IsCompletedSuccessfully)
                {
                    (savedPath, status) = saving.Result;
                }
                else
                {
                    status = "Could not save the report.";
                    UnityEngine.Debug.LogWarning("Debug report export failed: " + saving.Exception.GetBaseException().GetType().Name);
                }
                saving = null;
                noticeUntil = Time.unscaledTimeAsDouble + 8;
            }
        }

        internal void ObserveFrame()
        {
            if (capture == null || clip != null && !pending || DuelRuntime.Active && DuelRuntime.I.DebugPaused) return;
            capture.ObserveFrame();
        }

        internal void ObservePresentation()
        {
            if (capture != null && clip == null && !(DuelRuntime.Active && DuelRuntime.I.DebugPaused))
                capture.ObservePresentation();
        }

        internal void ObserveShot(ReplayShot shot)
        {
            if (clip == null) capture?.ObserveShot(shot);
        }

        void PauseSolo()
        {
            game.paused = true;
            game.PauseSkirmishPlanning(true);
            Time.timeScale = 0f;
        }

        internal void AddRoutes(long tick, DebugUnit[] units) => capture?.AddRemote(tick, units);
        internal DebugClip FreezeCompanion(long tick) => capture?.Freeze(tick);

        void RequestSelectedUnitDetails()
        {
            if (world == null || !world.DuelIsReplica || !DuelRuntime.Active || !DuelRuntime.I.DebugOwnsPause ||
                RecordedSelectionFrame is not DebugFrame frame || Time.unscaledTimeAsDouble < nextInspectionRequest) return;
            if (inspectionRequestTick == frame.tick && requestedSelection == inspectionSelection) return;
            var ids = selectedUnits.AsEnumerable().Reverse().Where(id =>
                frame.objects.Any(unit => unit.id == id && unit.mobile && !unit.destroyed))
                .Concat(frame.objects.Where(unit => unit.mobile && !unit.destroyed && !IsRecordedSelected(unit.id) &&
                    ShowRecordedRoute(unit)).Select(unit => unit.id)).Take(24).ToArray();
            if (ids.Length == 0) return;
            nextInspectionRequest = Time.unscaledTimeAsDouble + .1;
            if (DuelRuntime.I.RequestDebugInspection(frame.tick, ids))
            {
                if (inspectionRequestTick != frame.tick) inspectedUnits.Clear();
                inspectionRequestTick = frame.tick;
                requestedSelection = inspectionSelection;
            }
        }

        internal void AcceptDebugInspection(long tick, DebugUnit[] units)
        {
            if (tick != inspectionRequestTick || RecordedSelectionFrame is not DebugFrame frame || frame.tick != tick) return;
            inspectedTick = tick;
            foreach (var unit in units)
                if (unit != null && IsRecordedSelected(unit.id)) inspectedUnits[unit.id] = unit;
        }

        internal bool HandleTab(bool eligible)
        {
            if (!DoubleTabPressed(Keyboard.current, eligible && CanOpen && Application.isFocused)) return false;
            Open();
            return clip != null;
        }

        bool DoubleTabPressed(Keyboard keyboard, bool eligible)
        {
            if (!eligible || keyboard == null)
            {
                pressedAt = double.NegativeInfinity;
                return false;
            }
            double now = Time.unscaledTimeAsDouble;
            bool second = now - pressedAt <= DoubleTabInterval;
            if (second && keyboard.allKeys.Any(key => key != keyboard.tabKey && key.wasPressedThisFrame))
            {
                pressedAt = double.NegativeInfinity;
                return false;
            }
            if (!keyboard.tabKey.wasPressedThisFrame) return false;
            pressedAt = second ? double.NegativeInfinity : now;
            return second;
        }

        internal void Open()
        {
            if (!CanOpen || !lens) return;
            pressedAt = double.NegativeInfinity;
            if (hud.Pause && hud.Pause.IsOpen) hud.Pause.Close();
            hud.Production?.Close();
            long trigger = world.TickIndex;
            var fragment = capture.Freeze(trigger);
            if (fragment.FramesInMemory.Length == 0) return;
            if (!DuelRuntime.Active) OzTacticalPause.YieldToDebugReport(game);
            oldPaused = game.paused;
            oldScale = Time.timeScale;
            clip = fragment;
            localFogReview = !DuelRuntime.Active && !world.DuelIsReplica;
            reviewFogHidden = false;
            ResetPlaybackControls();
            incidentImage = null;
            incidentDuringPlacement = hud.input.Placing != null;
            firstTick = Math.Max(clip.FramesInMemory[0].tick, trigger - DebugCapture.WindowTicks);
            selectedTick = trigger;
            playTick = trigger;
            selectedUnit = -1;
            selectedUnits.Clear();
            inspectedUnits.Clear();
            inspectionRequestTick = inspectedTick = -1;
            ResetBattlefieldClick();
            nextMark = 1;
            marks.Clear();
            routeMarks.Clear();
            routeMarkTick = -1;
            views.Clear();
            highlightHistory.Clear();
            highlightHistoryPosition = 0;
            description = "";
            status = null;
            noticeUntil = 0;
            savedPath = null;
            report = new DebugReport {
                id = Guid.NewGuid().ToString("N"), utc = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"),
                map = game.level, seat = (int)game.player,
                mode = (world.Map.skirmish ? "Skirmish" : DuelRuntime.Active ? "Multiplayer" : "Solo") +
                    (DuelRuntime.Active ? " / " + DuelRuntime.I.DebugTransport : ""),
                role = DuelRuntime.Active ? DuelRuntime.I.IsHost ? "Host" : "Guest" : "Local",
                match = DuelRuntime.Active ? DuelRuntime.I.DebugMatchId : null,
                triggerTick = trigger, pauseTick = trigger, firstTick = clip.FirstTick,
                cameraFocus = cameraView.focus, cameraHeight = cameraView.height, cameraPosition = lens.transform.position,
                cameraRotation = lens.transform.eulerAngles, cameraFov = lens.fieldOfView,
                droppedEntries = 0
            };
            if (DuelRuntime.Active)
            {
                pending = true;
                if (!DuelRuntime.I.StartDebugPause()) { pending = false; Close(false); return; }
            }
            else PauseSolo();
            RecordMatchMetadata(game, report);
            if (clip != null && !Application.isBatchMode)
            {
                capturingIncidentImage = true;
                StartCoroutine(CaptureIncidentImage(clip));
            }
        }

        IEnumerator CaptureIncidentImage(DebugClip target)
        {
            yield return new WaitForEndOfFrame();
            if (clip != target) yield break;
            Texture2D image = null;
            try
            {
                image = ScreenCapture.CaptureScreenshotAsTexture();
                if (image) incidentImage = image.EncodeToJPG(75);
            }
            catch (Exception ex) { UnityEngine.Debug.LogWarning("Debug screenshot unavailable: " + ex.GetType().Name); }
            finally
            {
                if (image) Destroy(image);
                capturingIncidentImage = false;
            }
        }

        void Close(bool release, bool saved = false)
        {
            if (clip == null) return;
            if (release) releasedFrame = Time.frameCount;
            pressedAt = double.NegativeInfinity;
            ResetBattlefieldGesture();
            if (clip != null) RestoreLiveViews();
            if (reviewFogHidden) ResetReviewRenderHistory();
            reviewFogHidden = false;
            clip = null;
            EditingText = false;
            capturingIncidentImage = capturingHighlights = false;
            views.Clear();
            incidentImage = null;
            pending = reading = false;
            if (DuelRuntime.Active)
            {
                if (release && DuelRuntime.I.DebugOwnsPause) DuelRuntime.I.EndDebugPause(saved);
            }
            else if (game)
            {
                game.paused = oldPaused;
                game.PauseSkirmishPlanning(oldPaused);
                Time.timeScale = oldScale;
            }
        }

        void SubmitReport()
        {
            if (saving != null || capturingHighlights) return;
            reading = false;
            var marked = marks.Where(mark => !mark.removed).GroupBy(mark => mark.tick)
                .OrderBy(group => group.Key).Select(group => group.Last()).ToArray();
            if (marked.Length == 0) SaveReport();
            else StartCoroutine(CaptureHighlights(clip, marked));
        }

        IEnumerator CaptureHighlights(DebugClip target, DebugMark[] marked)
        {
            capturingHighlights = true;
            target.Screenshots.Clear();
            var focus = cameraView.focus;
            var height = cameraView.height;
            var position = lens.transform.position;
            var rotation = lens.transform.rotation;
            float fov = lens.fieldOfView;
            bool fog = reviewFogHidden;
            long time = selectedTick;
            foreach (var mark in marked)
            {
                var view = views[mark];
                selectedTick = mark.tick;
                playTick = selectedTick;
                reviewFogHidden = view.fog;
                cameraView.yaw = view.rotation.eulerAngles.y;
                cameraView.FocusGhostView(view.focus, view.height);
                lens.fieldOfView = view.fov;
                lens.transform.SetPositionAndRotation(view.position, view.rotation);
                ResetReviewRenderHistory();
                // Wait for historical models and the camera to update before rendering the overlay.
                yield return null;
                if (clip != target) yield break;
                yield return new WaitForEndOfFrame();
                if (clip != target) yield break;
                Texture2D image = null;
                try
                {
                    image = ScreenCapture.CaptureScreenshotAsTexture();
                    if (!image) throw new IOException("Empty screenshot.");
                    target.Screenshots.Add(new DebugScreenshot {
                        tick = mark.tick, cameraPosition = lens.transform.position,
                        cameraRotation = lens.transform.eulerAngles, cameraFov = lens.fieldOfView,
                        jpeg = image.EncodeToJPG(75)
                    });
                }
                catch (Exception ex)
                {
                    RestoreCamera();
                    status = "Screenshot failed. Please retry submission.";
                    noticeUntil = Time.unscaledTimeAsDouble + 8;
                    UnityEngine.Debug.LogWarning(status + " " + ex.GetType().Name);
                    yield break;
                }
                finally { if (image) Destroy(image); }
            }
            RestoreCamera();
            SaveReport();

            void RestoreCamera()
            {
                selectedTick = time;
                playTick = time;
                capturingHighlights = false;
                reviewFogHidden = fog;
                cameraView.yaw = rotation.eulerAngles.y;
                cameraView.FocusGhostView(focus, height);
                lens.fieldOfView = fov;
                lens.transform.SetPositionAndRotation(position, rotation);
                ResetReviewRenderHistory();
            }
        }

        void SaveReport()
        {
            try
            {
                report.description = description;
                report.categories = new[] { "Other" };
                report.highlights = marks.OrderBy(mark => mark.tick).ThenBy(mark => mark.number).ToArray();
                reading = false;
                status = "Saving report...";
                saving = Track(QueueSubmission(clip.Save(DebugDirectory, report, incidentImage, incidentDuringPlacement)));
                reportWrites.Add(saving);
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                status = "Could not save the report.";
                UnityEngine.Debug.LogWarning("Debug report export failed: " + ex.GetType().Name);
            }
            finally
            {
                // The incident must be captured before the simulation resumes. The ZIP and delivery are asynchronous.
                Close(true, saved: saving != null);
                noticeUntil = Time.unscaledTimeAsDouble + 8;
            }
        }

        static async Task<(string path, string notice)> QueueSubmission(Task<string> save)
        {
            string path = await save.ConfigureAwait(false);
            return (path, DebugReportDelivery.Queue(path));
        }

        internal static string DebugDirectory => Path.Combine(Application.persistentDataPath, "OpenZ-VK", "Debug");

        internal static void RecordMatchMetadata(ZGame game, DebugReport report)
        {
            var identity = OzForkVersion.Identity;
            report.version = OzForkVersion.Number;
            report.build = OzForkVersion.Label;
            report.commit = identity.commit;
            report.builtUtc = identity.builtUtc;
            report.buildGuid = Application.isEditor ? null : Application.buildGUID;
            report.buildDirty = identity.dirty;
            report.unityVersion = Application.unityVersion;
            report.platform = Application.platform.ToString();
            report.operatingSystem = SystemInfo.operatingSystem;
            report.graphicsApi = SystemInfo.graphicsDeviceType.ToString();
            report.graphicsDevice = SystemInfo.graphicsDeviceName;

            var world = game.World;
            var custom = OzPortfolioLibrary.Find(game.level);
            report.seed = custom?.seed;
            report.generatorVersion = custom?.builtWith ?? 0;
            report.generatorFactoryLevel = custom?.factoryLevel ?? 0;
            var generatorTech = custom?.FactoryOverrides ?? default;
            report.generatorVehicleFactoryLevel = generatorTech.Vehicles;
            report.generatorRobotFactoryLevel = generatorTech.Robots;
            report.generatorFortLevel = generatorTech.Fort;
            report.generatorStartingVehicles = custom?.vehicleChoice ?? 0;
            report.generatorStartingVehicleSlots = custom?.startingVehicles;
            report.generatorFortTurrets = custom?.fortTurrets;
            report.generatorFortTurretTypes = custom?.fortTurretSlots;
            report.generatorStartingVehicleTypes = custom?.startingVehicleSlots;
            report.preferences = OzForkPreferences.CaptureDebugPreferences();
            report.settingsSummary = OzSettings.Describe();
            report.bindings = OzBindings.Summary();
            report.buildKeys = OzBuildKeys.Units.Concat(OzBuildKeys.Actions)
                .Select(unit => unit + "=" + OzBuildKeys.Get(unit)).ToArray();
            report.tankDynamics = world.BehaviorProfile(ZBehaviorFamily.Tanks).Encode();
            report.robotDynamics = world.BehaviorProfile(ZBehaviorFamily.Robots).Encode();
            report.screenWidth = Screen.width;
            report.screenHeight = Screen.height;
            report.fullscreen = Screen.fullScreen;
            var skirmishRules = world.DebugSkirmishRules;
            var duelRules = world.DuelConfiguration;
            report.rulesJson = skirmishRules != null ? JsonUtility.ToJson(skirmishRules) :
                duelRules != null ? JsonUtility.ToJson(duelRules) : JsonUtility.ToJson(new SoloRules {
                    Difficulty = game.ShownDifficulty.ToString(), Tech = world.TechBonus,
                    PlayerBalancingEnabled = game.LocalMapBalancingRequested,
                    FortMissileNerf1996 = world.FortMissileNerf1996,
                    AiLevel = game.SoloAi2026.ToString(), IdleSeconds = OzBattleOptions.SoloIdle,
                    FactoryCapture = OzBattleOptions.SoloCapture, HeadStart = game.SoloHeadStartSelected });
            report.requestedRulesJson = world.RequestedSkirmishRules != null ?
                JsonUtility.ToJson(world.RequestedSkirmishRules) : report.rulesJson;
            var bots = world.Bots.Select(bot => (team: bot.Team, difficulty: bot.Difficulty));
            IEnumerable<Team> players = new[] { game.player };
            if (DuelRuntime.Active)
            {
                var runtime = DuelRuntime.I;
                report.network = runtime.CaptureDebugNetwork();
                if (runtime.SkirmishRoom)
                {
                    var participants = runtime.EndMatchParticipants();
                    players = participants.Where(player => !player.difficulty.HasValue).Select(player => player.team);
                    if (world.DuelIsReplica)
                        bots = participants.Where(player => player.difficulty.HasValue)
                            .Select(player => (player.team, player.difficulty.Value));
                }
                else players = new[] { Team.Red, Team.Blue };
            }

            var aiSeats = bots.OrderBy(bot => bot.team).ToArray();
            var humanTeams = players.Where(team => team != Team.Neutral && aiSeats.All(bot => bot.team != team))
                .OrderBy(team => team).ToArray();
            report.bots = aiSeats.Select(bot => $"{bot.team}: {bot.difficulty}").ToArray();
            report.aiOpponentsByPlayer = humanTeams
                .Select(team => new DebugPlayerAi {
                    team = team.ToString(),
                    opponents = aiSeats.Where(bot => !world.AreAllied(team, bot.team))
                        .Select(bot => new DebugAiOpponent {
                            team = bot.team.ToString(),
                            profile = ZAiDifficulty.Label(bot.difficulty),
                            generation = ZAiDifficulty.IsModern(bot.difficulty) ? "AI 2026" : "Classic OpenZ"
                        }).ToArray()
                }).ToArray();
            report.battle = CaptureBattleSettings(game, humanTeams.Concat(aiSeats.Select(bot => bot.team)).OrderBy(team => team).ToArray());
        }

        static DebugBattleSettings CaptureBattleSettings(ZGame game, Team[] teams)
        {
            var world = game.World;
            var duel = world.DuelConfiguration;
            var skirmish = world.DebugSkirmishRules;
            bool solo = duel == null && !world.Map.skirmish;
            bool balancingAvailable = world.IsOpeningDuel && (duel != null || skirmish != null || solo);
            bool mapBalance = world.OpeningPlanApplied;
            bool requested = skirmish?.PlayerBalancingEnabled ?? duel?.PlayerBalancingEnabled ?? game.LocalMapBalancingRequested;
            bool replica = world.DuelIsReplica || world.OpeningPlanResult == "Replica";
            var tanks = world.BehaviorProfile(ZBehaviorFamily.Tanks);
            var robots = world.BehaviorProfile(ZBehaviorFamily.Robots);
            var customStats = world.CustomStatsInUse;
            var radar = OzRadarLoss.I;
            return new DebugBattleSettings {
                difficulty = solo ? game.ShownDifficulty.ToString() : null,
                dynamicsProfile = robots.id == "native" && tanks.id == "native" ? "OpenZ" :
                    robots.id == "native" && tanks.id == ZBehaviorProfile.ExperimentalDodgeId ? "OpenZ-VK" : "Custom",
                tankProfileId = tanks.id, tankProfileName = tanks.name, robotProfileId = robots.id, robotProfileName = robots.name,
                unitStatsProfile = customStats?.Name ?? "OpenZ",
                customUnitStats = customStats?.Rows.Keys.OrderBy(type => type, StringComparer.Ordinal).Select(world.S.Unit).ToArray(),
                customShuttleHp = customStats?.ShuttleHp ?? 0, customShuttleSpeedPx = customStats?.ShuttleSpeedPx ?? 0,
                radarLoss = OzRadarLoss.RuleFor(world).ToString(),
                radarFogActive = radar && radar.Fog, radarZoomLocked = radar && radar.Zoom, radarJammed = radar && radar.Jammed,
                campaignFog = OzFogOfWar.Wanted,
                unitRoster = solo ? game.SoloUnitPreset.ToString() : duel?.UnitPreset.ToString() ??
                    (skirmish?.CustomRoster == true ? "Custom" : skirmish?.ClassicUnits == true ? "Z1996" : "OpenZ"),
                allowedUnits = DuelUnitRoster.All.Concat(new[] { ZBigTanks.Mammoth, ZBigTanks.Bizon })
                    .Distinct().Where(world.DuelAllowsUnit).ToArray(),
                worldSeed = game.seed, gameSpeed = game.gameSpeed,
                nativeMapTech = world.UseNativeMapTech,
                vehicleFactoryTech = world.MapFactoryTech("vehicle_factory"), robotFactoryTech = world.MapFactoryTech("robot_factory"),
                planningSeconds = skirmish?.PlanningSeconds ?? duel?.PlanningSeconds ?? game.SoloOpeningOrdersSeconds,
                moveSpeed1996 = world.MoveSpeed1996,
                mayhem = solo && game.IsMayhem,
                headStartSelected = solo && game.SoloHeadStartSelected,
                headStartUnits = solo ? ZGame.HeadStartMade : 0,
                headStartRefusedMayhem = solo && ZGame.HeadStartRefusedMayhem,
                startingShuttle = solo && (game.level == "L16" && ZWorld.ShuttlePlayableDeviation && ZWorld.ShuttleOn ||
                    game.level == "L17" && ZWorld.L17ShuttlesDeviation && ZWorld.L17StartShuttle ||
                    game.level == "L18" && ZWorld.L18ShuttleDeviation && ZWorld.L18StartShuttle),
                retryEvilZod = solo && world.EvilRetryId >= 0,
                classicMissileLauncher = world.ClassicMissileLauncher, heavy1996 = world.UseHeavy1996,
                nerfedHowitzers = world.DuelNerfedHowitzers, friendlyFire = world.SkirmishFriendlyFire,
                allForOne = world.SkirmishAllForOne, tankDamageEffects = false, disableFortMegaMortar = world.DisableFortMegaMortar,
                howitzerUnprecision = world.HowitzerUnprecision is HowitzerSpread spread ? DuelRules.HowitzerSpreadName(spread) : null,
                fortDefense = world.OpenZFortDefense is bool openZ ? DuelRules.FortDefenseName(openZ) : null,
                replaceFortTurrets = world.ReplaceFortTurrets,
                noFortMissiles = world.NoFortMissiles,
                fortMissileNerf1996 = world.FortMissileNerf1996,
                fortMissileNerf1996Effective = world.FortMissileNerf1996Active,
                fortMissileNerf1996SkipReason = world.FortMissileNerf1996
                    ? world.NoFortMissiles ? "fort-missiles-prohibited" : ""
                    : "disabled",
                mapBalancingRequested = requested, mapBalancingApplied = mapBalance,
                mapBalancingOutcomeKnown = !replica,
                mapBalancingSource = world.OpeningSource,
                mapBalancingResult = replica ? "Replica" : mapBalance ? world.OpeningPlanResult : !requested ? "Disabled" :
                    world.OpeningPlanResult == "NotRequested" ? "NotAttempted" : world.OpeningPlanResult,
                sniperGhillie = world.GhillieEnabled, thinIce = ZWorld.IceDeviation, repairApron = ZWorld.RepairApronDeviation,
                playerBalancingAvailable = balancingAvailable,
                playerBalancingEnabled = mapBalance,
                balancingRecorded = balancingAvailable,
                mapBalancingEnabled = mapBalance,
                individualPlayerBalancingEnabled = duel?.AppliesPlayerBalancing ??
                    (skirmish != null && teams.Any(team => skirmish.HasPlayerAdjustments((int)team - 1))),
                smootherPathing = ZWorld.PathV3Deviation, friendlyUnitsOverlap = ZWorld.FriendsOverlap,
                fastUnitsOvertake = ZWorld.OvertakeDeviation, enemyStrikeGroups = ZWorld.StrikeGroupDeviation,
                highGroundRange = ZWorld.HighGroundDeviation, lavaBurnsRobots = ZWorld.LavaDeviation,
                ai2026TacticalGroups = world.UseAi2026TacticalGroups, ai2026GrenadeTactics = world.UseAi2026GrenadeTactics,
                ai2026ObservedApproaches = world.UseAi2026ObservedApproaches,
                ai2026InitialRush = world.UseAi2026InitialRush,
                ai2026MissionContinuity = world.UseAi2026MissionContinuity,
                landableShuttleOrders = OzShuttleOrdersOption.LandableOnly, tacticalPause = !DuelRuntime.Active && OzTacticalPause.On,
                seats = teams.Select(team => CaptureBattleSeat(world, team, teams, duel, skirmish)).ToArray()
            };
        }

        static DebugBattleSeat CaptureBattleSeat(ZWorld world, Team team, Team[] teams, DuelRules duel, SkirmishRules skirmish)
        {
            int slot = (int)team - 1;
            bool handicap = duel?.AppliesPlayerBalancing == true && duel.HandicapSlot == slot;
            var army = duel?.EffectiveFor(slot);
            return new DebugBattleSeat {
                team = team.ToString(),
                allies = teams.Where(other => other != team && world.AreAllied(team, other)).Select(other => other.ToString()).ToArray(),
                startingUnits = army?.StartingUnits.ToArray() ?? skirmish?.StartingUnits(slot).ToArray(),
                additionalUnits = handicap ? duel.Handicap.StartingUnits.Where(unit => !string.IsNullOrEmpty(unit)).ToArray() :
                    skirmish?.Extras.Skip(slot * 4).Take(4).Where(unit => !string.IsNullOrEmpty(unit)).ToArray(),
                fortTurrets = army?.FortTurrets ?? (skirmish?.OverrideFortTurrets == true ? skirmish.FortTurrets : null),
                buildDurationPercent = army != null ? army.BuildDuration * 100 : skirmish?.BuildPercent[slot] ?? 100,
                techBonus = (int)team < world.TechBonus.Length ? world.TechBonus[(int)team] : 0,
                aiIdleSeconds = handicap ? duel.AiIdleSeconds : skirmish?.AiIdleSeconds[slot] ?? 0,
                aiFactoryCapture = skirmish?.AiFactoryCapture[slot] ?? 0,
                aiManageProduction = handicap && duel.AiManageProduction,
                aiCancelProduction = handicap && duel.AiCancelProduction
            };
        }

        // A random local profile identifies only the recording seat. Names stay in the review tool.
        internal static string RecordingPlayerId(string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "recording-player.id");
                using var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                if (file.Length != 0)
                {
                    if (file.Length > 64) return null;
                    using var reader = new StreamReader(file);
                    return Guid.TryParseExact(reader.ReadToEnd().Trim(), "N", out var id) && id != Guid.Empty
                        ? id.ToString("N") : null;
                }
                string created = Guid.NewGuid().ToString("N");
                using var writer = new StreamWriter(file, new System.Text.UTF8Encoding(false));
                writer.Write(created);
                return created;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        internal static DebugCapture BeginCapture(ZGame game, bool companion = false, bool review = true)
        {
            var world = game.World;
            var report = new DebugReport {
                id = Guid.NewGuid().ToString("N"), utc = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"),
                map = game.level, seat = (int)game.player, firstTick = world.TickIndex,
                playerId = game.player == Team.Neutral ? null :
                    RecordingPlayerId(Path.Combine(Application.persistentDataPath, "OpenZ-VK")),
                mode = DuelRuntime.Active ? "Multiplayer / " + DuelRuntime.I.DebugTransport : world.Map.skirmish ? "Skirmish" : "Solo",
                role = companion ? "Host companion" : DuelRuntime.Active ? DuelRuntime.I.IsHost ? "Host" : "Guest" : "Local",
                match = DuelRuntime.Active ? DuelRuntime.I.DebugMatchId : null
            };
            RecordMatchMetadata(game, report);
            string grid = JsonUtility.ToJson(world.Map);
            report.mapHash = DebugClip.Hash(grid);
            var dynamics = new CombatDynamics
            {
                tanks = report.tankDynamics,
                robots = report.robotDynamics,
                authoritative = !world.DuelIsReplica,
                nativePremiumDodge = ZWorld.PremiumDodgeDeviation,
                nativePremiumMultiplier = ZWorld.PremiumDodgeSpeedMul,
                nativeRunMultiplier = world.S.run_unit_speed
            };
            string brotli = Path.Combine(Application.streamingAssetsPath, DebugBrotli.FolderName);
            var recording = new DebugMatch(report, grid, report.rulesJson, JsonUtility.ToJson(dynamics), brotli);
            return new DebugCapture(game, review && !companion, recording);
        }

        // Match finalization may outlive the scene. The menu notices the queue signal
        // even if the player returned there before the worker finished.
        static readonly List<Task> writes = new();
        internal static Task<T> Track<T>(Task<T> task)
        {
            writes.RemoveAll(item => item.IsCompleted);
            writes.Add(task);
            _ = task.ContinueWith(failed => UnityEngine.Debug.LogWarning(
                "Debug archive failed: " + failed.Exception.GetBaseException().Message),
                TaskContinuationOptions.OnlyOnFaulted);
            return task;
        }

        void FinishRecording()
        {
            if (capture == null) return;
            var previous = capture;
            capture = null;
            var reports = reportWrites.ToArray();
            reportWrites.Clear();
            var info = previous.RecordingInfo;
            finishedAnalysis = Track(FinalizeAnalysis(previous.Finish(DebugDirectory), armed && analysis, reports, info));
        }

        // Never substitute another recording from the library for the displayed match.
        internal Task<string> FinishedAnalysis(ZWorld match) => world == match ? finishedAnalysis : null;

        static async Task<string> FinalizeAnalysis(Task<string> file, bool share, Task[] reports, DebugReport info = null)
        {
            string path = await file.ConfigureAwait(false);
            if (path == null) return null;
            if (info != null) AnalysisRecording.SaveLabel(path, info.map, info.mode, info.utc);
            foreach (var reportWrite in reports)
            {
                try { await reportWrite.ConfigureAwait(false); share = true; }
                catch (Exception) { /* Track logs a failed report independently. */ }
            }
            if (share)
            {
                DebugReportDelivery.Queue(path);
                return null;
            }
            using (File.Create(path + ".private")) { }
            return path;
        }

        void OnApplicationQuit()
        {
            FinishRecording();
            WaitForArchives();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterShutdown()
        {
            Application.quitting -= WaitForArchives;
            Application.quitting += WaitForArchives;
        }

        static void WaitForArchives()
        {
            try { Task.WaitAll(writes.ToArray()); }
            catch (AggregateException ex) { UnityEngine.Debug.LogWarning(ex.GetBaseException().Message); }
            writes.Clear();
        }

        [Serializable] sealed class CombatDynamics
        {
            public string tanks, robots;
            public bool authoritative, nativePremiumDodge;
            public double nativePremiumMultiplier, nativeRunMultiplier;
        }

        internal void CompanionSaved(string path, string error)
        {
            savedPath = path;
            status = path == null ? "Host debug capture failed: " + error : "HOST DEBUG CAPTURE SAVED";
            noticeUntil = Time.unscaledTimeAsDouble + 8;
        }

        [Serializable] sealed class SoloRules
        {
            public string Difficulty, AiLevel;
            public int[] Tech;
            public int IdleSeconds, FactoryCapture;
            public bool PlayerBalancingEnabled, HeadStart, FortMissileNerf1996;
        }

        long ReviewTick(long tick)
        {
            if (tick >= report.triggerTick) return report.triggerTick;
            var frames = clip.Visuals.Frames;
            for (int i = frames.Length - 1; i >= 0; i--)
                if (frames[i].Tick <= tick) return frames[i].Tick;
            return FirstReplayTick;
        }

        void Seek(long tick)
        {
            reading = false;
            if (!CanReviewHistory) return;
            long target = Math.Max(FirstReplayTick, Math.Min(report.triggerTick, tick));
            if (target != playTick) ResetReviewRenderHistory();
            // Scrubbing selects the nearest recorded frame, including the incident.
            long before = ReviewTick(target);
            long after = report.triggerTick;
            foreach (var frame in clip.Visuals.Frames)
                if (frame.Tick > target) { after = frame.Tick; break; }
            selectedTick = target - before <= after - target ? before : after;
            playTick = selectedTick;
            ResetBattlefieldClick();
        }

        void TogglePlayback()
        {
            if (!CanReviewHistory) return;
            if (!reading && selectedTick >= report.triggerTick) Seek(FirstReplayTick);
            reading = !reading;
        }

        void BackToTrigger()
        {
            Seek(report.triggerTick);
            cameraView.yaw = report.cameraRotation.y;
            cameraView.FocusGhostView(report.cameraFocus, report.cameraHeight);
            lens.fieldOfView = report.cameraFov;
            lens.transform.SetPositionAndRotation(report.cameraPosition, Quaternion.Euler(report.cameraRotation));
            ResetReviewRenderHistory();
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            ResetBattlefieldGesture();
            ResetBattlefieldClick();
        }

        void OnDestroy()
        {
            Close(true);
            FinishRecording();
            ClearModels();
            if (active == this) active = null;
        }
    }
}
