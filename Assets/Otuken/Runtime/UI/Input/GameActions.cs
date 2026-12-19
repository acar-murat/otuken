using System;
using UnityEngine.InputSystem;

namespace Otuken.UI
{
    /// <summary>
    /// The match actions, built in code (no .inputactions asset to keep in sync). Defaults per SPEC 9.3.1: WASD and
    /// arrows move, Space jump, E skill, Left Shift skill2, Q ult, H hero, V talk, LMB fire, RMB alt; Esc/P pause,
    /// Tab scoreboard. Gamepad bindings are an addition (8.1.8 leaves gamepad open). Rebinds are saved as Input
    /// System override JSON in GameSettings.KeyBindingsJson.
    /// </summary>
    public sealed class GameActions : IDisposable
    {
        public readonly InputActionMap Map = new InputActionMap("Match");
        public readonly InputAction Move, Look, LookStick, Fire, Alt, Skill, Skill2, Ult, Jump, Hero, Talk, Pause, Scoreboard;

        /// <summary>Actions the rebind panel lists, in order, with their loc keys (Godot "key_*").</summary>
        public readonly (InputAction action, string key)[] Rebindable;

        public GameActions()
        {
            Move = Map.AddAction("move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            Move.AddBinding("<Gamepad>/leftStick");

            Look = Map.AddAction("look", InputActionType.Value, "<Mouse>/delta");
            LookStick = Map.AddAction("lookStick", InputActionType.Value, "<Gamepad>/rightStick");

            Fire = Button("fire", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            Alt = Button("alt", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            Skill = Button("skill", "<Keyboard>/e", "<Gamepad>/rightShoulder");
            Skill2 = Button("skill2", "<Keyboard>/leftShift", "<Gamepad>/leftShoulder");
            Ult = Button("ult", "<Keyboard>/q", "<Gamepad>/buttonNorth");
            Jump = Button("jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            Hero = Button("hero", "<Keyboard>/h", "<Gamepad>/select");
            Talk = Button("talk", "<Keyboard>/v", "<Gamepad>/buttonWest");
            Pause = Button("pause", "<Keyboard>/escape", "<Gamepad>/start");
            Pause.AddBinding("<Keyboard>/p");
            Scoreboard = Button("scoreboard", "<Keyboard>/tab", "<Gamepad>/buttonEast");

            Rebindable = new[]
            {
                (Move, "key_fwd"), (Move, "key_back"), (Move, "key_left"), (Move, "key_right"),
                (Jump, "key_jump"), (Skill, "key_skill"), (Skill2, "key_skill2"), (Ult, "key_ult"),
                (Hero, "key_hero"), (Talk, "key_talk"),
            };
        }

        InputAction Button(string name, string key, string pad)
        {
            var a = Map.AddAction(name, InputActionType.Button, key);
            a.AddBinding(pad);
            return a;
        }

        /// <summary>
        /// Binding index the rebind row edits: the first keyboard/mouse binding of the action, or for movement the
        /// matching part ("up", "down" ...) of the first (WASD) composite. Arrow keys stay fixed (9.3.1).
        /// </summary>
        public static int RebindIndex(InputAction action, string rowKey)
        {
            string part = rowKey == "key_fwd" ? "up" : rowKey == "key_back" ? "down" : rowKey == "key_left" ? "left" : rowKey == "key_right" ? "right" : null;
            var b = action.bindings;
            for (int i = 0; i < b.Count; i++)
            {
                if (part != null)
                {
                    if (b[i].isPartOfComposite && string.Equals(b[i].name, part, StringComparison.OrdinalIgnoreCase)) return i;
                    continue;
                }
                if (!b[i].isComposite && IsKeyboardMouse(b[i].effectivePath)) return i;
            }
            return -1;
        }

        public static bool IsKeyboardMouse(string path) =>
            path != null && (path.StartsWith("<Keyboard>", StringComparison.Ordinal) || path.StartsWith("<Mouse>", StringComparison.Ordinal));

        /// <summary>Keycap for an action's keyboard/mouse binding, from the live (possibly rebound) path [FIX 19.4.11].</summary>
        public static string Keycap(InputAction action, string rowKey = null)
        {
            if (action == null) return "";
            int i = RebindIndex(action, rowKey);
            return i >= 0 ? KeyLabels.FromPath(action.bindings[i].effectivePath) : "";
        }

        /// <summary>Gamepad glyph for an action, when a gamepad is the active device.</summary>
        public static string PadCap(InputAction action)
        {
            if (action == null) return "";
            var b = action.bindings;
            for (int i = 0; i < b.Count; i++)
                if (b[i].effectivePath != null && b[i].effectivePath.StartsWith("<Gamepad>", StringComparison.Ordinal))
                    return KeyLabels.FromPath(b[i].effectivePath);
            return "";
        }

        public void LoadOverrides(string json)
        {
            Map.RemoveAllBindingOverrides();
            if (!string.IsNullOrEmpty(json))
            {
                try { Map.LoadBindingOverridesFromJson(json); }
                catch (Exception) { Map.RemoveAllBindingOverrides(); }   // a broken save must not break input
            }
        }

        public string SaveOverrides() => Map.SaveBindingOverridesAsJson();

        public void Dispose() => Map.Dispose();
    }
}
