using System;
using System.Collections;
using UnityEngine;

namespace OpenZ
{
    // One timing master per performance. The amplitude trace contains the actors alone,
    // so the cans, steel door and speaker cabinets cannot move a character's jaw.
    [Serializable]
    sealed class RedFieldReport
    {
        public float duration;
        public OzEndLine[] lines;
        public ZodCue[] cues;
        public float[] jaw;
        public bool Valid(AudioClip clip, bool solo)
        {
            if (!clip || duration <= 0f || Mathf.Abs(duration - clip.length) > .09f ||
                lines == null || lines.Length < (solo ? 1 : 2) || cues == null || cues.Length < 2 ||
                jaw == null || jaw.Length < duration * 60 - 1) return false;
            float prior = 0f;
            foreach (var l in lines)
            {
                if (l == null || string.IsNullOrEmpty(l.who) || l.start < prior || l.end <= l.start || l.end > duration) return false;
                prior = l.end;
            }
            prior = 0f;
            foreach (var c in cues)
            {
                if (string.IsNullOrEmpty(c.text) || c.start < prior || c.end <= c.start || c.end > duration) return false;
                prior = c.end;
            }
            return true;
        }
    }

    public sealed partial class ZodBriefing
    {
        const string Reports = "OpenZ/Zod/FieldReports/";
        static readonly string[] NewWins = { "RW1", "RW2", "RW3" };
        static readonly string[] NewLosses = { "RL4", "RL5" };
        string plannedCommander;

        // Called only after campaign and mission-specific directors have declined.
        // Old commands still use their original end-screen cues and visual choreography.
        public static string PlanFieldReport(bool won)
        {
            var z = I;
            if (!z || z.mode != Mode.Level || !z.game || z.game.player != Team.Red || OzPlayBlue.Active ||
                z.Bots || !Enabled || z.endingScenePlayed || z.punchDone) return null;
            // The departing shuttle closes the desert. It must not consume a generic shuffle entry.
            if (won && z.game.level == "L04") return "RW4";
            var additions = won ? NewWins : NewLosses;
            string chosen = null;
            if (chosen == null)
            {
                if (GameBoot.TestMode || z.Automated) return null;
                chosen = z.lib.Pick(won ? "victory" : "defeat", additions);
            }
            if (Array.IndexOf(additions, chosen) < 0)
            {
                z.plannedCommander = chosen;
                return null;
            }
            return chosen;
        }

        // RW3 carries the boys' song in the report itself. Include its short
        // pre-roll so the score has faded before that recording starts. The
                                                                              
        internal static bool SpeakerShow => I && I.isActiveAndEnabled && I.perf != null &&
            I.perf.id == "RW3" && I.perf.report != null && !I.perf.done && !I.perf.closing &&
            I.perf.fadeSpeed <= 0f && I.perf.t < I.perf.voiceEnd;

        public static IEnumerator FieldReport(string id, Func<bool> released)
        {
            var z = I;
            if (!z) yield break;
            float wait = 0f;
            while (z && z.perf != null && !released() && wait < 3f)
            {
                if (!z.Paused) wait += PresentationStep;
                yield return null;
            }
            if (!z || released() || z.perf != null) yield break;
            if (!z.TryOpenFieldReport(id)) yield break;
            z.punchDone = z.idleDone = true;
            // Keep the fire visible while giving the first words a clear lead.
            OzFortInferno.DuckAll(-25f, .43f, "field report");
            if (CombatAudio.I) CombatAudio.I.DuckFor(1.25f, -15f, -11f);
            var run = z.perf;
            while (z && z.perf == run)
            {
                if (released()) { run.Abort(.1f); if (z.voice) z.voice.Stop(); yield break; }
                yield return null;
            }
        }

        // Keep a failed set from ticking in LateUpdate or abandoning the
        // parent victory coroutine until the end-screen safety timeout.
        bool TryOpenFieldReport(string id)
        {
            try
            {
                if (OpenFieldReport(id)) return true;
                Debug.LogError("[RedReport] Could not stage " + id);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
                perf = null;
                if (voice) voice.Stop();
                if (stage) stage.SetLive(false);
                comms?.Close();
            }
            return false;
        }

