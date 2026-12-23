// OpenZ (GPL-3.0). Red L03/L04 and L20 use a single sample clock for the cast, cues and flyover.
using System;
using UnityEngine;

namespace OpenZ
{
    [Serializable]
    sealed class RedDesertOrders
    {
        [Serializable]
        public sealed class Take
        {
            public string id, role, line;
            public float start, end;
        }

        public float duration;
        public Take[] lines, captions;
        [NonSerialized] public bool valley, city;
        [NonSerialized] public float now, jaw;
        [NonSerialized] public bool alan;
        [NonSerialized] public ZodLine line;
        float[] envelope;
        const int Fps = 60;

        public bool Bind(string level, string id, AudioClip clip)
        {
            city = level == "L20";
            valley = level == "L03" || city;
            int n = valley ? 3 : 2;
            if (lines == null || lines.Length != n || captions == null || captions.Length != (city ? 7 : valley ? 6 : 3)
                || duration <= 0f || Mathf.Abs(duration - clip.length) > .08f) return false;
            for (int i = 0; i < n; i++)
            {
                var row = lines[i];
                if (row == null || row.id != (city ? level : level[2].ToString()) + "R" + (i + 1) || row.role != (i == (valley ? 1 : 0) ? "Alan" : "Zod")
                    || row.end <= row.start || (i > 0 && row.start < lines[i - 1].end)) return false;
            }
            line = new ZodLine { id = id, group = "briefing", duration = duration, cues = new ZodCue[captions.Length], words = Array.Empty<ZodWord>() };
            for (int i = 0; i < captions.Length; i++)
            {
                var c = captions[i];
                if (c == null || string.IsNullOrEmpty(c.line) || c.end <= c.start || c.end > duration + .01f
                    || (i > 0 && c.start < captions[i - 1].end)) return false;
                line.cues[i] = new ZodCue { text = c.line, start = c.start, end = c.end };
                line.text += (i == 0 ? "" : " ") + c.line;
            }
            // Decompressed mono takes. Derive a compact jaw track once, before
                                                                                
            if (clip.channels == 1 && clip.loadState == AudioDataLoadState.Loaded)
            {
                int samples = clip.samples;
                int step = Mathf.CeilToInt(clip.frequency / (float)Fps);
                var scratch = new float[step * 16];
                int frames = Mathf.CeilToInt(clip.length * Fps);
                envelope = new float[frames + 1];
                int block = -1;
                for (int i = 0; i < frames; ++i)
                {
                    int start = i * clip.frequency / Fps;
                    int stop = Mathf.Min(samples, (i + 1) * clip.frequency / Fps);
                    if (block < 0 || stop > block + scratch.Length)
                    {
                        block = start;
                        if (!clip.GetData(scratch, block)) { envelope = null; break; }
                    }
                    double sum = 0.0;
                    for (int j = start; j < stop; ++j) { float x = scratch[j - block]; sum += x * x; }
                    float db = 10f * Mathf.Log10(1e-8f + (float)(sum / Mathf.Max(1, stop - start)));
                    float v = Mathf.InverseLerp(-42f, -16f, db);
                    envelope[i] = v * v;
                }
            }
            return true;
        }

        public void At(float t, AudioSource voice)
        {
            now = t;
            Take question = lines[valley ? 1 : 0];
            alan = t >= question.start - .09f && t < question.end + .075f;
            jaw = 0f;
            if (t < 0f || t >= duration || !voice || !voice.isPlaying) return;
            if (envelope == null)
            {
                fallback ??= new float[256];
                voice.GetOutputData(fallback, 0);
                float sum = 0f;
                for (int j = 0; j < fallback.Length; ++j) sum += fallback[j] * fallback[j];
                jaw = Mathf.Clamp01(Mathf.Sqrt(sum / fallback.Length) * 7f);
                return;
            }
            // Give the jaw motor a single frame of lead for its soft attack.
            float f = (t + .018f) * Fps;
            int i = Mathf.FloorToInt(f);
            if (i < envelope.Length - 1) jaw = Mathf.Lerp(envelope[i], envelope[i + 1], f - i);
        }

        [NonSerialized] float[] fallback;
    }

    public sealed partial class ZodBriefing
    {
        static bool UsesRedOrders(string level) => (level == "L03" || level == "L04" || level == "L20") && !OzPlayBlue.Active;

        bool StartRedOrders(string id)
        {
            string path = (game.level=="L20" ? "OpenZ/Zod/City20/" : "OpenZ/Zod/Desert34/") + game.level + "R";
            var clip = Resources.Load<AudioClip>(path);
            var cues = Resources.Load<TextAsset>(path + "_Cues");
            var orders = cues ? JsonUtility.FromJson<RedDesertOrders>(cues.text) : null;
            if (!clip || orders == null || !orders.Bind(game.level, id, clip))
            {
                Debug.LogError("[RedOrders] Missing or mismatched take " + path);
                return false;
            }
            var layout = ZodLayout.Briefing();
            layout.SetFieldSize(false);
            layout.eyebrow = "FIELD HEADQUARTERS";
            layout.channel = orders.city ? "CITY · CH 20" : "HQ · CH 01";
            var p = new Perf {
                id = id, kind = Kind.Briefing, layout = layout, clip = clip,
                line = orders.line, beats = new ZodBeatLine { id = id, tail = .75f },
                preroll = .65f, t = -.65f, voiceEnd = orders.duration, end = orders.duration + .75f,
                orders = orders
            };
            var px = comms.WellPixels(layout);
            stage.EnsureFeed(px.x, px.y);
            stage.SetLive(true);
            stage.SetBed("idle", 0f);
            stage.SetFraming("medium");
            stage.SnapFraming();
            stage.GazeBoys = false;
            voice.Stop();
            voice.clip = clip;
            voice.volume = VoiceGain();
            orders.At(p.t, voice);
            if (!stage.BeginRedOrders(orders))
            {
                stage.SetLive(false);
                Debug.LogError("[RedOrders] Missing cast for " + path);
                return false;
            }
            perf = p;
            comms.Open(layout, stage.Feed);
            comms.NameLabel?.Set("ZOD / ALAN / BRAD");
            if (staticEdge && staticEdge.isPlaying) staticEdge.Stop();
            Debug.Log($"[RedOrders] {id} {orders.duration:F2}s, {orders.captions.Length} captions, .65 lead / .75 tail");
            return true;
        }

        void DirectRedOrders(Perf p, string cue)
        {
            var o = p.orders;
            o.At(p.t, voice);
            if (cue != null && cue != p.desertCue)
            {
                string speaker = o.alan ? "ALAN" : "GEN ZOD";
                if (speaker != comms.LetterboxSpeakerText) comms.ChangeCueSpeaker(speaker);
            }
            p.desertCue = cue;
        }
    }
}
