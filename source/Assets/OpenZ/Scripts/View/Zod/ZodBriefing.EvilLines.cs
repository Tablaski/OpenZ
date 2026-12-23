                                                                                                                                        
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                 
                                                                                                                                       
                                                                                                                                       
                                                         
                                                                                                                                             
                                                                                                                                         
                                                                          
                                                                                                                                        
                                                                                                                                      
                                                                                                                                         
                                                                                                                                          
                                                                                                                                              
                               
                                                                                                                                  
                                                                                                               
                                                                                                                                   
                                                                                                                                 
                                                                                                                                 
                  
    public sealed partial class ZodBriefing
    {
        AudioSource evilVoice; readonly float[] evilRms = new float[1024];
        OzEvilCardLine evilLine; bool evilTalking;
        float evilVisitAt = float.NaN, evilFocusSince, evilOtherAt = -100f, evilNextDuck; int evilFocus = -1;
        readonly HashSet<string> evilSpoken = new HashSet<string>();
        /// <summary>Checks: the card lines started / heard (the voice began) / cut short (faded) since the game started.</summary>
        public static int EvilLinesStarted { get; private set; }
        public static int EvilLinesPlayed { get; private set; }
        public static int EvilLinesFaded { get; private set; }
        public static string EvilLastLineId { get; private set; } = "";
        /// <summary>Checks: a card line is up (from the camera's push-in to the end of its tail) and which one.</summary>
        public static bool EvilLineOn => I && I.evilLine != null;
        public static string EvilLineId => I && I.evilLine != null ? I.evilLine.Id : null;
        /// <summary>Checks: his voice source, the commander's own one, the card's subtitle, camera framing and EvilZod's mouth (0..1).</summary>
        public static AudioSource EvilVoice => I ? I.evilVoice : null;
        public static AudioSource CommanderVoice => I ? I.voice : null;
        public static string EvilCardCue => I && I.comms != null ? I.comms.SubtitleText : "";
        public static string EvilCardCamera => I && I.evilStage ? I.evilStage.CamName : "";
        public static float EvilMouth => I && I.evilStage ? I.evilStage.EzMouth : 0f;
        public static RectTransform EvilCardWindow => I && I.comms != null ? I.comms.Window : null;

                                                                                                                                             
        static bool EvilLineSpeaking() => I && I.evilTalking && !AudioListener.pause;

        float MenuViewAt() { try { return fViewAt != null ? (float)fViewAt.GetValue(menu) : 0f; } catch (System.Exception) { return 0f; } }

        /// <summary>Another voice is on: the announcer / the robots (the director's, playing or queued), the commander's line or source, an
        /// outside voice that reports itself, the faction screen's joke (its own source on the main menu).</summary>
        bool EvilOtherVoice()
        {
            if (AudioDirector.VoiceBusy || perf != null || (voice && voice.isPlaying)) return true;
            if (!evilTalking && AudioDirector.ExternalVoiceBusy != null && AudioDirector.ExternalVoiceBusy()) return true;
            var fv = menu ? menu.ProofFactionVoice : null;
            return fv && fv.isPlaying;
        }

        /// <summary>EvilCardTick, every frame the card is up: the rule of the commander's level lines, for EvilZod.</summary>
        void EvilLinesTick(float now)
        {
            float va = MenuViewAt();
            if (va != evilVisitAt) { evilVisitAt = va; evilSpoken.Clear(); evilFocus = -1; }                  // a new visit of the screen: every level may speak again
            if (EvilOtherVoice()) evilOtherAt = now;
            if (evilLine != null || fFocus == null) return;
            if (menu && menu.FirstConquest)
            {
                if (now-evilOtherAt<.2f || perf!=null || evilTalking) return;
                EvilLineStart(FirstOrders);
                if (evilLine==null) menu.EndWelcome();
                return;
            }
            int f = MenuFocus();
            if (f != evilFocus) { evilFocus = f; evilFocusSince = now; }
            if (f < 0 || f >= OzLevelDef.All.Length) return;
            string lvl = OzLevelDef.All[f].Id;
            string pool = OzDesert.Is(lvl) ? "L02" : lvl;
            if (evilSpoken.Contains(pool) || !ClickedSinceOpen(f) || now - evilFocusSince < quipFocus) return;
            if (now - lastBusyAt < 0.3f || now - evilOtherAt < 0.3f || perf != null) return;                // only into silence
            var line = OzEvilCardLines.Pick(pool);                                                           // ONE of its lines, a new draw each time
            evilSpoken.Add(pool);
            if (line != null) EvilLineStart(line);
        }

        // Deliberately separate from the random manual HQ lines.
        static readonly OzEvilCardLine FirstOrders = new OzEvilCardLine(
            "ConquestWelcome", "L01", "Ahh... the sweet world domination. So many options. Where do I begin? Desert planet, sir. Then get packing!", 9.552f, 20f,
            new OzEvilCue("Ahh... the sweet world domination.", 0f, 3.32f),
            new OzEvilCue("So many options.", 3.32f, 4.84f),
            new OzEvilCue("Where do I begin?", 4.84f, 6.24f),
            new OzEvilCue(OzBlueScenes.Sidekick,"Desert planet, sir.", 6.24f, 7.84f),
            new OzEvilCue("Then get packing!", 7.84f, 9.552f));

        void FirstOrdersAct(float t, ref int beat)
        {
            if (!evilStage) return;
            void B(string actor, string action, float a=0, float hold=0) =>
                evilStage.Beat(new OzBlueBeat {who=actor, beat=action, a=a, hold=hold});
            if (beat==0)
            {
                B("cam","ez_close"); B("cam","push",.065f,4.6f);
                B("ez","chest_up",.65f); B("sk","look_ez");
                beat++;
            }
            if (beat==1 && t>=3.06f) { B("ez","look_around"); beat++; }
            if (beat==2 && t>=4.83f) { B("ez","look_sk"); B("ez","chest_up",0); B("ez","lean_down",.45f); beat++; }
            if (beat==3 && t>=6.24f) { B("cam","sk_close"); B("sk","tilt",.55f,.74f); B("sk","lean",.38f,.76f); beat++; }
            if (beat==4 && t>=7.84f) { B("cam","ez_close"); B("ez","look_cam"); B("ez","lean_down",.14f); beat++; }
            if (beat==5 && t>=8.41f) { B("ez","nod"); B("ez","lean_down",.63f); beat++; }
        }

        void EvilLineStart(OzEvilCardLine line)
        {
            if (evilLine != null) return;                                                                   // never two lines at once
            var clip = OzEvilCardLines.Clip(line);
            if (!clip)
            {
                Debug.LogWarning("[ZodCameo] EvilZod's card line " + line.Id + ": no voice clip Resources/" + OzEvilCardLines.VoicePath + line.Id + " (he stays silent)");
                OzSoundLog.Add("EvilZod", "evil_card_line", line.Id, "missing clip");
                return;
            }
            if (!evilVoice)
            {
                evilVoice = gameObject.AddComponent<AudioSource>();
                evilVoice.playOnAwake = false; evilVoice.loop = false; evilVoice.spatialBlend = 0f; evilVoice.priority = 8; evilVoice.dopplerLevel = 0f;
                evilVoice.bypassReverbZones = true; evilVoice.ignoreListenerPause = false;
                AudioDirector.RegisterExternalVoice(evilVoice);                                                // the radio never talks over him
            }
            evilVoice.Stop(); evilVoice.clip = clip; evilVoice.pitch = 1f; evilVoice.volume = VoiceGain();
            evilLine = line; evilTalking = true; EvilLinesStarted++;
            if (evilStage) evilStage.SetBoardLevel(line.Level);                                                // his board shows the level he talks about
            Debug.Log($"[ZodCameo] EvilZod on the blue card: {line.Id} for {line.Level} ({clip.length:F2} s): \"{line.Text}\"");
            StartCoroutine(EvilLineRoutine(line, clip));
        }

        IEnumerator EvilLineRoutine(OzEvilCardLine line, AudioClip clip)
        {
            float t = -OzEvilCardLines.Preroll, fade = 1f, fadeSpeed = 0f, mouth = 0f, after = 0f;
            bool voiceOn = false, ended = false, kicked = false, stay = OzEvilCardLines.StaysOnHim(line);
            int moveStep = 0, cueSeen = 0;                                                                                                                     
            bool exchange = line.Exchange; string speaker = null;                                           // 1.3 item 30: BS-01 then EvilZod on one take
            bool first = line==FirstOrders;
            if (first) FirstOrdersAct(0,ref moveStep);
            else if (evilStage) evilStage.Beat(new OzBlueBeat { who = "cam", beat = stay ? "ez_med" : exchange && line.Cues[0].Who != OzBlueScenes.EvilZod ? "two" : "ez_close", a = OzEvilCardLines.Preroll });
            while (true)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                bool paused = AudioListener.pause;
                bool up = evilCardOn && comms != null && comms.IsOpen && MenuView() == "Select" && OzPlayBlue.BoxOn;
                if (first) up &= menu && menu.FirstConquest;
                if (!up && fadeSpeed <= 0f)
                {
                    fadeSpeed = 1f / 0.3f;
                    if (voiceOn && !ended) { EvilLinesFaded++; OzSoundLog.Add("EvilZod", "evil_card_line", clip.name, "FADE (the card folds)", evilVoice.volume); }
                    Debug.Log("[ZodCameo] EvilZod's card line " + line.Id + " fades out (the card folds: the screen left or the side changed)");
                }
                if (!paused)
                {
                    if (!voiceOn)
                    {
                        if (fadeSpeed > 0f) break;                                                              // gone before his first word: nothing was said
                        t += dt;
                        if (t >= 0f)
                        {
                            evilVoice.volume = VoiceGain(); evilVoice.Play(); voiceOn = true; t = 0f;
                            EvilLinesPlayed++; EvilLastLineId = line.Id;
                        if (first && menu && evilVoice.isPlaying) menu.HeardWelcome();
                            OzSoundLog.Add("EvilZod", "evil_card_line", clip.name, "PLAY", evilVoice.volume);
                        }
                    }
                    else if (evilVoice.isPlaying) t = evilVoice.timeSamples / (float)Mathf.Max(1, clip.frequency);
                    else { ended = true; t += dt; after += dt; }
                    if (fadeSpeed > 0f) { fade = Mathf.MoveTowards(fade, 0f, dt * fadeSpeed); if (fade <= 0f) break; }
                    if (ended && after >= OzEvilCardLines.Tail) break;
                    if (ended && after >= 0.15f) evilTalking = false;                                           // the other voices may go 0.15 s after his last word
                    if (first && up && voiceOn && fadeSpeed<=0f) FirstOrdersAct(t,ref moveStep);
                if (stay && voiceOn && fadeSpeed <= 0f && evilStage)
                    {   // talk motion without hands on the lines that stay on him: a lean in, a nod on each new sentence, the chest and the
                        // shoulders up into the stressed word, then settled again (the stage eases every one of them)
                        if (moveStep == 0 && t >= 0.15f) { moveStep = 1; evilStage.Beat(new OzBlueBeat { who = "ez", beat = "lean_down", a = 0.35f }); evilStage.Beat(new OzBlueBeat { who = "ez", beat = "nod" }); }
                        if (moveStep == 1 && t >= line.KickAt - 0.4f) { moveStep = 2; evilStage.Beat(new OzBlueBeat { who = "ez", beat = "chest_up", a = 1f }); evilStage.Beat(new OzBlueBeat { who = "ez", beat = "shoulders", a = 0.7f }); }
                        if (moveStep == 2 && t >= line.KickAt + 0.8f) { moveStep = 3; evilStage.Beat(new OzBlueBeat { who = "ez", beat = "chest_up", a = 0f }); evilStage.Beat(new OzBlueBeat { who = "ez", beat = "shoulders", a = 0f }); evilStage.Beat(new OzBlueBeat { who = "ez", beat = "lean_down", a = 0f }); }
                        for (int ci = cueSeen + 1; ci < line.Cues.Length; ci++) if (t >= line.Cues[ci].Start) { cueSeen = ci; evilStage.Beat(new OzBlueBeat { who = "ez", beat = "nod" }); }
                    }
                    if (voiceOn && !kicked && t >= line.KickAt && fadeSpeed <= 0f)
                    {   // the stressed word: a jolt; on a line that stays on him the crash zoom into his face (0.9 s, then it eases back to the mid shot)
                        kicked = true;
                        if (evilStage) { if (stay) evilStage.Crash(0.9f, 0.9f); evilStage.Kick(0.6f); }
                    }
                    if (voiceOn && fadeSpeed <= 0f && staticEdge && staticEdge.isPlaying)
                    {   // the card's static gets out of the way of his first word (as under the commander's)
                        staticEdge.volume = Mathf.MoveTowards(staticEdge.volume, 0f, dt / 0.12f * Mathf.Max(0.05f, VoiceGain()));
                        if (staticEdge.volume <= 0.001f) staticEdge.Stop();
                    }
                }
                if (evilVoice) evilVoice.volume = VoiceGain() * fade;
                float m = voiceOn && !ended && fadeSpeed <= 0f ? EvilLiveMouth() : 0f;
                mouth += (m - mouth) * (1f - Mathf.Exp(-Mathf.Max(dt, 0.0001f) / (m > mouth ? 0.025f : 0.045f)));
                if (evilStage) { evilStage.VoiceGain = VoiceGain(); evilStage.Talk(m > 0f ? line.WhoAt(t) : null, m); }   // 1.3 item 30: the cue's speaker (EvilZod on every 1.2 line)
                if (exchange && voiceOn && fadeSpeed <= 0f && comms != null && up && line.WhoAt(t) != speaker)
                {   // 1.3 item 30: the exchange's speaker changes: the label, and the close-up when EvilZod cuts in
                    speaker = line.WhoAt(t);
                    // Cut the incoming subtitle with its portrait, never over the last speaker.
                    if(first) comms.CutReceiver(line.CueAt(t));
                    string h = ZodComms.Host; ZodComms.Host = speaker == OzBlueScenes.Sidekick ? OzBlueScenes.SidekickLabel : OzBlueScenes.EvilZodLabel; comms.ApplyRank(); ZodComms.Host = h;
                    if (!first && speaker == OzBlueScenes.EvilZod && evilStage && t > 0.05f) evilStage.Beat(new OzBlueBeat { who = "cam", beat = "ez_close", a = 0.2f });
                }
                if (comms != null && up && fadeSpeed <= 0f)
                {
                    comms.SetCue(voiceOn ? line.CueAt(t) : first ? "" : OzBlueScenes.Company);                              // his words from his first one; the last holds through the tail
                    comms.SetVu(mouth);
                }
                if (voiceOn && !ended && !paused && Time.unscaledTime >= evilNextDuck)
                {   // as under the commander: the music, the ambience and the robots' bus dip (the director's subtle duck follows Speaking)
                    evilNextDuck = Time.unscaledTime + 0.3f;
                    if (AudioDirector.I) AudioDirector.I.AddDuck(AudioDirector.ZodMusicDuckOwned ? 0f : duckMusicDb, 0f, duckAmbienceDb, duckAlanBusDb, 0.55f, 0.2f, 1.0f);
                    if (CombatAudio.I) CombatAudio.I.DuckFor(0.55f, -6f, -2f);
                }
                yield return null;
            }
            if (evilVoice) evilVoice.Stop();
            if (first && menu) menu.EndWelcome();
            bool stillUp = !first && evilCardOn && comms != null && comms.IsOpen;
            if (evilStage)
            {
                evilStage.Talk(null, 0f);
                if (stillUp && !stay) evilStage.Beat(new OzBlueBeat { who = "cam", beat = "two", a = 0.8f });  // back to the two-shot (a line that stays on him keeps his mid shot)
            }
            if (stillUp) { comms.SetCue(OzBlueScenes.Company); comms.SetVu(0f); if (exchange) SetEvilSpeaker(); }   // 1.3 item 30: the card's label back to GEN EVILZOD
            evilTalking = false; evilLine = null; evilOtherAt = Time.unscaledTime;                              // the next line waits 0.3 s after this one
        }

        /// <summary>His voice's live level (0..1), the source's own volume taken out (as the blue scenes' director reads it).</summary>
        float EvilLiveMouth()
        {
            if (!evilVoice || !evilVoice.isPlaying) return 0f;
            evilVoice.GetOutputData(evilRms, 0);
            double s = 0; for (int i = 0; i < evilRms.Length; i++) s += evilRms[i] * evilRms[i];
            float db = 10f * Mathf.Log10((float)(s / evilRms.Length) + 1e-10f) - 20f * Mathf.Log10(Mathf.Max(0.05f, evilVoice.volume));
            float k = Mathf.Clamp01((db + 36f) / 20f);
            return k * k;
        }

        /// <summary>One-line state of the card lines (Play checks).</summary>
        public static string EvilLinesStatus()
        {
            if (!I) return "ZodBriefing: none in this scene";
            return $"EvilZod card lines: card {(EvilCardShown ? "up" : "down")}, line {(I.evilLine != null ? I.evilLine.Id : "none")}, speaking {I.evilTalking}, "
                 + $"started {EvilLinesStarted}, heard {EvilLinesPlayed}, faded {EvilLinesFaded}, last {EvilLastLineId}, spoken this visit [{string.Join(",", I.evilSpoken)}], "
                 + $"camera {EvilCardCamera}, mouth {EvilMouth:F2}, subtitle \"{EvilCardCue}\", voice gain {I.VoiceGain():F2}";
        }
    }
}
