using System;
using UnityEngine;

namespace OpenZ
{
    internal static partial class OzPassport01
    {
        internal const string Id = "L01_start", Officer = "customs";
        internal const float Answer = 4.31f, Ending = 6.20f, Duration = 14.7f;
        static readonly OzBlueLine[] Opening =
        {
            new OzBlueLine { who=Officer, start=0, end=4.05f, text="Welcome to the desert planet. What is the purpose of your visit?" },
            new OzBlueLine { who=OzBlueScenes.EvilZod, start=Answer, end=6.03f, text="World domination." },
            new OzBlueLine { who=Officer, start=Ending, end=7.65f, text="Occupation?" },
            new OzBlueLine { who=OzBlueScenes.EvilZod, start=9.80f, end=10.96f, text="Yes." },
            new OzBlueLine { who=Officer, start=12.95f, end=Duration, text="Next..." }
        };

        internal static OzBlueScene Assemble()
            => new OzBlueScene { id=Id, lines=Opening, length=Duration, beats=Array.Empty<OzBlueBeat>() };
        internal static string Label(string who) => who == Officer ? "PASSPORT CONTROL" :
            who == OzBlueScenes.EvilZod ? OzBlueScenes.EvilZodLabel : OzBlueScenes.SidekickLabel;

        // Hand-keyed silent beats support playback before a dialogue track is recorded.
        static readonly float[] OfficerPeaks = { .09f, .34f, .57f, .72f, .89f, 1.09f, 1.35f, 1.55f,
                                                  1.96f, 2.19f, 2.37f, 2.65f, 2.84f, 3.04f, 3.27f, 3.57f, 3.85f };
        static readonly float[] AnswerPeaks = { .16f, .32f, .60f, .81f, 1.06f, 1.32f };
        static readonly float[] QuestionPeaks = { .08f, .29f, .54f, .83f };
        internal static float Mouth(OzBlueLine line,float t)
        {
            if (line == null || t < line.start || t > line.end) return 0f;
            float local = t - line.start;
            float power = 0f;
            if (line.start >= 9f) return .85f * Mathf.SmoothStep(1f, 0f, Mathf.Abs(local-.24f)/.25f);
            var keys = line.start >= Ending ? QuestionPeaks : line.who == Officer ? OfficerPeaks : AnswerPeaks;
            for (int i=0; i<keys.Length; i++)
            {
                float d = Mathf.Abs(local - keys[i]);
                power = Mathf.Max(power, Mathf.SmoothStep(1f, 0f, d/.13f) * (i%2 == 0 ? 1f : .65f));
            }
            return power;
        }
    }

    public sealed partial class OzBlueCameo
    {
        OzL01Film arrivalFilm;
        bool arrivalOpen;
        internal static bool CustomsActive => I && I.arrivalFilm && BriefingActive;

        bool BeginArrival(ZodLayout lay)
        {
            if (!rts || !stage) throw new InvalidOperationException("The blue arrival needs a camera and the customs stage");
            var sc = OzPassport01.Assemble();
            arrivalOpen = false;
            lay.eyebrow = "PASSPORT CONTROL"; lay.channel = "ARRIVALS · 01";
            // Match the other Blue briefings without cropping the original lens.
            lay.scale = Mathf.Min(.85f, WindowScale);
            lay.wellH = 6f + (lay.wellW - 6f) * 304f / 438f;
            var px = comms.WellPixels(lay);
            stage.EnsureFeed(px.x, px.y);
            stage.SetLive(false);
            var holder = new GameObject("L01 blue arrival");
            holder.transform.SetParent(transform,false);
            arrivalFilm = holder.AddComponent<OzL01Film>();
            arrivalFilm.BuildArrival(game, rts);
            skipped = false;
            mouth = 0f;
            voice.Stop();
            voice.clip = Resources.Load<AudioClip>(OzBlueScenes.VoicePath + OzPassport01.Id);
            if (voice.clip && voice.clip.loadState==AudioDataLoadState.Unloaded) voice.clip.LoadAudioData();
            if (staticMid) { staticMid.Stop(); staticMid.clip = null; } // silent comms opening
            SetHost("PASSPORT CONTROL");
            show = new Show { kind = "briefing", scene = sc, layout = lay, preroll = OzL01Film.Radio,
                voiceEnd = sc.length, end = sc.length, t = -OzL01Film.Radio };
            LastSceneKind = "briefing";
            return true;
        }

