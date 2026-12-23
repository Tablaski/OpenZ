using System;
using System.Collections;
using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    internal static class OzVolcanicStory
    {
        internal static IEnumerator Land(MonoBehaviour presenter, ZGame g, RtsCamera camera, PlayerInput input, OpenZHud hud,
            Func<bool> skip, Func<bool> paused, Func<float> gain, Action handBack, Action ready)
        {
            bool begun=false, passed=false;
            try
            {
                g.enabled=false;
                if(input) input.enabled=false;
                if(hud && hud.Canvas==null) hud.Prebuild();
                begun=hud && hud.Canvas;
                if(hud) {if(begun) hud.SetVisible(false); hud.enabled=false;}
                Cursor.visible=false;
                using(var film=new OzVolcanicReel(presenter.transform,g,camera,false))
                {
                    float start=Time.unscaledTime;
                    var motion=film.Run(()=>Time.unscaledTime-start>.35f && skip(),paused,gain);
                    while(motion.MoveNext()) yield return motion.Current;
                }
                handBack();
                g.enabled=true;
                Cursor.visible=true;
                yield return null;
                passed=true;
            }
            finally
            {
                Cursor.visible=true;
                if(g) g.enabled=true;
                if(input) input.enabled=true;
                if(hud) { hud.enabled=true; if(begun) hud.SetVisible(true); }
                if(presenter && g) ready();
                if(!passed && presenter && g) Debug.LogWarning("[Caldera] Landing aborted, released input");
            }
        }
        // Every destination is opt-in. The original L08 Blue gift shop keeps its own route.
        internal static bool DepartureFor(string level,Team side) =>
            (level=="L08" && side==Team.Red) || (side==Team.Blue && (level=="L12" || level=="L16"));
        internal static bool Eligible(ZGame g) => g && DepartureFor(g.level,g.player) && ZodBriefing.Enabled &&
            (g.player==Team.Red ? ZodBriefing.FlyingOut : g.player==Team.Blue && OzBlueCameo.FlyingOut);
        internal static IEnumerator Leave(MonoBehaviour host,ZGame g,Func<bool> done)
        {
            var hud=OpenZHud.I;
            if(hud) hud.SetVisible(false);
            OzVolcanicReel reel;
            try { reel=new OzVolcanicReel(host.transform,g,null,true); }
            catch(Exception e)
            {
                Debug.LogException(e);
                reel=null;
            }
            if(reel==null) yield break;
            using(var film=reel)
            {
                var motion=film.Run(done,()=>Time.timeScale<=0f || AudioListener.pause || g.paused ||
                    (hud && hud.Pause && hud.Pause.IsOpen),
                    ()=>g.player==Team.Red?ZodBriefing.FlightGain:OzBlueCameo.FlightGain);
                while(motion.MoveNext()) yield return motion.Current;
            }
        }
    }

    public sealed partial class ZodBriefing
    {
        internal static bool FlyingOut => I && EndingSceneEnabled && !I.Bots && !GameBoot.TestMode && !I.Automated;
        internal static float FlightGain => I ? I.VoiceGain():0f;
        IEnumerator Land05()
        {
            phase=Phase.Briefing;
            skipped=false;
            bool Skip()
            {
                if(!skipped && SkipPressed()){skipped=true;AudioDirector.UI("ui_cancel");}
                return skipped;
            }
            return OzVolcanicStory.Land(this,game,rts,input,hud,Skip,()=>Paused,VoiceGain,
                ()=>phase=Phase.Handing,()=>{briefed.Add(game.level);phase=Phase.Play;});
        }
    }
    public sealed partial class OzBlueCameo
    {
        internal static bool FlyingOut => I && EndingSceneEnabled && !I.Bots && !GameBoot.TestMode && !I.Automated;
        internal static float FlightGain => I ? I.VoiceGain():0f;
        IEnumerator OpeningMission()
        {
            if(game.level!="L05") return BriefingRoutine();
            phase=Phase.Briefing;
            skipped=false;
            BriefingsPlayed++;
            bool Skip()
            {
                if(!skipped && SkipPressed()){skipped=true;AudioDirector.UI("ui_cancel");}
                return skipped;
            }
            return OzVolcanicStory.Land(this,game,rts,input,hud,Skip,()=>Paused,VoiceGain,
                ()=>phase=Phase.Handing,()=>{briefed.Add(game.level);phase=Phase.Play;});
        }
    }
}
