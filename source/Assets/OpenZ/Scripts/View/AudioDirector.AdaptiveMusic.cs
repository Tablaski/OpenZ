using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public partial class AudioDirector
    {
        // Surge is -14.3 LUFS at 0.35 gain. The adaptive masters are near -16 LUFS
        // through a -12 dB Music bus, so this matches their nominal output levels.
        const float AdaptiveMusicMakeupDb = 4.6f;

        AdaptiveMusicVoice adaptiveVoice;
        Task<float[][]> adaptiveLoad;
        CancellationTokenSource adaptiveCancellation;
        ZWorld adaptiveWorld;
        bool adaptiveFailed;
        bool adaptivePlayerEliminated;
        bool adaptiveInCutscene;
        bool adaptiveFadingOut;
        float adaptiveFade;
        bool AdaptiveMusicOwns => adaptiveVoice != null && !adaptiveInCutscene && !adaptiveFadingOut;

        void AdaptiveMusicTick(float dt)
        {
            var world = game != null && !OzUnitEditor.Active ? game.World : null;
            // The playground scene can be active before the editor component is ready.
            if (world != null && !ReferenceEquals(world, adaptiveWorld) && NoMatchHere) world = null;
            if (!ReferenceEquals(world, adaptiveWorld))
            {
                StopAdaptiveMusic();
                adaptiveWorld = world;
                adaptiveFailed = false;
                adaptivePlayerEliminated = false;
                adaptiveInCutscene = false;
            }

            bool enabled = OzAdaptiveMusic.Enabled;
            if (world == null || !enabled)
            {
                StopAdaptiveMusic();
                if (!enabled) adaptiveFailed = false;
                return;
            }
            bool matchEnding = adaptivePlayerEliminated || world.GameOver;
            if (matchEnding && !AdaptiveMusicOwns && !adaptiveFadingOut)
            {
                StopAdaptiveMusic();
                return;
            }

            bool paused = AudioListener.pause || Time.timeScale <= 0 || game.paused;
            if (matchEnding && (adaptiveFadingOut ||
                (OpenZNukeStrike.SecondsToImpact < 0f && !FortStrikeQueued(world))))
            {
                adaptiveFadingOut = true;
                if (musicDef == null) SwitchMusic();
                float fadeSeconds = MusicV3Owns ? musicV3Config.startFade : danger == Danger.Fort ? 1f : 2f;
                if (!paused) adaptiveFade = Mathf.MoveTowards(adaptiveFade, 0f, dt / Mathf.Max(.05f, fadeSeconds));
                if (adaptiveFade <= 0f) StopAdaptiveMusic();
                else ApplyAdaptiveMusic(paused);
                return;
            }

            bool wasInCutscene = adaptiveInCutscene;
            adaptiveInCutscene = !matchEnding && (HoldStartLines?.Invoke() == true ||
                CaptureKit.CineActive || (ZodFlyover.Live != null && ZodFlyover.Live.Active));
            if (adaptiveInCutscene)
            {
                adaptiveVoice?.Apply(0f, true, false);
                adaptiveFade = 0f;
                return;
            }
            if (wasInCutscene && adaptiveVoice != null) FadeMusicOut(.6f);
            if (adaptiveFailed) return;
            if (adaptiveVoice == null && adaptiveLoad == null)
            {
                string biome;
                switch ((world.Map?.planet ?? "").ToLowerInvariant())
                {
                    case "arctic": case "snow": biome = "Arctic"; break;
                    case "city": biome = "City"; break;
                    case "jungle": biome = "Jungle"; break;
                    case "volcanic": biome = "Volcanic"; break;
                    case "desert": biome = "Desert"; break;
                    default:
                        adaptiveFailed = true;
                        Debug.LogWarning("[AdaptiveMusic] Unknown biome; OpenZ music remains active.");
                        return;
                }
                string directory = Path.Combine(Application.streamingAssetsPath, "AdaptiveMusic", biome);
                adaptiveCancellation = new CancellationTokenSource();
                var token = adaptiveCancellation.Token;
                adaptiveLoad = Task.Run(() => AdaptiveMusicBank.Load(directory, token), token);
                // Observe failures even when a scene/mode change cancels and drops the task.
                adaptiveLoad.ContinueWith(task => { _ = task.Exception; },
                    TaskContinuationOptions.OnlyOnFaulted);
            }
            if (adaptiveVoice == null && adaptiveLoad != null && adaptiveLoad.IsCompleted)
            {
                try
                {
                    var tracks = adaptiveLoad.GetAwaiter().GetResult();
                    adaptiveVoice = new AdaptiveMusicVoice(transform, tracks, world.AdaptiveMusic.Requested(Player), world.Map.planet);
                    adaptiveFade = 0;
                    FadeMusicOut(.6f);
                    Debug.Log("[AdaptiveMusic] Full biome bank ready; shared phase, two- or four-bar gates.");
                }
                catch (Exception error)
                {
                    adaptiveFailed = true;
                    Debug.LogWarning("[AdaptiveMusic] Bank could not be loaded; OpenZ music remains active. " + error.Message);
                }
                adaptiveLoad = null;
                adaptiveCancellation.Dispose(); adaptiveCancellation = null;
            }
            if (adaptiveVoice == null) return;
            if (!paused) adaptiveFade = Mathf.Min(1, adaptiveFade + Mathf.Max(0, dt) / .6f);
            adaptiveVoice.Request(world.AdaptiveMusic.Requested(Player));
            ApplyAdaptiveMusic(paused);
        }

        void ApplyAdaptiveMusic(bool paused)
        {
            float gain = MusicOn
                ? masterVolume * Db(BusGainDb("Music") + pauseMusicDb + AdaptiveMusicMakeupDb) * adaptiveFade
                : 0;
            adaptiveVoice.Apply(gain, paused || !MusicOn, pauseMusicDb < 0);
        }

        static bool FortStrikeQueued(ZWorld world)
        {
            if (!OpenZNukeStrike.Enabled) return false;
            // CombatView starts the strike in LateUpdate, after the audio update sees the fort death.
            foreach (var e in world.Events)
                if (e.type == ZEventType.Death && world.GetAny(e.objId)?.IsFort == true) return true;
            return false;
        }

        void StopAdaptiveMusic()
        {
            adaptiveCancellation?.Cancel();
            adaptiveCancellation?.Dispose(); adaptiveCancellation = null;
            adaptiveLoad = null;
            adaptiveVoice?.Dispose(); adaptiveVoice = null;
            adaptiveFadingOut = false;
            adaptiveFade = 0;
        }
    }
}
