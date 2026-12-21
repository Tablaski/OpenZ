using System;
using System.Linq;
using UnityEngine;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        bool updatePromptSeen;

        RoomCompatibilityIssue PlayerCompatibility(RoomCompatibilityView view, OnlinePerson player) =>
            player.Host ? RoomCompatibilityIssue.None :
            view.Players?.FirstOrDefault(entry => entry.Id == R.RoomPresenceId(player.Id))?.Issue ?? RoomCompatibilityIssue.Checking;

        bool DrawRoomCompatibilityStatus(OnlinePerson[] people)
        {
            var view = R.LobbyCompatibility;
            if (view == null || R.EndLobbyOpen || people.Length < 2) return false;
            var blocked = people.Where(person => PlayerCompatibility(view, person) == RoomCompatibilityIssue.Update).ToArray();
            bool missingMap = view.Players.Any(player => player.Issue == RoomCompatibilityIssue.Map);
            bool downloading = view.Players.Any(player => player.Issue == RoomCompatibilityIssue.Downloading);
            bool checking = view.Players.Any(player => player.Issue == RoomCompatibilityIssue.Checking);
            string[] changes = CompatibilityChanges(view);
            string text = blocked.Length == 1 ? "Match blocked · " + blocked[0].Name + " needs a compatible build" :
                blocked.Length > 1 ? $"Match blocked · {blocked.Length} players need a compatible build" :
                missingMap ? "Match blocked · choose a shared map" :
                downloading ? (view.LocalIssue == RoomCompatibilityIssue.Downloading ? "Downloading map…" : "Waiting for map download…") :
                checking ? "Checking match compatibility…" : changes.Length == 1 ? changes[0] :
                changes.Length > 1 ? $"{changes.Length} match settings adjusted" :
                view.DifferentBuilds ? "Compatible builds · ready to play" : null;
            if (text == null) return false;
            bool warning = blocked.Length > 0 || missingMap || downloading || checking || changes.Length > 0;
            Label(root, text, 291, 998, 625, 18, warning ? (Color)OzUi.Amber : OzUi.Go);
            return true;
        }

        static string[] CompatibilityChanges(RoomCompatibilityView view)
        {
            var changes = new System.Collections.Generic.List<string>();
            if (view.HeavyReplaced) changes.Add("Heavy Tank replaces Heavy 1996");
            if (view.LauncherReplaced) changes.Add("Standard missile launcher replaces MSLR 1996");
            if (view.RemovedUnits != null)
            {
                var unavailable = view.RemovedUnits.Where(id => id != DuelUnitRoster.Heavy1996 && id != DuelUnitRoster.MissileLauncher1996).ToArray();
                if (unavailable.Length == 1) changes.Add(UnitName(unavailable[0]) + " unavailable in this match");
                else if (unavailable.Length > 1) changes.Add($"{unavailable.Length} units unavailable in this match");
            }
            return changes.ToArray();
        }

        void DrawRoomVersions(OnlinePerson[] people)
        {
            var view = R.LobbyCompatibility;
            var panel = OnlineDialog("GAME VERSIONS & MATCH COMPATIBILITY",230,214,1460,652);
            var changes = view == null ? Array.Empty<string>() : CompatibilityChanges(view);
            bool blocked = view != null && view.Players.Any(player => player.Issue == RoomCompatibilityIssue.Update || player.Issue == RoomCompatibilityIssue.Map);
            Label(panel,"PLAYER",28,194,365,16,OzUi.Muted);
            Label(panel,"VERSION",418,194,158,16,OzUi.Muted);
            Label(panel,"VS YOUR GAME",592,194,170,16,OzUi.Muted);
            Label(panel,"MATCH STATUS",780,194,280,16,OzUi.Muted);
            Label(panel, view == null ? "Checking player versions and match compatibility..." : blocked ? "Resolve the marked players to launch this match." : changes.Length > 0 ? "Match adjustments" :
                "Players can use the same match settings.", 28, 62, 920, 22, blocked ? OzUi.Amber : OzUi.Ink);
            for (int i = 0; i < changes.Length; i++) Label(panel, changes[i], 28, 96 + i * 27, 920, 17, OzUi.Amber);
            int y = 230;
            foreach (var person in people)
            {
                var issue = view == null ? RoomCompatibilityIssue.Checking : PlayerCompatibility(view, person);
                string text = issue switch
                {
                    RoomCompatibilityIssue.Update => "Compatible build required",
                    RoomCompatibilityIssue.Map => "Map unavailable on this build",
                    RoomCompatibilityIssue.Downloading => "Downloading map",
                    RoomCompatibilityIssue.Checking => "Checking compatibility",
                    _ => "Compatible"
                };
                ClipReplayText(Label(panel, person.Name + (person.Host ? " / HOST" : ""), 28, y, 370, 17, OzUi.Ink));
                Label(panel,R.RoomPresence(R.RoomPresenceId(person.Id))?.Version ?? "Unknown",418,y,160,17,OzUi.Ink);
                string comparison = VersionStatus(person.Id);
                Label(panel,comparison,592,y,165,17,comparison == "Match" ? OzUi.Go : OzUi.Amber);
                Label(panel, text, 780, y, 285, 17, issue == RoomCompatibilityIssue.None ? (Color)OzUi.Go : OzUi.Amber);
                if (R.IsHost && !person.Host && (issue == RoomCompatibilityIssue.Update || issue == RoomCompatibilityIssue.Map))
                {
                    string id = person.Id, name = person.Name;
                    Button(panel, "KICK AND RECOMMEND UPDATE", 1080, y - 6, 354, () => OzConfirm.Ask("KICK THIS PLAYER?",
                        name + " will get a link to the latest release.", () => R.RemoveIncompatibleRoomPlayer(id), null, canvas.sortingOrder + 1), height: 33);
                }
                y += 42;
            }
            if (R.IsHost && view != null && view.Players.Any(player => player.Issue == RoomCompatibilityIssue.Map))
                Button(panel, "CHOOSE ANOTHER MAP", 28, 582, 280, () => OpenOnlinePopup(OnlinePopup.Maps), height: 36);
        }

        void DrawAutomaticUpdatePrompt()
        {
            if (R.IsHost || R.LobbyCompatibility?.LocalIssue != RoomCompatibilityIssue.Update || updatePromptSeen) return;
            DrawRoomUpdatePrompt(() => { updatePromptSeen = true; dirty = true; }, inLobby: true);
        }

        void DrawRoomUpdatePrompt(Action close, bool inLobby = false, string backLabel = "BACK TO MENU")
        {
            var panel = OnlineDialog("A COMPATIBLE BUILD IS REQUIRED", 528, 370, 864, 300, "CLOSE", close);
            Label(panel, inLobby ? "This lobby needs a compatible build before you can play." :
                "The host removed you because this lobby needs a compatible build.", 32, 90, 800, 22, OzUi.Ink);
            Label(panel, "Download the latest OpenZ-VK release on GitHub, then rejoin the lobby.", 32, 135, 800, 19, OzUi.Muted);
            Button(panel, "DOWNLOAD ON GITHUB", 32, 212, 312, () => Application.OpenURL(FindReleasePage), true, height: 52);
            Button(panel, inLobby ? "STAY IN LOBBY" : backLabel, 366, 212, 262, close, height: 52);
        }

        void DrawUnavailableOnlineMap()
        {
            Label(root, "This build needs a different battlefield. Ask the host to choose a shared map.", 60, 200, 1250, 24, OzUi.Amber);
            Button(root, "LEAVE LOBBY", 60, 998, 216, LeaveLobby);
            DrawAutomaticUpdatePrompt();
        }
    }
}
