using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Otuken.Core;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Otuken.UI
{
    /// <summary>
    /// The local player's <see cref="IInputSource"/>: keyboard/mouse, gamepad and the custom multi-touch layer, all
    /// through the Input System. <see cref="FrameUpdate"/> runs every rendered frame (look, edges, touch routing);
    /// Gameplay calls <see cref="ReadCommand"/> once per 60 Hz tick.
    /// </summary>
    public sealed class PlayerInputSource : IInputSource
    {
        public readonly GameActions Actions = new GameActions();
        public readonly CommandBuilder Builder = new CommandBuilder();
        public readonly TouchRouter Touch = new TouchRouter();

        bool _enabled = true;
        bool _touchMode;
        Vector2 _move;
        CommandButtons _held;

        /// <summary>Raised on the press frame of UI-level match keys (pause, hero picker, scoreboard state).</summary>
        public event System.Action PausePressed, HeroPressed;
        public bool ScoreboardHeld { get; private set; }
        public bool TalkHeld { get; private set; }

        /// <summary>True on phones, with OTUKEN_TOUCH=1, or after any touch (8.1.7).</summary>
        public bool TouchMode
        {
            get => _touchMode;
            set
            {
                if (_touchMode == value) return;
                _touchMode = value;
                if (value && !EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
            }
        }

        /// <summary>Gameplay reads commands only while enabled; the pause menu and menus switch it off.</summary>
        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                Builder.ClearEdges();
                Touch.Clear();
                if (!value) Builder.Unsync();
            }
        }

        /// <summary>Mouse look and LMB fire only count while the cursor is captured (9.3.3).</summary>
        public bool MouseCaptured => Cursor.lockState == CursorLockMode.Locked;

        public PlayerInputSource(bool touchMode)
        {
            TouchMode = touchMode;
            Actions.Map.Enable();
        }

        public void ApplySettings(GameSettings s)
        {
            Builder.Sensitivity = s.Sensitivity;
            Builder.InvertY = s.InvertY;
            Actions.Map.Disable();
            Actions.LoadOverrides(s.KeyBindingsJson);
            Actions.Map.Enable();
        }

        /// <summary>Call once per rendered frame. <paramref name="overUi"/> tells if a screen point is on a uGUI control.</summary>
        public void FrameUpdate(float dt, System.Func<Vector2, bool> overUi)
        {
            if (Actions.Pause.WasPressedThisFrame()) PausePressed?.Invoke();
            if (Actions.Hero.WasPressedThisFrame()) HeroPressed?.Invoke();
            ScoreboardHeld = Actions.Scoreboard.IsPressed();
            TalkHeld = Actions.Talk.IsPressed();

            if (!_enabled) { _held = CommandButtons.None; _move = Vector2.zero; return; }

            if (_touchMode) PollTouches(overUi);

            // Movement: keyboard/gamepad plus the floating stick, capped at length 1 by the builder.
            _move = Actions.Move.ReadValue<Vector2>() + Touch.MoveVector();

            // Look.
            if (MouseCaptured)
            {
                var md = Actions.Look.ReadValue<Vector2>();
                Builder.Look(md.x, md.y, CommandBuilder.MouseLook);
            }
            var stick = Actions.LookStick.ReadValue<Vector2>();
            if (stick.sqrMagnitude > 0.01f) Builder.LookStick(stick.x, stick.y, dt);
            var tl = Touch.ConsumeLook();
            if (tl != Vector2.zero)
            {
                float toVirtual = Screen.height > 0 ? 720f / Screen.height : 1f;
                Builder.Look(tl.x * toVirtual, tl.y * toVirtual, CommandBuilder.TouchLook);
            }

            // Buttons.
            var held = CommandButtons.None;
            if (MouseCaptured || Gamepad.current != null)
            {
                if (Actions.Fire.IsPressed()) held |= CommandButtons.Fire;
                if (Actions.Alt.IsPressed()) held |= CommandButtons.Alt;
            }
            if (Actions.Skill.IsPressed()) held |= CommandButtons.Skill1;
            if (Actions.Skill2.IsPressed()) held |= CommandButtons.Skill2;
            if (Actions.Ult.IsPressed()) held |= CommandButtons.Ult;
            if (Actions.Jump.IsPressed()) held |= CommandButtons.Jump;
            if (TalkHeld) held |= CommandButtons.Talk;
            held |= Touch.Held();
            Builder.Press(Touch.ConsumeTaps());
            Builder.Frame(held);
            _held = held;
        }

        void PollTouches(System.Func<Vector2, bool> overUi)
        {
            var touches = ETouch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                int id = t.touchId;
                switch (t.phase)
                {
                    case UnityEngine.InputSystem.TouchPhase.Began:
                        Touch.Begin(id, t.screenPosition, overUi != null && overUi(t.screenPosition));
                        break;
                    case UnityEngine.InputSystem.TouchPhase.Moved:
                    case UnityEngine.InputSystem.TouchPhase.Stationary:
                        Touch.Move(id, t.screenPosition);
                        break;
                    case UnityEngine.InputSystem.TouchPhase.Ended:
                    case UnityEngine.InputSystem.TouchPhase.Canceled:
                        Touch.Move(id, t.screenPosition);
                        Touch.End(id);
                        break;
                }
            }
        }

        public PlayerCommand ReadCommand(IUnit localUnit)
        {
            if (localUnit != null && (!Builder.Synced || !localUnit.State.Alive)) Builder.Sync(localUnit.Yaw, localUnit.Pitch);
            if (!_enabled) return new PlayerCommand { Yaw = Builder.Yaw, Pitch = Builder.Pitch };
            return Builder.Build(_move.x, _move.y, _held);
        }

        public void Dispose()
        {
            Actions.Map.Disable();
            Actions.Dispose();
        }
    }
}
