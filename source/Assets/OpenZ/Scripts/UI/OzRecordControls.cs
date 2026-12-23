using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OpenZ
{
                                                                                   
    // UI click sound or polling coroutine survives on behalf of the recorder.
    [DefaultExecutionOrder(-200)]
    public sealed class OzRecordControls : MonoBehaviour
    {
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
        const double FlashSeconds = .50, TailSeconds = 10;
        static OzRecordControls live;
        OpenZMainMenu menu;
        RectTransform button, content;
        Canvas overlay;
        CanvasGroup flash;
        Image rim, plate, lamp, square;
        OzText text, explanation;
        RectTransform strip;
        string message;
        double messageEnds;
        int toggled = -1;
        bool pressed, waitForRelease;
        double flashAt = -1, stopAt = -1;
        static double Now => Time.realtimeSinceStartupAsDouble;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (live || Application.isBatchMode) return;
            var go = new GameObject("OpenZ_RecordControls");
            DontDestroyOnLoad(go);
            live = go.AddComponent<OzRecordControls>();
            SceneManager.sceneLoaded += live.Loaded;
        }

        void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single || !menu) menu = FindFirstObjectByType<OpenZMainMenu>();
            pressed = false;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= Loaded;
            if (live == this) live = null;
        }

        void BuildOverlay()
        {
            var go = new GameObject("OpenZ_RecordButton", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(transform,false);
            overlay = go.AddComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = 32010; // also visible above the startup film
            overlay.pixelPerfect = true;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.matchWidthOrHeight = 1;
            var corner = Vector2.one;
            button = Hud.Node("Record",go.transform).Anchor(corner,corner,new Vector2(-24,-20),new Vector2(114,36));
            Hud.Shadow(button,"Buttons/btn_s_mask",2,3,.32f);
            // The kit's danger face is gunmetal. Use the same cut corners, but tint its
            // white mask directly so the frame, enamel and lamp keep independent colours.
            const string mask = "Buttons/btn_s_mask";
            rim = Hud.Kit(button,"Rim",mask,new OzRect(0,0,114,36),new Color32(107,114,103,255));
            plate = Hud.Kit(button,"Plate",mask,new OzRect(2,2,110,32),new Color32(33,38,34,255));
            Hud.Img(button,"Lip",new Color32(255,243,216,66)).rectTransform.TL(8,2,101,1);
            content = Hud.Node("Content",button); content.Fill();
            lamp = Hud.Kit(content,"Lamp","Bits/ring",new OzRect(9,10,16,16),new Color32(200,204,192,255),Image.Type.Simple);
            square = Hud.Img(content,"Stop",Color.white);
            square.rectTransform.TL(12,13,10,10);
            square.gameObject.SetActive(false);
            text = Hud.Label(content,"Caption","REC",14,OzUi.Ink,.09f,OzStyle.Plain)
                .At(50,18,OzH.C,true,47);
            var key = Hud.Node("Shortcut",content).TL(78,8,27,20);
            Hud.Kit(key,"Keycap","Panels/keycap",new OzRect(0,0,27,20));
            Hud.Label(key,"Key","F1",12,OzUi.Ink,.05f,OzStyle.Plain).FillParent(OzH.C);
            button.gameObject.SetActive(false);

            var pulse = Hud.Node("Start",go.transform).Anchor(corner,corner,new Vector2(-4,-3),new Vector2(18,18));
            flash = pulse.gameObject.AddComponent<CanvasGroup>();
            flash.blocksRaycasts = false; flash.interactable = false;
            Hud.Kit(pulse,"Halo","Bits/dot",new OzRect(0,0,18,18),new Color32(255,16,20,78),Image.Type.Simple);
            Hud.Kit(pulse,"Light","Bits/dot",new OzRect(3.5f,3.5f,11,11),new Color32(255,24,18,255),Image.Type.Simple);
            pulse.gameObject.SetActive(false);
            strip=Hud.Node("Recording status",go.transform).Anchor(corner,corner,new Vector2(-24,-20),new Vector2(498,36));
            var group=strip.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts=false;group.interactable=false;
            Hud.Kit(strip,"Backing",mask,new OzRect(0,0,498,36),new Color32(24,22,17,248));
            explanation=Hud.Label(strip,"Recorder notice","",13,new Color32(255,215,155,255),.01f,OzStyle.Plain)
                .At(249,18,OzH.C,true,474);
            strip.gameObject.SetActive(false);
            overlay.enabled = false;
        }

                                                                                           
                                                                         
        internal static void Notice(string line)
        {
            if(!live)return;
            live.message=line;
            live.messageEnds=Now+5;
        }

        public static void Started()
        {
            if (!live) return;
            live.messageEnds=0;
            live.flashAt = Now;
            if(OpenZEndScreen.AnyShown)ResultsVisible();
        }

        public static void ResultsVisible()
        {
            if (!live || !OzGameRecorder.Recording || live.stopAt >= 0) return;
            live.stopAt = Now + TailSeconds;
        }

        public static void ResultsLeaving()
        {
            if (live && live.stopAt >= 0) live.StopResults("leaving");
        }

        void StopResults(string cause)
        {
            double started = stopAt - TailSeconds;
            stopAt = -1;
            if (!OzGameRecorder.Recording) return;
            flashAt = -1; pressed = false;
            toggled = Time.frameCount;
            Debug.Log($"[OZRec] automatic stop after results elapsed={Now-started:F3}s reason={cause}");
            OzGameRecorder.Stop();
        }

        void OnApplicationFocus(bool focused)
        {
            pressed = false;
            waitForRelease = !focused || (Keyboard.current != null && Keyboard.current.f1Key.isPressed);
        }

        void Toggle(string source)
        {
            if (toggled == Time.frameCount) return;
            bool stopping = OzGameRecorder.Recording;
            if(OzGameRecorder.Waiting)stopping=true;
            toggled = Time.frameCount;
            pressed = false;
            Debug.Log($"[OZRec] input={source} action={(stopping ? "stop" : "start")}");
            if (!OzGameRecorder.Toggle()) return;
            stopAt = -1;
            if (stopping) flashAt = -1;
            else if (OpenZEndScreen.AnyShown) ResultsVisible();
        }

        void Update()
        {
            // Real elapsed time, independent of tactical pause, time scale or scene changes.
            if (stopAt >= 0)
            {
                if (!OzGameRecorder.Recording) stopAt = -1;
                else if (Now >= stopAt)
                {
                    StopResults("timer");
                    return;
                }
            }
            if (!AcceptInput) return;
            var kb = Keyboard.current;
            if (kb == null || !kb.f1Key.isPressed) waitForRelease = false;
            if (!waitForRelease && kb != null && kb.f1Key.wasPressedThisFrame) Toggle("F1");
        }

        static bool AcceptInput => Application.isFocused
            ;

        Vector2 NoticePosition()
        {
            // Use the hint row when the campaign header has navigation controls.
            if(menu && menu.RecordMenuVisible && menu.RecordOnDeck)
                return new Vector2(522f - 1080f * Screen.width / Mathf.Max(1f,Screen.height),-921f);
            return button.anchoredPosition+Vector2.left*126f;
        }
        void LateUpdate()
        {
            var hud = OpenZHud.I;
            bool show = !Intro.OzIntro.Running && !OzConfirm.Blocks &&
                ((menu && menu.RecordMenuVisible) || (hud && hud.Pause && hud.Pause.IsOpen)) &&
                OzGameRecorder.Supported;
            double age = Now - flashAt;
            bool pulse = flashAt >= 0 && age >= 0 && age < FlashSeconds;
            bool warning=Now<messageEnds && !OzGameRecorder.Recording;
            if (!show && !pulse && !warning)
            {
                pressed = false;
                if (overlay && overlay.enabled)
                {
                    flash.gameObject.SetActive(false);
                    button.gameObject.SetActive(false);
                    strip.gameObject.SetActive(false);
                    overlay.enabled = false;
                }
                return;
            }
            // MENU and the pause screen's REC occupy the same corner. LateUpdate
            // sees the same mouse press that opened Pause. Only accept presses on
            // a button which was actually on screen before this frame's input.
            bool wasOffered = overlay && overlay.enabled && button && button.gameObject.activeInHierarchy;
            Vector2 previousCorner = wasOffered ? button.anchoredPosition : Vector2.zero;
            if (!overlay) BuildOverlay();
            overlay.enabled = true;
            flash.gameObject.SetActiveFast(pulse);
            if (pulse) flash.alpha = 1 - Mathf.SmoothStep(0,1,(float)(age/FlashSeconds));
            button.gameObject.SetActiveFast(show);
            strip.gameObject.SetActiveFast(warning);
            if(show)
                button.anchoredPosition = menu && menu.RecordMenuVisible ? menu.RecordPosition : new Vector2(-24f,-20f);
            if(warning)
            {
                explanation.Set(message);
                strip.anchoredPosition=show ? NoticePosition() : new Vector2(-24,-20);
            }
            if (!show) { pressed = false; return; }
            var m = Mouse.current;
            bool hover = m != null && AcceptInput &&
                RectTransformUtility.RectangleContainsScreenPoint(button,m.position.ReadValue(),null);
            if (!wasOffered || previousCorner != button.anchoredPosition || m == null || !AcceptInput) pressed = false;
            else
            {
                if (m.leftButton.wasPressedThisFrame) pressed = hover && toggled != Time.frameCount;
                if (m.leftButton.wasReleasedThisFrame)
                {
                    if (pressed && hover) Toggle("button");
                    pressed = false;
                }
            }
            bool active = OzGameRecorder.Recording;
            lamp.gameObject.SetActiveFast(!active);
            square.gameObject.SetActiveFast(active);
            text.Set(active ? "STOP" : OzGameRecorder.Waiting ? "WAIT" : OzGameRecorder.Saving ? "SAVE" : "REC");
            if(hover && !warning && !active && !OzGameRecorder.Waiting && !OzGameRecorder.Saving)
            {
                string dir=OzGameRecorder.Destination;
                if(!string.IsNullOrEmpty(dir))
                {
                    strip.gameObject.SetActiveFast(true);
                    strip.anchoredPosition=NoticePosition();
                    explanation.Set(dir.Length>52 ? "..."+dir.Substring(dir.Length-49) : dir);
                }
            }
            bool highlight = hover || OzGameRecorder.Waiting || OzGameRecorder.Saving;
            text.color = active ? Color.white : highlight ? OzUi.Amber : OzUi.Ink;
            lamp.color = highlight ? OzUi.Amber : new Color32(200,204,192,255);
            rim.color = active ? new Color32(255,74,57,255) : highlight ? OzUi.Amber : new Color32(107,114,103,255);
            content.anchoredPosition = pressed && hover ? Vector2.down * 1.5f : Vector2.zero;
            if(active) plate.color = hover ? new Color32(168,19,30,255) : new Color32(149,17,26,255);
            else plate.color = highlight ? new Color32(65,57,36,255) : new Color32(33,38,34,255);
        }
#else
        public static void Started() { }
        public static void ResultsVisible() { }
        public static void ResultsLeaving() { }
#endif
    }

    // The title art fills the canvas. Only replace the small tick strip by
    // sampling the same gradient a few pixels above it. Keep the corner and
    // the rest of the artwork pixel aligned and untouched, even at 21:9.
    sealed class OzRecordRuler : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount != 4) return;
            UIVertex bl=default, tr=default;
            mesh.PopulateUIVertex(ref bl,0); mesh.PopulateUIVertex(ref tr,2);
            mesh.Clear();
            void Vertex(float x,float y,float sourceY)
            {
                var v=bl;
                v.position = new Vector3(Mathf.Lerp(bl.position.x,tr.position.x,x/1920f),
                    Mathf.Lerp(tr.position.y,bl.position.y,y/1080f),bl.position.z);
                v.uv0 = new Vector2(Mathf.Lerp(bl.uv0.x,tr.uv0.x,x/1920f),
                    Mathf.Lerp(tr.uv0.y,bl.uv0.y,sourceY/1080f));
                mesh.AddVert(v);
            }
            void Quad(float x0,float y0,float x1,float y1,bool cover=false)
            {
                int n=mesh.currentVertCount;
                float bottom=cover ? y0 : y1;
                Vertex(x0,y1,bottom);Vertex(x0,y0,y0);Vertex(x1,y0,y0);Vertex(x1,y1,bottom);
                mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n+2,n+3,n);
            }
            Quad(0,0,1920,38);Quad(0,38,1734,54);Quad(1734,38,1834,54,true);
            Quad(1834,38,1920,54);Quad(0,54,1920,1080);
        }
    }

    public partial class OpenZMainMenu
    {
        // The menu kit contains a 12-tick ruler and a bracket drawn as a single
        // ornament. Keep the bracket and reserve the tick row for the control.
        internal bool RecordOnDeck => view==View.Select;
        internal Vector2 RecordPosition
        {
            get
            {
                if (RecordOnDeck) return new Vector2(-32,-23);
                if (view != View.Main) return new Vector2(-32,-52);
                if (testChipText != null) return new Vector2(-32,-78);
                if (backdrop && backdrop.enabled && !backdrop.TryGetComponent<OzRecordRuler>(out _))
                    backdrop.gameObject.AddComponent<OzRecordRuler>();
                float aspect = Screen.width * 1080f / Mathf.Max(1, Screen.height);
                return new Vector2(-60.5f * aspect / 1920f - 18f, -28f);
            }
        }
        internal bool RecordMenuVisible => isActiveAndEnabled && root && root.gameObject.activeInHierarchy &&
            view != View.Loading && side == Side.None && !hsOpen;
    }
}
