using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace OneSecondDelivery.Core
{
    /// <summary>
    /// Unity 6 New Input System과 Legacy Input Manager 양쪽 모두를 지원하는 확장 입력 어댑터.
    /// </summary>
    public static class InputAdapter
    {
        public static Vector2 GetMouseScreenPosition()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }

        public static Vector2 GetMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#else
            return new Vector2(Input.GetAxisRaw("Mouse X") * 12f, Input.GetAxisRaw("Mouse Y") * 12f);
#endif
        }

        public static bool GetMouseLeftDown()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        public static bool GetMouseLeftHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
            return Input.GetMouseButton(0);
#endif
        }

        public static bool GetMouseLeftUp()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
#else
            return Input.GetMouseButtonUp(0);
#endif
        }

        public static bool GetMouseRightHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
            return Input.GetMouseButton(1);
#endif
        }

        public static bool GetMouseMiddleHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.middleButton.isPressed;
#else
            return Input.GetMouseButton(2);
#endif
        }

        public static float GetMouseScrollDeltaY()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null)
            {
                return 0f;
            }

            float raw = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(raw) > 10f)
            {
                raw /= 120f;
            }
            return raw;
#else
            return Input.mouseScrollDelta.y;
#endif
        }

        public static Vector2 GetPanAxis()
        {
            Vector2 axis = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) axis.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) axis.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) axis.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) axis.y += 1f;
            }
#else
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) axis.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) axis.x += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) axis.y -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) axis.y += 1f;
#endif
            return axis.sqrMagnitude > 1f ? axis.normalized : axis;
        }

        public static bool GetKeyDown(KeyCode keyCode)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return false;
            }

            return keyCode switch
            {
                KeyCode.Tab => kb.tabKey.wasPressedThisFrame,
                KeyCode.Space => kb.spaceKey.wasPressedThisFrame,
                KeyCode.Escape => kb.escapeKey.wasPressedThisFrame,
                KeyCode.Alpha1 => kb.digit1Key.wasPressedThisFrame,
                KeyCode.Alpha2 => kb.digit2Key.wasPressedThisFrame,
                KeyCode.Alpha3 => kb.digit3Key.wasPressedThisFrame,
                KeyCode.Alpha4 => kb.digit4Key.wasPressedThisFrame,
                KeyCode.Alpha5 => kb.digit5Key.wasPressedThisFrame,
                KeyCode.Alpha6 => kb.digit6Key.wasPressedThisFrame,
                KeyCode.R => kb.rKey.wasPressedThisFrame,
                KeyCode.G => kb.gKey.wasPressedThisFrame,
                KeyCode.M => kb.mKey.wasPressedThisFrame,
                KeyCode.F => kb.fKey.wasPressedThisFrame,
                KeyCode.E => kb.eKey.wasPressedThisFrame,
                KeyCode.X => kb.xKey.wasPressedThisFrame,
                KeyCode.LeftShift => kb.leftShiftKey.wasPressedThisFrame,
                KeyCode.RightShift => kb.rightShiftKey.wasPressedThisFrame,
                KeyCode.Return => kb.enterKey.wasPressedThisFrame,
                KeyCode.KeypadEnter => kb.numpadEnterKey.wasPressedThisFrame,
                _ => false
            };
#else
            return Input.GetKeyDown(keyCode);
#endif
        }

        public static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
