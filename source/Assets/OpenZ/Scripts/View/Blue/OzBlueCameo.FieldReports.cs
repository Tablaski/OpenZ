                 
                                                                                              
using System;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzBlueCameo
    {
        const string ReportPath = "OpenZ/Blue/FieldReports/";
        static DesertTrack ReportTrack(ResultPair pair, string name, float lead, float tail,
            params (string key, string who, string text, float gap)[] takes)
        {
            var clips = new AudioClip[takes.Length];
            int frames = 0, rate = 0, channels = 0;
            var lines = new OzBlueLine[takes.Length];
            for (int i = 0; i < takes.Length; ++i)
            {
                var take = takes[i];
                var clip = clips[i] = Resources.Load<AudioClip>(ReportPath + take.key);
                if (!clip || clip.samples < 512) throw new InvalidOperationException("Missing " + take.key);
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                if (clip.loadState != AudioDataLoadState.Loaded) throw new InvalidOperationException("Cannot decode " + take.key);
                if (i == 0) { rate = clip.frequency; channels = clip.channels; }
                if (clip.frequency != rate || clip.channels != channels) throw new InvalidOperationException("Incompatible voice format " + take.key);
                frames += Mathf.RoundToInt(rate * take.gap);
                lines[i] = new OzBlueLine
                {
                    text = take.text, who = take.who, start = frames / (float)rate,
                    end = (frames + clip.samples) / (float)rate
                };
                frames += clip.samples;
            }
            AudioClip track = clips[0];
            if (clips.Length > 1)
            {
                                                                                    
                                                                               
                var pcm = new float[frames * channels];
                for (int i = 0; i < clips.Length; i++)
                {
                    var src = new float[channels * clips[i].samples];
                    if (!clips[i].GetData(src, 0)) throw new InvalidOperationException("Missing samples " + clips[i].name);
                    Array.Copy(src, 0, pcm, Mathf.RoundToInt(lines[i].start * rate) * channels, src.Length);
                }
                track = pair.combined = AudioClip.Create(name, frames, channels, rate, false);
                if (!track || !track.SetData(pcm, 0)) throw new InvalidOperationException("Cannot mix " + name);
            }
            var result = new DesertTrack
            {
                clip = track,
                scene = new OzBlueScene
                {
                    id = name, length = track.length, preroll = lead, tail = tail, voice = track.name,
                    lines = lines, beats = Array.Empty<OzBlueBeat>(), words = Array.Empty<OzBlueWord>()
                }
            };
            result.Analyze();
            return result;
        }

        static void PrepareReport(ResultPair p, bool win)
        {
            const string ez = OzBlueScenes.EvilZod, sk = OzBlueScenes.Sidekick;
            if (!win)
            {
                PrepareDefeat(p);
                return;
            }
            if (p.id == "A" || p.id == "C")
            {
                p.intro = ReportTrack(p, "BWA1", .54f, 1.15f, ("BWA1", ez, "I am inevitable…", 0f));
                if (p.id == "C")
                {
                    p.outro = ReportTrack(p, "BWC2", .60f, .85f,
                        ("BWA2", ez, "Game over, Zod. I win!", 0f),
                        ("BWC_Cut", ez, "Cut! Did… did you get all that?", .42f),
                        ("BWC_Chills", sk, "Yes, sir! Very evil, sir. I got chills! I… didn’t get the footage. Forgot to hit record. Again.", .13f),
                        ("BWC_Again", ez, "Dammit! We have to do the whole thing again. Find me another fort to nuke! And charge those batteries!", .321f));
                    return;
                }
                p.outro = ReportTrack(p, "BWA2", .60f, .73f, ("BWA2", ez, "Game over, Zod. I win!", 0f));
            }
            else
            {
                p.intro = ReportTrack(p, "BWB1", .54f, 1.12f, ("BWB1", ez, "Finally, world domination!", 0f));
                p.outro = ReportTrack(p, "BWB2", .60f, .88f,
                    ("BWB2", sk, "Shall I cancel your return flight, sir?", 0f),
                    ("BWB3", ez, "Now bring me that burger!", .27f));
            }
        }

        bool StartFieldReport(ZodLayout lay, ResultPair p, bool won, bool setup)
        {
            var track = setup ? p.intro : p.outro;
            var sc = track.scene;
            if (!stage || !stage.HasEvilZod || !stage.HasSidekick) return false;
            lay.SetFieldSize(true, WindowScale);
            if (setup) lay.sub = ZodSubMode.Below;
            var px = comms.WellPixels(lay);
            stage.EnsureFeed(px.x, px.y, true);
            stage.SetLive(true);
            stage.Frozen = false;
            stage.VoiceGain = VoiceGain();
            stage.BeginFieldReport(sc, won, setup, setup ? p.Press : -1f);
            skipped = false;
            mouth = 0f;
            SetHost(sc.lines[0].who == OzBlueScenes.EvilZod ? OzBlueScenes.EvilZodName : OzBlueScenes.SidekickLabel);
            voice.Stop();
            voice.clip = track.clip;
            voice.volume = VoiceGain();
            show = new Show
            {
                kind = setup ? "nuke" : "ending", scene = sc, clip = track.clip, layout = lay, desert = track,
                preroll = sc.preroll, end = sc.length + sc.tail,
                voiceEnd = setup ? p.Press + .10f : sc.length,
                t = -sc.preroll, evilRuns = EvilRuns(sc)
            };
            if (!setup)
            {
                OzFortInferno.DuckAll(-25f, .43f, "blue field report");
                if (CombatAudio.I) CombatAudio.I.DuckFor(1.25f, -16f, -12f);
            }
            stage.FrameFieldReport(show.t, true);
            comms.Open(lay, stage.Feed);
            LastSceneKind = show.kind;
            Debug.Log($"{Tag} Blue {sc.id} on air, {sc.length:F3}s voice, {show.end + show.preroll:F3}s total");
            return true;
        }
    }
}
