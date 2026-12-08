using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace ProjectLopHoc.UI
{
    public class DashboardManager : MonoBehaviour
    {
        [Header("Tham chiếu 2 Bảng UI")]
        public GameObject lecturerPanel;
        public GameObject studentSlidePanel;

        [Header("Phím tắt đóng/mở")]
        public KeyCode toggleKey = KeyCode.Tab;

        private bool _isLecturer;
        private bool _isOpen = false;
        private bool _xrMode;
        private bool _xrToggleWasPressed;

        private void Start()
        {
            // Kiểm tra quyền từ phiên đăng nhập (bản Web: riêng từng tab)
            _isLecturer = UttSession.IsLecturer;
            _xrMode = !UttWebPresentation.Active && (FindFirstObjectByType<XROrigin>() != null || XRSettings.isDeviceActive);

            // Đóng cả 2 bảng khi mới vào Scene
            if (lecturerPanel != null) lecturerPanel.SetActive(false);
            if (studentSlidePanel != null) studentSlidePanel.SetActive(false);
        }

        private void Update()
        {
            // Bản Web: phím L/Tab do UttClassPanel tự xử lý.
            if (UttWebPresentation.Active) return;
            if (UttWebPresentation.Active && (SceneQuickMenu.IsOpen || UttChat.IsTyping)) return;
            // VR: nút A không mở bảng cũ nữa – bảng lớp học mới (UttClassPanel) mở từ bảng điều khiển chung
            bool togglePressed = _xrMode ? (!UttVrRig.Active && WasXRControllerTogglePressed()) : WasToggleKeyPressed();
            if (togglePressed)
            {
                ToggleDashboard();
            }
        }

        private bool WasXRControllerTogglePressed()
        {
            UnityEngine.XR.InputDevice rightController = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool primaryPressed = false;
            bool pressed = rightController.isValid &&
                           rightController.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out primaryPressed) &&
                           primaryPressed;
            bool pressedThisFrame = pressed && !_xrToggleWasPressed;
            _xrToggleWasPressed = pressed;
            return pressedThisFrame;
        }

        private bool WasToggleKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            if (UttWebPresentation.Active && Keyboard.current.lKey.wasPressedThisFrame)
                return !UttWebPresentation.PointerOverUi ||
                    UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject?.GetComponent<TMPro.TMP_InputField>()?.isFocused != true;

            string controlName = toggleKey.ToString().ToLowerInvariant();
            KeyControl control = Keyboard.current.TryGetChildControl<KeyControl>(controlName);
            return control != null && control.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(toggleKey);
#else
            return false;
#endif
        }

        public void ToggleDashboard()
        {
            // Bản Web: dùng bảng Liquid Glass mới (UttClassPanel), bảng cũ của bản VR luôn tắt.
            if (UttWebPresentation.Active)
            {
                if (lecturerPanel != null) lecturerPanel.SetActive(false);
                if (studentSlidePanel != null) studentSlidePanel.SetActive(false);
                UttClassPanel.Toggle();
                return;
            }

            _isOpen = !_isOpen;

            if (_isLecturer)
            {
                if (lecturerPanel != null) lecturerPanel.SetActive(_isOpen);
            }
            else
            {
                if (studentSlidePanel != null) studentSlidePanel.SetActive(_isOpen);
            }

            // Mouse cursor is only relevant in desktop mode; XR panels use the tracked ray.
            if (!_xrMode && !UttWebPresentation.Active)
            {
                Cursor.lockState = _isOpen ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = _isOpen;
            }
        }
    }
}
