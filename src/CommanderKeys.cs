using System;
using UnityEngine;

namespace B3AMod
{
    internal static class CommanderKeys
    {
        internal const string View = "Commander Sight Key", Control = "Commander Takeover Key";
        internal const string ViewDefault = "Comma", ControlDefault = "Period";
        internal const string ViewHint = "主键盘逗号进出车长观察窗。T 切换日光与热像。填写单个 Unity KeyCode，避开 T 和接管键。";
        internal const string ControlHint = "主键盘句号接管或交还主炮，仅在车长窗内生效。填写单个 Unity KeyCode，避开 T 和观察键。";

        internal struct Pair
        {
            internal KeyCode View, Control;
        }

        static Pair current;
        static string lastView, lastControl;
        internal static Pair Get(string view, string control)
        {
            if (current.View != KeyCode.None && view == lastView && control == lastControl)
                return current;
            lastView = view;
            lastControl = control;
            current.View = Parse(view, KeyCode.Comma);
            current.Control = Parse(control, KeyCode.Period);
            if (current.View == current.Control)
                current.Control = current.View == KeyCode.Period ? KeyCode.Comma : KeyCode.Period;
            return current;
        }

        static KeyCode Parse(string value, KeyCode fallback)
        {
            value = value?.Trim();
            if (value == "," || value == "，") return KeyCode.Comma;
            if (value == "." || value == "。") return KeyCode.Period;
            if (string.IsNullOrEmpty(value) || !char.IsLetter(value[0]) || value.Contains(",") ||
                !Enum.TryParse(value, true, out KeyCode key) || !Enum.IsDefined(typeof(KeyCode), key))
                return fallback;
            switch (key)
            {
                case KeyCode.None:
                case KeyCode.T:
                case KeyCode.Escape:
                case KeyCode.Mouse0:
                case KeyCode.Mouse1:
                    return fallback;
                default:
                    return key;
            }
        }
    }
}
