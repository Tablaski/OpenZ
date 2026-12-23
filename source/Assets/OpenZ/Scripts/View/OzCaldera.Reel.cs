using System;
using System.Collections;
using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    // One contiguous track per film. Mouths, shutters and subtitles follow the same sample clock.
    public sealed class OzVolcanicReel : IDisposable
    {
        [Serializable] public sealed class Line
        {
            public string id, role, line;
            public float start, end;
        }
        [Serializable] sealed class Sheet { public float duration; public Line[] captions; public int[] mouth; }

        readonly bool blue, landing, headquarters;
        readonly string key;
        readonly GameObject house;
        readonly ZodComms screen;
        readonly ZodLayout layout;
        readonly AudioSource sound;
        readonly Sheet sheet;
        readonly string previous;
        OzEvilStage airport;
        ZodStage cockpit;
        OzL01Film shuttle;
        string host;
        bool open, folded, stopped;
        float duck, last;
        public float Seconds { get; private set; }
        public float End => sheet.duration;
        public static OzVolcanicReel Active { get; private set; }
        public static bool Playing => Active != null && !AudioListener.pause;
        internal static bool FinalShot => Active != null && !Active.landing;

        #if UNITY_EDITOR
        public static bool Shelve;
        public static OzVolcanicReel Study(ZGame g, RtsCamera camera,bool screeningPreview)
        {
            if(screeningPreview && (g.player!=Team.Blue || g.level!="L08"))
                throw new ArgumentException("Expected a Blue screening-only review");
            return new OzVolcanicReel(g.transform,g,camera,g.level!="L05",screeningPreview?"L12":g.level);
        }
        public RenderTexture StudyFeed => airport ? airport.Feed : cockpit.Feed;
        public bool PaneOn => open;
        public Canvas FilmCanvas => house.GetComponentInChildren<Canvas>(true);
        public string CueLabel => host;
        public string MotionProbe()
        {
            if(!landing) return null;
            return Seconds<OzL01Film.Radio ? shuttle.ReadFlight() :
                (blue && open ? airport.ReadBaggage(Seconds) : null);
        }
        public void SettlePane()
        {
            foreach(var c in house.GetComponentsInChildren<Camera>()) if(c.targetTexture==StudyFeed && c.enabled) c.Render();
        }
#endif
        internal OzVolcanicReel(Transform parent, ZGame g, RtsCamera camera, bool end)
            : this(parent,g,camera,end,g.level) { }

        OzVolcanicReel(Transform parent, ZGame g, RtsCamera camera, bool end, string level)
        {
            if(end ? !OzVolcanicStory.DepartureFor(level,g.player) : level!="L05")
                throw new ArgumentException("No special scene for "+level+" "+g.player);
            landing=!end; blue=g.player==Team.Blue;
            key=level+(blue?"B":"R");
            headquarters=key=="L16B";
            string track="OpenZ/Zod/Voice/Ash_"+key;
            var text=Resources.Load<TextAsset>(track+"_Cues");
            var clip=Resources.Load<AudioClip>(track);
            sheet=text ? JsonUtility.FromJson<Sheet>(text.text) : null;
            int count=landing ? (blue ? 5 : 4) : (blue ? 6 : 3);
            if(!clip || sheet?.captions?.Length!=count || sheet.mouth==null ||
               Mathf.Abs(sheet.mouth.Length*.01f-sheet.duration)>.015f || Mathf.Abs(clip.length-sheet.duration)>.07f)
                throw new InvalidOperationException("Volcanic track or cues missing for "+key);
            if(clip.loadState==AudioDataLoadState.Unloaded) clip.LoadAudioData();
            previous=ZodComms.Host;
            house=new GameObject("Caldera "+key+(end?" departure":" arrival"));
            house.transform.SetParent(parent,false);
            try
            {
                screen=new ZodComms(house.transform);
                screen.SetUiScale(1f);
                screen.Letterbox(true,landing?"MISSION BRIEFING":"",landing?"OPERATION L05 · HOT NUTS":"");
                screen.LetterboxCue=true;
                layout=ZodLayout.Briefing();
                layout.scale=.944f; layout.wellW=455f; layout.wellH=294f;
                layout.eyebrow=headquarters?"EVIL HQ":blue?(end?"ARCTIC AIRPORT":"VOLCANO AIRPORT"):"FLIGHT DECK";
                layout.channel=headquarters?"WAR ROOM":blue?(end?"TO JUNGLE":"ARRIVALS"):(end?"ARCTIC":"VOLCANIC");
                Vector2Int res=screen.WellPixels(layout);
#if UNITY_EDITOR
                if(Application.isBatchMode) res=new Vector2Int(764,494);
#endif
                sound=house.AddComponent<AudioSource>();
                sound.playOnAwake=false; sound.spatialBlend=0f; sound.bypassReverbZones=true;
                sound.dopplerLevel=0f; sound.priority=8; sound.clip=clip;
                AudioDirector.RegisterExternalVoice(sound);
                if(blue)
                {
                    airport=headquarters ? OzEvilStage.Create(house.transform,level)
                                    : OzEvilStage.CreateCustoms(house.transform,g,true,true,end);
                    airport.SetLive(false);
                    airport.EnsureFeed(res.x,res.y,true);
                    if(headquarters)
                    {
                        airport.transform.SetParent(house.transform,true);
                        airport.SetupPremium();
                    }
                    else airport.SetSecurity(end);
                }
                else
                {
                    cockpit=ZodStage.Create(house.transform,g.level);
                    cockpit.SetLive(false);
                    cockpit.EnsureFeed(res.x,res.y,true);
                    var lines=Array.ConvertAll(sheet.captions,x=>new OzEndLine{who=x.role,text=x.line,start=x.start,end=x.end});
                    if(!cockpit.BeginRedWin(end?"C8":"C5",lines)) throw new InvalidOperationException("Flight deck missing cast or rig");
                }
                if(landing)
                {
                    var stage=new GameObject("Volcanic approach");
                    stage.transform.SetParent(house.transform,false);
                    shuttle=stage.AddComponent<OzL01Film>();
                    shuttle.BuildArrival(g,camera,true);
                }
                else OzFortInferno.DuckAll(-24f,2.5f,"Planet departure");
                Active=this;
                Frame(0f,0f);
                Debug.Log($"[Caldera] {key} {count} lines, {End:F2}s. "+(landing?"Landing":"After impact"));
            }
            catch { Dispose(); throw; }
        }

        public void Frame(float t,float dt)
        {
            Seconds=t;
            if(shuttle) shuttle.Arrival(t,dt,End);
            if(!open && (!landing || t>=(blue?9.51f:1.946f)))
            {
                open=true;
                ZodComms.Host=host=headquarters?"EVIL HQ":blue?"SECURITY":"FLIGHT DECK";
                if(blue) airport.SetLive(true);
                else cockpit.SetLive(true);
                screen.Open(layout,blue ? airport.Feed : cockpit.Feed);
                screen.ChangeCueSpeaker(host); // Arrival cut from the cabin PA to security.
            }
            int q=-1;
            for(int i=0;i<sheet.captions.Length;i++)
                if(t>=sheet.captions[i].start-.042f && t<=sheet.captions[i].end+.137f) q=i;
            var cue=q>=0?sheet.captions[q]:null;
            float m=sheet.mouth[Mathf.Clamp(Mathf.RoundToInt(t*100f),0,sheet.mouth.Length-1)]/255f;
            // The final cut is a silent reaction. Do not credit the aide over the General.
            if(headquarters && t>=33.25f)
            {
                if(host!="EVIL HQ")
                {
                    host=ZodComms.Host="EVIL HQ";
                    screen.ChangeCueSpeaker(host);
                    if(open) screen.NameLabel?.Set(host);
                }
            }
            else if(cue!=null)
            {
                string name=cue.role=="EvilZod"?"GEN EVILZOD":cue.role=="Clerk"?"SECURITY":cue.role.ToUpperInvariant();
                if(name!=host)
                {
                    host=ZodComms.Host=name;
                    screen.ChangeCueSpeaker(name);
                    if(open) screen.NameLabel?.Set(name);
                }
            }
            if(open)
            {
                if(!landing && !blue && t>=11.68f && host!="FLIGHT DECK")
                {
                    host=ZodComms.Host="FLIGHT DECK";
                    screen.NameLabel?.Set(host);
                }
                if(headquarters) airport.PremiumFrame(t,dt,cue?.role,m);
                else if(blue && !landing) airport.ArcticBagFrame(t,dt,cue?.role,m);
                else if(blue) airport.SecurityFrame(t-OzL01Film.Radio,dt,cue?.role,m);
                else cockpit.TickRedWin(t,q,m);
            }
            if(t>=End-.610f && !folded) {screen.Close();folded=true;}
            screen.SetCue(cue?.line);
            screen.SetVu(m);
            if(landing) screen.SetProgress(t/End);
            screen.Tick();
        }

        public IEnumerator Run(Func<bool> skip,Func<bool> paused,Func<float> gain)
        {
            int good=0;
            float dt,time=0;
            while(good<2 && time<2f)
            {
                yield return null;
                if(skip()) yield break;
                dt=Time.unscaledDeltaTime;
                good=dt<.20f?good+1:0;
                time+=dt;
                screen.Tick();
            }
            sound.volume=gain();
            sound.Play();
            float t=0f;
            while(t<End && !skip())
            {
                if(!paused())
                {
                    dt=Time.captureFramerate>0 ? 1f/Time.captureFramerate : Time.unscaledDeltaTime;
                    if(cockpit) cockpit.Frozen=false;
                    t=Time.captureFramerate==0 && sound.isPlaying ?
                        Mathf.Max(t,(float)sound.timeSamples/sound.clip.frequency) : t+dt;
                    if(AudioDirector.I && Time.unscaledTime>=duck)
                    {
                        duck=Time.unscaledTime+.26f;
                        AudioDirector.I.AddDuck(-5f,0f,-4f,-6f,.52f,.16f,.66f);
                        if(!landing && CombatAudio.I) CombatAudio.I.DuckFor(.54f,-9f,-4f);
                        if(!landing && blue) OzFortInferno.DuckAll(-24f,.62f,"Planet departure");
                    }
                    sound.volume=gain();
                    Frame(t,Mathf.Clamp(t-last,0f,.12f)); last=t;
                }
                else if(cockpit) cockpit.Frozen=true;
                yield return null;
            }
        }

        public void Dispose()
        {
            if(stopped) return;
            stopped=true;
            if(Active==this) Active=null;
            if(sound) { sound.Stop(); sound.clip=null; }
            if(shuttle) shuttle.Release();
            if(cockpit) {cockpit.SetLive(false);cockpit.EndRedWin();}
            if(airport) airport.SetLive(false);
            if(screen!=null && house) {screen.SetCue(null);screen.CloseNow();screen.Letterbox(false);screen.Destroy();}
            ZodComms.Host=previous;
            if(house) {house.SetActive(false);UnityEngine.Object.Destroy(house);}
            Debug.Log($"[Caldera] {key} film closed at {Seconds:F3}");
        }
    }
}
