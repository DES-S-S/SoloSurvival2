using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SoloSurvival
{
    // Scripted input for the trailer recording (DemoPilot): while Active, GameInput reads these instead of the devices.
    public static class DemoInput
    {
        public static bool Active;
        public static Vector2 move, mouse;
        public static bool run, aim, crouch;
        public static int fireFrame = -1, interactFrame = -1, reloadFrame = -1, slot1Frame = -1, slot2Frame = -1;
        public static bool Now(int frame) => frame == Time.frameCount;
        public static void Reset() { move = Vector2.zero; run = aim = crouch = false; fireFrame = interactFrame = reloadFrame = slot1Frame = slot2Frame = -1; }
    }

    // Works with both the old Input Manager and the new Input System.
    public static class GameInput
    {
#if ENABLE_INPUT_SYSTEM
        public static Vector2 Move()
        {
            if (DemoInput.Active) return DemoInput.move;
            var k = Keyboard.current;
            if (k == null) return Vector2.zero;
            float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
            float y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
            return new Vector2(x, y);
        }
        public static bool Run() { if (DemoInput.Active) return DemoInput.run; var k = Keyboard.current; return k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed); }
        public static bool ThrowPressed() { if (DemoInput.Active) return DemoInput.Now(DemoInput.fireFrame); var m = Mouse.current; return m != null && m.leftButton.wasPressedThisFrame; }
        public static bool AltFirePressed() { if (DemoInput.Active) return false; var m = Mouse.current; return m != null && m.rightButton.wasPressedThisFrame; }
        public static Vector2 MousePosition() { if (DemoInput.Active) return DemoInput.mouse; var m = Mouse.current; return m != null ? m.position.ReadValue() : Vector2.zero; }
        public static bool RestartPressed() { if (DemoInput.Active) return false; var k = Keyboard.current; return k != null && k.rKey.wasPressedThisFrame; }
        public static bool DebugPressed() { if (DemoInput.Active) return false; var k = Keyboard.current; return k != null && k.tabKey.wasPressedThisFrame; }
        public static bool InventoryPressed() { if (DemoInput.Active) return false; var k = Keyboard.current; return k != null && k.iKey.wasPressedThisFrame; }
        public static bool InteractPressed() { if (DemoInput.Active) return DemoInput.Now(DemoInput.interactFrame); var k = Keyboard.current; return k != null && k.fKey.wasPressedThisFrame; }
        public static bool CancelPressed() { if (DemoInput.Active) return false; var k = Keyboard.current; return k != null && k.escapeKey.wasPressedThisFrame; }
#if UNITY_EDITOR
        static bool qLatch; static int qFrame = -1;
#endif
        public static bool AimHeld()
        {
            if (DemoInput.Active) return DemoInput.aim;
            var m = Mouse.current;
#if UNITY_EDITOR
            // editor only: Q locks / unlocks the aim (acts as held RMB), handy for testing
            var k = Keyboard.current;
            if (k != null && k.qKey.wasPressedThisFrame && qFrame != Time.frameCount) { qFrame = Time.frameCount; qLatch = !qLatch; }
            if (qLatch) return true;
#endif
            return m != null && m.rightButton.isPressed;
        }
        public static bool ReloadPressed() { if (DemoInput.Active) return DemoInput.Now(DemoInput.reloadFrame); var k = Keyboard.current; return k != null && k.rKey.wasPressedThisFrame; }
        public static bool QuickRestartPressed() { if (DemoInput.Active) return false; var k = Keyboard.current; return k != null && k.f5Key.wasPressedThisFrame; }
        public static bool MeleeSlotPressed() { if (DemoInput.Active) return DemoInput.Now(DemoInput.slot1Frame); var k = Keyboard.current; return k != null && (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame); }
        public static bool RangedSlotPressed() { if (DemoInput.Active) return DemoInput.Now(DemoInput.slot2Frame); var k = Keyboard.current; return k != null && (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame); }
        public static bool CrouchTogglePressed() { if (DemoInput.Active) return false; var k = Keyboard.current; return k != null && k.cKey.wasPressedThisFrame; }
        public static bool CrouchHeld() { if (DemoInput.Active) return DemoInput.crouch; var k = Keyboard.current; return k != null && k.leftCtrlKey.isPressed; }
        public static bool FireHeld() { if (DemoInput.Active) return false; var m = Mouse.current; return m != null && m.leftButton.isPressed; }
#else
        public static Vector2 Move()
        {
            if (DemoInput.Active) return DemoInput.move;
            float x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            float y = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            return new Vector2(x, y);
        }
        public static bool Run() { if (DemoInput.Active) return DemoInput.run; return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); }
        public static bool ThrowPressed() { if (DemoInput.Active) return DemoInput.Now(DemoInput.fireFrame); return Input.GetMouseButtonDown(0); }
        public static bool AltFirePressed() { if (DemoInput.Active) return false; return Input.GetMouseButtonDown(1); }
        public static Vector2 MousePosition() { if (DemoInput.Active) return DemoInput.mouse; return Input.mousePosition; }
        public static bool RestartPressed() { if (DemoInput.Active) return false; return Input.GetKeyDown(KeyCode.R); }
        public static bool DebugPressed() { if (DemoInput.Active) return false; return Input.GetKeyDown(KeyCode.Tab); }
        public static bool InventoryPressed() { if (DemoInput.Active) return false; return Input.GetKeyDown(KeyCode.I); }
        public static bool InteractPressed() { if (DemoInput.Active) return DemoInput.Now(DemoInput.interactFrame); return Input.GetKeyDown(KeyCode.F); }
        public static bool CancelPressed() { if (DemoInput.Active) return false; return Input.GetKeyDown(KeyCode.Escape); }
        public static bool AimHeld() { if (DemoInput.Active) return DemoInput.aim; return Input.GetMouseButton(1); }
        public static bool ReloadPressed() { if (DemoInput.Active) return DemoInput.Now(DemoInput.reloadFrame); return Input.GetKeyDown(KeyCode.R); }
        public static bool QuickRestartPressed() { if (DemoInput.Active) return false; return Input.GetKeyDown(KeyCode.F5); }
        public static bool MeleeSlotPressed() { if (DemoInput.Active) return DemoInput.Now(DemoInput.slot1Frame); return Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1); }
        public static bool RangedSlotPressed() { if (DemoInput.Active) return DemoInput.Now(DemoInput.slot2Frame); return Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2); }
        public static bool CrouchTogglePressed() { if (DemoInput.Active) return false; return Input.GetKeyDown(KeyCode.C); }
        public static bool CrouchHeld() { if (DemoInput.Active) return DemoInput.crouch; return Input.GetKey(KeyCode.LeftControl); }
        public static bool FireHeld() { if (DemoInput.Active) return false; return Input.GetMouseButton(0); }
#endif
    }
}
