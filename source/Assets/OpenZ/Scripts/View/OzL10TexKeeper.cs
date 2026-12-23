                                                                                                                                          
// the main menu (DEPLOY) runs the game's unused-asset sweep after the level's views start, and it UNLOADS a picture that was loaded by
                                                                                                                                            
// plate; OzL10IceView's StampHold cure). This keeper holds such level 10 pictures in a static list (a held picture is never swept) and, once
// a second while the level runs, binds any global that has lost its picture again. No change to what is drawn. Switch On (off = as before:
// bound only, nothing held).
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed class OzL10TexKeeper : MonoBehaviour
    {
        public static bool On = true;
        static readonly List<int> ids = new List<int>();
        static readonly List<Texture> texs = new List<Texture>();
        static OzL10TexKeeper inst;
        public static int Held => texs.Count;
        public static int Rebinds;
        float next;

        /// <summary>Shader.SetGlobalTexture, and the picture held for the life of this scene.</summary>
        public static void Bind(int id, Texture t)
        {
            Shader.SetGlobalTexture(id, t);
            if (!On || !t) return;
            int i = ids.IndexOf(id);
            if (i >= 0) texs[i] = t; else { ids.Add(id); texs.Add(t); }
            if (!inst && Application.isPlaying) { var go = new GameObject("OzL10TexKeeper") { hideFlags = HideFlags.HideInHierarchy }; inst = go.AddComponent<OzL10TexKeeper>(); }
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            for (int i = 0; i < ids.Count; i++)
            {
                var t = texs[i]; if (!t) continue;
                if (Shader.GetGlobalTexture(ids[i]) != t) { Shader.SetGlobalTexture(ids[i], t); Rebinds++; }
            }
        }

        void OnDestroy() { if (inst == this) { inst = null; ids.Clear(); texs.Clear(); } }   // the scene ends: the pictures are let go with it
    }
}
