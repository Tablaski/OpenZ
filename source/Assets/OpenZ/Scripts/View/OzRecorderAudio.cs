// OpenZ 1.7. This is a read-only filter on the game's active AudioListener.
// No device input, audio loopback, secondary listener or offline mixer.
using System;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    [AddComponentMenu("")]
    public sealed class OzRecorderAudio : MonoBehaviour
    {
        public const int SampleRate = 48000;
        public static int InputRate { get; private set; }
        public static bool Active { get; private set; }
        public static long Frames => Interlocked.Read(ref frames);
        public static string Error => Volatile.Read(ref error);
        public static long SilentBlocks => Interlocked.Read(ref silentBlocks);
        public static bool ProofLive { get; private set; }

        static long frames, silentBlocks;
        static string error;
        static bool wasBackground;
        static OzRecorderAudio owner;
        static bool reconfigure;
        static double retry;
        AudioListener listener;
        Stereo mix;
        int inFlight;


                                                                               
                                                                                  
        public static void Begin()
        {
            if (Active) return;
            Interlocked.Exchange(ref frames, 0);
            Interlocked.Exchange(ref silentBlocks, 0);
            Volatile.Write(ref error, null);
            wasBackground = Application.runInBackground;
            if (!wasBackground) Application.runInBackground = true;
            Active = true;
            reconfigure = true;
            retry = 0;
            SceneManager.sceneLoaded += Loaded;
            AudioSettings.OnAudioConfigurationChanged += Changed;
            Application.quitting += End;
            try { UpdateTap(); }
            catch { End(); throw; }
        }

        static void Loaded(Scene scene, LoadSceneMode mode) { retry = 0; UpdateTap(); }
        static void Changed(bool deviceChanged) { reconfigure = true; }

        // CombatAudio replaces the map camera's listener after the scene loads.
        // Transfer synchronously so even its first mastered audio is recorded.
        internal static void BeforeRigChange()
        {
            if (!Active) return;
            Detach();
            retry = 0;
        }

        public static void UpdateTap()
        {
            if (!Active) return;
            if (reconfigure)
            {
                reconfigure = false;
                Detach();
                InputRate = AudioSettings.outputSampleRate;
                retry = 0;
            }
            if (owner && owner.isActiveAndEnabled && owner.listener && owner.listener.isActiveAndEnabled)
            {
                return;
            }
            if (!ReferenceEquals(owner, null)) Detach();
            if (Time.realtimeSinceStartupAsDouble < retry) return;
            retry = Time.realtimeSinceStartupAsDouble + .05;
            foreach (var target in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            {
                if (!target || !target.isActiveAndEnabled) continue;
                if (InputRate < 8000 || InputRate > 384000)
                {
                    Interlocked.CompareExchange(ref error, "Game mixer unavailable.", null);
                    return;
                }
                AudioSettings.GetDSPBufferSize(out int block, out _);
                var stream = new Stereo(InputRate, block);
                var tap = target.gameObject.AddComponent<OzRecorderAudio>();
                tap.listener = target;
                tap.mix = stream;
                Volatile.Write(ref owner, tap);
                retry = 0;
                return;
            }
        }

        static void Detach()
        {
            var old = Interlocked.Exchange(ref owner, null);
            if (ReferenceEquals(old, null)) return;
                                                                            
                                                                
            if (Volatile.Read(ref old.inFlight) != 0 &&
                !SpinWait.SpinUntil(() => Volatile.Read(ref old.inFlight) == 0, 100))
                Interlocked.CompareExchange(ref error, "Recorder audio sink did not return promptly.", null);
            if (old) { old.enabled = false; Destroy(old); }
        }

        public static void End()
        {
            if (!Active) return;
            Active = false;
            SceneManager.sceneLoaded -= Loaded;
            AudioSettings.OnAudioConfigurationChanged -= Changed;
            Application.quitting -= End;
            Detach();
            if (!wasBackground) Application.runInBackground = false;
        }


        void OnAudioFilterRead(float[] data, int channels)
        {
            Interlocked.Increment(ref inFlight);
            try
            {
                if (!ReferenceEquals(Volatile.Read(ref owner), this) || Error != null || data == null || data.Length == 0) return;
                if (channels <= 0 || data.Length % channels != 0)
                {
                    Interlocked.CompareExchange(ref error, "Invalid game audio block.", null);
                    return;
                }
                float[] pcm = mix.Convert(data, channels);
                if (pcm.Length == 0) return;
                OzGameRecorder.PushAudio(pcm, 2);
                Interlocked.Add(ref frames, pcm.Length / 2);
            }
            catch (Exception)
            {
                // Capture failure must never interrupt the game or throw through Unity's mixer.
                Interlocked.CompareExchange(ref error, "Could not deliver the game audio block.", null);
            }
            finally
            {
                Interlocked.Decrement(ref inFlight);
            }
        }

        // Native stereo/48 kHz is a direct read. Mono and multichannel devices
        // are mixed down without mutating Unity's block. A rational clock keeps
        // alternate device rates aligned through non-integral buffer boundaries.
        internal sealed class Stereo
        {
            readonly int rate;
            float[] shortBuffer, longBuffer;
            int phase;
            float lastL, lastR;
            bool primed;

            internal Stereo(int rate, int block)
            {
                this.rate = rate;
                int n = (int)((long)Math.Max(1, block) * SampleRate / rate);
                shortBuffer = new float[2 * n];
                longBuffer = new float[2 * (n + 1)];
            }

            internal float[] Convert(float[] input, int channels)
            {
                if (rate == SampleRate && channels == 2) return input;
                int n = input.Length / channels;
                long ticks = (long)n * SampleRate;
                int count = (int)((phase + ticks) / rate);
                // Unity normally keeps DSP block length fixed. Reuse both
                // possible output sizes, including at a 44.1 kHz input rate.
                ref float[] buf = ref (count == ticks / rate ? ref shortBuffer : ref longBuffer);
                if (buf.Length != count * 2) buf = new float[count * 2];
                int dst = 0;
                for (int i = 0; i < input.Length; i += channels)
                {
                    float l = input[i], r = channels == 1 ? l : input[i+1];
                    if (channels > 2)
                    {
                        // Unity quad: FL FR RL RR. 5.0/5.1/7.1: FL FR C [LFE] surrounds.
                        float gain = 1f;
                        int k = 2;
                        if (channels != 4)
                        {
                            l += .7071068f * input[i+2]; r += .7071068f * input[i+2];
                            gain += .7071068f;
                            k++;
                        }
                        if (channels >= 6)
                        {
                            l += .25f * input[i+3]; r += .25f * input[i+3];
                            gain += .25f;
                            k++;
                        }
                        for (; k < channels; k += 2)
                        {
                            l += .5f * input[i+k]; r += .5f * input[i+Math.Min(k+1,channels-1)];
                            gain += .5f;
                        }
                        l /= gain; r /= gain;
                    }
                    if (!primed) { primed = true; lastL = l; lastR = r; }
                    phase += SampleRate;
                    while (phase >= rate)
                    {
                        phase -= rate;
                        float t = phase * (1f / SampleRate);
                        buf[dst++] = l + (lastL - l) * t;
                        buf[dst++] = r + (lastR - r) * t;
                    }
                    lastL = l; lastR = r;
                }
                return buf;
            }
        }
    }
}
