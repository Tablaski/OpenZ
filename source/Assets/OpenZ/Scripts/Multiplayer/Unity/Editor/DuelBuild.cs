using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using OpenZ.Replay;
using OpenZ.Sim;

namespace OpenZ.Multiplayer.Editor
{
    public static class DuelBuild
    {
        [MenuItem("OpenZ/Multiplayer/Build Windows Release")]
        public static void Windows()
        {
            if (File.Exists(Path.Combine(Application.dataPath, "StreamingAssets", "OpenZFindPlayers.json")))
                throw new InvalidOperationException("Keep the Find Players client profile outside StreamingAssets so Unity does not package it.");
            ValidateScriptBindings();
            OpenZ.Experimental.OzPortfolioKit.BakeCatalog();
            ValidateWire();
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            var requiredScenes = new[] { "MainMenu", OzCity.BridgeGameScene, OzUnitEditor.SceneName }
                .Select(scene => "Assets/OpenZ/Scenes/" + scene + ".unity")
                .Concat(OzAiMapCatalog.Playable.Select(map => map.ScenePath));
            foreach (string scene in requiredScenes)
                if (!scenes.Contains(scene))
                    throw new InvalidOperationException("Required compiled-game scene is disabled or missing: " + scene);
            foreach (string scene in scenes)
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(scene))
                    throw new InvalidOperationException("Required compiled-game scene is missing: " + scene);
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
            var args = Environment.GetCommandLineArgs();
            int outputOption = Array.IndexOf(args, "-oz-duel-output");
            string outputFolder = outputOption >= 0 && outputOption + 1 < args.Length ? Path.GetFullPath(args[outputOption + 1]) : Path.Combine(root, "builds", "OpenZ-Release");
            string output = Path.Combine(outputFolder, "openz-vk.exe");
            string brotli = Environment.GetEnvironmentVariable("OPENZ_DEBUG_BROTLI_DIR");
            string[] brotliFiles = { DebugBrotli.EncoderName, DebugBrotli.DecoderName, "brotlicommon.dll", "LICENSE.brotli" };
            if (!string.IsNullOrEmpty(brotli))
                foreach (string file in brotliFiles)
                    if (!File.Exists(Path.Combine(brotli, file))) throw new FileNotFoundException("Missing Brotli file.", file);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            OpenZ.EditorTools.OpenZBuild.IncludeRuntimeShaders();
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true;
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;
            EditorUserBuildSettings.buildWithDeepProfilingSupport = false;
            string previousVersion = PlayerSettings.bundleVersion;
            var defines = new[] { OpenZ.EditorTools.OpenZReleaseBuild.Define };
            if (args.Contains("-oz-dev-preview"))
                defines = defines.Concat(new[] { "OPENZ_DEV_PREVIEW" }).ToArray();
            if (args.Contains("-oz-network-checks"))
                defines = defines.Concat(new[] { "OPENZ_NETWORK_CHECKS" }).ToArray();
            const string eosFolder = "Assets/Plugins/OpenZFindPlayers/";
            if (File.Exists(Path.Combine(Application.dataPath, "Plugins/OpenZFindPlayers/Epic.OnlineServices.dll")) &&
                AssetImporter.GetAtPath(eosFolder + "EOSSDK-Win64-Shipping.dll") is PluginImporter eosNative &&
                eosNative.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64))
                defines = defines.Concat(new[] { "OPENZ_EOS" }).ToArray();
            BuildReport report;
            try
            {
                PlayerSettings.bundleVersion = OzForkVersion.Number;
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    target = BuildTarget.StandaloneWindows64, locationPathName = output,
                    options = BuildOptions.None,
                    extraScriptingDefines = defines
                });
            }
            finally
            {
                PlayerSettings.bundleVersion = previousVersion;
                OpenZ.EditorTools.OzMenuVideoBuildFilter.RestoreAll("after the Windows player build");
            }
            // Some graphics and preprocessing errors still allow Unity to write a player.
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
                throw new Exception($"Duel player build {report.summary.result} with {report.summary.totalErrors} errors. Check the Unity log.");
            // Split ZIP releases preserve Unity's original resource streams.
            if (System.Environment.GetEnvironmentVariable("OPENZ_LEGACY_RESOURCE_BANKS") == "1")
                WindowsResourceBanks.Pack(Path.Combine(outputFolder, Path.GetFileNameWithoutExtension(output) + "_Data"));
            OpenZ.Experimental.OzPortfolioKit.CopyCatalog(Path.Combine(outputFolder,
                Path.GetFileNameWithoutExtension(output)+"_Data","StreamingAssets"));
            string notices = Path.Combine(Application.dataPath, "../Packages/org.openz.datachannel/Third Party Notices.txt");
            File.Copy(notices, Path.Combine(Path.GetDirectoryName(output), "WebRTC Third Party Notices.txt"), true);
            string editorFolder = Path.Combine(outputFolder, "Unit Editor");
            Directory.CreateDirectory(editorFolder);
            File.WriteAllText(Path.Combine(editorFolder, "Open Unit Editor.bat"),
                "@echo off\r\nstart \"\" /D \"%~dp0..\" \"%~dp0..\\openz-vk.exe\" -oz-unit-editor %*\r\n");
            File.WriteAllText(Path.Combine(editorFolder, "README.txt"),
                "Double-click Open Unit Editor.bat to open the combat playground directly.\r\n" +
                "Keep this folder inside the complete compiled game folder; it shares the game runtime.\r\n" +
                "The editor is also available as UNIT EDITOR in the game's main menu.\r\n");
            if (!string.IsNullOrEmpty(brotli))
            {
                string libraryDirectory = Path.Combine(outputFolder, Path.GetFileNameWithoutExtension(output) + "_Data",
                    "StreamingAssets", DebugBrotli.FolderName);
                Directory.CreateDirectory(libraryDirectory);
                foreach (string file in brotliFiles)
                    File.Copy(Path.Combine(brotli, file), Path.Combine(libraryDirectory, file), true);
            }
            File.WriteAllText(Path.Combine(outputFolder, "BUILD_RESULT.txt"),
                report.summary.result + "\nErrors: " + report.summary.totalErrors + "\n" + output);
            Debug.Log("[OpenZ Duel] Built " + output);
        }
        public static void ValidateScriptBindings()
        {
            string[] paths = { "View/ZGame.cs", "UI/OpenZMainMenu.cs", "View/UnitView.cs", "View/RtsCamera.cs" };
            Type[] expected = { typeof(ZGame), typeof(OpenZMainMenu), typeof(UnitView), typeof(RtsCamera) };
            bool needsImport = false;
            for (int i = 0; i < paths.Length; i++)
            {
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>("Assets/OpenZ/Scripts/" + paths[i]);
                if (!script || script.GetClass() != expected[i]) needsImport = true;
            }
            // Moving a local project can leave cached MonoScript bindings stale.
            // Reimport script metadata without changing upstream source or scene files.
            if (needsImport)
                AssetDatabase.ImportAsset("Assets/OpenZ/Scripts", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            for (int i = 0; i < paths.Length; i++)
            {
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>("Assets/OpenZ/Scripts/" + paths[i]);
                if (!script || script.GetClass() != expected[i])
                    throw new InvalidOperationException("Unity script binding is invalid: " + paths[i] + ". Reimport the Scripts folder before building.");
            }
            Debug.Log("[OpenZ Duel] Scene script bindings validated.");
        }
        public static void ValidateWire()
        {
            var command = new DuelOrder { Sequence = 1, Kind = DuelOrderKind.Waypoints,
                Points = new[] { OpenZ.Sim.ZWaypoint.Move(123, 456) } };
            var restored = JsonUtility.FromJson<DuelOrder>(JsonUtility.ToJson(command));
            if (restored.Points == null || restored.Points.Length != 1 || restored.Points[0].x != 123 || restored.Points[0].y != 456)
                throw new Exception("Unity command serialization loses waypoints.");
            var events = new DuelEventData { Events = new[] { new OpenZ.Sim.ZEvent { objId = 42, type = OpenZ.Sim.ZEventType.GameOver, value = 2 } } };
            var restoredEvents = JsonUtility.FromJson<DuelEventData>(JsonUtility.ToJson(events));
            if (restoredEvents.Events == null || restoredEvents.Events.Length != 1 || restoredEvents.Events[0].objId != 42 || restoredEvents.Events[0].value != 2)
                throw new Exception("Unity event serialization loses combat data.");
            var lobby = new DuelLobby(); lobby.Join(0, "HOST"); lobby.Join(1, "GUEST");
            var rules = DuelRuntime.Defaults("L02"); rules.EnableHandicap(1); rules.Handicap.StartingUnits.Add("heavy");
            lobby.ChangeRules(0, rules);
            var read = JsonUtility.FromJson<DuelLobbyData>(JsonUtility.ToJson(DuelLobbyData.From(lobby))).ReadRules();
            if (!read.PlayerBalancingEnabled || !read.HandicapEnabled || read.HandicapSlot != 1 ||
                read.Handicap.StartingUnits.Count != rules.Handicap.StartingUnits.Count)
                throw new Exception("Unity lobby serialization loses the optional handicap.");
            read.PlayerBalancingEnabled = false;
            lobby.ChangeRules(0, read);
            var disabled = JsonUtility.FromJson<DuelLobbyData>(JsonUtility.ToJson(DuelLobbyData.From(lobby))).ReadRules();
            if (disabled.PlayerBalancingEnabled || !disabled.HandicapEnabled ||
                !disabled.EffectiveFor(1).StartingUnits.SequenceEqual(read.EffectiveFor(1).StartingUnits))
                throw new Exception("Unity lobby serialization changed player settings with Map Balancing off.");
            rules.SetUnitAllowed(ZBigTanks.Bizon, false);
            lobby.ChangeRules(0, rules);
            read = JsonUtility.FromJson<DuelLobbyData>(JsonUtility.ToJson(DuelLobbyData.From(lobby))).ReadRules();
            if (!read.Allows(ZBigTanks.Mammoth) || read.Allows(ZBigTanks.Bizon) || read.UnitPreset != DuelUnitPreset.Custom)
                throw new Exception("Unity lobby serialization loses independent map tank restrictions.");
            rules.SetUnitPreset(DuelUnitPreset.Z1996); rules.SetUnitAllowed("heavy", false);
            var tanks = new ZBehaviorProfile { family = ZBehaviorFamily.Tanks, name = "Wire tank profile", master = 100 };
            tanks.Set("light", ZBehaviorKey.RedShake, 2.5);
            rules.TankDynamics = tanks.Encode();
            rules.RobotDynamics = new ZBehaviorProfile { family = ZBehaviorFamily.Robots, name = "Wire robot profile", master = 50 }.Encode();
            lobby.ChangeRules(0, rules);
            read = JsonUtility.FromJson<DuelLobbyData>(JsonUtility.ToJson(DuelLobbyData.From(lobby))).ReadRules();
            if (read.UnitPreset != DuelUnitPreset.Custom || read.Allows("heavy") || read.Allows("electrobot") || !read.Allows("mtank") || read.Allows("medium") ||
                read.TankDynamics != rules.TankDynamics || read.RobotDynamics != rules.RobotDynamics)
                throw new Exception("Unity lobby serialization loses unit restrictions or server dynamics.");
            const string stock = DuelUnitRoster.MissileLauncher, classic = DuelUnitRoster.MissileLauncher1996;
            if (!read.Allows(stock) || read.AllowsTile(stock) || !read.AllowsTile(classic))
                throw new Exception("The custom roster loses the MSLR 1996 choice on the wire.");
            read.ToggleUnitTile(stock);
            if (!read.AllowsTile(stock) || read.AllowsTile(classic))
                throw new Exception("The OpenZ launcher must replace the MSLR 1996.");
            read.ToggleUnitTile(classic);
            if (read.AllowsTile(stock) || !read.AllowsTile(classic))
                throw new Exception("The MSLR 1996 must replace the OpenZ launcher.");
            read.ToggleUnitTile(classic);
            if (read.Allows(stock) || read.AllowsTile(stock) || read.AllowsTile(classic))
                throw new Exception("Disabling the selected missile launcher must clear the production slot.");
            read.SetUnitPreset(DuelUnitPreset.OpenZ);
            if (!read.AllowsTile(stock) || read.AllowsTile(classic))
                throw new Exception("The OpenZ roster must select only the stock launcher.");
            read.SetUnitPreset(DuelUnitPreset.Z1996);
            if (read.AllowsTile(stock) || !read.AllowsTile(classic))
                throw new Exception("The Z 1996 roster must select only the MSLR 1996.");
            foreach (var preset in new[] { DuelUnitPreset.OpenZ, DuelUnitPreset.Z1996 })
            {
                read.SetUnitPreset(preset);
                bool classicByDefault = preset == DuelUnitPreset.Z1996;
                read.ToggleUnitTile(classicByDefault ? stock : classic);
                lobby.ChangeRules(0, read);
                read = JsonUtility.FromJson<DuelLobbyData>(JsonUtility.ToJson(DuelLobbyData.From(lobby))).ReadRules();
                if (read.UnitPreset != preset || read.AllowsTile(classic) == classicByDefault ||
                    read.AllowsTile(stock) != classicByDefault)
                    throw new Exception("The missile launcher swap must preserve the named preset across the wire.");
                read.ToggleUnitTile(classicByDefault ? classic : stock);
                if (read.UnitPreset != preset || read.AllowsTile(classic) != classicByDefault)
                    throw new Exception("Switching back must restore the preset's default launcher.");
            }
            Debug.Log("[OpenZ Duel] Unity wire validation PASS: waypoints, combat events, common rules, optional handicap and exclusive missile launcher variants.");
        }
    }
}
