// OpenZ (GPL-3.0). The additional Blue HQ reel and Volcanic departure.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzBlueCameo
    {
        internal const string RevealId = "BGI", GiftId = "L08BE";
        const string BlueFilmFolder = "OpenZ/Blue/FieldReports/";
        const string GenericIntroKey = "oz.blue.intro.last";
        const string ShopClerk = "clerk", AirportPA = "pa";

        // Reserve only when no mission-specific film applies. Inspecting the
        // duration, the HQ radio and the menu must never consume the next one.
        static bool GenericBrief(string level, string id) =>
            !string.IsNullOrEmpty(level) && level!="L01" && !DesertLevel(level)
            && id==OzBlueScenes.Briefing;

        static bool RevealNext()
        {
#if UNITY_EDITOR
            if (ProofIntro != null) return ProofIntro == RevealId;
#endif
            return PlayerPrefs.GetInt(GenericIntroKey,0)!=1;
        }

        static void RememberGeneric(bool reveal)
        {
#if UNITY_EDITOR
            if (ProofIntro != null) return;
#endif
            PlayerPrefs.SetInt(GenericIntroKey,reveal ? 1 : 0);
        }

        static bool ToArctic(string level)
        {
#if UNITY_EDITOR
            // Stand in for a map that isn't built yet on an explicit film
            // shoot only. L07's own result remains untouched on real runs.
            if (level=="L07" && forceVictory=="GateZ") return true;
#endif
            return level=="L08";
        }

        ResultPair PlanGift(string level)
        {
            if (departurePlan!=null) return departurePlan.finished ? null : departurePlan;
            var track=LoadBlueTrack(GiftId, BlueFilmFolder, 6);
            if (track==null) return null;
            return departurePlan=new ResultPair { level=level, id="GateZ", outro=track };
        }

        static string TrackRole(string role)
        {
            switch(role)
            {
                case "Evil Zod": return OzBlueScenes.EvilZod;
                case "Sidekick": return OzBlueScenes.Sidekick;
                case "Clerk": return ShopClerk;
                case "PA": return AirportPA;
                default: return null;
            }
        }

#if UNITY_EDITOR
        internal static string ProofIntro;
        internal static bool ProofGeneric(string level) => GenericBrief(level,OzCity.BlueBriefingScene(level));
        internal static string IntroId => I ? I.show?.scene?.id : null;
#endif
    }
}
