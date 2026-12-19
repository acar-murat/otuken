using System;
using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>What a finger took when it landed (SPEC 9.4.3). Each finger keeps it until it lifts.</summary>
    public enum TouchClaim
    {
        None = 0,
        Button,      // one of TouchLayout.Buttons
        MoveStick,   // floating stick, origin where the thumb landed
        Look,
        Ui,          // a uGUI element (pause, hero, mic) took it
    }

    /// <summary>
    /// Multi-touch routing for the match: buttons, the floating move stick and look fingers, with finger ownership.
    /// Plain C#: the touch layer feeds screen positions in pixels and reads the result once per frame.
    /// </summary>
    public sealed class TouchRouter
    {
        struct Finger
        {
            public TouchClaim Claim;
            public int Button;
            public Vector2 Last;
        }

        readonly Dictionary<int, Finger> _fingers = new Dictionary<int, Finger>();
        readonly Vector2[] _centres = new Vector2[TouchLayout.Buttons.Length];
        readonly float[] _radii = new float[TouchLayout.Buttons.Length];
        readonly int[] _holders = new int[TouchLayout.Buttons.Length];
        int _moveFinger = -1, _lookFinger = -1;
        Vector2 _origin, _current;
        Vector2 _lookAccum;
        CommandButtons _taps;
        float _stickRadius = 1f, _slopPx, _screenWidth = 1f;

        public TouchRouter()
        {
            for (int i = 0; i < _holders.Length; i++) _holders[i] = -1;
        }

        public bool StickActive => _moveFinger >= 0;
        public Vector2 StickOrigin => _origin;
        public Vector2 StickCurrent => _current;
        public float StickRadius => _stickRadius;
        public int ActiveFingers => _fingers.Count;

        /// <summary>Set button geometry and metrics for this frame (from <see cref="TouchLayout"/>).</summary>
        public void SetLayout(Vector2[] centres, float[] radii, float stickRadius, float pxPerMm, float screenWidth)
        {
            int n = Math.Min(centres.Length, _centres.Length);
            for (int i = 0; i < n; i++) { _centres[i] = centres[i]; _radii[i] = radii[i]; }
            _stickRadius = stickRadius > 0f ? stickRadius : 1f;
            _slopPx = TouchLayout.SlopMm * pxPerMm;
            _screenWidth = screenWidth;
        }

        public Vector2 ButtonCentre(int i) => _centres[i];
        public float ButtonRadius(int i) => _radii[i];
        public bool ButtonHeld(int i) => _holders[i] >= 0;

        /// <summary>The nearest button whose circle + 2 mm holds the point, or -1.</summary>
        public int HitButton(Vector2 p)
        {
            int best = -1;
            float bd = float.MaxValue;
            for (int i = 0; i < _centres.Length; i++)
            {
                float d = Vector2.Distance(p, _centres[i]);
                if (d < _radii[i] + _slopPx && d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>A finger landed. <paramref name="overUi"/>: a uGUI control (pause, hero, mic) is under it.</summary>
        public TouchClaim Begin(int finger, Vector2 p, bool overUi)
        {
            var f = new Finger { Claim = TouchClaim.None, Button = -1, Last = p };
            if (overUi) f.Claim = TouchClaim.Ui;
            else
            {
                int b = HitButton(p);
                if (b >= 0)
                {
                    f.Claim = TouchClaim.Button;
                    f.Button = b;
                    if (_holders[b] < 0) _holders[b] = finger;
                    _taps |= ButtonBit(b);
                }
                else if (p.x < _screenWidth * TouchLayout.MoveZone && _moveFinger < 0)
                {
                    f.Claim = TouchClaim.MoveStick;
                    _moveFinger = finger;
                    _origin = _current = p;
                }
                else if (_lookFinger < 0)
                {
                    f.Claim = TouchClaim.Look;
                    _lookFinger = finger;
                }
            }
            _fingers[finger] = f;
            return f.Claim;
        }

        public void Move(int finger, Vector2 p)
        {
            if (!_fingers.TryGetValue(finger, out var f)) return;
            switch (f.Claim)
            {
                case TouchClaim.MoveStick:
                    _current = p;
                    var d = _current - _origin;
                    float follow = _stickRadius * TouchLayout.StickFollow;
                    if (d.magnitude > follow) _origin = _current - d.normalized * follow;
                    break;
                case TouchClaim.Look:
                    _lookAccum += p - f.Last;
                    break;
                case TouchClaim.Button:
                    // Dragging the fire finger also turns the view (9.4.5).
                    if (TouchLayout.Buttons[f.Button].Key == TouchLayout.Fire) _lookAccum += p - f.Last;
                    break;
            }
            f.Last = p;
            _fingers[finger] = f;
        }

        public void End(int finger)
        {
            if (!_fingers.TryGetValue(finger, out var f)) return;
            if (f.Claim == TouchClaim.MoveStick && _moveFinger == finger) _moveFinger = -1;
            if (f.Claim == TouchClaim.Look && _lookFinger == finger) _lookFinger = -1;
            if (f.Claim == TouchClaim.Button && f.Button >= 0 && _holders[f.Button] == finger) _holders[f.Button] = -1;
            _fingers.Remove(finger);
        }

        public void Clear()
        {
            _fingers.Clear();
            _moveFinger = _lookFinger = -1;
            for (int i = 0; i < _holders.Length; i++) _holders[i] = -1;
            _lookAccum = Vector2.zero;
            _taps = CommandButtons.None;
        }

        /// <summary>Stick vector: x strafe right, y forward; zero inside the 12% dead zone, length at most 1.</summary>
        public Vector2 MoveVector()
        {
            if (_moveFinger < 0) return Vector2.zero;
            return StickVector(_current - _origin, _stickRadius);
        }

        public static Vector2 StickVector(Vector2 d, float radius)
        {
            float len = d.magnitude;
            if (len <= radius * TouchLayout.StickDeadZone) return Vector2.zero;
            return d / MathF.Max(len, radius);
        }

        /// <summary>Look movement in screen pixels since the last call.</summary>
        public Vector2 ConsumeLook()
        {
            var v = _lookAccum;
            _lookAccum = Vector2.zero;
            return v;
        }

        /// <summary>Buttons held this frame (fire and alt repeat while held; the others count as held while down).</summary>
        public CommandButtons Held()
        {
            var b = CommandButtons.None;
            for (int i = 0; i < _holders.Length; i++) if (_holders[i] >= 0) b |= ButtonBit(i);
            return b;
        }

        /// <summary>Buttons that went down since the last call, so a tap shorter than a tick is never lost.</summary>
        public CommandButtons ConsumeTaps()
        {
            var t = _taps;
            _taps = CommandButtons.None;
            return t;
        }

        public static CommandButtons ButtonBit(int index)
        {
            switch (TouchLayout.Buttons[index].Key)
            {
                case TouchLayout.Fire: return CommandButtons.Fire;
                case TouchLayout.Jump: return CommandButtons.Jump;
                case TouchLayout.Alt: return CommandButtons.Alt;
                case TouchLayout.Skill: return CommandButtons.Skill1;
                case TouchLayout.Skill2: return CommandButtons.Skill2;
                case TouchLayout.Ult: return CommandButtons.Ult;
                default: return CommandButtons.None;
            }
        }
    }
}
