using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Thực hành bảo trì trên kính VR: tia tay phải thay chuột. Cò phải bấm = chuột trái bấm (kiểm tra chi tiết, đặt cấu kiện),
/// giữ cò = giữ chuột (siết, mài, kích). Bảng giao diện bấm bằng tia (XR Interaction Toolkit); A = Enter, B = Esc, ☰ = menu nổi
/// (Bảng nhiệm vụ, Chụp ảnh, Xoay cấu kiện, Hồ sơ) do UttVrRig chuyển thành phím – dùng chung logic với bản Web.
/// </summary>
public partial class RailPracticeManager
{
    InputDevice _vrRight;
    bool _vrTrigPrev, _vrGripPrev, _vrStickPrev;
    XRRayInteractor _vrRay;

    Transform VrRayOrigin()
    {
        if (_vrRay == null)
        {
            foreach (var r in FindObjectsByType<XRRayInteractor>(FindObjectsSortMode.None))
            {
                if (r.handedness == InteractorHandedness.Right || r.name.ToLowerInvariant().Contains("right")) { _vrRay = r; break; }
            }
        }
        return _vrRay != null ? (_vrRay.rayOriginTransform != null ? _vrRay.rayOriginTransform : _vrRay.transform) : null;
    }

    void VrPointerUpdate()
    {
        if (!UttVrRig.Active) return;
        if (!_vrRight.isValid) _vrRight = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool trig = _vrRight.isValid &&
                    ((_vrRight.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool b) && b) ||
                     (_vrRight.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float f) && f > 0.55f));
        bool grip = _vrRight.isValid && _vrRight.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool g) && g;
        bool stick = _vrRight.isValid && _vrRight.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out bool sc) && sc;
        bool down = trig && !_vrTrigPrev, up = !trig && _vrTrigPrev;
        bool gripDown = grip && !_vrGripPrev, stickDown = stick && !_vrStickPrev;
        _vrTrigPrev = trig; _vrGripPrev = grip; _vrStickPrev = stick;
        var origin = VrRayOrigin();
        if (origin == null) return;
        // Cầm – lắp cấu kiện bằng NẮM (grip) như cầm thật; bấm cần phải để xoay cấu kiện 90°
        if (_proc != null && _proc.Cur != null && (_proc.Cur.kind == StepKind.Place || _proc.Cur.kind == StepKind.Remove) && !ProcUiModal)
        {
            if (stickDown) { ProcPointer(false, false, false, Vector2.zero, true, false); return; }
            if (gripDown) { ProcPointer(true, true, false, Vector2.zero, false, false, new Ray(origin.position, origin.forward)); return; }
        }
        if (!trig && !up) return;
        // tia đang trỏ vào bảng giao diện: để XR Interaction Toolkit xử lý nút bấm
        if (_vrRay != null && _vrRay.TryGetCurrentUIRaycastResult(out var ui) && ui.gameObject != null) return;
        var ray = new Ray(origin.position, origin.forward);
        if (_proc != null && _proc.Cur != null && _proc.Cur.kind != StepKind.Verify && !ProcUiModal)
        {
            ProcPointer(down, trig, up, Vector2.zero, false, false, ray);
            return;
        }
        if (down && !_pickOpen && !UiOpen && !_toolBusy) TryPickRay(ray);
    }
}
