using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Heretical.Msdf
{
    // This project runs with activeInputHandler = Input System Package, where the legacy Input
    // class throws InvalidOperationException on every call. Route through whichever backend the
    // player actually has enabled.
    public static class MsdfInput
    {
#if ENABLE_INPUT_SYSTEM
        static readonly StringBuilder typed = new StringBuilder();
        static Keyboard subscribedTo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            typed.Length = 0;
            subscribedTo = null;
        }

        // Keyboard exposes typed characters as an Action<char> event rather than a pollable string,
        // so accumulate into a buffer that ReadText drains once per frame.
        static void EnsureSubscribed()
        {
            var kb = Keyboard.current;
            if (kb == null || ReferenceEquals(kb, subscribedTo)) return;
            if (subscribedTo != null)
            {
                subscribedTo.onTextInput -= AppendChar;
                subscribedTo = null;
            }
            kb.onTextInput += AppendChar;
            subscribedTo = kb;
        }

        static void AppendChar(char c) => typed.Append(c);

        public static string ReadText()
        {
            EnsureSubscribed();
            if (typed.Length == 0) return string.Empty;
            var result = typed.ToString();
            typed.Length = 0;
            return result;
        }

        public static bool GetKeyDown(KeyCode key)
        {
            var kb = Keyboard.current;
            return kb != null && kb[ToKey(key)].wasPressedThisFrame;
        }

        static Key ToKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.Backspace: return Key.Backspace;
                case KeyCode.Return: return Key.Enter;
                case KeyCode.LeftControl: return Key.LeftCtrl;
                case KeyCode.RightControl: return Key.RightCtrl;
                case KeyCode.Menu: return Key.ContextMenu;
                case KeyCode.Numlock: return Key.NumLock;
                case KeyCode.Print: return Key.PrintScreen;
            }
            var name = key.ToString();
            if (name.StartsWith("Alpha") && name.Length == 6 &&
                System.Enum.TryParse<Key>("Digit" + name.Substring(5), out var digit))
                return digit;
            return System.Enum.TryParse<Key>(name, ignoreCase: true, out var k) ? k : Key.None;
        }
#else
        public static string ReadText() => Input.inputString;
        public static bool GetKeyDown(KeyCode key) => Input.GetKeyDown(key);
#endif
    }
}
