using System.IO;
using System.Linq;
using OpenZ.Intro;
using UnityEditor;
using UnityEngine;

namespace OpenZ.EditorTools
{
    internal static class OzStartupGate17
    {
        public static string Problem(BuildTarget target)
        {
            if (!OzIntro.Offered || OzIntro.Pref != "oz_intro")
                return "Startup movie option unavailable";
            string intro = File.ReadAllText(Path.Combine(Application.dataPath, "OpenZ/Scripts/Intro/OzIntroData.cs"));
            if (!intro.Contains("PlayerPrefs.GetInt(Pref, 1) == 1") || !intro.Contains("\"-nointro\""))
                return "The startup movie needs a fresh-profile default of on and a -nointro switch";
            var first = EditorBuildSettings.scenes.FirstOrDefault(e => e.enabled);
            if (first == null || !first.path.EndsWith("/" + OzIntro.MenuScene + ".unity"))
                return "The menu hosting the startup movie must be first";
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OzStartupMovie.SourceFolder));
            foreach (string file in target == BuildTarget.StandaloneLinux64
                ? new[] {OzStartupMovie.Linux} : new[] {OzStartupMovie.Full, OzStartupMovie.Light})
            {
                var info = new FileInfo(Path.Combine(path,file));
                if (!info.Exists || info.Length < 1000000) return "Missing or truncated movie " + file;
            }
            return null;
        }
    }
}
