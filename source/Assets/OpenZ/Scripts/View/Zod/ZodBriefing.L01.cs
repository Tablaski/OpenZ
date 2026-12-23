using System.Collections;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodBriefing
    {
        OzL01Film holiday;
        bool holidaySkip;
        IEnumerator LevelOpening() => game && game.level == "L01" ? HolidayOpening() : game && game.level == "L05" ? Land05() : BriefingRoutine();

        // The ten takes, including the original L10 computer, share one sample clock.
        AudioClip campVoices;
        IEnumerator HolidayOpening()
        {
            phase = Phase.Briefing;
            bool handed = false, hudStarted = false;
            try
            {
                if (!rts || !rts.TryGetComponent<Camera>(out _) || game.World == null) yield break;
                game.enabled = false;
                if (input) input.enabled = false;
                if (hud && hud.Canvas == null) hud.Prebuild();
                hudStarted = hud && hud.Canvas != null;
                if (hud) { if (hudStarted) hud.SetVisible(false); hud.enabled = false; }
                EnsureStage(game.level); EnsureComms(1f);
                Cursor.visible = false;
                comms.Letterbox(true, "MISSION BRIEFING", "OPERATION L01 · VIRGIN SOLDIERS");
                comms.LetterboxCue = true;
                var go = new GameObject("L01 - Holiday landing");
                go.transform.SetParent(transform, false);
                holiday = go.AddComponent<OzL01Film>();
                skipped = holidaySkip = false;
                if (!holiday.Build(game, rts)) yield break;
                holiday.Overlay = comms;
                campVoices = Resources.Load<AudioClip>("OpenZ/Zod/Voice/L01_holiday");
                if (!campVoices) throw new System.InvalidOperationException("Missing L01 holiday track");
                if (campVoices.loadState == AudioDataLoadState.Unloaded) campVoices.LoadAudioData();
                holiday.ReadPerformance(campVoices);
                Debug.Log("[OpenZ L01] Virgin Soldiers, flight and camp ready");
                // Let the first asset-heavy frames finish before the flight and foley start.
                float warm = 0f;
                int ready = 0;
                while (ready < 2 && warm < 2f)
                {
                    yield return null;
                    warm += Time.unscaledDeltaTime;
                    ready = Time.unscaledDeltaTime <= 0.2f ? ready + 1 : 0;
                    if (SkipPressed() || holidaySkip) { holidaySkip = true; break; }
                }
                float elapsed = 0f;
                bool playbackStarted = false;
                string speaking = null;
                while (elapsed < OzL01Film.FullDuration)
                {
                    if (holidaySkip || (elapsed + warm > 0.35f && SkipPressed()))
                    {
                        skipped = true; AudioDirector.UI("ui_cancel");
                        break;
                    }
                    stage.Frozen = Paused;
                    if (!Paused)
                    {
                        float dt = Time.captureFramerate > 0 ? 1f / Time.captureFramerate : PresentationStep;
                        if (!playbackStarted && voice)
                        {
                            playbackStarted = true;
                            voice.Stop();
                            voice.clip = campVoices;
                            voice.volume = VoiceGain();
                            voice.Play();
                        }
                        if (Time.captureFramerate == 0 && voice && voice.clip == campVoices && voice.isPlaying)
                            elapsed = Mathf.Max(elapsed, voice.timeSamples / (float)campVoices.frequency);
                        else elapsed += dt;
                        holiday.Show(elapsed - OzL01Film.Prologue, dt);
                        comms.PositionReport(elapsed, 1f);
                        if (voice && voice.isPlaying && voice.clip == campVoices)
                        {
                            voice.volume = VoiceGain();
                            if (AudioDirector.I && Time.unscaledTime >= nextDuck)
                            {
                                nextDuck = Time.unscaledTime + .28f;
                                AudioDirector.I.AddDuck(-5f, 0f, -4f, -6f, .52f, .16f, .86f);
                            }
                        }
                        comms.SetProgress(elapsed / OzL01Film.FullDuration);
                        if (holiday.Speaker != null && speaking != holiday.Speaker)
                        {
                            speaking = holiday.Speaker;
                            comms.ChangeCueSpeaker(speaking);
                        }
                        comms.SetCue(holiday.Caption);
                    }
                    yield return null;
                }
                phase = Phase.Handing;
                EndHoliday();
                game.enabled = true;
                Cursor.visible = true;
                yield return null; // consume the dismissing click before player orders are accepted
                if (input) input.enabled = true;
                if (hud) { hud.enabled = true; if (hudStarted) hud.SetVisible(true); }
                briefed.Add(game.level);
                phase = Phase.Play;
                handed = true;
                Debug.Log($"[OpenZ L01] control returned after {elapsed:F2} s, skipped={skipped}");
            }
            finally
            {
                if (!handed) { EndHoliday(); EmergencyHandBack(hudStarted); }
            }
        }

        void EndHoliday()
        {
            if (voice && campVoices && voice.clip == campVoices)
            {
                voice.Stop();
                voice.clip = null;
            }
            campVoices = null;
            if (!holiday) return;
            holiday.Release();
            Destroy(holiday.gameObject);
            holiday = null;
            if (staticEdge) staticEdge.Stop();
            if (stage) { stage.Frozen = false; stage.SetLive(false); }
            if (comms != null) { comms.SetCue(null); comms.CloseNow(); comms.Letterbox(false); }
        }

        public static float HolidayClock => I && I.holiday ? I.holiday.Clock : -1f;
        public static bool SkipHoliday()
        {
            if (!I || !I.holiday || I.phase != Phase.Briefing) return false;
            I.holidaySkip = true;
            return true;
        }
    }
}
