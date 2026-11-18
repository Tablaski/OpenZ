// OpenZ (GPL-3.0) - version 1.6, kit menu16_winter_flybys: the main menu's side of the winter rule (the rule itself: UI/OzWinterFlybys.cs).
// Hooks in OpenZMainMenu.cs: FirstFlyby asks WinterFirst; the first background pick of the main view goes through TakeFirstFlyby (one
// forced pick per launch, one log line); SwitchBg hands the level its clip for the place (OzLevelPreview.ForCard); GoMain leaves a card
// clip that must not play in the main menu.
using System.Text;
using UnityEngine;

namespace OpenZ
{
    public partial class OpenZMainMenu
    {
        /// <summary>The level whose flyby opens the main menu: the winter level in the winter window, on the first menu of the launch only.</summary>
        int WinterFirst(int usual)
        {
            if (OzWinterFlybys.FirstTaken || levels == null || previews == null) return usual;
            var date = OzWinterFlybys.Today(out _);
            var ids = new string[levels.Length];
            for (int i = 0; i < levels.Length; i++) ids[i] = levels[i].Id;
            return OzWinterFlybys.FirstLevel(date, ids, i => InMenuFlybys(i) && previews[i] != null && previews[i].VideoOk && previews[i].HasMenuFlybys, usual);   // HasMenuFlybys: never the silent card clip when the three films are missing
        }

        /// <summary>Main view, every frame (TickBackground): hidden levels holding their card-only clip take their menu flyby back.</summary>
        void MenuClipsBack()
        {
            if (previews == null) return;
            for (int i = 0; i < previews.Length; i++) if (i != bgLevel && i != bgFrom && previews[i] != null) previews[i].MenuClipBackIfHidden();
        }

        /// <summary>The main view's first background pick of this menu: FirstFlyby, and the launch's one winter decision is used up and logged.</summary>
        int TakeFirstFlyby()
        {
            int first = FirstFlyby;
            if (OzWinterFlybys.FirstTaken) return first;
            var date = OzWinterFlybys.Today(out string why);
            bool winter = OzWinterFlybys.IsWinter(date);
            string rot = ProofMenuRotation;                                                                  // read before the pick is used up (it starts at FirstFlyby)
            OzWinterFlybys.FirstTaken = true;
            var p = first >= 0 && first < previews.Length ? previews[first] : null;
            string clip = p != null && p.VideoOk ? p.MenuClipName : "";                                     // the flyby SwitchBg plays now (ForCard: never a card-only clip)
            OzWinterFlybys.FirstClip = clip;
            var sb = new StringBuilder(200);
            sb.Append("[OpenZ Menu] winter flybys: ").Append(date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).Append(" (").Append(why).Append(") is ")
              .Append(winter ? "IN" : "not in").Append(" the winter window 1 Dec - 31 Jan: the first menu flyby of this launch is ")
              .Append(levels[first].Id).Append(' ').Append(clip.Length > 0 ? clip : "(its still)")
              .Append(winter ? (levels[first].Id == OzWinterFlybys.Level ? " (a winter flyby, picked at random)" : " (NOT a winter flyby: level " + OzWinterFlybys.Level + " is not in the rotation or has no playable video)") : " (the usual first)")
              .Append("; rotation ").Append(rot).Append("; ").Append(OzWinterFlybys.DateSelfTest().StartsWith("OK") ? "date test ok" : OzWinterFlybys.DateSelfTest());
            OzWinterFlybys.LastLine = sb.ToString();
            Debug.Log(OzWinterFlybys.LastLine);
            return first;
        }
    }
}
