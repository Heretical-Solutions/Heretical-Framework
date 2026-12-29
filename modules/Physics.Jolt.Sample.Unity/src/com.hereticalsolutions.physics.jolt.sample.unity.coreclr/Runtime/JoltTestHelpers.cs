using System;
using JoltPhysicsSharp;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Heretical.Jolt
{
    // This project runs with activeInputHandler = Input System Package, where the legacy
    // Input class throws InvalidOperationException on every call. Route through whichever
    // backend the player actually has enabled so the demo helpers work either way.
    public static class JoltInput
    {
#if ENABLE_INPUT_SYSTEM
        public static bool GetKey(KeyCode key)
        {
            var kb = Keyboard.current;
            return kb != null && kb[ToKey(key)].isPressed;
        }

        public static bool GetKeyDown(KeyCode key)
        {
            var kb = Keyboard.current;
            return kb != null && kb[ToKey(key)].wasPressedThisFrame;
        }

        public static bool GetMouseButtonDown(int button)
        {
            var m = Mouse.current;
            if (m == null) return false;
            switch (button)
            {
                case 0: return m.leftButton.wasPressedThisFrame;
                case 1: return m.rightButton.wasPressedThisFrame;
                case 2: return m.middleButton.wasPressedThisFrame;
                default: return false;
            }
        }

        public static bool AnyKey()
        {
            return Keyboard.current != null && Keyboard.current.anyKey.isPressed;
        }

        public static Vector2 MousePosition()
        {
            var m = Mouse.current;
            return m == null ? Vector2.zero : m.position.ReadValue();
        }

        static Key ToKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.Return: return Key.Enter;
                case KeyCode.LeftControl: return Key.LeftCtrl;
                case KeyCode.RightControl: return Key.RightCtrl;
                case KeyCode.LeftCommand: return Key.LeftWindows;
                case KeyCode.RightCommand: return Key.RightWindows;
                case KeyCode.Numlock: return Key.NumLock;
                case KeyCode.Menu: return Key.ContextMenu;
                case KeyCode.Print: return Key.PrintScreen;
                case KeyCode.Keypad0: return Key.Numpad0;
                case KeyCode.Keypad1: return Key.Numpad1;
                case KeyCode.Keypad2: return Key.Numpad2;
                case KeyCode.Keypad3: return Key.Numpad3;
                case KeyCode.Keypad4: return Key.Numpad4;
                case KeyCode.Keypad5: return Key.Numpad5;
                case KeyCode.Keypad6: return Key.Numpad6;
                case KeyCode.Keypad7: return Key.Numpad7;
                case KeyCode.Keypad8: return Key.Numpad8;
                case KeyCode.Keypad9: return Key.Numpad9;
                case KeyCode.KeypadPeriod: return Key.NumpadPeriod;
                case KeyCode.KeypadDivide: return Key.NumpadDivide;
                case KeyCode.KeypadMultiply: return Key.NumpadMultiply;
                case KeyCode.KeypadMinus: return Key.NumpadMinus;
                case KeyCode.KeypadPlus: return Key.NumpadPlus;
                case KeyCode.KeypadEnter: return Key.NumpadEnter;
                case KeyCode.KeypadEquals: return Key.NumpadEquals;
            }

            var name = key.ToString();
            if (name.StartsWith("Alpha") && name.Length == 6 &&
                Enum.TryParse<Key>("Digit" + name.Substring(5), out var digit))
                return digit;
            return Enum.TryParse<Key>(name, ignoreCase: true, out var k) ? k : Key.None;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        public static bool GetKey(KeyCode key) => Input.GetKey(key);
        public static bool GetKeyDown(KeyCode key) => Input.GetKeyDown(key);
        public static bool GetMouseButtonDown(int button) => Input.GetMouseButtonDown(button);
        public static bool AnyKey() => Input.anyKey;
        public static Vector2 MousePosition() => Input.mousePosition;
#else
        public static bool GetKey(KeyCode key) => false;
        public static bool GetKeyDown(KeyCode key) => false;
        public static bool GetMouseButtonDown(int button) => false;
        public static bool AnyKey() => false;
        public static Vector2 MousePosition() => Vector2.zero;
#endif
    }
}
