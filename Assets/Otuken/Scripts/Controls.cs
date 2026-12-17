using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Otuken
{
    public struct TouchPoint
    {
        public int Id;
        public Vector2 Pos; // screen pixels, origin bottom-left
        public Vector2 Delta;
    }

    /// <summary>
    /// Unified input reader supporting both Unity 6's Input System package and legacy Input Manager,
    /// custom PC key bindings (#60), mouse look + wheel zoom, multi-touch + pinch zoom, and gyro aiming.
    /// </summary>
    public static class Controls
    {
        public static readonly List<TouchPoint> Touches = new List<TouchPoint>(10);
        static float lastPinchDist = -1f;
        public static float PinchDelta { get; private set; }

        public static void Poll()
        {
            Touches.Clear();
            PinchDelta = 0f;
#if ENABLE_INPUT_SYSTEM
            var ts = Touchscreen.current;
            if (ts != null)
            {
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed) continue;
                    Touches.Add(new TouchPoint { Id = t.touchId.ReadValue(), Pos = t.position.ReadValue(), Delta = t.delta.ReadValue() });
                }
            }
#else
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                Touches.Add(new TouchPoint { Id = t.fingerId, Pos = t.position, Delta = t.deltaPosition });
            }
#endif
            if (Touches.Count == 2)
            {
                float d = Vector2.Distance(Touches[0].Pos, Touches[1].Pos);
                if (lastPinchDist > 0f) PinchDelta = (d - lastPinchDist) * 0.0025f;
                lastPinchDist = d;
            }
            else lastPinchDist = -1f;
        }

        public static Vector2 KeyMove()
        {
            Vector2 v = Vector2.zero;
            if (KeyHeld(Settings.Key("fwd")) || KeyHeld(KeyCode.UpArrow)) v.y += 1f;
            if (KeyHeld(Settings.Key("back")) || KeyHeld(KeyCode.DownArrow)) v.y -= 1f;
            if (KeyHeld(Settings.Key("left")) || KeyHeld(KeyCode.LeftArrow)) v.x -= 1f;
            if (KeyHeld(Settings.Key("right")) || KeyHeld(KeyCode.RightArrow)) v.x += 1f;
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        public static bool ActionDown(string action) => KeyDown(Settings.Key(action));
        public static bool ActionHeld(string action) => KeyHeld(Settings.Key(action));

        public static bool PausePressed => KeyDown(KeyCode.Escape);
        public static bool AdminPressed => KeyDown(KeyCode.F9);
        public static bool EnterPressed => KeyDown(KeyCode.Return) || KeyDown(KeyCode.KeypadEnter);

        public static bool KeyHeld(KeyCode kc)
        {
            if (kc == KeyCode.None) return false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            var ctrl = FindKeyControl(kb, kc);
            return ctrl != null && ctrl.isPressed;
#else
            return Input.GetKey(kc);
#endif
        }

        public static bool KeyDown(KeyCode kc)
        {
            if (kc == KeyCode.None) return false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            var ctrl = FindKeyControl(kb, kc);
            return ctrl != null && ctrl.wasPressedThisFrame;
#else
            return Input.GetKeyDown(kc);
#endif
        }

        static readonly KeyCode[] AllBindableKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));

        /// <summary>Used by the Key Bindings editor (#60): returns the key pressed this frame, or KeyCode.None.</summary>
        public static KeyCode AnyKeyPressed()
        {
            foreach (var kc in AllBindableKeys)
            {
                if (kc == KeyCode.None || kc == KeyCode.Mouse0 || kc == KeyCode.Mouse1 || kc == KeyCode.Mouse2 || kc == KeyCode.F9)
                    continue;
                if ((int)kc >= (int)KeyCode.JoystickButton0) continue;
                if (KeyDown(kc)) return kc;
            }
            return KeyCode.None;
        }

