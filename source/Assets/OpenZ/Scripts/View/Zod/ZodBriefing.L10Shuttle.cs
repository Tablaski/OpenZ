// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall", red side: Alan and Brad hold the mission-start briefing from inside the crashing shuttle.
// A line with "host": "shuttle" (zod_brief_L10, built by OzL10Briefing) on level 10 is held this way (the pattern of the level 16 / 18 hosts):
//  - StartPerf calls ShuttleHostBegin after the two other hosts' rules: the opening on the soldiers' backs and the cut to Alan are not played,
//    the commander is not in any picture (the stage's own camera rests: ZodStage.LoungerFeed with a camera that draws nothing), the window
//    shows the DEATH CAM insert (OzL10BriefingStage.CamFeed: the rendered cabin of the intro's shuttle; NO SIGNAL while the video is missing),
//    eyebrow LIVE FEED, channel SHUTTLE · CAM 01, and the plate / letterbox label is the speaker of the cue (ALAN, BRAD, COMPUTER).
//  - The stage breaks the window up on the intercept (5.73 s) and folds it (6.10 s) while the line goes on: the ship's computer and Brad speak under the
//    letterbox only. The window's usual close static at the end of the line is then not played again (it closed with its own).
//  - Every other line, and every other level, runs exactly as before: ShuttleHostBegin answers false.
// WRITTEN BY READING ONLY: compiled off-line against the project's code, never run in the engine. Remove this line once it runs.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodBriefing
    {
        /// <summary>Play check: lines held by the shuttle this session.</summary>
        public static int ShuttleHostLines { get; private set; }
        /// <summary>The window's opening of the shuttle line (s between the window opening and the first word).</summary>
        public static float L10Preroll { get; private set; } = OzL10Briefing.RedOpen;
        Perf l10Perf; bool l10WindowGone; Camera l10BlankCam;

        /// <summary>StartPerf: the shuttle holds this line (level 10's red briefing). False = not such a line (the caller goes on as before).</summary>
        bool ShuttleHostBegin(Kind kind, Perf p)
        {
            if (kind != Kind.Briefing || mode != Mode.Level || p?.line == null || p.line.host != OzL10Briefing.ShuttleHost || !game || !OzWinter.Is(game.level)) return false;
            l10Perf = p; l10WindowGone = false; L10Preroll = p.preroll;
            OzL10BriefingStage.Ensure();
            if (stage)
            {
                if (!l10BlankCam)
                {   // draws nothing: the commander's studio camera rests while the window shows the cabin video (one picture, one camera)
                    var go = new GameObject("L10BlankFeedCam"); go.transform.SetParent(transform, false); go.transform.position = new Vector3(0f, -500f, 0f);
                    l10BlankCam = go.AddComponent<Camera>();
                    l10BlankCam.enabled = false; l10BlankCam.cullingMask = 0; l10BlankCam.clearFlags = CameraClearFlags.SolidColor; l10BlankCam.backgroundColor = Color.black;
                    l10BlankCam.depth = -100f; l10BlankCam.useOcclusionCulling = false; l10BlankCam.allowHDR = false; l10BlankCam.allowMSAA = false; l10BlankCam.farClipPlane = 1f;
                }
                stage.LoungerFeed(l10BlankCam);
            }
            ZodComms.Host = OzL10Briefing.RedSpeakers[0]; comms?.ApplyRank();
            ShuttleHostLines++;
            Debug.Log($"[ZodCameo] {p.id}: held by Alan and Brad in the shuttle (DEATH CAM {(OzL10BriefingStage.CamFeed ? "video" : "NO SIGNAL: Resources/" + OzL10Briefing.DeathCamRes + " missing")}), preroll {p.preroll:F2} s");
            return true;
        }

        /// <summary>StartPerf: the window's look for the shuttle line (the eyebrow and the channel), every other line's layout unchanged.</summary>
        ZodLayout ShuttleLayout(Perf p, ZodLayout l)
        {
            if (p == null || p != l10Perf) return l;
            l.eyebrow = "LIVE FEED"; l.channel = "SHUTTLE · CAM 01";
            return l;
        }

        /// <summary>StartPerf: the window's picture: the DEATH CAM for the shuttle line (null = NO SIGNAL), every other line's feed unchanged.</summary>
        Texture ShuttleFeed(Perf p, Texture feed) => p != null && p == l10Perf ? (Texture)OzL10BriefingStage.CamFeed : feed;

        /// <summary>TickPerf at the line's end: the shuttle's window has already closed with its own static.</summary>
        bool ShuttleWindowGone(Perf p) => p != null && p == l10Perf && l10WindowGone;

        // ------------------------------------------------------------------------------------------------ the stage's side (OzL10BriefingStage)
        /// <summary>The shuttle line's clock: seconds on the voice clip (negative while the window opens), +infinity while it closes, NaN = no such line.</summary>
        public static float L10LineClock => I && I.perf != null && I.perf == I.l10Perf ? (I.perf.done ? float.PositiveInfinity : I.perf.t) : float.NaN;
        /// <summary>The shuttle line is being skipped (its fade-out runs): the window's own sounds stop with the voice.</summary>
        public static bool L10Skipping => I && I.perf != null && I.perf == I.l10Perf && I.perf.fadeSpeed > 0f;
        /// <summary>The briefing is paused (the window, the video and the stage stand still).</summary>
        public static bool L10Paused => I && I.Paused;
        /// <summary>The voice's linear gain (the window's sounds sit at a dB offset under it).</summary>
        public static float L10VoiceGain => I ? I.VoiceGain() : 0.8f;

        /// <summary>The intercept: the transmission breaks up (tear bands, colour split, static).</summary>
        public static void L10Burst()
        {
            if (!I || I.comms == null || I.l10Perf == null || I.l10WindowGone) return;
            I.comms.Glitch(1.3f, 0.45f);
            I.PlayStatic(I.staticMid, "burst", I.staticMidDb + 3f);
            OzSoundLog.Add("L10R", "l10_intercept_burst", "comms_static_burst", "PLAY 2D window (the intercept)");
        }

        /// <summary>The intercept's end: the window folds (its close static once) while the line goes on under the letterbox.</summary>
        public static void L10CloseWindow()
        {
            if (!I || I.comms == null || I.l10Perf == null || I.l10WindowGone) return;
            I.l10WindowGone = true;
            I.comms.Close();
            I.PlayStatic(I.staticEdge, "close", I.staticEdgeDb);
            OzSoundLog.Add("L10R", "l10_window_close", "comms_static_close", "PLAY 2D window (folds after the intercept)");
        }

        /// <summary>The speaker on the plate and the letterbox label (ALAN / BRAD / COMPUTER).</summary>
        public static void L10Speaker(string who)
        {
            if (!I || I.l10Perf == null || string.IsNullOrEmpty(who)) return;
            // round 4 (critic: the window's plate stayed ALAN while Brad spoke): ApplyRank sets the letterbox and subtitle labels only; the
            // window's own name plate (ZodComms.NameLabel, written once when the window opens) is set here as well
            I.comms?.NameLabel?.Set(who);
            if (ZodComms.Host == who) return;
            ZodComms.Host = who; I.comms?.ApplyRank();
        }

        /// <summary>The stage let go of the briefing (hand-back, skip, scene end): the studio's picture and the commander's plate back.</summary>
        public static void L10Release()
        {
            if (!I || I.l10Perf == null) return;
            if (I.stage) I.stage.LoungerFeed(null);
            I.l10Perf = null;
            BoysHostEnd();
        }
    }
}