        bool OpenFieldReport(string id)
        {
            var sound = Resources.Load<AudioClip>(Reports + id);
            var file = Resources.Load<TextAsset>(Reports + id + "_Cues");
            var data = file ? JsonUtility.FromJson<RedFieldReport>(file.text) : null;
            if (data == null || !data.Valid(sound, id == "RW4")) return false;
            bool won = id.StartsWith("RW", StringComparison.Ordinal);
            EnsureStage(game.level);
            EnsureComms(1f);
            var layout = ZodLayout.Briefing();
            layout.SetFieldSize(false);
            layout.sub = ZodSubMode.Below;
            layout.footer = false;
            layout.y = 107f;
            layout.sorting = 112;
            layout.channel = (id == "RL4" || id == "RW4") ? "SHUTTLE  ·  02" : "HQ  ·  01";
            layout.eyebrow = id == "RW4" ? "DEPARTURE" : id == "RL4" ? "ESCAPE CHANNEL" : "FIELD REPORT";
            var p = new Perf {
                id = id, kind = won ? Kind.Victory : Kind.Defeat, clip = sound, layout = layout, report = data,
                line = new ZodLine { id = id, group = won ? "victory" : "defeat", duration = data.duration,
                    cues = data.cues, words = Array.Empty<ZodWord>() },
                beats = new ZodBeatLine { id = id, tail = .12f }, t = -.52f, preroll = .52f,
                voiceEnd = data.duration, end = data.duration + .12f
            };
            var px = comms.WellPixels(layout);
            stage.EnsureFeed(px.x, px.y, true);
            stage.SetLive(true);
            stage.SetBed("idle", 0f);
            stage.SetFraming("medium");
            stage.SnapFraming();
            stage.GazeBoys = false;
            if (!stage.BeginRedWin(id, data.lines)) { stage.SetLive(false); return false; }
            voice.Stop();
            voice.clip = sound;
            voice.volume = VoiceGain();
            perf = p;
            comms.Open(layout, stage.Feed);
            DirectReport(p, null);
            if (staticEdge && staticEdge.isPlaying) staticEdge.Stop();
            Debug.Log($"[RedReport] started {id} {data.duration:F3}s");
            return true;
        }

        void DirectReport(Perf p, string cue)
        {
            var d = p.report;
            int k = -1;
            for (int i = 0; i < d.lines.Length; i++)
                if (p.t >= d.lines[i].start - .022f && p.t <= d.lines[i].end + .015f) { k = i; break; }
            float sample = Mathf.Max(0f, (p.t + .012f) * 60f);
            int j = (int)sample;
            float jaw = k >= 0 && j < d.jaw.Length - 1 && p.voiceOn
                ? Mathf.Lerp(d.jaw[j], d.jaw[j + 1], sample - j) : 0f;
            stage.TickRedWin(p.t, k, jaw);
            if (p.id == "RW3")
            {
                string channel = ZodStage.DiscoOutdoor(p.t, d.lines[1].start) ? "STAGE  ·  01" : "HQ  ·  01";
                if (p.layout.channel != channel) comms.SetReportChannel(p.layout.channel = channel);
            }
            if (cue != p.desertCue || p.reportSpeaker == null)
            {
                string who = "";
                if (!string.IsNullOrEmpty(cue))
                {
                    int n = 0;
                    while (n < d.lines.Length - 1 && p.t >= d.lines[n+1].start - .07f) ++n;
                    switch (d.lines[n].who)
                    {
                        case "Alan": who = "ALAN"; break;
                        case "Brad": who = "BRAD"; break;
                        case "Boys": who = "ALAN & BRAD"; break;
                        default: who = ZodComms.SpeakerName; break;
                    }
                }
                comms.SetReportSpeaker(who);
                p.reportSpeaker = who;
                p.desertCue = cue;
            }
        }
    }
}
