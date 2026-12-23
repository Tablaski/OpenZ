using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ
{
                 
                                                                                                                               
                                                                                                                                 
                                                                                                                          
                                                                                                                                  
                                                                                                                                  
                                                                                                                                
                                                   
                                                                                                                                    
                                                                                                                           
                                                                                                                                 
                                           
                                                                                                                                         
                                                                                                                            
                                                                                                                                 
                                           
                                                                                                  
                                                                                                                                     
                                                                                                                                 
                                                                                                                                    
                                                                                                                                   
                                                                                                                                 
                                                                                                       
                                                                      
                  
    [DefaultExecutionOrder(32000)]
    public sealed class OzSoftCursor : MonoBehaviour
    {
        public const string HdPrefix = "Cursors/HD/cur_";
        public const int HdSize = 256;
        /// <summary>Cursor side in screen px at 1080p and UI scale 1 (the kit's 32 px set); scaled by height / 1080 x UI scale.</summary>
        public static float BaseSize = 32f;
                                                                                                                
        public static string ForceName;
        /// <summary>Close-up captures: draw every cursor state in a row, left edge at this screen point (bottom-left origin).</summary>
        public static bool Gallery; public static Vector2 GalleryAt = new Vector2(200f, 200f);
        public static readonly string[] Names = { "arrow", "move", "attack", "enter", "exit", "grab", "pickup", "nono", "repair", "cannon", "place" };   // 1.2 item 17: pickup = the grenade hand

        static OzSoftCursor inst;
        static int prefsFrame = -1; static bool prefsOn = true, prefsHw = true; static float prefsScale = 1f;
        Canvas canvas; RectTransform rt; RawImage img; RawImage[] gallery;
        string cur = "arrow"; bool active, hwBlank, hwKit; int sizePx;
        string hwName; int hwFrame = -1, hwN; static bool hwLogged;                                   // task_cursors_hires: last applied HD hardware cursor
        static Texture2D blank;

        /// <summary>The software cursor's on-screen rect (screen px, bottom-left origin) while shown; else an empty rect.</summary>
        public static Rect ScreenRect => inst && inst.img && inst.img.enabled ? new Rect(inst.rt.anchoredPosition, inst.rt.sizeDelta) : default;
        /// <summary>Is the software cursor drawing right now?</summary>
        public static bool Showing => inst && inst.active && inst.img && inst.img.enabled;
        public static int SizePx => inst ? inst.sizePx : 0;
        /// <summary>task_cursors_hires: side (physical px) of the HD hardware cursor in use; 0 = not in hardware mode.</summary>
        public static int HardwarePx => inst && inst.active && inst.hwName != null ? inst.hwN : 0;

        static bool On { get { RefreshPrefs(); return prefsOn; } }

        /// <summary>PlayerPrefs and the UI scale, re-read twice a second (never per frame).</summary>
        static void RefreshPrefs()
        {
            if (Time.frameCount - prefsFrame <= 30 && prefsFrame >= 0) return;
            prefsFrame = Time.frameCount;
            prefsOn = PlayerPrefs.GetInt("oz_soft_cursor", 1) != 0;
            prefsHw = PlayerPrefs.GetInt("oz_cursor_hw", 1) != 0;
            prefsScale = OpenZHud.I ? OzText.UiScale : OzText.SavedScale;                             // the HUD's live scale, else the saved one (menus)
        }

        /// <summary>Show the software cursor with this state. False = unavailable (disabled, HD set not imported): use hardware.</summary>
        public static bool Show(string name)
        {
            if (!On || string.IsNullOrEmpty(name) ||
                (!(prefsHw && !OzTouch.SoftPointer && OzCursorFrames.Has(name)) && Tex(name, 0) == null)) { if (inst && inst.active) inst.Deactivate(false); return false; }
            if (!inst) Create();
            inst.cur = name;
            if (!inst.active) { inst.active = true; inst.hwBlank = inst.hwKit = false; }
            return true;
        }

        /// <summary>Back to the plain OS cursor (OpenZCursors disabled / oz_kit_cursor 0).</summary>
        public static void Hide() { if (inst && inst.active) inst.Deactivate(true); }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D[]> frames = new System.Collections.Generic.Dictionary<string, Texture2D[]>();
                                                                                                                                      
                                                                                                                                                       
        static Texture2D Tex(string name, int frame)
        {
            string art = OzKit.CursorArt(name);
            var t = Frames(art)[frame & 3];
            return t != null || art == name ? t : Frames(name)[frame & 3];
        }

        static Texture2D[] Frames(string art)
        {
            if (!frames.TryGetValue(art, out var f))
            {
                f = new Texture2D[4];
                for (int i = 0; i < 4; i++) f[i] = OzKit.GetTexture(HdPrefix + art + "_" + HdSize + "_" + i);
                frames[art] = f;
            }
            return f;
        }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> hwCache = new System.Collections.Generic.Dictionary<string, Texture2D>();
        /// <summary>Read the native size from the HD bake. For missing or nonstandard tiles use the original hardware path.</summary>
        public static Texture2D HardwareTexture(string name, int frame, int n)
        {
            if (string.IsNullOrEmpty(name)) return null;
            n = Mathf.Clamp(n, 8, HdSize);
            string key = OzKit.CursorArt(name) + "_" + (frame & 3) + "_" + n;                                 // 1.3 item 34: the blue twin bakes under its own key (red: as before)
            if (hwCache.TryGetValue(key, out var t) && t) return t;
            t = OzCursorFrames.Get(key, n);
            if (!t) t = FilterHardwareTile(Tex(name, frame), n, key);
            if (t) hwCache[key] = t;
            return t;
        }

        internal static Texture2D CreateHardwareTile(int n, string key) =>
            new Texture2D(n, n, TextureFormat.RGBA32, false, false) { name = "OZ_CursorHD_" + key, hideFlags = HideFlags.DontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };

        // Shared by the editor bake and fallback. Keep the mip choice, colour space and RGBA orientation identical.
        public static Texture2D FilterHardwareTile(Texture2D src, int n, string key)
        {
            if (src == null) return null;
            Texture2D t = null;
            RenderTexture prev = RenderTexture.active, rt = null;
            try
            {
                rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                t = CreateHardwareTile(n, key);
                t.ReadPixels(new Rect(0, 0, n, n), 0, 0, false);
                t.Apply(false, false);                                                                 // stays readable: Cursor.SetCursor needs it
            }
            catch (System.Exception e)
            {
                if (t)
                {
#if UNITY_EDITOR
                    if (!Application.isPlaying) DestroyImmediate(t); else
#endif
                    Destroy(t);
                }
                Debug.LogWarning("[OzCursor] HD bake " + key + ": " + e.Message);
                t = null;
            }
            finally { RenderTexture.active = prev; if (rt) RenderTexture.ReleaseTemporary(rt); }
            return t;
        }

        /// <summary>task_cursors_hires: apply the HD hardware cursor at the overlay's size in physical display pixels. False = unavailable.</summary>
        bool HardwareTick(string name, int frame)
        {
            int n = OzKit.HardwareCursorSize;                                                                                                                                                         
            string art = OzKit.CursorArt(name);                                                        // 1.3 item 34: the side's set (red side: art == name)
            if (hwName != null && art == hwName && frame == hwFrame && n == hwN) return true;
            var t = HardwareTexture(name, frame, n);
            if (t == null) return false;
            float hx = name == "arrow" ? 4f / 32f : 0.5f, hy = name == "arrow" ? 3f / 32f : 0.5f;         // hotspot from the top-left (kit: arrow (4,3) of 32)
            OzKit.ApplyPointer(t, new Vector2(Mathf.Round(hx * n), Mathf.Round(hy * n)));
            hwName = art; hwFrame = frame; hwN = n; hwBlank = true; hwKit = false;
            if (!hwLogged)
            {
                hwLogged = true;
                Debug.Log("[OzCursor] HD hardware cursor " + n + "x" + n + " px (" + name + ", baked from " + HdSize + " px; overlay size " + sizePx + ", screen " + Screen.width + "x" + Screen.height
                          + ", display " + Screen.currentResolution.width + "x" + Screen.currentResolution.height + ", " + Screen.fullScreenMode + ")");
            }
            return true;
        }

        static void Create()
        {
            var go = new GameObject("OpenZ_SoftCursor", typeof(RectTransform)) { layer = 5 };
            DontDestroyOnLoad(go);
            inst = go.AddComponent<OzSoftCursor>();
            var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 32767; c.pixelPerfect = true;   // no CanvasScaler: 1 unit = 1 screen px
            inst.canvas = c;
            inst.img = NewImage(go.transform, "Cursor", out inst.rt);
        }

        static RawImage NewImage(Transform parent, string name, out RectTransform r)
        {
            var g = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            r = (RectTransform)g.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = Vector2.zero;
            var im = g.AddComponent<RawImage>(); im.raycastTarget = false; im.enabled = false;
            return im;
        }

        void Deactivate(bool restoreOs)
        {
            active = false; hwName = null;
            if (img) img.enabled = false;
            if (gallery != null) foreach (var g in gallery) if (g) g.enabled = false;
            if (hwBlank || restoreOs) OzKit.ApplyPointer(null, Vector2.zero);
            hwBlank = hwKit = false;
        }

        static Texture2D Blank()
        {
            if (blank) return blank;
            blank = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "OZ_CursorBlank", hideFlags = HideFlags.DontSave };
            var px = new Color32[32 * 32]; blank.SetPixels32(px); blank.Apply(false, false);            // stays readable: Cursor.SetCursor needs it
            return blank;
        }

        void LateUpdate()
        {
            if (!active) return;
            var m = Mouse.current;
            Vector2 mp = m != null ? m.position.ReadValue() : new Vector2(-1f, -1f);
            bool inside = mp.x >= 0f && mp.y >= 0f && mp.x < Screen.width && mp.y < Screen.height;
            bool focused = Application.isFocused;
            string name = string.IsNullOrEmpty(ForceName) ? cur : ForceName;
            int frame = (int)(Time.unscaledTime / 0.2f) & 3;
            RefreshPrefs();
            float s = Screen.height / 1080f * Mathf.Clamp(prefsScale, 0.5f, 2f);
            sizePx = Mathf.Clamp(Mathf.RoundToInt(BaseSize * s * 0.5f) * 2, 16, 192);                 // even: the centre hotspot sits on a pixel corner
            if (prefsHw && !OzTouch.SoftPointer && HardwareTick(name, frame)) { img.enabled = false; SetGallery(Gallery && Cursor.visible, frame); return; }   // task_cursors_hires: the OS draws it (visible / focus handled by the OS)
            if (!focused)
            {   // background window: the OS draws the kit's hardware cursor, no software one
                img.enabled = false; SetGallery(false, 0);
                if (!hwKit) { OzKit.SetHardwareCursor(name, frame); hwKit = true; hwBlank = false; }
                return;
            }
            if (!hwBlank || hwName != null) { OzKit.ApplyPointer(Blank(), Vector2.zero); hwBlank = true; hwKit = false; hwName = null; }
            var tex = Tex(name, frame);
            bool show = Cursor.visible && inside && tex != null;
            img.enabled = show;
            if (show)
            {
                if (img.texture != tex) img.texture = tex;
                float hx = name == "arrow" ? 4f / 32f : 0.5f, hy = name == "arrow" ? 3f / 32f : 0.5f;          // hotspot from the top-left (kit: arrow (4,3) of 32)
                var bl = new Vector2(Mathf.Round(mp.x) - Mathf.Round(hx * sizePx), Mathf.Round(mp.y) - (sizePx - Mathf.Round(hy * sizePx)));
                rt.anchoredPosition = bl; rt.sizeDelta = new Vector2(sizePx, sizePx);
            }
            SetGallery(Gallery && Cursor.visible, frame);
        }

        void SetGallery(bool on, int frame)
        {
            if (!on) { if (gallery != null) foreach (var g in gallery) if (g && g.enabled) g.enabled = false; return; }
            if (gallery == null)
            {
                gallery = new RawImage[Names.Length];
                for (int i = 0; i < Names.Length; i++) gallery[i] = NewImage(transform, "Gallery_" + Names[i], out _);
            }
            for (int i = 0; i < Names.Length; i++)
            {
                var g = gallery[i]; var t = Tex(Names[i], frame);
                g.enabled = t != null; if (!g.enabled) continue;
                g.texture = t;
                var r = g.rectTransform;
                r.anchoredPosition = new Vector2(Mathf.Round(GalleryAt.x) + i * (sizePx + 12), Mathf.Round(GalleryAt.y));
                r.sizeDelta = new Vector2(sizePx, sizePx);
            }
        }

        void OnApplicationFocus(bool f) { if (f) { hwBlank = false; hwName = null; } else hwKit = false; }                  // re-apply after every switch
        void OnDestroy() { if (inst == this) { inst = null; if (hwBlank) OzKit.ApplyPointer(null, Vector2.zero); } }
    }

    // HD cursor tiles are prefiltered at editor bake time using the existing GPU path.
    // The packed data never changes animation, hotspot, sizing or cursor ownership.
    public static class OzCursorFrames
    {
        public const string Resource = "OpenZ/Kit/Cursors/HDFrames";
        const int DigestBytes = 32;
        // Headless editors may only expose gamma, so sign the project colour space.
        // On the actual player only accept a pack for the active graphics mode.
#if UNITY_EDITOR
        public static string Recipe => "OZHD/1/" + Application.unityVersion + "/" + QualitySettings.desiredColorSpace + "/" + OzSoftCursor.HdSize;
#else
        public static string Recipe => "OZHD/1/" + Application.unityVersion + "/" + QualitySettings.activeColorSpace + "/" + OzSoftCursor.HdSize;
#endif
        static readonly System.Collections.Generic.Dictionary<string, int> offsets = new System.Collections.Generic.Dictionary<string, int>(256);
        static byte[] pixels;
        static readonly System.Collections.Generic.HashSet<string> states = new System.Collections.Generic.HashSet<string>();

        public static System.Collections.Generic.IEnumerable<string> Art()
        {
            foreach (string name in OzSoftCursor.Names)
            {
                yield return name;
                string blue = OzKit.CursorArt(name, true);
                if (name != blue) yield return blue;
            }
        }

        public static System.Collections.Generic.IEnumerable<int> Sizes()
        {
            yield return 32;
            yield return 48;
            yield return 64;
        }

        // Recipe and source fingerprint, then raw readable RGBA, then a content digest.
        // Generate the index from the same ordering as the bake, never from untrusted offsets.
        public static bool Valid(byte[] data, string sourceHash = null)
        {
            if (data == null || data.Length < 100 || data.Length > (4 << 20)) return false;
            using (var stream = new System.IO.MemoryStream(data, false))
            using (var reader = new System.IO.BinaryReader(stream))
            {
                try
                {
                    if (reader.ReadString() != Recipe) return false;
                    string fingerprint = reader.ReadString();
                    if (fingerprint.Length != 64 || (sourceHash != null && fingerprint != sourceHash)) return false;
                    long total = DigestBytes;
                    foreach (string art in Art())
                    {
                        if (reader.ReadString() != art) return false;
                        foreach (var n in Sizes()) total += 4 * 4 * n * n;
                    }
                    total += stream.Position;
                    if (total != data.Length) return false;
                    using (var sha = System.Security.Cryptography.SHA256.Create())
                    {
                        byte[] digest = sha.ComputeHash(data, 0, data.Length - DigestBytes);
                        for (int i = 0; i < DigestBytes; ++i)
                            if (data[data.Length - DigestBytes + i] != digest[i]) return false;
                    }
                    return true;
                }
                catch (System.IO.IOException) { return false; }
                catch (System.FormatException) { return false; }
            }
        }

        public static int FirstTile(byte[] data)
        {
            using (var stream = new System.IO.MemoryStream(data, false))
            using (var reader = new System.IO.BinaryReader(stream))
            {
                reader.ReadString(); reader.ReadString();
                foreach (string unused in Art()) reader.ReadString();
                return (int)stream.Position;
            }
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Load()
        {
            offsets.Clear();
            pixels = null;
            TextAsset asset = null;
            try
            {
                asset = Resources.Load<TextAsset>(Resource);
                if (!asset || !ValidAndIndex(asset.bytes))
                    Debug.LogWarning("[OzCursor] HD tile pack unavailable. Using the original hardware path.");
            }
            catch (System.Exception ex)
            {
                offsets.Clear();
                Debug.LogWarning("[OzCursor] HD pack " + ex.Message);
            }
            finally { if (asset) Resources.UnloadAsset(asset); }
        }
#endif

        static bool ValidAndIndex(byte[] data)
        {
            if (!Valid(data)) return false;
            states.Clear();
            int at = FirstTile(data);
            foreach (string art in Art())
            {
                states.Add(art);
                for (int frame = 0; frame < 4; ++frame)
                    foreach (int side in Sizes())
                    {
                        offsets.Add(art + "_" + frame + "_" + side, at);
                        at += 4 * side * side;
                    }
            }
            if (at != data.Length - DigestBytes) return false;
            pixels = data;
            Debug.Log("[OzCursor] Precomputed " + offsets.Count + " HD hardware frames, " + data.Length + " B");
            return true;
        }


        internal static bool Has(string name) => pixels != null && states.Contains(OzKit.CursorArt(name));
        internal static Texture2D Get(string key, int n)
        {
            if (pixels == null || !offsets.TryGetValue(key, out int source)) return null;
            Texture2D t = null;
            try
            {
                t = OzSoftCursor.CreateHardwareTile(n, key);
                // One bounded copy into Unity's CPU buffer. Never synchronize on a GPU read.
                var buffer = t.GetRawTextureData<byte>();
                Unity.Collections.NativeArray<byte>.Copy(pixels, source, buffer, 0, buffer.Length);
                t.Apply(false, false);
                return t;
            }
            catch (System.Exception ex)
            {
                if (t) UnityEngine.Object.Destroy(t);
                pixels = null;
                offsets.Clear();
                Debug.LogWarning("[OzCursor] Tile " + key + ": " + ex.Message);
                return null;
            }
        }
    }
}
