using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    internal sealed class OzLoadingMusic : MonoBehaviour
    {
        internal const string Label = "LOADING MUSIC";
        internal const string Preference = "oz_vk_loading_music";
        const string ResourcePath = "OpenZ/Audio/Music/mus_loading_surge";

        static OzLoadingMusic current;
        AudioSource source;
        bool survivesSceneLoad;

        internal static bool Enabled
        {
            get => PlayerPrefs.GetInt(Preference, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(Preference, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        internal static bool ReplacingSoundtrack => current && current.source && current.source.isPlaying;

        internal static OzLoadingMusic PlayOn(GameObject owner, bool throughFirstSceneFrame = false)
        {
            if (!Enabled || !AudioDirector.MusicEnabled) return null;
            if (current && current.gameObject == owner) return current;

            var clip = Resources.Load<AudioClip>(ResourcePath);
            if (!clip) return null;

            if (current) current.Stop();
            if (throughFirstSceneFrame) owner = new GameObject("Loading music");
            var player = owner.GetComponent<OzLoadingMusic>();
            if (!player) player = owner.AddComponent<OzLoadingMusic>();
            if (throughFirstSceneFrame)
            {
                player.survivesSceneLoad = true;
                DontDestroyOnLoad(owner);
                SceneManager.sceneLoaded += player.OnSceneLoaded;
            }
            if (!player.source) player.source = owner.AddComponent<AudioSource>();

            var source = player.source;
            source.playOnAwake = false;
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            source.volume = Volume;
            source.Play();
            current = player;
            return player;
        }

        static float Volume => 0.35f * Mathf.Clamp01(PlayerPrefs.GetFloat("oz_vol_music", 1f))
            * (AudioDirector.I ? AudioDirector.I.masterVolume : 1f);

        void Update()
        {
            if (current != this) return;
            if (!Enabled || !AudioDirector.MusicEnabled) Stop();
            else source.volume = Volume;
        }

        internal void Stop()
        {
            if (current == this) current = null;
            if (survivesSceneLoad)
            {
                survivesSceneLoad = false;
                SceneManager.sceneLoaded -= OnSceneLoaded;
                Destroy(gameObject);
            }
            if (!source) return;
            source.Stop();
            source.clip = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            StartCoroutine(StopAfterFirstFrame());
        }

        IEnumerator StopAfterFirstFrame()
        {
            // Scene activation may leave the last loading frame visible during initialization.
            yield return new WaitForEndOfFrame();
            Stop();
        }

        void OnDisable() => Stop();
    }
}
