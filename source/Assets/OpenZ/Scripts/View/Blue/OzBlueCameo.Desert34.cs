// OpenZ, GPL-3.0
// L03 and L04 Blue use one recorded voice track per scene. A single clock drives
// the main flyover, the actors, the comms camera, the room sounds and the cues.
using System;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzBlueCameo
    {
        // Reveal punch lines at the accented word. The uncut recording and speaker
        // continue across the pause so the jaw and reaction timing keep their track.
        static string FieldCaption(OzBlueScene scene, OzBlueLine line, float now)
        {
            if(line==null) return null;
            float t=now-line.start;
            switch(scene.id)
            {
                case "L20B" when line==scene.lines[0]:
                    return t<2.31f ? "Sir, there’s something you should know" : "about your victory parade.";
                case "L20B" when line==scene.lines[1]:
                    return t<1.6f ? "Yes, yes." : t<3.12f ? "All eight bridges on the route" : "are named after ME!";
                case "L20B" when line==scene.lines[2]:
                    return t<1.34f ? "Yes, sir." : "They’ve all collapsed, sir.";
                case "L20B" when line==scene.lines[3]:
                    return t<1.42f ? "Get me a crane." : "And fire the Minister of Transport!";
                case RevealId when line==scene.lines[0]:
                    return t<1.14f ? "Behold!" : t<2.61f ? "Introducing your new" : "World-Domination-inator, sir!";
                case RevealId when line==scene.lines[1]:
                    return t<1.76f ? "It’s too round on top." : "It has to be POINTY!";
                case RevealId when line==scene.lines[2]:
                    return t<1.66f ? "Sir, have you been watching" : "those dictator movies again?";
                case RevealId when line==scene.lines[3]:
                    return t<.8f ? "No." : t<2.55f ? "Those were documentaries." : "Now get back to work.";
                case GiftId when line==scene.lines[0]:
                    return t<2.03f ? "The secret to world domination?" : "One globe at a time.";
                case GiftId when line==scene.lines[2]:
                    return t<.71f ? "No." : "This world is MINE.";
                case GiftId when line==scene.lines[3]:
                    return t<1.91f ? "Last call for EvilZod." : "Arctic flight, Gate Z.";
                case GiftId when line==scene.lines[5]:
                    return t<.95f ? "Arctic?!" : "You did pack my long johns, right?";
                case "BWC2" when line==scene.lines[1]:
                    return t<.69f ? "Cut!" : "Did… did you get all that?";
                case "BWC2" when line==scene.lines[2]:
                    if(t<1.38f) return "Yes, sir!";
                    if(t<2.86f) return "Very evil, sir.";
                    if(t<4.32f) return "I got chills!";
                    if(t<5.12f) return "I…";
                    if(t<6.70f) return "I… didn’t get the footage.";
                    if(t<8.16f) return "Forgot to hit record.";
                    return t<8.35f ? null : "Again.";
                case "BWC2" when line==scene.lines[3]:
                    return t<.82f ? "Dammit!" : t<2.98f ? "We have to do the whole thing again."
                         : t<4.87f ? "Find me another fort to nuke!" : "And charge those batteries!";
                case "BWC2":
                case "BWA2":
                    return t<1.84f ? "Game over, Zod." : t<3f ? null : t<4.24f ? "I…" : "WIN!";
                case "BLB" when line==scene.lines[0]:
                    return t<2.34f ? "We might have lost the battle…" : t<2.54f ? null : "but NOT THE WAR!";
                case "BLC" when line==scene.lines[2]:
                    return t<2.17f ? "Then what’s that little blue dot" : "running away so damn fast?";
                case "win_nuke" when line==scene.lines[0]:
                    return t<3.31f ? "BEHOLD! My World-Domination-inator!" :
                           t<3.91f ? null : "Where’s the power switch?!";
                default: return line.text;
            }
        }

        const string DesertPath = "OpenZ/Blue/Desert34/";
        const float DesertLead = .65f, DesertTail = .75f;
        static bool DesertLevel(string level) => level == "L03" || level == "L04" || level == "L20";

        [Serializable] sealed class DesertPhrase
        {
            public string id, role, line;
            public float start, end;
        }

        [Serializable] sealed class DesertSheet
        {
            public float duration;
            public DesertPhrase[] captions;
            public int[] mouth;
        }

        sealed class DesertTrack
        {
            public OzBlueScene scene;
            public AudioClip clip;
            public float[] power;
            public bool opening;

            // Sample the game clip directly so the mouths keep working in a muted
            // capture and do not react to the volume slider or the rest of the mix.
            public void Analyze()
            {
                if (clip.loadState != AudioDataLoadState.Loaded) return;
                int hop = Mathf.Max(1, clip.frequency / 100);
                int count = clip.samples / hop, stride = hop * clip.channels;
                var pcm = new float[clip.samples * clip.channels];
                if (!clip.GetData(pcm, 0)) return;
                var result = new float[count];
                for (int i = 0; i < count; ++i)
                {
                    int a = Mathf.Max(0, i - 1) * stride, b = Mathf.Min(i + 2, count) * stride;
                    double sum = 0;
                    for (int k = a; k < b; k++) sum += pcm[k] * pcm[k];
                    float db = 10f * Mathf.Log10(1e-10f + (float)(sum / (b - a)));
                    result[i] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-39f, -12f, db));
                }
                power = result;
            }

            public float MouthAt(float t)
            {
                if (power == null || power.Length < 2 || t < 0f || t >= clip.length) return 0f;
                float index = (t + .018f) * clip.frequency / Mathf.Max(1, clip.frequency / 100);
                int k = Mathf.Clamp(Mathf.FloorToInt(index), 0, power.Length - 2);
                return Mathf.Lerp(power[k], power[k + 1], index - k);
            }
        }

        static DesertTrack LoadDesert(string level) => level == "L20"
            ? LoadBlueTrack("L20B","OpenZ/Blue/City20/",4)
            : LoadBlueTrack(level + "B",DesertPath,5);

        static DesertTrack LoadBlueTrack(string key, string folder, int expected)
        {
            string path = folder + key;
            try
            {
                var clip = Resources.Load<AudioClip>(path);
                var sheet = Resources.Load<TextAsset>(path + "_Cues");
                var data = sheet ? JsonUtility.FromJson<DesertSheet>(sheet.text) : null;
                if (!clip || data?.captions == null || data.captions.Length != expected ||
                    Mathf.Abs(clip.length - data.duration) > .10f)
                    throw new InvalidOperationException("Missing or mismatched voice track or captions");
                var lines = new OzBlueLine[data.captions.Length];
                float previous = 0f;
                for (int i = 0; i < lines.Length; i++)
                {
                    var c = data.captions[i];
                    if (c == null || string.IsNullOrEmpty(c.line) ||
                        TrackRole(c.role) == null ||
                        (key != GiftId && c.role != "Evil Zod" && c.role != "Sidekick") ||
                        c.start < previous - .001f || c.end <= c.start || c.end > clip.length + .10f)
                        throw new InvalidOperationException("Invalid caption " + i);
                    lines[i] = new OzBlueLine
                    {
                        text = c.line, start = c.start, end = c.end,
                        who = TrackRole(c.role)
                    };
                    previous = c.end;
                }
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                if (clip.loadState == AudioDataLoadState.Failed)
                    throw new InvalidOperationException("Cannot decode voice track");
                var track = new DesertTrack
                {
                    clip = clip,
                    scene = new OzBlueScene
                    {
                        id = key, voice = path, length = data.duration, preroll = key==GiftId ? .39f : DesertLead, tail = folder==BlueFilmFolder ? .25f : DesertTail,
                        lines = lines, beats = Array.Empty<OzBlueBeat>(), words = Array.Empty<OzBlueWord>()
                    }
                };
                // The new files include the room, foley and crowd. Only the
                // isolated dry dialogue should move the active speaker's jaw.
                if ((folder == BlueFilmFolder || key=="L20B") && data.mouth != null &&
                    Mathf.Abs(.01f * data.mouth.Length - data.duration) < .02f)
                    track.power = Array.ConvertAll(data.mouth, a => Mathf.Clamp01(a / 255f));
                else track.Analyze();
                return track;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{Tag} {key} unavailable. Using the standard scene. {e.Message}");
                return null;
            }
        }

        bool BeginDesert(ZodLayout lay, DesertTrack track)
        {
            var sc = track.scene;
            bool report = sc.id == "L03B", reveal = sc.id == RevealId;
            lay.eyebrow = report ? "FIELD REPORT" : "INCOMING TRANSMISSION";
            lay.channel = sc.id=="L20B" ? "EVIL HQ · 20" : reveal ? "EVIL HQ · R&D" : report ? "DEATH VALLEY · 03" : "EVIL HQ · 04";
            lay.SetFieldSize(true, WindowScale);
            var px = comms.WellPixels(lay);
            stage.EnsureFeed(px.x, px.y, reveal);
            stage.SetLive(true);
            stage.Frozen = false;
            stage.VoiceGain = VoiceGain();
            voice.Stop();
            voice.clip = track.clip;
            voice.volume = VoiceGain();
            skipped = false;
            mouth = 0f;
            if (reveal) stage.BeginFieldReport(sc, true, false, -1f);
            SetHost(report || reveal || sc.id=="L20B" ? OzBlueScenes.SidekickLabel : OzBlueScenes.EvilZodName);
            show = new Show
            {
                kind = "briefing", scene = sc, clip = track.clip, layout = lay, desert = track,
                preroll = sc.preroll, end = sc.length + sc.tail, voiceEnd = sc.length,
                t = -sc.preroll, evilRuns = EvilRuns(sc), pendingOpen = settling
            };
            if (reveal) stage.FrameFieldReport(show.t, true);
            else stage.FrameDesert34(show.t, true);
            if (!settling) comms.Open(lay, stage.Feed);
            LastSceneKind = "briefing";
            Debug.Log($"{Tag} {sc.id} on air, {sc.length:F2}s voice, {show.end + show.preroll:F2}s total");
            return true;
        }

        void TickDesert(Show p, float dt)
        {
            if (p.closing) return;
            var track = p.desert;
            bool paused = Paused || settling;
            bool exiting = p.fadeSpeed > 0 || p.done;
            if (paused && !exiting) return;
            float step = paused ? 0f : dt;
            if (!exiting && !track.opening)
            {
                track.opening = true;
                if (staticEdge && staticEdge.isPlaying) staticEdge.Stop();
            }
            if (p.voiceOn && voice.isPlaying && Time.captureFramerate == 0 && !exiting)
                p.t = Mathf.Max(p.t, voice.timeSamples / (float)track.clip.frequency);
            else p.t += step;

            if (!p.voiceOn && p.t >= 0f && !exiting)
            {
                p.voiceOn = true;
                if (Time.captureFramerate == 0) p.t = 0f;
                voice.volume = VoiceGain() * EvilGain(p);
                voice.Play();
            }
            if (exiting)
            {
                p.fade = Mathf.MoveTowards(p.fade, 0f, dt * p.fadeSpeed);
                if (p.fade <= 0f) p.done = true;
            }
            if (p.t >= p.end) p.done = true;
            float gain = VoiceGain();
            voice.volume = Mathf.Clamp01(gain * p.fade * EvilGain(p));
            if (staticEdge.isPlaying)
            {
                staticEdge.volume *= 1f - Mathf.InverseLerp(-.20f, -.02f, p.t);
                if (p.t >= -.02f || exiting) staticEdge.Stop();
            }
            // The common scene helper lets the previous line linger across
            // a new phrase. Prefer the latest word onset on this timed track.
            OzBlueLine line = null;
            if (p.voiceOn && !exiting)
            {
                foreach (var phrase in p.scene.lines)
                {
                    if (p.t < phrase.start - .022f) break;
                    if (p.t < phrase.end + .14f) line = phrase;
                }
            }
            // In a two-way transmission the camera changes just before each
            // reply. The ID plate belongs to the new shot immediately, while
            // the subtitle and mouth wait for the measured word onset.
            OzBlueLine plate = null;
            if (p.voiceOn && !exiting && p.kind == "briefing" && p.scene.id != RevealId && p.scene.id != "L20B")
            {
                float cue = p.scene.lines[2].start;
                if (p.t >= cue - (p.scene.id == "L03B" ? .17f : .13f) && p.t < cue)
                    plate = p.scene.lines[2];
                if (p.scene.id == "L04B" && p.t >= p.scene.lines[3].start - .10f &&
                    p.t < p.scene.lines[3].start)
                    plate = p.scene.lines[3];
                if (plate != null && line != null && plate.who != line.who) line = null;
            }
            else if(p.voiceOn && !exiting && (p.kind == "ending" || p.scene.id == RevealId || p.scene.id == "L20B"))
            {
                // In the reverse angles the name plate belongs to the new
                // camera from its first frame, even in a short breath.
                for (int i=1;i<p.scene.lines.Length;i++)
                {
                    float lead = p.scene.id switch
                    {
                        "BLA" => i==1 ? .122f : i==2 ? .12f : .173f,
                        "BLB" => i==1 ? .11f : .106f,
                        "BLC" => i==1 ? .086f : i==2 ? .151f : .085f,
                        "BWB2" => .106f,
                        "BWC2" => i==2 ? .085f : .122f,
                        DepartureId => .179f,
                        RevealId => .135f,
                            "L20B" => .135f,
                        GiftId => i==3 ? .24f : .127f,
                        _ => 0f
                    };
                    var reply = p.scene.lines[i];
                    if (p.t >= reply.start-lead && p.t < reply.start)
                        plate = reply;
                }
                if (plate != null && line != null && plate.who != line.who) line = null;
            }
            float m = line == null ? 0f : track.power == null ? LiveMouth() : track.MouthAt(p.t);
            mouth = Mathf.Lerp(mouth, m, 1f - Mathf.Exp(-step / (m > mouth ? .021f : .042f)));
            if (stage)
            {
                stage.VoiceGain = gain * p.fade;
                stage.Talk(line?.who, mouth);
                if (p.scene.id == DepartureId) stage.DepartureMouth = line?.who == OzPassport01.Officer ? mouth : 0f;
                if (p.scene.id == GiftId) stage.DepartureMouth = line?.who == ShopClerk ? mouth : 0f;
                if (p.kind == "briefing" && p.scene.id != RevealId) stage.FrameDesert34(p.t, exiting || p.done);
                else stage.FrameFieldReport(p.t, exiting || p.done);
            }
            var speaker = plate ?? line ?? (!p.voiceOn && !exiting ? p.scene.lines[0] : null);
            if (speaker != null)
            {
                bool corporal = speaker.who == OzBlueScenes.Sidekick;
                bool officer = speaker.who == OzPassport01.Officer;
                bool clerk = speaker.who == ShopClerk, announcer = speaker.who == AirportPA;
                string label = clerk ? "SHOP CLERK" : announcer ? "AIRPORT PA" : officer ? "PASSPORT CONTROL" :
                    corporal ? OzBlueScenes.SidekickLabel : OzBlueScenes.EvilZodLabel;
                if (label != p.speaker)
                {
                    p.speaker = label;
                    ZodComms.Host = label;
                    comms.ApplyRank();
                    comms.ChangeCueSpeaker(label);
                    comms.NameLabel?.Set(officer || clerk || announcer ? label : corporal ? OzBlueScenes.SidekickLabel : OzBlueScenes.EvilZodName);
                }
            }
            comms.SetCue(FieldCaption(p.scene,line,p.t));
            comms.SetVu(mouth);
            if (p.kind == "briefing") comms.SetProgress((p.t + p.preroll) / (p.end + p.preroll));
            if (!exiting && p.t < p.voiceEnd && Time.unscaledTime >= nextDuck)
            {
                nextDuck = Time.unscaledTime + .3f;
                if (AudioDirector.I) AudioDirector.I.AddDuck(duckMusicDb, 0f, duckAmbienceDb, duckAlanBusDb, .55f, .20f, 1f);
                if (CombatAudio.I) CombatAudio.I.DuckFor(.55f, p.kind == "ending" ? -16f : -6f, p.kind == "ending" ? -11f : -2f);
            }
            if (!p.done) return;
            p.closing = true;
            voice.Stop();
            voice.clip = null;
            comms.SetCue(null);
            comms.SetVu(0f);
            comms.Close();
            if (!exiting) PlayStatic(staticEdge, "burst2", staticEdgeDb - 8f);
        }
    }
}
