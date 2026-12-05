using System;
using System.Collections.Generic;
using System.Linq;
using OpenZ.Replay;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelRuntime
    {
        [Serializable] sealed class DebugControl
        {
            public string match;
            public int operation;
        }

        [Serializable] sealed class DebugState
        {
            public string match, name;
            public int owner = -1;
            public long tick;
            public bool modernAi;
        }

        [Serializable] sealed class DebugRoutes
        {
            public string match;
            public long tick;
            public DebugUnit[] units;
        }

        readonly HashSet<int> debugArmedPeers = new HashSet<int>();
        ZWorld debugWorld;
        DebugState debugState;
        DebugCapture debugCompanionCapture;
        DebugClip debugCompanionClip;
        DebugReport debugCompanionReport;
        System.Threading.Tasks.Task<string> debugCompanionSave;
        double debugNextSync, debugNextRoutes;
        int debugPendingOperation;
        bool debugReleaseOnAcquire;
        internal bool DebugPaused => debugState?.owner >= 0;
        internal long DebugPauseTick => debugState?.tick ?? -1;
        internal string DebugPauseName => debugState?.name;
        internal string DebugMatchId => debugState?.match;
        internal bool DebugHasModernAi => debugState?.modernAi == true;
        internal bool DebugOwnsPause => DebugPaused && debugState.owner == DebugLocalId;
        internal bool CanRecoverDebugPause => IsHost && DebugPaused && !DebugOwnsPause &&
            (SkirmishRoom ? RoomTransport == null || !RoomTransport.Remotes.Any(link => link.Id == debugState.owner && link.Ready) : !Connected);
        internal string DebugTransport => RoomTransport?.IsTcp == true || peer is DuelTcpPeer ? "TCP/IP" : "Online";
        int DebugLocalId => SkirmishRoom ? RoomTransport?.Id ?? -1 : LocalSeat;
        Team DebugGuestTeam => View?.TeamSlot(1) == 0 ? Team.Red : Team.Blue;

        bool CanFreezeDebugMatch => Playing && Connected && Game && !Game.World.GameOver &&
            !MatchPaused && !MatchMenusBlocked && !restartPending && !DebugPaused;
        internal bool CanStartDebugPause => CanFreezeDebugMatch && !MatchGhost &&
            (IsHost || DebugMatchId != null);

        void ResetDebugNetwork()
        {
            if (DebugPaused && Game && Game.World != null) Game.PauseSkirmishPlanning(false);
            debugWorld = null;
            debugState = null;
            debugCompanionCapture?.Dispose();
            debugCompanionCapture = null;
            debugCompanionClip = null;
            debugCompanionReport = null;
            debugArmedPeers.Clear();
            debugNextSync = debugNextRoutes = 0;
            debugPendingOperation = 0;
            debugReleaseOnAcquire = false;
        }

        void EnsureDebugMatch(ZGame game)
        {
            if (debugWorld == game.World) return;
            ResetDebugNetwork();
            debugWorld = game.World;
            if (IsHost) debugState = new DebugState { match = Guid.NewGuid().ToString("N"),
                modernAi = game.World.Bots.Any(bot => ZAiDifficulty.IsModern(bot.Difficulty)) };
        }

        internal void DebugArmChanged()
        {
            debugNextSync = 0;
            if (!IsHost && Connected && DebugMatchId != null)
                SendDebugControl(DebugSession.For(Game)?.Armed == true ? 1 : 0);
        }

        internal bool StartDebugPause()
        {
            if (!CanStartDebugPause || DebugSession.For(Game)?.Armed != true) return false;
            EnsureDebugMatch(Game);
            if (IsHost) { PublishDebugPause(DebugLocalId, localName); return true; }
            debugReleaseOnAcquire = false;
            debugPendingOperation = 2;
            SendDebugControl(1);
            SendDebugControl(2);
            return true;
        }

        internal void EndDebugPause(bool saved = false)
        {
            if (!DebugPaused || !DebugOwnsPause && !IsHost) return;
            if (IsHost) PublishDebugPause(-1, null);
            else
            {
                debugPendingOperation = saved ? 4 : 3;
                SendDebugControl(debugPendingOperation);
            }
        }

        internal void CancelPendingDebugPause()
        {
            if (IsHost) return;
            debugPendingOperation = 0;
            debugReleaseOnAcquire = true;
            if (DebugOwnsPause) EndDebugPause();
        }

        bool SendDebugControl(int operation) => SendDebug(DuelMessage.DebugControl,
            new DebugControl { match = DebugMatchId, operation = operation });

        bool SendDebug(DuelMessage kind, object value, SkirmishOnline.Link recipient = null)
        {
            var packet = new DuelPacket(kind, System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(value)));
            if (recipient != null) return recipient.Send(packet);
            if (RoomTransport != null) return RoomTransport.Send(packet);
            return peer?.Send(packet) == true;
        }

        void PublishDebugPause(int owner, string name)
        {
            var next = new DebugState { match = DebugMatchId, owner = owner, name = name, tick = Game.World.TickIndex,
                modernAi = DebugHasModernAi };
            if (owner >= 0 && owner != DebugLocalId) debugCompanionClip =
                DebugSession.For(Game)?.FreezeCompanion(next.tick) ?? debugCompanionCapture?.Freeze(next.tick);
            else debugCompanionClip = null;
            debugCompanionReport = debugCompanionClip?.FramesInMemory.Length > 0
                ? CreateDebugCompanionReport(debugCompanionClip, next.tick) : null;
            ApplyDebugState(next);
            if (owner >= 0)
            {
                if (SkirmishRoom) DriveRoom(Game, false);
                else SendState(DuelMessage.Delta, false);
            }
            SendDebug(DuelMessage.DebugState, next);
            debugNextSync = Now + 1;
        }

        void ApplyDebugState(DebugState state)
        {
            bool wasPaused = DebugPaused;
            debugState = state;
            if (wasPaused == DebugPaused || !Game || Game.World == null) return;
            Game.World.DuelOrdersPaused = MatchPlayPaused;
            Game.PauseSkirmishPlanning(DebugPaused || MapChangeActive);
            Time.timeScale = MatchPlayPaused ? 0f : 1f;
            if (DebugPaused) OpenZHud.I?.Production?.Close();
        }

        bool HandleDebugPacket(DuelPacket packet, SkirmishOnline.Link sender = null)
        {
            if (packet.Kind != DuelMessage.DebugControl && packet.Kind != DuelMessage.DebugState && packet.Kind != DuelMessage.DebugRoutes)
                return false;
            if (!Playing || !Game || Game.World == null || Game.World.GameOver) return true;
            if (SkirmishRoom && sender == null) return true;
            EnsureDebugMatch(Game);
            if (packet.Kind == DuelMessage.DebugControl && IsHost && packet.Payload.Length <= 256)
            {
                int id = sender?.Id ?? 1;
                Team team = sender == null ? DebugGuestTeam : room.HumanTeam(RoomGuest(id));
                if (team == Team.Neutral || sender != null && IsMatchGhost(id)) return true;
                var control = ReadJson<DebugControl>(packet);
                if (control?.match != DebugMatchId) return true;
                switch (control.operation)
                {
                    case 0: debugArmedPeers.Remove(id); break;
                    case 1: debugArmedPeers.Add(id); break;
                    case 2:
                        if (debugArmedPeers.Contains(id) && CanFreezeDebugMatch)
                        {
                            string name = sender == null ? View?.GuestName : room.Members.FirstOrDefault(member => member.Id == RoomGuest(id)).Name;
                            PublishDebugPause(id, name);
                        }
                        else SendDebug(DuelMessage.DebugState, debugState, sender);
                        break;
                    case 3:
                    case 4:
                        if (DebugPaused && debugState.owner == id)
                        {
                            if (control.operation == 4) SaveDebugCompanion();
                            PublishDebugPause(-1, null);
                        }
                        break;
                }
            }
            else if (!IsHost && (sender == null || sender.Id == 1))
            {
                if (packet.Kind == DuelMessage.DebugState && packet.Payload.Length <= 512)
                {
                    var state = ReadJson<DebugState>(packet);
                    if (state != null && Guid.TryParseExact(state.match, "N", out _) && state.owner >= -1 &&
                        (state.name?.Length ?? 0) <= 64 && state.tick >= 0 &&
                        (DebugMatchId == null || DebugMatchId == state.match))
                    {
                        bool first = DebugMatchId == null;
                        ApplyDebugState(state);
                        if (DebugOwnsPause && debugReleaseOnAcquire) EndDebugPause();
                        else if (DebugOwnsPause && debugPendingOperation == 2 ||
                            !DebugOwnsPause && debugPendingOperation >= 3 ||
                            DebugPaused && !DebugOwnsPause && debugPendingOperation == 2) debugPendingOperation = 0;
                        if (first) DebugArmChanged();
                    }
                }
                else if (packet.Kind == DuelMessage.DebugRoutes && packet.Payload.Length <= 48 * 1024)
                {
                    var routes = ReadJson<DebugRoutes>(packet);
                    if (routes != null && routes.match == DebugMatchId && routes.units != null &&
                        DebugSession.For(Game) is DebugSession debug && debug.Armed)
                        debug.AddRoutes(routes.tick, routes.units);
                }
            }
            return true;
        }

        void UpdateDebugNetwork(ZGame game)
        {
            EnsureDebugMatch(game);
            if (IsHost)
            {
                bool needsCompanion = debugArmedPeers.Count > 0 && DebugSession.For(game)?.Armed != true;
                if (needsCompanion && debugCompanionCapture == null)
                    debugCompanionCapture = new DebugCapture(game);
                else if (!needsCompanion && debugCompanionCapture != null && !DebugPaused)
                {
                    debugCompanionCapture.Dispose();
                    debugCompanionCapture = null;
                }
                if (debugCompanionSave?.IsCompleted == true)
                {
                    var completed = debugCompanionSave;
                    debugCompanionSave = null;
                    DebugSession.For(game)?.CompanionSaved(completed.IsCompletedSuccessfully ? completed.Result : null,
                        completed.Exception?.GetBaseException().Message);
                }
            }
            if (Now >= debugNextSync)
            {
                debugNextSync = Now + 2;
                if (IsHost) SendDebug(DuelMessage.DebugState, debugState);
                else if (DebugMatchId != null)
                {
                    SendDebugControl(DebugSession.For(game)?.Armed == true ? 1 : 0);
                    if (debugPendingOperation != 0) SendDebugControl(debugPendingOperation);
                }
            }
            if (!IsHost || DebugPaused || debugArmedPeers.Count == 0 || Now < debugNextRoutes || QueuedSendBytes > 64 * 1024) return;
            debugNextRoutes = Now + .2;
            if (SkirmishRoom)
            {
                foreach (var link in RoomTransport.Remotes)
                    if (link.Ready && debugArmedPeers.Contains(link.Id))
                        SendDebugRoutes(game.World, room.HumanTeam(RoomGuest(link.Id)), link);
            }
            else if (debugArmedPeers.Contains(1))
                SendDebugRoutes(game.World, DebugGuestTeam, null);
        }

        internal void ObserveDebugCompanion(ZGame game)
        {
            if (game == Game && !DebugPaused) debugCompanionCapture?.ObserveFrame();
        }

        void ForgetDebugPeer(int id) => debugArmedPeers.Remove(id);

        DebugReport CreateDebugCompanionReport(DebugClip clip, long tick)
        {
            var report = new DebugReport {
                id = Guid.NewGuid().ToString("N"), utc = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"),
                match = DebugMatchId,
                map = Game.level, seat = (int)Game.player, mode = "Multiplayer / " + DebugTransport, role = "Host companion",
                description = "Authoritative capture for a guest report. Match ID and pause tick link the two captures.",
                firstTick = clip.FramesInMemory[0].tick, triggerTick = tick, pauseTick = tick,
                droppedEntries = clip.Dropped,
                categories = Array.Empty<string>(), highlights = Array.Empty<DebugMark>()
            };
            DebugSession.RecordMatchMetadata(Game, report);
            return report;
        }

        void SaveDebugCompanion()
        {
            if (debugCompanionReport == null || debugCompanionSave?.IsCompleted == false) return;
            debugCompanionSave = DebugSession.SaveClip(Game, debugCompanionClip, debugCompanionReport, DebugSession.DebugDirectory);
        }

        void SendDebugRoutes(ZWorld world, Team team, SkirmishOnline.Link recipient)
        {
            if (team == Team.Neutral) return;
            // Only the recipient's own orders are sent. References to other teams stay out of the route stream.
            var routes = new List<DebugUnit>();
            foreach (var unit in world.Objects)
            {
                if (unit.Owner != team || !unit.IsUnit || unit.Destroyed) continue;
                var item = DebugUnit.Read(unit, true, describeTarget: false);
                if (world.Get(item.target)?.Owner != team) item.target = -1;
                if (world.Get(item.heldBy)?.Owner != team) item.heldBy = -1;
                routes.Add(item);
            }
            var data = new DebugRoutes { match = DebugMatchId, tick = world.TickIndex, units = routes.ToArray() };
            byte[] payload = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
            if (payload.Length > 48 * 1024) return;
            var packet = new DuelPacket(DuelMessage.DebugRoutes, payload);
            if (recipient != null) recipient.Send(packet);
            else peer?.Send(packet);
        }
    }
}
