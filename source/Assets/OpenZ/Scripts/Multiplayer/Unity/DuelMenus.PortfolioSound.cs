// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        enum PortfolioSound { Spin, ReelTick, ReelStop, Hold, Release }

        readonly Dictionary<PortfolioSound, AudioClip> portfolioSounds = new();
        AudioSource portfolioSoundSource;

        void PlayPortfolioSound(PortfolioSound sound)
        {
            if (page != Page.Portfolio || portfolioPage != PortfolioPage.Draw || portfolioMinimapMaximized)
                return;
            float gain = OzAudio.EffectsLin(PlayerPrefs.GetFloat("oz_vol_effects", .5f));
            if (gain <= 0f) return;

            if (!portfolioSounds.TryGetValue(sound, out var clip))
                portfolioSounds[sound] = clip = CreatePortfolioSound(sound);
            if (!portfolioSoundSource)
            {
                portfolioSoundSource = gameObject.AddComponent<AudioSource>();
                portfolioSoundSource.playOnAwake = false;
                portfolioSoundSource.spatialBlend = 0f;
                portfolioSoundSource.ignoreListenerPause = true;
            }
            portfolioSoundSource.PlayOneShot(clip, .45f * gain);
        }

        static AudioClip CreatePortfolioSound(PortfolioSound sound)
        {
            const int sampleRate = 24000;
            var samples = new float[sound switch
            {
                PortfolioSound.Spin => 6720,
                PortfolioSound.ReelTick => 960,
                PortfolioSound.ReelStop => 4320,
                _ => 2400
            }];
            var noise = new System.Random((int)sound);

            // Layer short mechanical strikes with pitched metal resonances.
            void Strike(double start, double duration, double pitch, double level, double grit)
            {
                int first = (int)(start * sampleRate);
                int count = Math.Min((int)(duration * sampleRate), samples.Length - first);
                for (int i = 0; i < count; i++)
                {
                    double time = (double)i / sampleRate;
                    double progress = (double)i / count;
                    double envelope = Math.Min(time / .002, 1) * Math.Exp(-5 * progress) * (1 - progress);
                    double phase = 2 * Math.PI * pitch * time;
                    double tone = .65 * Math.Sin(phase) + .35 * Math.Sin(2.76 * phase);
                    double impact = (2 * noise.NextDouble() - 1) * Math.Exp(-80 * time);
                    samples[first + i] += (float)(level * envelope * ((1 - grit) * tone + grit * impact));
                }
            }

            switch (sound)
            {
                case PortfolioSound.Spin:
                    Strike(0, .08, 180, .75, .55);
                    Strike(.035, .12, 440, .55, .15);
                    Strike(.085, .13, 554, .48, .12);
                    Strike(.14, .14, 659, .45, .10);
                    break;
                case PortfolioSound.ReelTick:
                    Strike(0, .04, 755, .24, .60);
                    break;
                case PortfolioSound.ReelStop:
                    Strike(0, .08, 160, .80, .50);
                    Strike(.012, .168, 980, .43, .12);
                    break;
                case PortfolioSound.Hold:
                    Strike(0, .055, 400, .58, .48);
                    Strike(.026, .074, 1150, .48, .18);
                    break;
                case PortfolioSound.Release:
                    Strike(0, .05, 700, .49, .42);
                    Strike(.024, .065, 310, .55, .45);
                    break;
            }

            var clip = AudioClip.Create("Portfolio " + sound, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
