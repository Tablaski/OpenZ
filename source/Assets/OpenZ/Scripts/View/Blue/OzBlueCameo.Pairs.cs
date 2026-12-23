// OpenZ, GPL-3.0
// One shuffle per actual result. The launch planner may query the duration repeatedly.
using System;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzBlueCameo
    {
        const string OriginalReport = "Classic";
        const string WinBag = "oz.blue.fieldreports.wins";
        const string LossBag = "oz.blue.fieldreports.losses";
        static readonly System.Random reportRandom = new System.Random();

        sealed class ResultPair
        {
            public string id, level, bag;
            public int remaining, bit;
            public bool reserved, played, pressed, finished;
            public DesertTrack intro, outro;
            public AudioClip combined;
            public float Press => intro.clip.length + (id == "B" ? .155f : .19f);
            public void Release()
            {
                if (combined) UnityEngine.Object.Destroy(combined);
                combined = null;
                intro = null;
                outro = null;
            }
        }
        ResultPair victoryPlan, defeatPlan;
        bool playingResult, playingVictory;

        void ReleaseReports()
        {
            victoryPlan?.Release(); defeatPlan?.Release();
            if (departurePlan != victoryPlan) departurePlan?.Release();
            victoryPlan = defeatPlan = departurePlan = null;
        }

#if UNITY_EDITOR
        static string forceVictory, forceDefeat;
        public static string ProofBlueWinId
        {
            get => forceVictory;
            set
            {
                if (forceVictory == value && I && I.victoryPlan?.finished == false) return;
                forceVictory = value;
                if (I && !I.playingResult)
                {
                    I.victoryPlan?.Release();
                    I.victoryPlan = null;
                }
            }
        }
        public static string ProofBlueLoseId
        {
            get => forceDefeat;
            set
            {
                forceDefeat = value;
                if (I && !I.playingResult)
                {
                    I.defeatPlan?.Release();
                    I.defeatPlan = null;
                }
            }
        }
        public static string BlueWinId => I ? I.victoryPlan?.id ?? "" : "";
        public static string BlueLoseId => I ? I.defeatPlan?.id ?? "" : "";
        public static bool BlueWinActive => I && I.playingResult && I.playingVictory && I.show != null && !I.show.done;
        public static bool BlueLoseActive => I && I.playingResult && !I.playingVictory && I.show != null && !I.show.done;
        public static float BlueWinTime => BlueWinActive ? I.show.t : -99f;
        public static float BlueLoseTime => BlueLoseActive ? I.show.t : -99f;
        public static string BlueWinPhase => BlueWinActive ? (I.show.kind == "nuke" ? "setup" : "payoff") : "";
        static string CurrentSpeaker => I && I.show != null && I.show.voiceOn ? OzBlueScenes.SpeakerAt(I.show.scene, I.show.t) ?? "" : "";
        public static string BlueWinSpeaker => BlueWinActive ? CurrentSpeaker : "";
        public static string BlueLoseSpeaker => BlueLoseActive ? CurrentSpeaker : "";
#endif

        static bool GenericLevel(string level)
        {
            // Gate the shuffled reports on normal campaign maps only. The Christmas
            // launch and both capital endings have their own scene commitments.
            return level != null && level.Length == 3 && level[0] == 'L' &&
                int.TryParse(level.Substring(1), out var map) && map >= 1 && map < 20 &&
                !OzWinter.Is(level);
        }

        static int PickReport(int choices, int previous)
        {
            int mask = choices & ~previous;
            if (mask == 0) mask = choices;
            int pick = 0, n = 0;
            for (int bit = 1; bit <= 8; bit <<= 1)
                if ((mask & bit) != 0 && reportRandom.Next(++n) == 0) pick = bit;
            return pick;
        }

        static ResultPair ReserveReport(string level, bool win)
        {
            string key = win ? WinBag : LossBag, forced = null;
#if UNITY_EDITOR
            forced = win ? forceVictory : forceDefeat;
#endif
            if (!GenericLevel(level) || (win && (level == "L04" || ToArctic(level) ||
                OzVolcanicStory.DepartureFor(level, Team.Blue))))
                return new ResultPair { level = level, id = OriginalReport };
            // The dot's colour and the captured fort's colour are spoken aloud.
                                                                         
            bool dot = !win && DotReady && (!TeamColors.Swap || forced == "C");
            // Victory C shares A's setup, but has its own unplayed bit and payoff.
            bool allowC = win || dot;
            int fullBag = allowC ? 15 : 7;
            int bag = PlayerPrefs.GetInt(key, fullBag) & fullBag;
            int previous = PlayerPrefs.GetInt(key + ".last", 0);
            if (bag == 0) bag = fullBag;
            // Preserve existing saves. Avoid consecutive versions of the same
            // opening whenever a different one is left in the current shuffle.
            int avoid = win && (previous == 1 || previous == 8) ? 9 : previous;
            int bit = forced == "A" ? 1 : forced == "B" ? 2 : allowC && forced == "C" ? 8 : forced == OriginalReport ? 4 : PickReport(bag, avoid);
            var pair = new ResultPair
            {
                id = bit == 1 ? "A" : bit == 2 ? "B" : bit == 8 ? "C" : OriginalReport, bit = bit,
                level = level, bag = key, remaining = bag & ~bit, reserved = forced == null
            };
            if (bit != 4)
            {
                try { PrepareReport(pair, win); }
                catch (Exception e)
                {
                    Debug.LogWarning($"{Tag} Blue {pair.id} report unavailable. {e.Message}. Keeping the original scene.");
                    pair.Release();
                    pair.id = OriginalReport; pair.bit = 4;
                    // Do not block the rest of the shuffle on absent audio.
                    pair.remaining &= ~4;
                }
            }
            return pair;
        }

        static void RememberReport(ResultPair p)
        {
            if (p.played) return;
            p.played = true;
            if (!p.reserved) return;
            PlayerPrefs.SetInt(p.bag, p.remaining);
            PlayerPrefs.SetInt(p.bag + ".last", p.bit);
            // The game flushes prefs when it saves and on exit. Never stall the shot.
        }

        ResultPair PlanVictory()
        {
            string level = game ? game.level : null;
            if (victoryPlan == null || victoryPlan.level != level)
            {
                victoryPlan?.Release();
                victoryPlan = ReserveReport(level, true);
            }
            return victoryPlan;
        }

        ResultPair PlanOutcome(bool won)
        {
            string level = game ? game.level : null;
            if (won && level == "L04") return PlanDeparture();
            if (won && ToArctic(level)) return PlanGift(level);
            if (won)
            {
                // A missing/skipped launch, a replayed payoff or another match can
                // never trigger the second half of a report borrowed from elsewhere.
                if (victoryPlan != null && victoryPlan.level == level && victoryPlan.played &&
                    victoryPlan.pressed && !victoryPlan.finished)
                    return victoryPlan;
                return null;
            }
            if (defeatPlan == null || defeatPlan.level != level)
            {
                defeatPlan?.Release();
                defeatPlan = ReserveReport(level, false);
            }
            return defeatPlan;
        }

        bool StartLaunchReport(ZodLayout lay, Action callback, bool debug)
        {
            var p = PlanVictory();
            if (p.played) return false;
            bool ok = p.intro != null ? StartFieldReport(lay, p, true, true) :
                StartShow("nuke", OzBlueScenes.WinNuke, lay, false, .45f);
            if (!ok) return false;
            playingResult = playingVictory = true;
            if (debug) p.reserved = false;
            RememberReport(p);
            if (!debug) NukeScenesPlayed++;
            stage.OnPress = () =>
            {
                if (p.pressed || p != victoryPlan) return;
                p.pressed = true;
                if (!debug) NukePresses++;
                try { callback?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
                Debug.Log($"{Tag} Blue {p.id} contact at {show?.t:F3}, expected {(p.intro != null ? p.Press : -1f):F3}");
            };
            return true;
        }

        bool StartOutcomeReport(bool won, string id)
        {
            var p = PlanOutcome(won);
            var lay = EndingLayout();
            if (won && p != null && p == departurePlan)
            {
                if (TryDeparture(ref lay))
                {
                    if (victoryPlan != p) victoryPlan?.Release();
                    victoryPlan = p;
                }
                else p = null;
            }
            else if (!won && p?.outro?.scene?.id == "BLC")
            {
                lay.eyebrow = "FIELD REPORT";
                lay.channel = "EVAC · CH 02";
            }
            bool ok = p?.outro != null ? StartFieldReport(lay, p, won, false) : StartShow("ending", id, lay, false, .60f);
            if (!ok) return false;
            if (p == null)
            {
                victoryPlan?.Release();
                victoryPlan = p = new ResultPair { id = OriginalReport, level = game ? game.level : null };
            }
            RememberReport(p);
            p.finished = true;
            playingResult = true;
            playingVictory = won;
            return true;
        }
    }
}
