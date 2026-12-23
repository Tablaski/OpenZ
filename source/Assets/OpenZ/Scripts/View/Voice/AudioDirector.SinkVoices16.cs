                                                                                                                                             
                                              
using System.Collections;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                        
                                                                                                                                            
                                                                                                                                         
                                                                                                                                        
                                                                                                                                     
                                                                                                                        
                  
    public partial class AudioDirector
    {
        /// <summary>THE switch of the sinking lines (read at every sinking).</summary>
        public static bool SinkLines16 = true;
                                                                                                                                          
                                                                                                                                                       
        public static float SinkReplyChance = 1f / 3f, SinkReplyGap = 0.4f, SinkLineWait = 3f, SinkLineDelay = 0.5f;
        public const string SinkDriverId = "vo_sink_driver", SinkRadioId = "vo_sink_radio";
        /// <summary>Counters (sound log / checks): sinkings heard by the director, driver lines said, replies said, lines given up (no floor).</summary>
        public static int SinkEvents16, SinkLinesSaid16, SinkRepliesSaid16, SinkLinesDropped16;
        static readonly System.Random sinkRng = new System.Random(System.Environment.TickCount);   // view only: never the rules' stream
        static string sinkLastLine;
        static bool sinkBootSaid;
        bool sinkRunning;
        readonly List<string> sinkLines = new List<string>(12);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void SinkBoot16()
        {
            if (sinkBootSaid) return; sinkBootSaid = true;
            Debug.Log($"[OpenZ] voice16_lines: sinking lines {(SinkLines16 ? "on" : "off")} (AudioDirector.SinkLines16; reply chance {SinkReplyChance:0.00}, gap {SinkReplyGap:0.0} s); classic select + help lines in the sound table; ice sound trace {(OzIceSoundTrace.On ? "ON" : "off (OzIceSoundTrace.Enable() or -oz-icesound)")}");
        }

        /// <summary>OnDeath: a vehicle went down through the ice (its sinking is OzL10IceView's).</summary>
        void SinkVoice16(ZObject o, Vector3 p)
        {
            if (o == null) return;
            SinkEvents16++;
            bool mine = o.Owner == Player;
            if (OzIceSoundTrace.On) { OzIceSoundTrace.Line($"SINK event: vehicle #{o.Id} {o.Type}, {(mine ? "the player's" : "not the player's")}, at {p.x:F0},{p.z:F0}"); IceSoundChain16("at the sinking"); }
            if (!SinkLines16 || !mine || sinkRunning) return;                                      // one line per sinking (a convoy that goes down together: one line)
            var d = Def(SinkDriverId);
            if (d == null || d.loaded.Count == 0) { OzSoundLog.Add("dir", SinkDriverId, null, "DROP no sinking lines in the table"); return; }
            sinkLines.Clear();
            foreach (var l in d.lines) if (!string.IsNullOrEmpty(l) && !sinkLines.Contains(l)) sinkLines.Add(l);
            if (sinkLines.Count == 0) return;
            string line;
            do { line = sinkLines[sinkRng.Next(sinkLines.Count)]; } while (sinkLines.Count > 1 && line == sinkLastLine);   // never the same line twice in a row
            StartCoroutine(SinkLineRun16(d, line));
        }

        /// <summary>The game is paused (pause menu, tactical pause, time stopped): the sinking line and the reply wait, their timers stand
        /// still (voice sources ignore the listener pause, so a line started now would play over the pause menu).</summary>
        bool SinkHeld16 => AudioListener.pause || Time.timeScale <= 0f;

        /// <summary>Waits s seconds of unpaused time.</summary>
        IEnumerator SinkWait16(float s)
        {
            float t = 0f;
            while (t < s) { if (!SinkHeld16) t += Time.unscaledDeltaTime; yield return null; }
        }

        IEnumerator SinkLineRun16(SoundEventDef d, string line)
        {
            sinkRunning = true;
            yield return SinkWait16(SinkLineDelay);                                                  // the plunge and the splash first
            float waited = 0f; bool said = false;
            float before = lastLine.TryGetValue(SinkDriverId, out var lb) ? lb : -1f;
            while (waited < SinkLineWait)
            {                                                                                                                                  
                                                                                                                                
                if (lastLine.TryGetValue(SinkDriverId, out var la0) && la0 > before) { said = true; break; }
                if (!SinkHeld16)
                {
                    waited += Time.unscaledDeltaTime;
                    if (!AnyVoiceBusy && rachelQueue.Count == 0)
                    {
                        SayImpl(SinkDriverId, "=" + line);
                        if (lastLine.TryGetValue(SinkDriverId, out var la) && la > before) { said = true; break; }
                    }
                }
                yield return null;
            }
            if (!said)
            {
                SinkLinesDropped16++; OzSoundLog.Add("dir", SinkDriverId, null, "DROP no voice floor for " + SinkLineWait.ToString("0.0") + " s");
                sinkRunning = false; yield break;
            }
            sinkLastLine = line; SinkLinesSaid16++;
            OzSoundLog.Add("dir", SinkDriverId, null, "SINK line: " + line);
            while (alanAlert != null && alanAlert.src && alanAlert.src.isPlaying && alanAlert.def == d) yield return null;   // the driver's line to its end
            bool asksReply = line.IndexOf("sinking", System.StringComparison.OrdinalIgnoreCase) >= 0;                                                                     
            if (asksReply && sinkRng.NextDouble() < SinkReplyChance)
            {
                yield return SinkWait16(SinkReplyGap);
                while (SinkHeld16) yield return null;                                               // never into a pause
                if (!AnyVoiceBusy && rachelQueue.Count == 0)
                {
                    float rBefore = lastLine.TryGetValue(SinkRadioId, out var rb) ? rb : -1f;
                    SayImpl(SinkRadioId, null);
                    if (lastLine.TryGetValue(SinkRadioId, out var ra) && ra > rBefore) { SinkRepliesSaid16++; OzSoundLog.Add("dir", SinkRadioId, null, "SINK radio reply"); }
                }
                else OzSoundLog.Add("dir", SinkRadioId, null, "DROP reply: another voice speaks");
            }
            sinkRunning = false;
        }

        /// <summary>-oz-icesound: one line per ice / ford / sinking event of the table: row found, clips loaded and alive, import state, bus,
        /// priority, the gains on its way out. Called by OzIceSoundTrace at the level start, after the scene's unused-asset sweep, and at a sinking.</summary>
        internal void IceSoundChain16(string why)
        {
            if (!OzIceSoundTrace.On) return;
            var ca = CA;
            OzIceSoundTrace.Line($"chain ({why}): director {(Loaded ? "loaded" : "NOT LOADED")}, voices {(voices ? "on" : "OFF")}, master {masterVolume:F2}, CombatAudio {(ca ? $"vol {ca.volume:F2} zoom gain {ca.ZoomGain:F2} range x{ca.RangeScale:F2}" : "MISSING")}, listener paused {AudioListener.pause}, listener volume {AudioListener.volume:F2}, ice view {(OzL10IceView.I ? "on" : "off")}");
            foreach (var id in OzIceSoundTrace.Ids)
            {
                var d = defs.TryGetValue(id, out var dd) ? dd : null;
                if (d == null) { OzIceSoundTrace.Line($"chain {id}: NO ROW in the sound table"); continue; }
                int rows = d.clips != null ? d.clips.Length : 0, alive = 0;
                if (d.clipsWait) LoadClips(d);
                var sb = new System.Text.StringBuilder();
                foreach (var c in d.loaded) if (c) { alive++; sb.Append(' ').Append(c.name).Append('(').Append(c.loadState).Append(' ').Append(c.length.ToString("0.00")).Append(" s)"); }
                foreach (var cr in d.clips ?? new SoundClipRef[0]) if (cr != null && !Resources.Load<AudioClip>(cr.res)) sb.Append(" MISSING:").Append(cr.res);
                float busG = ca && d.bus.StartsWith("SFX") ? CombatAudio.BusGain(MapBus(d.bus)) * ca.DuckOf(MapBus(d.bus)) : Db(BusGainDb(d.bus));
                OzIceSoundTrace.Line($"chain {id}: row yes, clips {alive} alive of {d.loaded.Count} loaded of {rows} listed, Has {(Has(id) ? "yes" : "NO")}, bus {d.bus} gain {busG:F2}, volDb {d.volDb:F1}, 3D {d.is3D}, maxDist {d.maxDist:F0}, priority {d.priority}, maxVoices {d.maxVoices};{sb}");
            }
        }
    }
}
