// OpenZ (GPL-3.0)
// in-game window before the bomb drops on the fallen red fort): General EvilZod's last line "EXCELLENT! Now watch the fireworks!" becomes
// "EXCELLENT! Ho ho ho! Now get your Christmas delivery! No returns!" (or the spare reading the kit's take was made from), in his own voice;
// his fist lands on the button on "No". Every other level plays the scene exactly as before.
// The data: Resources/OpenZ/Blue/l10_evil_win16.json, a whole OzBlueScene with the id "win_nuke" (the old scene up to "EXCELLENT!", then
// the new line's words, subtitle and beats, made by the kit's tool from the chosen take), and its voice Resources/OpenZ/Blue/Voice/
// scene_win_nuke_l10.wav (the old join up to the pause after "EXCELLENT!", then the new take). OzBlueScenes.Scene hands it out on level 10;
// everything the old scene drives follows the data by itself: the bomber's hold and the press wait (OzBlueCameo.NukeLeadSeconds /
// NukeMaxSeconds), the subtitle, the mouth (the live level inside the line windows), EvilZod's voice lift (his word runs), the beats.
// Either file missing or unreadable: the old scene plays (logged once per match with the reason). Switch: On (false = every level as before).
using System;
using UnityEngine;

namespace OpenZ
{
    public static class OzL10EvilWin16
    {
        /// <summary>The level 10 Christmas line in the blue nuke scene (false = the fireworks line on every level, as before).</summary>
        public static bool On = true;
        public const string DataPath = "OpenZ/Blue/l10_evil_win16";
        /// <summary>For the look hook's `get`: whether the level 10 scene was handed out in this session, its length and its press beat
        /// (s on its clip), and the state in words (ready / the reason it is not used).</summary>
        public static bool Served16;
        public static float Length16, Press16;
        public static string Status16 = "not asked yet";

        static OzBlueScene scene; static bool tried; static ZGame loggedFor;

        static bool Level10 => ZGame.I && OzWinter.Is(ZGame.I.level);

        /// <summary>OzBlueScenes.Scene: the level 10 copy of the nuke scene, or null (another scene, another level, the switch off, data
        /// missing: then the scene file's own scene is used).</summary>
        public static OzBlueScene SceneFor(string id)
        {
            if (!On || id != OzBlueScenes.WinNuke || !Level10) return null;
            var s = Load();
            if (loggedFor != ZGame.I)
            {
                loggedFor = ZGame.I;
                Debug.Log(s != null
                    ? $"[EvilZod] voice16_l10_evil_win: level 10's nuke scene = the Christmas delivery line ({s.voice}, {s.length:F2} s, press beat {Press16:F2} s; the fireworks scene is 10.66 s, press 9.28 s)"
                    : $"[EvilZod] voice16_l10_evil_win: level 10 keeps the fireworks line ({Status16})");
            }
            if (s != null) Served16 = true;
            return s;
        }

        static OzBlueScene Load()
        {
            if (tried) return scene;
            tried = true;
            try
            {
                var ta = Resources.Load<TextAsset>(DataPath);
                if (!ta) { Status16 = "no Resources/" + DataPath + ".json"; return null; }
                var s = JsonUtility.FromJson<OzBlueScene>(ta.text);
                if (s == null || s.id != OzBlueScenes.WinNuke || string.IsNullOrEmpty(s.voice) || s.lines == null || s.lines.Length == 0
                    || s.words == null || s.beats == null || s.beats.Length == 0 || s.length <= 0f) { Status16 = "the scene data is incomplete"; return null; }
                var clip = Resources.Load<AudioClip>(s.voice.StartsWith("OpenZ/") ? s.voice : OzBlueScenes.VoicePath + s.voice);
                if (!clip) { Status16 = "no voice clip " + OzBlueScenes.VoicePath + s.voice; return null; }
                float press = -1f;
                foreach (var b in s.beats) if (b != null && b.who == "ez" && b.beat == "press") press = b.t;
                if (press < 0f) { Status16 = "no press beat in the scene data"; return null; }
                Length16 = s.length; Press16 = press;
                Status16 = $"ready: {s.voice} {clip.length:F2} s, press beat {press:F2} s, last line \"{s.lines[s.lines.Length - 1].text}\"";
                scene = s;                                                                              // beats come sorted from the kit's tool (stable: the old order for equal times)
            }
            catch (Exception e) { Status16 = "unreadable: " + e.Message; scene = null; }
            return scene;
        }
    }
}
