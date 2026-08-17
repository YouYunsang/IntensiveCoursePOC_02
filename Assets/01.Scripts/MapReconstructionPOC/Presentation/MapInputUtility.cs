using UnityEngine;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MapReconstruction.Poc
{
    /// <summary>
    /// Unity Input System과 Legacy Input의 차이를 Presentation 계층에서 격리합니다.
    /// </summary>
    internal static class MapInputUtility
    {
        /// <summary>
        /// 현재 마우스 포인터의 화면 좌표를 반환합니다.
        /// </summary>
        public static Vector2 GetPointerPosition()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }

        /// <summary>
        /// 이번 Frame에 마우스 왼쪽 버튼을 눌렀는지 반환합니다.
        /// </summary>
        public static bool WasLeftPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        /// <summary>
        /// 이번 Frame에 마우스 왼쪽 버튼을 놓았는지 반환합니다.
        /// </summary>
        public static bool WasLeftReleasedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
#else
            return Input.GetMouseButtonUp(0);
#endif
        }

        /// <summary>
        /// 마우스 왼쪽 버튼이 현재 눌려 있는지 반환합니다.
        /// </summary>
        public static bool IsLeftHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
            return Input.GetMouseButton(0);
#endif
        }

        /// <summary>
        /// 이번 Frame에 마우스 오른쪽 버튼을 눌렀는지 반환합니다.
        /// </summary>
        public static bool WasRightPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(1);
#endif
        }

        /// <summary>
        /// 이번 Frame에 마우스 오른쪽 버튼을 놓았는지 반환합니다.
        /// </summary>
        public static bool WasRightReleasedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.rightButton.wasReleasedThisFrame;
#else
            return Input.GetMouseButtonUp(1);
#endif
        }

        /// <summary>
        /// 마우스 오른쪽 버튼이 현재 눌려 있는지 반환합니다.
        /// </summary>
        public static bool IsRightHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
            return Input.GetMouseButton(1);
#endif
        }

        /// <summary>
        /// 마우스 가운데 버튼이 현재 눌려 있는지 반환합니다.
        /// </summary>
        public static bool IsMiddleHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.middleButton.isPressed;
#else
            return Input.GetMouseButton(2);
#endif
        }

        /// <summary>
        /// 이번 Frame의 마우스 이동 Delta를 반환합니다.
        /// </summary>
        public static Vector2 GetPointerDelta()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#else
            return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
#endif
        }

        /// <summary>
        /// 이번 Frame의 휠 스크롤 Delta를 반환합니다.
        /// </summary>
        public static float GetScrollDelta()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#else
            return Input.mouseScrollDelta.y * 120f;
#endif
        }

        /// <summary>
        /// Rotate 단축키 R을 이번 Frame에 눌렀는지 반환합니다.
        /// </summary>
        public static bool WasRotatePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }

        /// <summary>
        /// Delete 또는 Backspace 단축키를 이번 Frame에 눌렀는지 반환합니다.
        /// </summary>
        public static bool WasDeletePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null
                && (Keyboard.current.deleteKey.wasPressedThisFrame || Keyboard.current.backspaceKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace);
#endif
        }

        /// <summary>
        /// Escape 단축키를 이번 Frame에 눌렀는지 반환합니다.
        /// </summary>
        public static bool WasCancelPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        /// <summary>
        /// Ctrl+Z Undo 단축키를 이번 Frame에 눌렀는지 반환합니다.
        /// </summary>
        public static bool WasUndoPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null)
                return false;

            bool controlHeld = Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed;
            return controlHeld && Keyboard.current.zKey.wasPressedThisFrame;
#else
            bool controlHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            return controlHeld && Input.GetKeyDown(KeyCode.Z);
#endif
        }

        /// <summary>
        /// Ctrl+Y Redo 단축키를 이번 Frame에 눌렀는지 반환합니다.
        /// </summary>
        public static bool WasRedoPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null)
                return false;

            bool controlHeld = Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed;
            return controlHeld && Keyboard.current.yKey.wasPressedThisFrame;
#else
            bool controlHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            return controlHeld && Input.GetKeyDown(KeyCode.Y);
#endif
        }

        /// <summary>
        /// 포인터가 런타임 UI 위에 있어 지도 입력을 막아야 하는지 검사합니다.
        /// </summary>
        public static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
