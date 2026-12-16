using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GravityCourier.Game
{
    /// <summary>
    /// Reads the keyboard through whichever input handler the project has switched on
    /// (the Input System package, the old Input Manager, or both).
    /// </summary>
    public static class Keys
    {
        public static int Move()
        {
            int m = 0;
            if (Held(KeyCode.LeftArrow) || Held(KeyCode.A)) m -= 1;
            if (Held(KeyCode.RightArrow) || Held(KeyCode.D)) m += 1;
            return m;
        }

        public static bool FlipPressed() =>
            Pressed(KeyCode.Space) || Pressed(KeyCode.UpArrow) || Pressed(KeyCode.W) || Pressed(KeyCode.DownArrow) || Pressed(KeyCode.S);

        public static bool Pressed(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Map(key);
            return k != null && k.wasPressedThisFrame;
#else
            return UnityEngine.Input.GetKeyDown(key);
#endif
        }

        public static bool Held(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Map(key);
            return k != null && k.isPressed;
#else
            return UnityEngine.Input.GetKey(key);
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static UnityEngine.InputSystem.Controls.KeyControl Map(KeyCode key)
        {
            var kb = Keyboard.current;
            if (kb == null) return null;
            switch (key)
            {
                case KeyCode.LeftArrow: return kb.leftArrowKey;
                case KeyCode.RightArrow: return kb.rightArrowKey;
                case KeyCode.UpArrow: return kb.upArrowKey;
                case KeyCode.DownArrow: return kb.downArrowKey;
                case KeyCode.A: return kb.aKey;
                case KeyCode.D: return kb.dKey;
                case KeyCode.W: return kb.wKey;
                case KeyCode.S: return kb.sKey;
                case KeyCode.G: return kb.gKey;
                case KeyCode.R: return kb.rKey;
                case KeyCode.Space: return kb.spaceKey;
                case KeyCode.Return: return kb.enterKey;
                case KeyCode.Escape: return kb.escapeKey;
                default: return null;
            }
        }
#endif
    }
}
