using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    // One visual take. The gameplay clock and the actual playable characters are never animated by this component.
    [DefaultExecutionOrder(220)]
    public sealed partial class OzL01Film : MonoBehaviour
    {
        public const float Impact = 6.35f, Stop = 8.25f, Door = 8.4f, Exit = 9.18f, Lounge = 14.10f;
        public const float ReportAt = Stop + .05f;
        public const float CampAt = 14.90f;
        float[] jaw;
        public float CampMouth { get; private set; }
        // Measure the imported mono track once at 60 Hz. Jaws stop in pauses even with sound muted.
        public void ReadPerformance(AudioClip clip)
        {
            int stride = Mathf.Max(1, clip.frequency / 60);
            int count = clip.samples / stride;
            var data = new float[clip.samples];
            if (clip.channels != 1 || !clip.GetData(data, 0)) throw new InvalidOperationException("L01 voice data missing");
            jaw = new float[count];
            for (int i = 0; i < count; ++i)
            {
                float e = 0f;
                for (int j = 0; j < stride; ++j) { float sample = data[i * stride + j]; e += sample * sample; }
                float db = 10f * Mathf.Log10(e / stride + 1e-10f);
                float target = Mathf.InverseLerp(-40f, -13f, db);
                jaw[i] = Mathf.Lerp(i == 0 ? 0 : jaw[i-1], target * target, .58f);
            }
        }
        public const float Signal = 21.75f, Burst = 22.34f, Order = 28.84f, PullBack = 31.55f, Duration = 33.65f;

        public const float Prologue = RedLead, ReplyDelay = 3.75f;
        public const float FullDuration = Duration + Prologue + ReplyDelay;
        public float CampExtra { get; private set; }
        public float Clock => redFilm ? elapsedFilm : now;
        float elapsedFilm;
        bool redFilm, drawCamp;
        internal ZodComms Overlay;

        // The performance clock always advances. Only the previously authored
        // blocking track is stretched for Alan's double take.
        void RenderCampAfterPose()
        {
            if (!redFilm || !drawCamp || released) return;
            drawCamp = false;
            RenderRedTour();
            // Dip only the inset across the time jump. Leave its frame, the
            // voice meter and the landscape running through the transition.
            float iris = 1f - Ease(Lounge-.36f, Lounge-.03f, now)
                            + Ease(Lounge+.03f, Lounge+.43f, now);
            Overlay?.CampTransmission(CampFeed, CampOpacity, CampMouth, iris);
        }
        public string Caption { get; private set; }
        public string Speaker { get; private set; }
        public bool NewCue { get; private set; }
        public float CueRemaining { get; private set; }
        static readonly (float start, float end, string speaker, string text)[] Lines = {
            (-7.02f, -1.15f, "ALAN", "Oh no. The desert planet again? I hate sand. It gets everywhere."),
            (-1.05f, 3f, "BRAD", "Relax. It's gonna be a nice little holiday for us!"),
            (ReportAt, ReportAt + 2.48f, "COMPUTER", "Landing sixty percent successful."),
            (11.06f, 13.56f, "ALAN", "I told you I should've been driving."),
            (CampAt, 19.22f, "ALAN", "Brad, before you crack another Rocket Fuel, what's the mission again?"),
            (19.34f, 21.60f, "BRAD", "My memory's a little hazy."),
            (22.651f, 22.835f, "ALAN", "Zod?! I mean, sir! General, sir!"),
            (22.84f, 26.11f, "GENERAL ZOD", "I hope that refreshes your memory."),
            (26.24f, 28.66f, "GENERAL ZOD", "Now get your lard asses in gear!"),
            (Order, 31.53f, "GENERAL ZOD", "Capture the flags and crush that enemy fort!")
        };

        ZGame game;
        ZodFlyover shot;
        Vector3 pad, chairs;
        float heading;
        float now, last = -1;
        bool released;
        public bool Crossed(float at) => last < at && now >= at;
        static float U(float a, float b, float t) => Mathf.InverseLerp(a, b, t);
        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, U(a, b, t));
        float Ground(Vector3 p) => game.GroundY(p.x, p.z);
        static T Need<T>(string res) where T : UnityEngine.Object
        {
            var obj = Resources.Load<T>(res);
            if (!obj) throw new InvalidOperationException("Missing briefing asset " + res);
            return obj;
        }

        public bool Build(ZGame level, RtsCamera rig)
        {
            game = level;
            try
            {
                var playable = game.World.PlayableShuttle;
                bool red = playable != null && !playable.Destroyed && playable.Owner == Team.Red;
                pad = red ? game.CenterWorldSmooth(playable) : new Vector3(81, 0, -139);
                pad.y = Ground(pad);
                heading = red ? Mathf.DeltaAngle(0f, playable.ShuttleHeadingDeg + 90f) : 0f;
                chairs = new Vector3(85.2f, 0, -151.8f);
                chairs.y = Ground(chairs);
                redFilm = true;
                BuildShip();
                BuildRedOrbit(rig);
                FlightExposure();
                BuildActors();
                BuildGeneral();
                bounceKey = FlightLight("Sand bounce", new Color(1f, .85f, .69f));
                skyEdge = FlightLight("Dusk rim", new Color(.73f, .83f, 1f));
                BuildCans();
                BuildLandingSet();
                BuildSound();
                MaskCast();
                var day = FindFirstObjectByType<DayNight>();
                if (day) day.Apply(day.timeOfDay);
                shot = new ZodFlyover(rig, game);
                shot.BeginHoliday();
                BuildRedTour();
                now = last = -Prologue;
                Show(-Prologue, 0f);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }
        }

        void ReadLines()
        {
            string before = Caption;
            Speaker = Caption = null; CueRemaining = 0f;
            foreach (var line in Lines)
            {
                if (now < line.start || now >= line.end) continue;
                Caption = line.text; Speaker = line.speaker; CueRemaining = line.end - now;
                break;
            }
            NewCue = Caption != null && Caption != before;
        }

        public void Show(float t, float dt)
        {
            last = now;
            float previous = elapsedFilm;
            elapsedFilm = Mathf.Max(0, t + Prologue);
            CampExtra = ReplyDelay * U(22.65f, 22.84f + ReplyDelay, t);
            now = t - CampExtra;
            ReadLines();
            float frame = elapsedFilm * 60f;
            int k = Mathf.FloorToInt(frame);
            CampMouth = jaw != null && k >= 0 && k + 1 < jaw.Length ? Mathf.Lerp(jaw[k], jaw[k+1], frame-k) : 0f;
            // The gameplay lounger kit can finish building a few frames after the scene loads.
            if (now < PullBack && (Crossed(0.1f) || Crossed(0.5f) || Crossed(1.5f) || Crossed(4f) || Crossed(8f) || Crossed(11f) || Crossed(14f) || Crossed(21f))) MaskCast();
            RedSound(previous);
            if (now < 0f)
            {
                if (Crossed(-6.96f) || Crossed(-4f) || Crossed(-1f)) MaskCast();
                ShowRedOrbit();
                return;
            }
            Flight(dt);
            Action();
            TickGeneral();
            DressLanding();
            AudioBeat();
            FrameShot();
            FollowCans();
            PrepareRedTour();
            drawCamp = true;
        }

        Light bounceKey, skyEdge;
        int dustStep = -1;
        void DressLanding()
        {
            // Warm return off the sand beneath the cast, cool rim on the far shoulder.
            Vector3 at = now < Door ? ship.position : now < Lounge ? pad + Vector3.back * 5.2f : chairs;
            float exposure = now < Door ? 0.65f : 1f;
            if (now >= PullBack) exposure = 0f;
            bounceKey.transform.position = at + new Vector3(-2.6f,3.8f,-3.3f);
            skyEdge.transform.position = at + new Vector3(2.4f,3.4f,1.9f);
            bounceKey.intensity = 20.5f * exposure;
            skyEdge.intensity = 12.5f * exposure;
            if (now < Impact || now > Stop || !DustTrails.Active) return;
            if (Crossed(Impact) || Crossed(7.36f))
            {
                // A short spreading fan from the landing feet. Leave the lens side of the hull readable.
                float scale = now < Impact+.2f ? 1f : .52f;
                for (int j=0;j<20;j++)
                {
                    float angle = j * Mathf.PI * .1f;
                    Vector3 dir = ship.right * Mathf.Cos(angle) + ship.forward * Mathf.Sin(angle);
                    Vector3 origin = ship.position + dir*1.86f;
                    origin.y = Ground(origin)+.11f;
                    float speedUp = 1.36f + .46f*(j%4);
                    DustTrails.I.Emit(origin, (dir*(2.5f+(j%3)*1.12f) + Vector3.up*speedUp)*scale,
                        .62f+(j%3)*.17f,1.31f*scale,.5f,OpenZFxCatalog.M12Dust.color);
                }
            }
            float clock = FlightTime(now);
            int k = Mathf.FloorToInt((now-Impact)*15f);
            if (k == dustStep) return;
            dustStep = k;
            // Keep the nose and the leeward side visible. Work in a local pair of tracks.
            float energy = 1f - Ease(Impact+.14f, Stop, clock);
            float speed = Mathf.Clamp01((FlightTime(now+.02f)-FlightTime(now-.02f))*25f);
            for (int i = 0; i < 6; ++i)
            {
                float side = i%2 == 0 ? 1f : -1f;
                float phase = Mathf.Repeat((k*6+i)*.618034f, 1f);
                var p = ship.position + ship.right * (side*(1.72f+phase*.6f)) - ship.forward*(.65f + phase);
                p.y = Ground(p)+.1f;
                Color sand = Color.Lerp(OpenZFxCatalog.M12Dust.color, new Color(.95f,.61f,.32f),.30f);
                Vector3 v = ship.right*(side*(1.7f+phase*2f)) + Vector3.up*(1.1f+2.4f*phase) - ship.forward*(1.8f+phase*2f);
                DustTrails.I.Emit(p,v*(.32f+speed*.68f)*energy, .53f+phase*.57f,1.04f+phase*.48f,.57f*energy,sand);
            }
        }

        // L01 has an independent visual cast so the no-shuttle option can still play the film.
        // Leave gameplay actors enabled. Only suppress their renderers until the camera pulls back.
        HashSet<Renderer> hidden;
        void Hide(Transform t)
        {
            if (!t) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                if (r && !r.forceRenderingOff) { (hidden ??= new HashSet<Renderer>()).Add(r); r.forceRenderingOff = true; }
        }
        void MaskCast()
        {
            foreach (var o in game.World.Objects)
            {
                if (o == null || o.IsGeneralBike || o.Owner != Team.Red || (!o.IsHero && !o.IsRobot && o != game.World.PlayableShuttle)) continue;
                if (!game.Views.TryGetValue(o.Id, out var v) || !v) continue;
                Hide(v.transform);
                if (v.Antic != null) v.Antic.HideHolidayProps(Hide);
            }
        }
        void Reveal()
        {
            if(hidden==null) return;
            foreach (var r in hidden) if (r) r.forceRenderingOff = false;
            hidden.Clear();
        }
        public void Release()
        {
            if (released) return;
            released = true;
            Reveal();
            if (redFilm)
            {
                drawCamp = false;
                ReleaseLandingSet();
                ReleaseRedTour();
                ReleaseRedOrbit();
                Overlay?.HideCampTransmission();
                Overlay?.HidePositionReport();
                Overlay = null;
            }
            ReleaseOrbit();
            shot?.EndHoliday();
            jets?.Dispose();
            gameObject.SetActive(false);
        }
        void OnDestroy() { if (!released) Release(); }
    }

    public sealed partial class AnticRun
    {
        internal void HideHolidayProps(Action<Transform> hide)
        {
            if (Kind != AnticKind.Sunbed) return;
            hide(bed); hide(parasol); hide(can);
        }
    }
}
