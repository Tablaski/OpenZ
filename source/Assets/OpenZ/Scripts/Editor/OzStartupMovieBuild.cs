using System.IO;
using OpenZ.Intro;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace OpenZ.EditorTools
{
    /// <summary>Ship only the codecs available to this standalone player, without importing movie duplicates.</summary>
    public sealed class OzStartupMovieBuild : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            var target = context.BuildPlayerOptions.target;
            if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneWindows &&
                target != BuildTarget.StandaloneOSX && target != BuildTarget.StandaloneLinux64) return;
            var files = target == BuildTarget.StandaloneLinux64
                ? new[] { OzStartupMovie.Linux }
                : new[] { OzStartupMovie.Full, OzStartupMovie.Light };
            foreach (var file in files)
            {
                string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OzStartupMovie.SourceFolder, file));
                if (!File.Exists(path) || new FileInfo(path).Length == 0)
                    throw new BuildFailedException("Missing startup movie " + path);
                string targetPath = OzStartupMovie.PlayerFolder + "/" + file;
                context.AddAdditionalPathToStreamingAssets(path, targetPath);
                Debug.Log($"[OpenZ Intro] {target} includes StreamingAssets/{targetPath}");
            }

            // The final victory movie is optional in development and on
            // platforms without a matching codec. Never ship duplicate codecs.
            var ending=target==BuildTarget.StandaloneLinux64 ? OpenZVictory.ChaseVP8 : OpenZVictory.ChaseHD;
            string source=Path.GetFullPath(Path.Combine(Application.dataPath,"..",OzStartupMovie.SourceFolder,ending));
            if (!File.Exists(source) || new FileInfo(source).Length==0)
            {
                Debug.LogWarning($"[OpenZ Finale] Missing {ending}, L20 Red goes straight to the results after the blast.");
                return;
            }
            string destination=OzStartupMovie.PlayerFolder+"/"+ending;
            context.AddAdditionalPathToStreamingAssets(source,destination);
            Debug.Log($"[OpenZ Finale] {target} includes StreamingAssets/{destination}");
        }
    }
}