        void EndArrival()
        {
            if (!arrivalFilm) return;
            var holder = arrivalFilm.gameObject;
            comms?.HidePositionReport();
            arrivalFilm.Release();
            Destroy(holder);
            arrivalFilm = null;
            if (voice) { voice.Stop(); voice.clip = null; }
            if (staticMid) { staticMid.Stop(); staticMid.clip = null; }
        }

        void TickArrival(Show p, float dt)
        {
            if (p.done || !arrivalFilm) return;
            if (settling || Paused) dt = 0f;
            try
            {
                                                                                       
                                                                                         
                if (p.voiceOn && dt>0f && Time.captureFramerate==0 && p.fadeSpeed<=0f && voice && voice.clip && voice.isPlaying)
                    p.t = Mathf.Max(p.t,voice.timeSamples/(float)voice.clip.frequency);
                else p.t += dt;
                if (p.fadeSpeed > 0) p.fade = Mathf.MoveTowards(p.fade,0,dt*p.fadeSpeed);
                float elapsed = p.t+p.preroll;
                arrivalFilm.Arrival(elapsed, dt, p.end + p.preroll);
                comms.PositionReport(elapsed,p.fade);
                comms.SetProgress(elapsed / (p.end + p.preroll));
                if (!arrivalOpen && p.t >= -1.31f && p.fadeSpeed <= 0f)
                {
                    arrivalOpen = true;
                    stage.SetLive(true);
                    comms.Open(p.layout, stage.Feed);
                }
                if (arrivalOpen)
                {
                    if (staticEdge.isPlaying && p.t > -.33f)
                    {
                        staticEdge.volume = Mathf.MoveTowards(staticEdge.volume, 0f, dt*4f);
                        if (staticEdge.volume == 0f) staticEdge.Stop();
                    }
                    var line = p.fadeSpeed <= 0f ? OzBlueScenes.LineAt(p.scene,p.t,.12f) : null;
                    if (!p.voiceOn && p.t >= 0f && p.fadeSpeed <= 0f && voice.clip)
                    {
                        voice.volume = VoiceGain();
                        voice.Play();
                        p.voiceOn = true;
                        if (Time.captureFramerate==0) p.t = 0f;
                    }
                    stage.VoiceGain = VoiceGain();
                    if (voice.isPlaying)
                    {
                        voice.volume = Mathf.Clamp01(VoiceGain() * p.fade);
                        if (!Paused && Time.unscaledTime >= nextDuck)
                        {
                            nextDuck = Time.unscaledTime + .3f;
                            if (AudioDirector.I) AudioDirector.I.AddDuck(duckMusicDb, 0f, duckAmbienceDb, duckAlanBusDb, .55f, .2f, 1f);
                        }
                    }
                    float a = p.voiceOn && voice.isPlaying ? LiveMouth() : OzPassport01.Mouth(line,p.t);
                    stage.Talk(line?.who,a);
                    stage.CustomsPose(p.t,dt,line?.who == OzPassport01.Officer ? a : 0f);
                    if (line != null && p.speaker != line.who)
                    {
                        p.speaker = line.who;
                        comms.ChangeCueSpeaker(OzPassport01.Label(p.speaker));
                    }
                    comms.SetCue(line?.text);
                    comms.SetVu(a);
                }
                if (p.t < p.end && p.fade > 0f) return;
            }
            catch (Exception ex) { Debug.LogException(ex); skipped = true; }
            p.done = true;
            p.closing = true;
            comms.SetCue(null);
            comms.SetVu(0f);
            if (arrivalOpen)
            {
                comms.Close();
                PlayStatic(staticEdge, "burst2", staticEdgeDb - 3f);
            }
            else
            {
                show = null;
                RestoreHost();
                UnloadStage();
            }
        }
    }
}
