using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzL01Film
    {
        const string Sfx = "OpenZ/Audio/Sfx/", Shuttle = "OpenZ/Audio/Shuttle/", Landing = "OpenZ/L10Cut/Sfx/";
        static readonly (float time, string res, float level, float pitch)[] Cues =
        {
            // Align broad peaks, not the file heads, with the ridge and braking pass.
            (1.27f, Sfx + "demo-flyby-whoosh", 0.44f, 0.97f),
            (3.15f, Landing + "l10_stall_alarm", 0.32f, 1.05f),
            (3.95f, Shuttle + "shuttle_flip_whoosh", 0.32f, 0.93f),
            (4.72f, Shuttle + "shuttle_spool_up", 0.33f, 1.03f),
            (Impact, Landing + "l10_crash_impact", 0.82f, 0.83f),
            (Impact + 0.02f, Landing + "l10_crash_skid", 0.46f, 1.07f),
            // FlightTime maps the two lighter contacts to 7.361 and 7.607 seconds.
            (7.361f, Shuttle + "shuttle_landing", 0.33f, 1.24f),
            (7.607f, Shuttle + "shuttle_skid_scrape", 0.33f, 1.08f),
            (Door, Shuttle + "shuttle_door_open", 0.21f, 1.36f),
            (9.74f, Sfx + "sd_step_robot_concrete_04", .27f, .84f),
            (10.29f, Sfx + "sd_step_robot_concrete_06", .31f, .96f),
            (10.62f, Sfx + "sd_step_robot_concrete_02", .29f, .88f),
            (10.87f, Sfx + "sd_step_robot_concrete_01", .37f, .93f),
            (11.24f, Sfx + "sd_step_robot_concrete_05", .33f, .90f),
            (11.65f, Sfx + "sd_step_robot_sand_01", .33f, 1.07f),
            (11.67f, Sfx + "Foley/sd_can_clatter_a",.25f,1.08f),
            (11.79f, Sfx + "Foley/sd_can_clink_b",.18f,.96f),
            (12.07f, Sfx + "Foley/sd_can_clatter_c",.20f,1.15f),
            (12.34f, Sfx + "Foley/sd_can_clink_a",.22f,1.02f),
            (12.96f, Sfx + "Foley/sd_can_clatter_d",.125f,.87f),
            (13.14f, Sfx + "Foley/sd_can_clink_b",.145f,.92f),
            (13.78f, Sfx + "Foley/sd_can_clatter_b",.265f,.95f),
            (14.02f, Sfx + "Foley/sd_can_clink_a",.19f,.87f),
            (11.85f, Sfx + "sd_step_robot_concrete_07", .30f, .95f),
            (12.20f, Sfx + "sd_step_robot_sand_04", .37f, .96f),
            (12.45f, Sfx + "sd_step_robot_sand_03", .39f, .89f),
            (12.74f, Sfx + "sd_step_robot_sand_02", .36f, 1.03f),
            (12.90f, Sfx + "SoundV3/s3_servo_tick_a", .33f, .83f),
            (13.11f, Sfx + "sd_step_robot_sand_05", .38f, .95f),
            (13.19f, Sfx + "SoundV3/s3_servo_tick_b", .34f, .88f),
            (13.48f, Sfx + "SoundV3/s3_servo_tick_a", .28f, .94f),
            (13.66f, Sfx + "sd_step_robot_sand_07", .31f, .99f),
            (Lounge, Sfx + "Foley/sd_sunbed_creak_a", .38f, .98f),
            (Lounge + 0.06f, "OpenZ/Zod/Sfx/zod_win_02_can_open", .44f, 1.01f),
            (Lounge + 0.35f, Sfx + "Foley/sd_can_glug_a", .30f, .97f),
            (18.94f, Sfx + "Foley/sd_neck_servo_b", .19f, .96f),
            // The metal double beat belongs to the reveal, not to the subsequent hit.
            (Burst - .535f, "OpenZ/Zod/Bike/Rack66", .66f, 1f),
            (Order-.18f, Sfx + "sd_body_whoosh_c", .30f, 1.06f),
            (PullBack-.12f, Sfx + "demo-flyby-whoosh", .30f, 1.19f),
            (Burst, Sfx + "EvilZod/evilzod_shot_3", .53f, 1f),
            (Burst+.036f, Sfx + "sd_sandbag_burst_a", .62f, .96f),
            (Burst + 0.08f, Sfx + "Foley/sd_sunbed_creak_b", .16f, 1.05f),
            (Burst + 0.16f, Sfx + "Foley/sd_sunbed_creak_a", .18f, 1.04f),
            // Two cans hitting the sand and their lighter second contacts. Cues use the camp clock.
            (41.50f-Prologue-ReplyDelay, Sfx + "Foley/sd_can_clatter_c", .20f, 1.06f),
            (41.69f-Prologue-ReplyDelay, Sfx + "Foley/sd_can_clatter_b", .185f, .93f),
            (41.79f-Prologue-ReplyDelay, Sfx + "Foley/sd_can_clink_a", .078f, 1.12f),
            (42.00f-Prologue-ReplyDelay, Sfx + "Foley/sd_can_clink_b", .071f, .97f)
        };
                                                                            
                                                                              
        static float FlightScoreGain
        {
            get
            {
                if (!AudioDirector.MusicEnabled) return 0f;
                var ad = AudioDirector.I;
                if (!ad) return .5f;
                return ad.music ? ad.VoiceBusLinear("Music") : 0f;
            }
        }

        void RedSound(float previous)
        {
            float baseMusic = FlightScoreGain;
            // The score is already ducked against all ten takes. Carry the
            // surf riff through the pass, then let the landing report cut it off.
            float descent = 1f-Ease(5.85f,6.41f,now);
            float bed = Mathf.Lerp(.68f,.82f,descent) + .13f * Ease(2.5f,3.8f,now)*descent;
            arrivalScore.volume = Mathf.Clamp01(baseMusic*bed);
            approach.volume = WorldBus*Mathf.Lerp(.48f,.78f,Ease(2.94f,3.8f,now));
            if (previous <= 0f && Clock > 0f)
            {
                approach.Play();
                arrivalScore.Play();
            }
        }
        AudioSource[] cues;
        static float WorldBus => CombatAudio.I ? CombatAudio.I.volume * CombatAudio.BusGain(CombatAudio.Bus.World) : 0.55f;

        AudioSource Source(string res, float pitch, bool loop = false)
        {
            var c = Need<AudioClip>(res);
            if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.loop = loop; src.spatialBlend = 0f;
            src.bypassReverbZones = true; src.ignoreListenerPause = false;
            src.clip = c; src.pitch = pitch;
            return src;
        }
        void BuildSound()
        {
            arrivalScore = Source("OpenZ/Audio/Music/oz_01_red_score", 1f);
            approach = Source(Sfx+"oz_01_red_approach",1f);
            cues = new AudioSource[Cues.Length];
            for (int i = 0; i < cues.Length; i++) cues[i] = Source(Cues[i].res, Cues[i].pitch);
        }

        void AudioBeat()
        {
            for (int i = 0; i < cues.Length; i++)
            {
                var cue = Cues[i];
                // Keep a deliberate beat of silence before the General's first word.
                if (cue.time == Burst && now > Burst && cues[i].isPlaying)
                {
                    float tail = 1f - Ease(Burst + .28f,Burst + .43f,now + CampExtra);
                    cues[i].volume = Mathf.Clamp01(cue.level * WorldBus * tail);
                    if (tail == 0f) cues[i].Stop();
                }
                if (!Crossed(cue.time)) continue;
                cues[i].volume = Mathf.Clamp01(cue.level * WorldBus);
                // The kit's latch peak is at 1.52 s. Trim the leading hiss to put the clunk at Exit.
                if (cue.time == Door) cues[i].time = 0.46f;
                cues[i].Play();
            }
        }

        void SandBurst()
        {
            Vector3 at = chairs + Vector3.back * 0.50f;
            at.y = Ground(at) + 0.04f;
            if (OpenZFxPlayer.I) OpenZFxPlayer.I.Dust(at, 0.52f);
            if (!DustTrails.Active) return;
            // Keep the column between the chairs. The plume rises above the cans and disperses
            // before the commander's next line, without disturbing gameplay or leaving a crater.
            Color sand = OpenZFxCatalog.M12Dust.color;
            for (int n = 0; n < 23; n++)
            {
                float a = n * 2.399963f;
                float radius = 0.28f + (n % 5) * 0.16f;
                var velocity = new Vector3(Mathf.Sin(a) * radius, 1.25f + n % 7 * 0.56f, Mathf.Cos(a) * radius);
                DustTrails.I.Emit(at, velocity, 0.21f + n % 4 * 0.07f, 0.49f + n % 6 * 0.069f, 0.73f, sand);
            }
        }
    }
}
