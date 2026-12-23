                                                                                                                   
                                                                                                                                   
                                                                                                                                 
                                                                                                                                  
                                                    
                                                                                                                                  
                                                                                                                                  
                                                                                                                                     
                                                                                                         
                                                        
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
                                                                                                                                          
                                                                                                                                                        
        public static int JungleLateParts, JungleToldOther, JungleSwitchedLive, JunglePrebuilds;
        bool junglePrebuilt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetJungleHold() { JungleLateParts = JungleToldOther = JungleSwitchedLive = JunglePrebuilds = 0; }

        /// <summary>JungleSetting: the level whose setting the stage shows. While level 16 is played, always level 16.</summary>
        string JungleLevelFor(string level)
        {
            var g = ZGame.I;
            if (g && g.level == JungleLevel)
            {
                if (level != JungleLevel) JungleToldOther++;
                level = JungleLevel;
            }
            if ((level == JungleLevel) != jungleOn && Live) JungleSwitchedLive++;
            return level;
        }

        /// <summary>JungleTick, every frame while the jungle is on: the late parts built at once, the room parts looked for every frame while
        /// the window shows.</summary>
        void JungleEveryFrame()
        {
            if (!jungleOn) return;
            if (!junglePrebuilt && cam)
            {   // the stage is complete (its camera exists): the parts it would build later are built now and set like the rest
                junglePrebuilt = true; JunglePrebuilds++;
                BuildFrontSet(); BuildAlarm();
                jungleNext = 0f;                                                                     // the regular pass of this same call hides them, posts the beacons, greens the floor
                return;
            }
            if (!Live) return;
            int n0 = jungleHid.Count;
            JungleHide(transform);
            var fs = transform.Find("FrontSet"); if (fs) JungleHide(fs);
            if (junglePrebuilt && jungleHid.Count > n0) JungleLateParts += jungleHid.Count - n0;
        }

        /// <summary>Play check of the jungle setting in one line.</summary>
        public static string JungleHoldStatus()
        {
            var b = ZodBriefing.I; var st = FindFirstObjectByType<ZodStage>();
            string s = st ? $"jungle {(st.JungleSettingOn ? "on" : "off")}, room parts not drawn {st.JungleHiddenParts}, posts {st.JunglePostCount}, prebuilt {st.junglePrebuilt}, window live {st.Live}" : "no stage";
            return $"jungle hold: {s}; late room parts found while the window showed {JungleLateParts}, told another level while level 16 played {JungleToldOther}, switched while the window showed {JungleSwitchedLive}, prebuilds {JunglePrebuilds}" + (b ? "" : " (no briefing director)");
        }
    }
}
