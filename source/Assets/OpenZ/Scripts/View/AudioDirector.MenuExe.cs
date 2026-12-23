using UnityEngine;

namespace OpenZ
{
                                                                                                                                   
                                                                                                 
                                                                                                                               
                                                                                                            
                                                                                                                               
                                                                                                                        
                                                                                   
                                                                                                                                 
                                                                                                                      
                                                                                                                                   
    public partial class AudioDirector
    {
                                                                                                     
        public static bool SessionMusicOff;
        /// <summary>menu_exe_v1: the main-menu music level against its own mix (dB): under the UI, not loud.</summary>
        public const float MenuMusicDb = -6f;

                                                                                                                                      
                                                                                                                             
        public static bool HudKeyTick()
        {
            if (!OzBindings.Pressed(OzAction.HideHud)) return false;
            UI("ui_hud_toggle");
            return true;
        }

        /// <summary>After StartMenuMusic's PlayMusic: log what plays (or why nothing does).</summary>
        void MenuMusicStarted(SoundEventDef d)
        {
            var v = musicOnA ? musicA : musicB;
            bool playing = musicDef == d && v != null && v.src && v.src.clip;
            string clip = playing ? v.src.clip.name : "-";
            if (playing) OzSoundLog.Add("AD", d.id, clip, "PLAY Music (menu)", v.baseLin, null);
            else OzSoundLog.Add("AD", d.id, null, MusicOn ? "DROP menu music did not start" : "DROP music off (oz_music)", 0f, null);
            Debug.Log(playing
                ? $"[AudioDirector] menu music: {clip} ({d.loaded.Count} menu tracks), {MenuMusicDb:0} dB under its mix, music volume {Mathf.RoundToInt(PlayerPrefs.GetFloat("oz_vol_music", 1f) * 100)} %, oz_music {PlayerPrefs.GetInt(MusicPref, 1)}"
                : $"[AudioDirector] menu music NOT started (music {(MusicOn ? "on: no clip" : "off")})");
        }

                                                                                                                        
        bool MenuMusicOffNote()
        {
            Debug.Log($"[AudioDirector] menu music OFF ({(SessionMusicOff ? "-take session" : "oz_music 0")}): {(menuAmbience ? "the dusk bed plays" : "silence")}");
            OzSoundLog.Add("AD", "mus_menu", null, "DROP music off (oz_music)", 0f, null);
            return false;
        }
    }
}
