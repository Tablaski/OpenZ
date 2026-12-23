using System.IO;
using UnityEngine.Video;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace OpenZ
{

    /// <summary>
    /// The end of the game as ONE sequence, before the end screen.
    /// <list type="number">
    /// <item>The sim's game over no longer pops the end screen at once: OpenZEndScreen waits while HoldEndScreen is true
    /// (fx_v2 patch), so the bomber, the nuke and the celebration are seen. Safety release after MaxHold game seconds; Enter / Space /
    /// click after the blast skips to the screen (Esc stays the pause menu, which freezes the sequence).</item>
    /// <item>AudioDirector's own game-over voices (Rachel +0.8 s, an Alan face every 1.2 s: they cut and overlapped each other)
    /// and the sting are skipped while OwnsEndSequence (fx_v2 patch); the music still fades out.</item>
    /// <item>After the nuke impact (OpenZNukeStrike.Impacted) + PostImpactDelay: the winner's robots cheer (OpenZCheer: hops,
    /// a twirl, rifles fired into the sky, desynced) and the lines play strictly one after another (each waits until no Alan /
    /// Rachel line is playing or queued, + Gap): victory = Rachel "Enemy eliminated." -> Alan "Yee-haa!" -> Alan "Nice one!"
    /// -> Alan "We won!" -> Rachel "Mission completed."; defeat = Rachel "Mission failed." -> two Alan lose lines. Missing new
    /// events fall back to the existing ones (ann_enemy_fort_destroyed, vo_win_lines "We've done it!", ann_victory).</item>
    /// <item>Then the end screen and its sting (ter_victory_sfx / ter_defeat_sfx).</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(-44)]
    public sealed class OpenZVictory : MonoBehaviour
    {
        public static OpenZVictory I { get; private set; }
        public static bool Enabled = true, AutoCreate = true;
        public static float PostImpactDelay = 1.25f, Gap = 0.22f, MaxHold = 24f, NoStrikeDelay = 1.2f, LineTimeout = 5f;
        /// <summary>endings_v1: pause after the nuke's death wave before the first line; the end screen comes at least this many real
        /// </summary>
        public static float WaveGap = 0.35f, MinTotalVictory = 15.5f, MinTotalDefeat = 15f, HoldCap = 6f;

        /// <summary>OpenZEndScreen (fx_v2 patch): true while the end sequence runs after the sim's game over.</summary>
        public static bool HoldEndScreen => Enabled && I && I.isActiveAndEnabled && I.game && I.game.World != null && I.game.World.GameOver && !I.released;
        /// <summary>AudioDirector (fx_v2 patch): the game-over voices and sting belong to this sequence.</summary>
        public static bool OwnsEndSequence => Enabled && I && I.isActiveAndEnabled;
        /// <summary>True only while the end sequence actually runs (from the sim's game over). OwnsEndSequence is true all game
        /// </summary>
        public static bool EndSequenceRunning => Enabled && I && I.isActiveAndEnabled && I.started;
        /// <summary>fx_v2 CHECK (AudioDirector.SayImpl / AnnounceImpl): while the end lines play (impact + PostImpactDelay until the end
        /// screen) no other Alan / Rachel line may start: selection acks on Alan's main channel, barks, production and territory
        /// announcements. Only the line this sequence is starting passes. Lines queued before (nuke launched...) still play first.</summary>
        public static bool MutesVoice(string id) => Enabled && I && id != I.allowId && (I.released ? I.started : (I.speaking || OpenZEnding.QuietVoices(id)));   // endings_v1: quiet from the fort's fall (nuke lines pass); endgame_ui_v1: and for good once the end screen is up (no routine / combat lines after the win)
        /// <summary>endgame_ui_v1: longest wait for the crowd's playing cheers before one of Rachel's end lines starts.</summary>
        public static float CrowdWait = 2.5f;
        /// <summary></summary>
        static readonly string[] LossFilters = { "blown it", "crap", "shambles", "commander", "stuffed", "disaster", "useless", "Rubbish", "It's over", "testing their defences" };   // 1.5 voice_lines_check_r3 (FAILS A4): item 21's loss line in the rotation (was never asked)

        ZGame game; bool started, released, skippable; float overAt;
        float extraHold;                                                                     // voice_lines_v3: the nuke intro's wait
        bool speaking; string allowId;                                                     // fx_v2 CHECK: MutesVoice
        readonly List<OpenZCheer> cheers = new List<OpenZCheer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnSceneLoaded; SceneManager.sceneLoaded += OnSceneLoaded; }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!AutoCreate || I) return;
            var g = ZGame.I ? ZGame.I : FindFirstObjectByType<ZGame>();
            if (!g) return;
            g.gameObject.AddComponent<OpenZVictory>();
        }

        void Awake()
        {
            if (I && I != this) { Destroy(this); return; }
            I = this; game = GetComponent<ZGame>(); if (!game) game = ZGame.I;
        }

        void OnDestroy() { if (I == this) I = null; }



        public const string ChaseHD="Chase_1080.mp4", ChaseVP8="Chase_vp8.webm";
        const float BreathSeconds=3f;
        int enemyImpact=-1, skipFrame=-1;
        float breath, clock, budget;
        bool finale, onAir;
        string state="idle", unavailable;
        IEnumerator blueScene;
        RedMovie redMovie;
        public static string FinaleState => I ? I.state : "idle";


        internal static bool HasCampaignFinale(ZGame owner) =>
            I && I.game == owner && (I.state == "complete" || I.state == "skipped");
        public static bool FinalePlaying => I && I.finale && I.onAir;
        public static float FinaleClock => I ? I.clock : 0f;
        public static float FinaleBreath => I ? I.breath : 0f;
        bool Paused => Time.timeScale<=0f || AudioListener.pause || (game && game.paused) ||
                       (OpenZHud.I && OpenZHud.I.Pause && OpenZHud.I.Pause.IsOpen);
        static float Step => Time.captureFramerate>0 ? 1f/Time.captureFramerate : Time.unscaledDeltaTime;

        void OnEnable() { if (I==this) OpenZNukeStrike.Impacted+=AfterImpact; }
        void OnDisable()
        {
            OpenZNukeStrike.Impacted-=AfterImpact;
            if (finale) { StopCampaign(); released=true; }
        }

        void AfterImpact(Vector3 at,bool ours)
        {
            if (ours || released || !game || game.level!=OzCity.Finale || enemyImpact>=0) return;
            enemyImpact=Time.frameCount;
            breath=0f;
        }

        bool CampaignWanted(Team winner)
        {
            if (game.level!=OzCity.Finale || enemyImpact<0 || winner!=game.player ||
                (winner!=Team.Red && winner!=Team.Blue) || (winner==Team.Red ? game.redBot : game.blueBot) ||
                PlayerPrefs.GetInt("oz_botmatch",0)==1 || !ZodBriefing.Enabled) return false;
            return !GameBoot.TestMode && !CaptureKit.Enabled && !GateBattery.Running &&
                   !NightLumaCheck.Running && !OzFpsBench.Running &&
                   !FindFirstObjectByType<OzCombatSoundCheck>() && !FindFirstObjectByType<IdleLegsCheck>() &&
                   !FindFirstObjectByType<CombatViewCheck>();
        }

        void BeginCampaign(Team winner)
        {
            speaking=finale=true;
            state="waiting";
            Debug.Log($"[OpenZ Finale] {winner} won L20. Waiting {BreathSeconds:F1}s from enemy impact.");
            try
            {
                if (winner==Team.Blue)
                {
                    if (!OzBlueCameo.FinaleWanted()) unavailable="no Blue transmission";
                    else budget=Mathf.Clamp(OzBlueCameo.FinaleSeconds()+2f,5f,180f);
                }
                else
                {


                    string file=OzMenuVideo.LinuxSet ? ChaseVP8 : ChaseHD;
                    string path=Application.isEditor
                        ? Path.GetFullPath(Path.Combine(Application.dataPath,"..",Intro.OzStartupMovie.SourceFolder,file))
                        : Path.Combine(Application.streamingAssetsPath,Intro.OzStartupMovie.PlayerFolder,file);
                    if (!File.Exists(path) || new FileInfo(path).Length==0) unavailable="missing "+file;
                    else
                    {
                        redMovie=new RedMovie();
                        redMovie.Prepare(path);
                    }
                }
            }
            catch (System.Exception e) { unavailable=e.GetType().Name+" preparing the finale"; }
            if (!Paused && SkipPressed()) SkipCampaign();
        }

        bool SkipCampaign()
        {
            if (!finale || released || skipFrame>=0 || Paused) return false;
            skipFrame=Time.frameCount;


            if (redMovie!=null) redMovie.Silence();
            return true;
        }

        void TickCampaign()
        {
            if (skipFrame>=0)
            {
                if (Time.frameCount!=skipFrame) EndCampaign("skipped");
                return;
            }
            bool paused=Paused;
            if (!paused && SkipPressed()) { SkipCampaign(); return; }
            if (paused) { redMovie?.Pause(true); return; }
            if (breath<BreathSeconds) return;
            if (unavailable!=null) { EndCampaign("fallback",unavailable); return; }
            if (onAir) clock+=Step;
            if (redMovie!=null)
            {
                redMovie.Pause(false);
                redMovie.Advance(breath-BreathSeconds,clock);
                if (redMovie.Error!=null) { EndCampaign("fallback",redMovie.Error); return; }
                if (redMovie.Finished) { EndCampaign("complete"); return; }
                if (!onAir && redMovie.Visible) RevealCampaign("red");
                return;
            }
            if (!onAir)
            {
                blueScene=OzBlueCameo.FinaleScene(()=>released || skipFrame>=0);
                if (blueScene==null) { EndCampaign("fallback","no Blue show"); return; }
                RevealCampaign("blue");
            }
            if (clock>budget) { EndCampaign("fallback","Blue show timeout"); return; }


            if (!blueScene.MoveNext()) EndCampaign("complete");
        }

        void RevealCampaign(string side)
        {
            state="playing-"+side;
            onAir=true;
            Debug.Log($"[OpenZ Finale] {state}, {breath:F3}s after impact");
        }

        void StopCampaign()
        {
            finale=onAir=false;
            try { redMovie?.Dispose(); }
            catch (System.Exception e) { Debug.LogWarning("[OpenZ Finale] movie cleanup: "+e.Message); }
            redMovie=null;
            if (blueScene==null) return;
            try { (blueScene as System.IDisposable)?.Dispose(); }
            catch (System.Exception e) { Debug.LogWarning("[OpenZ Finale] Blue disposal: "+e.Message); }
            blueScene=null;
            try { OzBlueCameo.StopFinale(); }
            catch (System.Exception e) { Debug.LogWarning("[OpenZ Finale] Blue cleanup: "+e.Message); }
        }

        void EndCampaign(string result,string why=null)
        {
            if (!finale) return;
            state=result;
            StopCampaign();
            if (why!=null) Debug.LogWarning("[OpenZ Finale] "+why);
            Debug.Log($"[OpenZ Finale] {state}, visible {clock:F3}s. Returning to results.");
            Release("L20 "+state);
        }


        sealed class RedMovie : System.IDisposable
        {
            GameObject host;
            RectTransform prompt;
            VideoPlayer decoder;
            AudioSource audio;
            RawImage image;
            bool launched, paused, cursor;
            long lastFrame=-1;
            float lastChange, firstRequest, duckAt;
            public bool Visible { get; private set; }
            public bool Finished { get; private set; }
            public string Error { get; private set; }

            public void Prepare(string path)
            {
                host=new GameObject("L20 Chase");
                audio=host.AddComponent<AudioSource>();
                audio.playOnAwake=false;
                audio.spatialBlend=0f;
                audio.priority=0;
                audio.bypassReverbZones=true;
                audio.mute=true;
                var v=decoder=host.AddComponent<VideoPlayer>();
                v.playOnAwake=false; v.isLooping=false; v.waitForFirstFrame=true;
                v.source=VideoSource.Url;
                v.url=new System.Uri(path).AbsoluteUri;
                v.renderMode=VideoRenderMode.APIOnly;
                v.audioOutputMode=VideoAudioOutputMode.AudioSource;
                v.controlledAudioTrackCount=1;
                v.EnableAudioTrack(0,true);
                v.SetTargetAudioSource(0,audio);
                v.errorReceived+=Failed;
                v.loopPointReached+=Ended;
                v.Prepare();
            }
            void Failed(VideoPlayer v,string reason) { if (v==decoder) Error=reason; }
            void Ended(VideoPlayer v) { if (v==decoder) Finished=true; }

            static float Mix()
            {
                float music=PlayerPrefs.GetInt("oz_music",1)==1 ? PlayerPrefs.GetFloat("oz_vol_music",1f) : 0f;
                return Mathf.Clamp01((music+PlayerPrefs.GetFloat("oz_vol_effects",1f)+
                    PlayerPrefs.GetFloat("oz_vol_voice",1f)+PlayerPrefs.GetFloat("oz_vol_robots",1f))*.25f);
            }

            void Present()
            {
                var root=Hud.Node("Screen",host.transform);
                var canvas=root.gameObject.AddComponent<Canvas>();
                canvas.renderMode=RenderMode.ScreenSpaceOverlay;

                canvas.sortingOrder=(OpenZHud.I ? OpenZHud.I.sortingOrder : 100)+4;
                var scaler=root.gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution=new Vector2(1920,1080);
                scaler.matchWidthOrHeight=1f;
                Hud.Img(root,"Matte",Color.black).rectTransform.Fill();
                var screen=Hud.Node("Film",root);
                image=screen.gameObject.AddComponent<RawImage>();
                image.raycastTarget=false;
                image.texture=decoder.texture;
                var fit=screen.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio=(float)decoder.width/Mathf.Max(1f,decoder.height);
                prompt=Hud.Img(root,"Skip",new Color32(14,17,18,210)).rectTransform;
                prompt.Anchor(Vector2.right,Vector2.right,new Vector2(-36,32),new Vector2(141,34));
                Hud.Img(prompt,"Accent",OzUi.Amber).rectTransform.TL(0,0,3,34);
                Hud.Img(prompt,"Key",new Color32(245,180,62,255)).rectTransform.TL(11,6,65,22);
                Hud.Label(prompt,"Space","SPACE",13,new Color32(22,23,24,255),.07f,OzStyle.Plain).At(43.5f,17,OzH.C,true,64);
                Hud.Label(prompt,"Action","SKIP",14,OzUi.Ink,.09f,OzStyle.Plain).At(108,17,OzH.C,true,53);
                cursor=Cursor.visible;
                Visible=true;
                Cursor.visible=false;
                audio.volume=Mix();
                audio.mute=false;
                OzFortInferno.DuckAll(-24f,2.5f,"L20 Chase");
                Debug.Log($"[OpenZ Finale] Chase {decoder.width}x{decoder.height}, {decoder.frameRate:F1} fps, {decoder.length:F2}s");
            }

            public void Advance(float wait,float played)
            {
                if (Error!=null || Finished) return;
                if (!decoder || !audio) { Error="Chase decoder unavailable"; return; }
                if (!launched)
                {
                    if (!decoder.isPrepared) { if (wait>3f) Error="Chase prepare timeout"; return; }
                    if (decoder.audioTrackCount<1) { Error="Chase soundtrack missing"; return; }
                    if (decoder.canSetTimeUpdateMode) decoder.timeUpdateMode=VideoTimeUpdateMode.DSPTime;
                    if (decoder.canSetSkipOnDrop) decoder.skipOnDrop=true;
                    firstRequest=wait;
                    launched=true;
                    decoder.Play();
                }
                if (!Visible)
                {
                    if (!decoder.texture || decoder.frame<0)
                    {
                        if (wait-firstRequest>2.5f) Error="Chase first frame timeout";
                        return;
                    }
                    Present();
                }
                if (played>=duckAt)
                {
                    if (CombatAudio.I) CombatAudio.I.DuckFor(.55f,-28f,-24f);
                    duckAt=played+.40f;
                }
                if (played>3f && prompt.gameObject.activeSelf) prompt.gameObject.SetActive(false);
                if (decoder.texture && decoder.texture!=image.texture) image.texture=decoder.texture;
                if (decoder.frame!=lastFrame) { lastFrame=decoder.frame; lastChange=played; }
                if (!decoder.isPlaying && decoder.frameCount>0 && lastFrame>=(long)decoder.frameCount-1) Finished=true;
                else if (played-lastChange>2.5f || played>600f || (decoder.length>0 && played>decoder.length+5d))
                    Error="Chase playback stalled";
            }

            public void Silence() { if (audio) audio.mute=true; }
            public void Pause(bool value)
            {
                if (!decoder || paused==value || !launched) return;
                paused=value;
                if (value) decoder.Pause();
                else { audio.volume=Mix(); decoder.Play(); }
                if (Visible) Cursor.visible=value;
            }
            public void Dispose()
            {
                Silence();
                if (Visible) Cursor.visible=cursor;
                if (host) host.SetActive(false);
                try
                {
                    if (image) image.texture=null;
                    if (decoder)
                    {
                        decoder.errorReceived-=Failed;
                        decoder.loopPointReached-=Ended;
                        decoder.Stop();
                    }
                    if (audio) audio.Stop();
                }
                finally
                {
                    if (host) Object.Destroy(host);
                    decoder=null; host=null; Visible=false;
                }
            }
        }

        void Update()
        {
            if (!game) game = ZGame.I;
            if (!Enabled || game == null || game.World == null) return;
            if (enemyImpact>=0 && enemyImpact!=Time.frameCount && !released && !onAir && !Paused) breath+=Step;
            if (!started && game.World.GameOver) { started = true; overAt = Time.time; StartCoroutine(Run(game.World.Winner)); }
            if (finale)
            {
                try { TickCampaign(); }
                catch (System.Exception e) { EndCampaign("fallback",e.GetType().Name+": "+e.Message); }
                return;
            }
            if (started && !released)
            {
                extraHold = Mathf.Max(extraHold, OpenZNukeStrike.HoldSeconds);                              // voice_lines_v3
                if (Time.time - overAt > MaxHold + extraHold) Release("safety timeout");
                else if (skippable && SkipPressed()) Release("skipped");
            }
        }

        static bool SkipPressed()
        {
            // fx_v2 CHECK: keyboard only. The world stays clickable during the celebration (selecting a cheering robot is natural), and

            var kb = Keyboard.current;
            return kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
        }

        void Release(string why)
        {
            if (released) return;
            released = true;
            allowId = null; OpenZCelebrate.End();
            foreach (var cheer in cheers) if (cheer) cheer.StopPose();
            OpenZEnding.OnEndScreen();                                                       // endings_v1: camera back to the player, held deaths finish
            OzFortInferno.DuckAll(-14f, 1f, "end screen");
            bool won = game && game.World != null && game.World.IsWinningSeat(game.player);
            bool draw = game && game.World != null && game.World.IsDraw;
            if (!draw) AudioDirector.UI(won ? "ter_victory_sfx" : "ter_defeat_sfx");
            if (!draw) AudioDirector.UI(won ? "ui_victory_hit" : "ui_defeat_hit");                         // sound_v3: the hit also with music off            // the sting with the screen
            Debug.Log($"[OpenZ] end sequence: end screen ({why}) {Time.time - overAt:F1} s after the game over");
        }

        IEnumerator Run(Team winner)
        {
            bool draw = game.World.IsDraw, won = winner == game.player;
            // 1) the strike: wait for its impact (it may still be in the air: the fort fell up to ~1 s before the game over)
            float t0 = Time.time;                                                            // game time: the pause menu freezes the sequence
            while (Time.time - t0 < NoStrikeDelay && !OpenZNukeStrike.Active && OpenZNukeStrike.LastImpactTime < overAt - 8f) yield return null;
            while (OpenZNukeStrike.Active && OpenZNukeStrike.SecondsToImpact >= 0f && Time.time - t0 < 10f + OpenZNukeStrike.HoldSeconds) yield return null;           // voice_lines_v3: + the nuke intro's hold
            bool hadStrike = OpenZNukeStrike.LastImpactTime > overAt - 8f;


            if (!released && !draw)
            {
                StartCheer(winner);



                if(hadStrike && !CampaignWanted(winner))StartCoroutine(ClearSky(winner,OpenZNukeStrike.LastImpactTime));
            }
            if (!released && hadStrike && CampaignWanted(winner))
            {
                BeginCampaign(winner);
                yield break;
            }
            float from = hadStrike ? OpenZNukeStrike.LastImpactTime + PostImpactDelay : Time.time + 0.4f;
            skippable = true;                                                                // endings_v1: Enter / Space skip from the impact on
            while (Time.time < from) yield return null;
            // level 16 endings: the two robots on the sun loungers, the fallen fort's mushroom far behind them (ZodBriefing.EndingScene.cs);
            if (!released && won && OzVolcanicStory.Eligible(game))
            {
                speaking=true;
                extraHold+=game.player==Team.Blue ? (game.level=="L16" ? 41f : 28f) : 20f;
            // any other level, or no set bound: false, and everything below runs as before
                float startWave=Time.time;
                while(!released && Time.time-startWave<7.5f &&
                    (OpenZEnding.WaveRunning || Time.time<OpenZEnding.WaveEndTime+WaveGap ||
                     (hadStrike && Time.time<OpenZNukeStrike.LastImpactTime+3.1f))) yield return null;
                if(!released) yield return WaitVoices();
                if(!released) yield return OzVolcanicStory.Leave(this,game,()=>released);
                if(!released) Release("planet departure");
                yield break;
            }
            if (!draw && ZodBriefing.EndingSceneWanted(won))
            {
                speaking = true;                                                             // no other robot / announcer line starts under the scene
                yield return ZodBriefing.EndingScene(won, () => released);
                if (!released) Release("ending scene done");
                yield break;
            }

            // screen (View/Blue/OzBlueCameo.Endings.cs); false on the red side, in a bot match, a test, or with no fort down
            if (!draw && OzBlueCameo.EndingSceneWanted(won))
            {
                speaking = true;
                extraHold += OzBlueCameo.EndingSeconds(won);                                // the safety release (MaxHold) waits for the whole scene
                yield return OzBlueCameo.EndingScene(won, () => released);
                if (!released) Release("blue ending scene done");
                yield break;
            }
            // endings_v1: the lines wait until the nuke's death wave is over (OpenZEnding: the eliminated team dies outward from the bomb)
            if (!released && !draw)
            {
                string report = ZodBriefing.PlanFieldReport(won);
                if (!string.IsNullOrEmpty(report))
                {
                    speaking = true;
                    extraHold += 22f;
                    yield return WaitVoices();
                    if (!released) yield return ZodBriefing.FieldReport(report, () => released);
                    if (!released) Release("field report complete");
                    yield break;
                }
            }
            float w0 = Time.time;
            while (OpenZEnding.WaveRunning && Time.time - w0 < 7f) yield return null;
            while (Time.time < OpenZEnding.WaveEndTime + WaveGap && Time.time - w0 < 7.5f) yield return null;
            speaking = true;                                                                 // fx_v2 CHECK: other voices muted from here
            if (draw) { yield return WaitVoices(); Release("draw"); yield break; }

            // 2) the lines, strictly one after another; the winner's robots start cheering with the first Alan line
            if (won)
            {
                yield return Line(true, "ann_enemy_eliminated", null, "ann_enemy_fort_destroyed", null);
                StartCrowd(winner);

                // vo_victory_cheer lines, a whoop first, random, never the lines of the previous victory (OpenZVoiceV3.VictoryPicks)
                var cheer = OpenZVoiceV3.VictoryPicks(3, winner == Team.Red);
                if (cheer.Count == 3)
                {
                    yield return Line(false, "vo_victory_cheer", "=" + cheer[0], "vo_win_lines", "Yeee");
                    yield return Line(false, "vo_victory_cheer", "=" + cheer[1], "vo_win_lines", "Nice one");
                    if (Random.value < AudioDirector.VictoryInstalledChance) yield return Line(false, "vo_win_lines", "=" + AudioDirector.VictoryInstalledLine, "vo_victory_cheer", "=" + cheer[2]);   // 1.5 voice_lines_check_r3 (FAILS A4): item 21's win line, about 1 victory in 3 (was never asked)
                    else yield return Line(false, "vo_victory_cheer", "=" + cheer[2], "vo_we_won", null);
                }
                else
                {
                    yield return Line(false, "vo_win_lines", "Yeee", null, null);
                    yield return Line(false, "vo_win_lines", "Nice one", null, null);
                    yield return Line(false, "vo_we_won", null, "vo_win_lines", "done it");
                }
                yield return Line(true, "ann_mission_completed", null, "ann_victory", null);
            }
            else
            {

                yield return Line(false, "vo_lose_lines", "lost it", null, null);
                StartCrowd(winner);

                // A second, different loss line
                yield return Line(false, "vo_lose_lines", LossFilters[Random.Range(0, LossFilters.Length)], "vo_lose_lines", "blown it");
                yield return Line(true, "ann_defeat", "Mission failed", "ann_defeat", null);
            }
            yield return WaitVoices();
            yield return new WaitForSeconds(0.25f);
            // endings_v1: a last look at the ruin (the camera pushes in) until 15-20 s after the fort fell, pause excluded
            float held = 0f;
            while (!released && OpenZEnding.Running && OpenZEnding.RealSinceFall < (won ? MinTotalVictory : MinTotalDefeat) && held < HoldCap)
            { if (Time.timeScale > 0f) held += Time.unscaledDeltaTime; yield return null; }
            Release("sequence done");
        }

        /// <summary>One voice line after the previous one has finished (+ Gap). rachel = announcer queue, else Alan (end channel).</summary>
        IEnumerator Line(bool rachel, string id, string filter, string fallbackId, string fallbackFilter)
        {
            if (released) yield break;                                                        // skipped: the screen is up, no more lines
            yield return WaitVoices();
            string use = id, f = filter;
            if (!AudioDirector.Has(use)) { use = fallbackId; f = fallbackFilter; }
            if (use == null || !AudioDirector.Has(use)) yield break;
            if (rachel)
            {   // endgame_ui_v1: the crowd never talks over Rachel: no new cheer from here, the playing ones end first
                OpenZCelebrate.HoldForRachel = true;
                float c0 = Time.time;
                while (OpenZCelebrate.Busy && Time.time - c0 < CrowdWait) yield return null;
            }
            yield return new WaitForSeconds(Gap);
            if (released) { OpenZCelebrate.HoldForRachel = false; yield break; }
            allowId = use;                                                                   // fx_v2 CHECK: MutesVoice lets this one through
            if (rachel) AudioDirector.Announce(use, f); else AudioDirector.Say(use, f);          // endings_v1: Rachel lines take a filter too
            // let it start (the Rachel queue plays it on the next UpdateChannels)
            float s = Time.time;
            while (!AudioDirector.VoiceBusy && Time.time - s < 0.5f) yield return null;
            if (rachel) StartCoroutine(CrowdAfterRachel());                                  // endgame_ui_v1
        }

        /// <summary>endgame_ui_v1: the crowd may cheer again 0.2 s after Rachel's line has ended.</summary>
        IEnumerator CrowdAfterRachel()
        {
            float s = Time.time;
            while (AudioDirector.VoiceBusy && Time.time - s < 8f) yield return null;
            yield return new WaitForSeconds(0.2f);
            if (!released) OpenZCelebrate.HoldForRachel = false;
        }

        IEnumerator WaitVoices()
        {
            float s = Time.time;
            while (AudioDirector.VoiceBusy && Time.time - s < LineTimeout) yield return null;
        }

        /// <summary>Play-mode check (README): every fort part of the other team (or ours with enemy false) falls the way the gate
        /// battery's "fort_falls" stage kills it (GateBattery.Kill), so the real chain runs: RulesView -> strike -> nuke,
        /// TeamEliminated, GameOver -> this sequence -> end screen. an editor script: OpenZ.OpenZVictory.DebugFortFalls();</summary>
        public static int DebugFortFalls(bool enemy = true)
        {
            var g = ZGame.I; if (!g || g.World == null) return 0;
            var W = g.World; int n = 0;
            foreach (var o in new List<ZObject>(W.Objects))
            {
                if (o == null || !o.IsFort || o.Destroyed) continue;
                if (enemy ? (o.Owner == g.player || o.Owner == Team.Neutral) : o.Owner != g.player) continue;
                o.DamageHealth(o.Health + 1); W.UpdateObjectHealth(o, -1); n++;
            }
            Debug.Log($"[OpenZ] DebugFortFalls: {n} {(enemy ? "enemy" : "own")} fort part(s) destroyed");
            return n;
        }

        /// <summary>Winner robots (alive, on foot, standing) cheer, desynced; the ones on screen also fire into the sky (max 14).</summary>
        IEnumerator ClearSky(Team team,float at)
        {
            while(!released && Time.time<at+6.71f)yield return null;
            var cam=Camera.main;
            if(released || !cam || !game || !OpenZEnding.Running || OpenZEndScreen.AnyShown)yield break;
            int n=0;
            foreach(var cheer in cheers)
            {
                if(!cheer || !cheer.gameObject.activeInHierarchy)continue;
                var bot=cheer.GetComponent<UnitView>();
                if(!bot || bot.Dying || bot.Obj==null || bot.Obj.Owner!=team)continue;
                var p=cam.WorldToViewportPoint(bot.transform.position+Vector3.up*1.1f);
                if(p.z<=0 || p.x<.01f || p.x>.99f || p.y<.03f || p.y>.98f)continue;
                if(cheer.HandUp())n++;
            }
            #if UNITY_EDITOR
            Debug.Log($"[OpenZ] Raised hands after the fire {n}, age {Time.time-at:F2}");
            #endif
        }

        void StartCheer(Team team)
        {
            var cam = Camera.main; int shooters = 0;
            foreach (var kv in game.Views)
            {
                var v = kv.Value; if (!v || !v.isActiveAndEnabled) continue;
                var o = v.Obj; if (o == null || o.Kind != ZKind.Robot || o.Owner != team || o.Destroyed || v.Dying || o.IsEvilZod || o.KillAt >= 0) continue;
                bool onScreen = false;
                if (cam) { var vp = cam.WorldToViewportPoint(v.transform.position); onScreen = vp.z > 0f && vp.x > -0.05f && vp.x < 1.05f && vp.y > -0.05f && vp.y < 1.05f; }
                var c = v.GetComponent<OpenZCheer>(); if (!c) c = v.gameObject.AddComponent<OpenZCheer>();


                c.Begin(v, false, o.Id);
                if (onScreen) shooters++;
                cheers.Add(c);
            }
            Debug.Log($"[OpenZ] end sequence: {cheers.Count} {team} robots cheer ({shooters} on camera)");
        }
        void StartCrowd(Team team)
        {

            var crowd = new List<UnitView>();
            int rifleCount=0; var cam=Camera.main;
            foreach (var c in cheers)
            {
                if (!c) continue;
                var bot=c.GetComponent<UnitView>(); if (!bot || bot.Dying || !bot.isActiveAndEnabled) continue;
                crowd.Add(bot);
                if (!cam || rifleCount>=14) continue;
                var vp=cam.WorldToViewportPoint(bot.transform.position);
                if (vp.z<=0 || vp.x<0 || vp.x>1 || vp.y<0 || vp.y>1) continue;
                if (c.FireSalute()) rifleCount++;
            }
            OpenZCelebrate.Begin(game, team, crowd);
        }
    }
}
