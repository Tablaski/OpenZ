using System;
using UnityEngine;
using UnityEngine.Video;

namespace OpenZ
{
    public sealed partial class OzLevelPreview
    {
        // Only these eight film masters and their light/VP8 equivalents belong on Main.
        // Never discover the menu by scanning for additional variants of a mission.
        internal static readonly string[] GeneralFilms =
        {
            "L02_preview_2","L02_preview_3",
            "L10_preview_2","L10_preview_3","L10_preview_4",
            "L16_preview_2","L17_preview_2","L17_preview_3",
        };
#if UNITY_EDITOR
        public static string[] MenuInventory()=> (string[])GeneralFilms.Clone();
        public static bool Approved(string level,string name)=> GeneralName(level,name);
#endif
        static bool GeneralName(string level, string file)
        {
            if (string.IsNullOrEmpty(file) || !file.StartsWith(level+"_",StringComparison.Ordinal)) return false;
            if (file.EndsWith(OzMenuVideo.Suffix,StringComparison.Ordinal)) file=file.Substring(0,file.Length-OzMenuVideo.Suffix.Length);
            else if(file.EndsWith(OzMenuVideo.LinuxSuffix,StringComparison.Ordinal)) file=file.Substring(0,file.Length-OzMenuVideo.LinuxSuffix.Length);
            return Array.IndexOf(GeneralFilms,file)>=0;
        }
        internal bool OnGeneral => HasMenuFlybys && Player && Player.clip && !IsCard(Player.clip);
        internal Texture GeneralStill {get; private set;}

        VideoClip OpenAlbum(VideoClip standard,bool light)
        {
            if (Array.IndexOf(CardOnlyLevels,Level)>=0)
            {
                cardClip=standard;
                foreach(string master in GeneralFilms)
                {
                    if(!master.StartsWith(Level+"_",StringComparison.Ordinal)) continue;
                    var film=LoadClip(master,light);
                    if(film && GeneralName(Level,film.name))clips.Add(film);
                }
                GeneralStill=Resources.Load<Texture2D>(MenuPath+Level+"_general");
                if(clips.Count>0)
                {
                    Shuffle(null);
                    return clips[0];
                }
                // Even if all three codecs go missing never promote the card to Main.
                selectionOnly=true;
            }
            if(!standard) return SelectionBase();
            clips.Add(standard);
            if(Level=="L18")
            {
                var second=LoadClip("L18_preview_2",light);
                if(second) clips.Add(second);
            }
            return standard;
        }
        // Keep the 16 mission-only video decoders closed until first visit.
        internal bool WaitForSelection => !HasMenuFlybys;
        internal void RestOffscreen()
        {
            if(!VideoOk || !WaitForSelection || queued || !Player || wantPlay ||
               Time.unscaledTime-playCalledAt<1.6f || Time.unscaledTime-pausedAt<1.2f) return;
            if(firstRunning || preparing==this) return;
            Player.Stop(); Prepared=false; queued=true;
            ReleaseCard();
            if(Frame && Frame.IsCreated())Frame.Release();
            if(blurChain!=null) foreach(var tex in blurChain) if(tex && tex.IsCreated())tex.Release();
            posterBlurred=false;blurredFrame=-2;
        }
    }

    public partial class OpenZMainMenu
    {
        // Use the stable mission ID, never a build index. Adding a missing scene must not
        // change where a player from an earlier build arrives.
#if UNITY_EDITOR
        public static int CheckReturn(string id)=>ResumeIndex(OzLevelDef.All,id);
#endif
        internal static int ResumeIndex(OzLevelDef[] available, string last)
        {
            int exact=Array.FindIndex(available,x=>x.Id==last);
            if(exact>=0)return exact;
            int slot=OzCampaignRoute.Slot(last);
            if(slot<0)return 0;
            return Mathf.Max(0,Array.FindIndex(available,x=>OzCampaignRoute.Slot(x.Id)/4==slot/4));
        }
        internal static void RecordLaunch(string level)
        {
            if(OzCampaignRoute.Slot(level)<0 || PlayerPrefs.GetString(PrefLevel,"")==level) return;
            PlayerPrefs.SetString(PrefLevel,level);
            PlayerPrefs.Save();
        }
        static string Theater(OzLevelDef level)
        {
            int s=OzCampaignRoute.Slot(level.Id);
            return s<0 ? "CAMPAIGN" : OzCampaignRoute.Planets[s/4].Name;
        }
    }
}