#if ENABLE_INPUT_SYSTEM
        public static bool MousePresent => Mouse.current != null;
        public static bool MouseHeld => Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool MouseClicked => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool RightMouseHeld => Mouse.current != null && Mouse.current.rightButton.isPressed;
        public static bool RightMouseClicked => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        public static Vector2 MousePos => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        public static Vector2 MouseDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.12f : Vector2.zero;
        public static float ScrollDelta => Mouse.current != null ? Mouse.current.scroll.ReadValue().y * 0.002f : 0f;

        static KeyControl FindKeyControl(Keyboard kb, KeyCode kc)
        {
            switch (kc)
            {
                case KeyCode.W: return kb.wKey; case KeyCode.A: return kb.aKey; case KeyCode.S: return kb.sKey; case KeyCode.D: return kb.dKey;
                case KeyCode.Q: return kb.qKey; case KeyCode.E: return kb.eKey; case KeyCode.R: return kb.rKey; case KeyCode.F: return kb.fKey;
                case KeyCode.C: return kb.cKey; case KeyCode.V: return kb.vKey; case KeyCode.X: return kb.xKey; case KeyCode.Z: return kb.zKey;
                case KeyCode.H: return kb.hKey; case KeyCode.G: return kb.gKey; case KeyCode.T: return kb.tKey; case KeyCode.B: return kb.bKey;
                case KeyCode.N: return kb.nKey; case KeyCode.M: return kb.mKey; case KeyCode.J: return kb.jKey; case KeyCode.K: return kb.kKey;
                case KeyCode.L: return kb.lKey; case KeyCode.U: return kb.uKey; case KeyCode.I: return kb.iKey; case KeyCode.O: return kb.oKey;
                case KeyCode.P: return kb.pKey; case KeyCode.Y: return kb.yKey;
                case KeyCode.Space: return kb.spaceKey;
                case KeyCode.LeftShift: return kb.leftShiftKey; case KeyCode.RightShift: return kb.rightShiftKey;
                case KeyCode.LeftControl: return kb.leftCtrlKey; case KeyCode.RightControl: return kb.rightCtrlKey;
                case KeyCode.LeftAlt: return kb.leftAltKey; case KeyCode.RightAlt: return kb.rightAltKey;
                case KeyCode.Tab: return kb.tabKey;
                case KeyCode.Escape: return kb.escapeKey;
                case KeyCode.Return: return kb.enterKey; case KeyCode.KeypadEnter: return kb.numpadEnterKey;
                case KeyCode.UpArrow: return kb.upArrowKey; case KeyCode.DownArrow: return kb.downArrowKey;
                case KeyCode.LeftArrow: return kb.leftArrowKey; case KeyCode.RightArrow: return kb.rightArrowKey;
                case KeyCode.Alpha1: return kb.digit1Key; case KeyCode.Alpha2: return kb.digit2Key; case KeyCode.Alpha3: return kb.digit3Key;
                case KeyCode.Alpha4: return kb.digit4Key; case KeyCode.Alpha5: return kb.digit5Key;
                case KeyCode.F1: return kb.f1Key; case KeyCode.F2: return kb.f2Key; case KeyCode.F3: return kb.f3Key;
                case KeyCode.F5: return kb.f5Key; case KeyCode.F9: return kb.f9Key;
                default: return null;
            }
        }
#else
        public static bool MousePresent => Input.mousePresent;
        public static bool MouseHeld => Input.GetMouseButton(0);
        public static bool MouseClicked => Input.GetMouseButtonDown(0);
        public static bool RightMouseHeld => Input.GetMouseButton(1);
        public static bool RightMouseClicked => Input.GetMouseButtonDown(1);
        public static Vector2 MousePos => Input.mousePosition;
        public static Vector2 MouseDelta => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2.2f;
        public static float ScrollDelta => Input.mouseScrollDelta.y * 0.12f;
#endif

        public static Vector2 GyroDelta(float dt)
        {
            if (!Settings.Gyro || !SystemInfo.supportsGyroscope) return Vector2.zero;
            Vector3 rr = Input.gyro.rotationRateUnbiased;
            // Landscape orientation: device X/Y rotation maps to pitch/yaw
            return new Vector2(-rr.y, rr.x) * (Settings.GyroSens * 1.15f);
        }

        public static string KeyLabel(KeyCode kc)
        {
            switch (kc)
            {
                case KeyCode.LeftShift: return "SHIFT";
                case KeyCode.RightShift: return "R-SHIFT";
                case KeyCode.LeftControl: return "CTRL";
                case KeyCode.Space: return "SPACE";
                case KeyCode.Alpha1: return "1";
                case KeyCode.Alpha2: return "2";
                case KeyCode.Alpha3: return "3";
                case KeyCode.Alpha4: return "4";
                default: return kc.ToString().ToUpperInvariant();
            }
        }
    }
}
