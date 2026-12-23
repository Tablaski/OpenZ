// OpenZ (GPL-3.0). The end of the blue campaign. Keep the existing HQ channel,
// UI, voice envelope, real-time clock and close animation for this transmission.
using System;
using System.Collections;
using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    public sealed partial class OzBlueCameo
    {
        const string FinalReport = "OpenZ/Blue/finale20";
        OzBlueScene finalReport;
        Show finalShow;
        public static bool FinalePlaying => I && I.finalShow != null;
        public static float FinaleClock => FinalePlaying ? I.finalShow.t : -99f;

        OzBlueScene ReadReport()
        {
            if (finalReport != null) return finalReport;
            var text = Resources.Load<TextAsset>(FinalReport);
            if (!text) return null;
            OzBlueScene data;
            try { data = JsonUtility.FromJson<OzBlueScene>(text.text); }
            catch (Exception e) { Debug.LogWarning(Tag+" finale data: "+e.Message); return null; }
            if (data == null || data.id!="finale20" || data.lines == null || data.lines.Length < 2) return null;
            bool general=false, corporal=false;
            float last=-1f;
            foreach (var l in data.lines)
            {
                if (l==null || string.IsNullOrWhiteSpace(l.text) || l.start < last || l.end <= l.start) return null;
                last=l.start;
                general |= l.who==OzBlueScenes.EvilZod;
                corporal |= l.who==OzBlueScenes.Sidekick;
                data.length=Mathf.Max(data.length,l.end);
            }
            if (!general || !corporal || data.length>120f) return null;
            data.preroll=Mathf.Max(.60f,data.preroll);
            data.tail=Mathf.Max(.95f,data.tail);
            var clip=OzBlueScenes.Shared.Clip(data);
            if (clip) data.length=Mathf.Max(data.length,clip.length);
            return finalReport=data;
        }

        public static bool FinaleWanted()
        {
            var z=I;
            if (!EndingSceneEnabled || !z || !z.game || z.game.level!="L20" ||
                z.game.player!=Team.Blue || !OzPlayBlue.Active || z.Bots || GameBoot.TestMode) return false;
            bool qa=false;
            if (!qa && z.Automated) return false;
            return z.ReadReport()!=null;
        }

        // Includes the fold and two seconds of headroom. The post-fall delay belongs to OpenZVictory.
        public static float FinaleSeconds()
        {
            var d=I ? I.ReadReport() : null;
            return d==null ? 0f : d.preroll+d.length+d.tail+3.3f;
        }

        public static IEnumerator FinaleScene(Func<bool> skipped)
        {
            var z=I;
            if (!z || !FinaleWanted() || z.finalShow!=null || (skipped!=null && skipped())) yield break;
            if (z.show != null)
            {
                z.show.Abort(.12f);
                for(float left=1.25f;z && z.show!=null && left>0f;left-=Mathf.Max(.001f,Step))
                {
                    if (skipped!=null && skipped()) yield break;
                    yield return null;
                }
                if (!z || z.show!=null) yield break;
            }
            try
            {
                z.OpenReport();
                float remaining=FinaleSeconds();
                while(z && z.finalShow!=null && z.show==z.finalShow)
                {
                    if (skipped!=null && skipped()) yield break;
                    var p=z.finalShow;
                    if(!z.Paused)
                    {
                        remaining-=Mathf.Min(.10f,Step);
                        if (remaining<=0f) { Debug.LogWarning(Tag+" finale exceeded its clock"); yield break; }
                    }
                    if (!z.stage) yield break;
                    if (!p.clip && !p.closing)
                    {
                        var who=OzBlueScenes.SpeakerAt(p.scene,p.t);
                        float syllable=who==null ? 0f : .45f+.29f*Mathf.Sin(28f*p.t)+.15f*Mathf.Sin(47.2f*p.t);
                        z.stage.Talk(who,syllable);
                        z.comms.SetVu(syllable);
                    }
                    z.stage.FinalFrame(p.t,z.Paused ? 0f : Mathf.Min(.10f,Step));
                    if (!z.Paused && Time.unscaledTime>=z.nextDuck-.05f && CombatAudio.I)
                        CombatAudio.I.DuckFor(.55f,p.t < 4.7f ? -16f : -10f,p.t < 4.7f ? -10f : -5f);
                    yield return null;
                }
            }
            finally
            {
                if(z) z.CloseReport();
            }
        }

        void OpenReport()
        {
            var d=ReadReport();
            var clip=OzBlueScenes.Shared.Clip(d);
            // The five cue times are consumed by the stage directly. They aren't stock
            // stage commands and must never leak to the generic scene beat dispatcher.
            var sc=new OzBlueScene { id=d.id, voice=d.voice, lines=d.lines, words=d.words,
                length=d.length, preroll=d.preroll, tail=d.tail, beats=Array.Empty<OzBlueBeat>() };
            var lay=EndingLayout();
            finalShow=new Show { kind="ending",scene=sc,clip=clip,layout=lay,preroll=d.preroll,
                t=-d.preroll,voiceEnd=d.length,end=d.length+d.tail,evilRuns=EvilRuns(sc),
                voiceOn=!clip }; // no take yet: TickShow uses the frame clock, no Play(null)
            EnsureStage(); EnsureComms();
            if (!stage.HasEvilZod || !stage.HasSidekick) throw new InvalidOperationException("Missing L20 HQ cast");
            if (hud) hud.SetVisible(false);
            comms.Letterbox(true,"",""); comms.LetterboxCue=true;
            SetHost(OzBlueScenes.EvilZodName);
            stage.VoiceGain=VoiceGain();
            var px=comms.WellPixels(lay);
            stage.EnsureFeed(px.x,px.y);
            stage.SetLive(true,false);
            stage.BeginScene(sc,false);
            stage.FinalDesk(d);
            voice.Stop();voice.clip=clip;voice.volume=VoiceGain();
            show=finalShow; skipped=false; mouth=0f;
            comms.Open(lay,stage.Feed);
            if (staticEdge && staticEdge.isPlaying) staticEdge.Stop();
            EndingsPlayed++;
            LastSceneKind="ending";
            // By the first word the opening roar must be below the transmission.
            OzFortInferno.DuckAll(-27f,.64f,"blue HQ finale");
            if (CombatAudio.I) CombatAudio.I.DuckFor(1.7f,-16f,-10f);
            if (AudioDirector.I) AudioDirector.I.AddDuck(-8f,-11f,-6f,-8f,1.8f,.14f,.72f);
            EndingStatus="blue L20 HQ "+(clip ? clip.name : "timed captions")+" "+d.length.ToString("F2")+" s";
            Debug.Log(Tag+" "+EndingStatus);
        }

        public static void StopFinale() { if (I) I.CloseReport(); }
        void CloseReport()
        {
            if (finalShow==null) return;
            var p=finalShow; finalShow=null;
            if (show!=null && show!=p) return;
            if (voice) { voice.Stop(); voice.clip=null; }
            if (staticEdge) staticEdge.Stop();
            if (staticMid) staticMid.Stop();
            if (comms!=null)
            {
                comms.SetCue(null); comms.SetVu(0f); comms.CloseNow();
                comms.LetterboxCue=false; comms.Letterbox(false);
            }
            p.done=true; show=null; RestoreHost();
            if (stage) { stage.SetLive(false); UnloadStage(); }
        }
    }
}
