using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenZ.Multiplayer;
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
        Task<float[]> adaptiveOpeningLoad;
        AdaptiveMusicMixer adaptiveMixer;
        float[] adaptiveOpening;
        CancellationTokenSource adaptiveCancellation;
        ZWorld adaptiveWorld;
        bool adaptiveFailed;
        bool adaptivePlayerEliminated;
        bool adaptiveInCutscene;
        bool adaptiveFadingOut;
        bool adaptiveOpeningUsed;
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
                adaptiveOpeningUsed = false;
            }

            bool enabled = OzAdaptiveMusic.Enabled;
            bool wasInCutscene = adaptiveInCutscene;
            var duel = DuelRuntime.I;
            bool awaitingMatch = world != null && (game.SoloOpeningOrdersPending ||
                DuelRuntime.Active && !duel.Planning && !duel.Playing);
            adaptiveInCutscene = world != null && !adaptivePlayerEliminated && !world.GameOver &&
                (awaitingMatch || HoldStartLines?.Invoke() == true || CaptureKit.CineActive ||
                    (ZodFlyover.Live != null && ZodFlyover.Live.Active));
            if (world != null && !adaptiveInCutscene && (!enabled || !MusicOn || game.Replay))
            {
                adaptiveOpeningUsed = true;
                adaptiveOpening = null;
            }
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

            if (!adaptiveFailed && adaptiveVoice == null && adaptiveMixer == null && adaptiveCancellation == null)
                BeginAdaptiveMusicLoad(world);
            if (!adaptiveFailed) FinishAdaptiveMusicLoads();
            if (adaptiveInCutscene)
            {
                adaptiveVoice?.Apply(0f, true, false);
                adaptiveFade = 0f;
                return;
            }
            if (wasInCutscene && adaptiveVoice != null) FadeMusicOut(.6f);
            if (adaptiveFailed) return;
            var demand = world.AdaptiveMusic.Requested(Player);
            if (adaptiveVoice == null)
            {
                if (paused || !MusicOn || !adaptiveOpeningUsed && adaptiveOpeningLoad != null) return;
                var opening = adaptiveOpeningUsed ? null : adaptiveOpening;
                if (opening == null && adaptiveMixer == null) return;
                adaptiveVoice = new AdaptiveMusicVoice(transform, opening, adaptiveMixer, demand);
                adaptiveOpeningUsed = true;
                adaptiveOpening = null;
                adaptiveFade = opening != null ? 1f : 0f;
                FadeMusicOut(.6f);
            }
            if (!paused) adaptiveFade = Mathf.Min(1, adaptiveFade + Mathf.Max(0, dt) / .6f);
            adaptiveVoice.Request(demand);
            ApplyAdaptiveMusic(paused);
        }

        void BeginAdaptiveMusicLoad(ZWorld world)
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
            if (!adaptiveOpeningUsed && !game.Replay)
            {
                string path = Path.Combine(directory, "00-Intro.wav");
                adaptiveOpeningLoad = Task.Run(() => File.Exists(path) ? AdaptiveMusicBank.ReadOpening(path, token) : null, token);
                ObserveAdaptiveLoad(adaptiveOpeningLoad);
            }
            adaptiveLoad = Task.Run(() => AdaptiveMusicBank.Load(directory, token), token);
            ObserveAdaptiveLoad(adaptiveLoad);
        }

        static void ObserveAdaptiveLoad(Task load) =>
            load.ContinueWith(task => { _ = task.Exception; }, TaskContinuationOptions.OnlyOnFaulted);

        void FinishAdaptiveMusicLoads()
        {
            if (adaptiveOpeningLoad != null && adaptiveOpeningLoad.IsCompleted)
            {
                try
                {
                    if (!adaptiveOpeningUsed) adaptiveOpening = adaptiveOpeningLoad.GetAwaiter().GetResult();
                }
                catch (Exception error)
                {
                    Debug.LogWarning("[AdaptiveMusic] Opening could not be loaded: " + error.Message);
                }
                adaptiveOpeningLoad = null;
            }
            if (adaptiveLoad != null && adaptiveLoad.IsCompleted)
            {
                try
                {
                    var tracks = adaptiveLoad.GetAwaiter().GetResult();
                    adaptiveMixer = new AdaptiveMusicMixer(tracks, AdaptiveMusicBank.BarFrames, AdaptiveMusicBank.FadeFrames);
                    adaptiveVoice?.SetMixer(adaptiveMixer);
                    Debug.Log("[AdaptiveMusic] Full biome bank ready; progressive bar-aligned transitions.");
                }
                catch (Exception error)
                {
                    StopAdaptiveMusic();
                    adaptiveFailed = true;
                    Debug.LogWarning("[AdaptiveMusic] Bank could not be loaded; OpenZ music remains active. " + error.Message);
                    return;
                }
                adaptiveLoad = null;
            }
            if (adaptiveLoad != null || adaptiveOpeningLoad != null) return;
            adaptiveCancellation?.Dispose();
            adaptiveCancellation = null;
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
            adaptiveOpeningLoad = null;
            adaptiveMixer = null;
            adaptiveOpening = null;
            adaptiveVoice?.Dispose(); adaptiveVoice = null;
            adaptiveFadingOut = false;
            adaptiveFade = 0;
        }
    }
}
