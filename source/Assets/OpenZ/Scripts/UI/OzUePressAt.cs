using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace OpenZ
{
    /// <summary>Capture the ordered edges shared by selection, the HUD, recorder,
    /// Alt+F and editor dock. Reading only the final state loses a whole drag or
    /// chord when a long frame contains the press, motion and release.</summary>
    public static class OzUePressAt
    {
        /// <summary>The screen point (px) of the last left press, read from its input event.</summary>
        public static Vector2 Pos { get; private set; }
        /// <summary>The frame that press was seen in (-1 none).</summary>
        public static int Frame { get; private set; } = -1;
        /// <summary>Checks: left presses read from the events since the hook went on.</summary>
        public static int Seen;
        static int users;
        static bool merging0;
        static int upFrame=-1, fFrame=-1;
        static Keyboard fDevice, escDevice;
        static int escFrame=-1;
        static Mouse startDevice, endDevice;
        static Vector2 end;
        static bool add, ctrl, combo;
        // A FastMouse can merge the first pressed event with the next
        // motion (same buttons), changing its coordinates. Share the
        // override with the editor dock and restore the caller's setting.
        public static void Hook()
        {
            if (++users!=1) return;
            Seen=0;
            Frame=upFrame=fFrame=escFrame=-1;
            merging0=InputSystem.settings.disableRedundantEventsMerging;
            if (!merging0) InputSystem.settings.disableRedundantEventsMerging=true;
            InputSystem.onEvent+=OnEvent;
        }
        // the dock is up every mouse event is kept (merging off), so the press event is seen where it happened; put back on Unhook.
        public static void Unhook()
        {
            if (users==0 || --users!=0) return;
            InputSystem.onEvent-=OnEvent;
            if (!merging0) InputSystem.settings.disableRedundantEventsMerging=false;
            fDevice=escDevice=null; startDevice=endDevice=null;
            Frame=upFrame=fFrame=escFrame=-1;
        }

        static bool Down => Frame==Time.frameCount && startDevice==Mouse.current;
        public static bool ThisFrame(out Vector2 at) { at=Pos; return Down; }
        public static Vector2 StartAt(Vector2 fallback) => Down ? Pos : fallback;
        public static Vector2 EndAt(Vector2 fallback) => upFrame==Time.frameCount && endDevice==Mouse.current ? end : fallback;
        public static bool Add(bool fallback) => Down ? add : fallback;
        public static bool Ctrl(bool fallback) => Down ? ctrl : fallback;
        public static bool Escape(Keyboard k) => k!=null &&
            ((escFrame==Time.frameCount && escDevice==k) || k.escapeKey.wasPressedThisFrame);
        /// <summary>The press seen in this frame's input update: its screen point.</summary>
        public static bool FirstPerson(Keyboard k)
        {
            if (k==null) return false;
            if (fFrame==Time.frameCount && fDevice==k) return combo;
            return k.fKey.wasPressedThisFrame && k.altKey.isPressed;
        }
        // InputSystem runs this BEFORE committing e. Button state here is
        // the prior state. Only read the incoming position/modifiers on edges.
        static void OnEvent(InputEventPtr e, InputDevice d)
        {
            if (e.handled || (!e.IsA<StateEvent>() && !e.IsA<DeltaStateEvent>())) return;
            if (d is Keyboard k)
            {
                if (!k.escapeKey.isPressed && k.escapeKey.ReadValueFromEvent(e,out float esc) && esc>=.5f)
                { escDevice=k; escFrame=Time.frameCount; }
                if (k.fKey.isPressed || !k.fKey.ReadValueFromEvent(e,out float f) || f<.5f) return;
                bool left=k.leftAltKey.ReadValueFromEvent(e,out float l) ? l>=.5f : k.leftAltKey.isPressed;
                bool right=k.rightAltKey.ReadValueFromEvent(e,out float r) ? r>=.5f : k.rightAltKey.isPressed;
                if (fFrame!=Time.frameCount || fDevice!=k) combo=false;
                fFrame=Time.frameCount; fDevice=k; combo|=left||right;
                return;
            }
            if (!(d is Mouse m) || !m.leftButton.ReadValueFromEvent(e,out float value)) return;
            bool down=value>=.5f;
            if (down==m.leftButton.isPressed) return;
            var at=m.position.ReadValueFromEvent(e,out Vector2 p) ? p : m.position.ReadValue();
            if (!down) { upFrame=Time.frameCount; endDevice=m; end=at; return; }
            startDevice=m; Pos=at; Frame=Time.frameCount; Seen++;
            var kb=Keyboard.current;
            add=kb!=null && kb.shiftKey.isPressed;
            ctrl=kb!=null && kb.ctrlKey.isPressed;
        }
    }
}
