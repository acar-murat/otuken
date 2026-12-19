using System;

namespace Otuken.UI
{
    /// <summary>
    /// Keycap text from an Input System control path ("&lt;Keyboard&gt;/leftShift" → "Shift"). The HUD asks the live
    /// binding for its effective path, so keycaps follow rebinding instead of hard-coded "E", "Shift", "Q" [FIX 19.4.11].
    /// Words (mouse buttons, Space ...) go through Loc keys "key_cap_*" with the English text as the fallback.
    /// </summary>
    public static class KeyLabels
    {
        public static string FromPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            int slash = path.LastIndexOf('/');
            string device = slash > 0 ? path.Substring(0, slash) : "";
            string control = slash >= 0 ? path.Substring(slash + 1) : path;
            if (device.IndexOf("Mouse", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                switch (control)
                {
                    case "leftButton": return Cap("lmb", "LMB");
                    case "rightButton": return Cap("rmb", "RMB");
                    case "middleButton": return Cap("mmb", "MMB");
                    case "forwardButton": return "M5";
                    case "backButton": return "M4";
                }
            }
            if (device.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                switch (control)
                {
                    case "buttonSouth": return "A";
                    case "buttonEast": return "B";
                    case "buttonWest": return "X";
                    case "buttonNorth": return "Y";
                    case "leftShoulder": return "LB";
                    case "rightShoulder": return "RB";
                    case "leftTrigger": return "LT";
                    case "rightTrigger": return "RT";
                    case "leftStickPress": return "L3";
                    case "rightStickPress": return "R3";
                    case "start": return "≡";
                    case "select": return "⧉";
                }
            }
            switch (control)
            {
                case "leftShift": case "rightShift": case "shift": return Cap("shift", "Shift");
                case "leftCtrl": case "rightCtrl": case "ctrl": return Cap("ctrl", "Ctrl");
                case "leftAlt": case "rightAlt": case "alt": return Cap("alt", "Alt");
                case "space": return Cap("space", "Space");
                case "tab": return "Tab";
                case "enter": case "numpadEnter": return Cap("enter", "Enter");
                case "escape": return "Esc";
                case "backspace": return "⌫";
                case "capsLock": return "Caps";
                case "upArrow": return "↑";
                case "downArrow": return "↓";
                case "leftArrow": return "←";
                case "rightArrow": return "→";
                case "backquote": return "`";
                case "minus": return "-";
                case "equals": return "=";
                case "leftBracket": return "[";
                case "rightBracket": return "]";
                case "semicolon": return ";";
                case "quote": return "'";
                case "comma": return ",";
                case "period": return ".";
                case "slash": return "/";
                case "backslash": return "\\";
            }
            if (control.StartsWith("digit", StringComparison.Ordinal) && control.Length == 6) return control.Substring(5);
            if (control.StartsWith("numpad", StringComparison.Ordinal) && control.Length == 7) return "Num" + control.Substring(6);
            if (control.Length == 1) return control.ToUpperInvariant();
            if (control.Length <= 3 && control[0] == 'f' && char.IsDigit(control[1])) return control.ToUpperInvariant();
            return char.ToUpperInvariant(control[0]) + control.Substring(1);
        }

        static string Cap(string id, string english)
        {
            string key = "key_cap_" + id;
            string t = UiText.T(key);
            return t == key ? english : t;
        }
    }
}
