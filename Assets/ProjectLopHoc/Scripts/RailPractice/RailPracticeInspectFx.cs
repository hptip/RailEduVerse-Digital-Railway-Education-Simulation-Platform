using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Hiệu ứng kiểm tra tại chỗ cho Thực hành bảo trì:
/// - Ảnh cận cảnh: không vẽ mũi tên vàng, tự tìm góc nhìn rõ (thử nhiều hướng, bỏ góc bị che), đèn pin chiếu vào chỗ hư hỏng.
/// - Dùng dụng cụ kiểm tra: camera cận cảnh zoom vào, dụng cụ hiện tại đúng chỗ và thao tác (cờ lê cắm vào bu lông rồi vặn,
///   thước lá đút vào khe kẹp, thước kẹp áp lên chỗ sứt, đầu dò siêu âm trượt trên mặt ray, đèn pin quét) rồi mới ra kết quả.
/// - Bảo trì: khi giữ để siết / mài / kích / làm sạch, dụng cụ ở ngay vị trí xử lý và chuyển động theo tiến độ (không cầm từ xa).
/// </summary>
public partial class RailPracticeManager
{
    const int NoInspectLayer = 30;   // lớp camera cận cảnh bỏ qua (mũi tên chỉ dẫn)
    Light _inspectLight;
    GameObject _fxTool;
    bool _toolAnimating;
    float _inspectFov = 34f;

    // ---------------------------------------------------------------- góc nhìn cận cảnh
    static void SetLayer(GameObject go, int layer) { foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }

    float PartSize(PartKey part, Vector3 target)
    {
        var mod = FindModule(part.module);
        if (mod != null && part.kind != Kind.Rail)
        {
            Transform[] arr = part.kind == Kind.Clip ? mod.clips : part.kind == Kind.Bolt ? mod.bolts : mod.pads;
            if (arr != null && part.index >= 0 && part.index < arr.Length && arr[part.index] != null)
            {
                var r = arr[part.index].GetComponentInChildren<Renderer>();
                if (r != null) return Mathf.Clamp(r.bounds.size.magnitude, 0.08f, 0.6f);
            }
        }
        var d = FindDefect(part);
        if (d != null && d.type == Defect.Obstacle) return 0.9f;
        return 0.3f;
    }

    /// <summary>Đặt camera cận cảnh: thử các hướng quanh mục tiêu, chọn hướng gần với hướng người chơi đang nhìn mà không bị vật khác che.</summary>
    void PlaceInspectCamera(PartKey part, Vector3 target)
    {
        if (_arrow != null && _arrow.layer != NoInspectLayer) SetLayer(_arrow, NoInspectLayer);
        _inspectCam.cullingMask &= ~(1 << NoInspectLayer);
        float size = PartSize(part, target);
        float dist = Mathf.Clamp(size * 2.6f, 0.32f, 1.6f);
        var cam = Camera.main;
        Vector3 view = cam != null ? target - cam.transform.position : forward; view.y = 0f;
        if (view.sqrMagnitude < 1e-4f) view = forward;
        view.Normalize();
        Vector3 best = target - view * dist * 0.75f + Vector3.up * dist * 0.65f; float bestScore = float.MinValue;
        float[] yaws = { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 180f };
        float[] pitches = { 42f, 60f, 28f };
        foreach (float pitch in pitches)
            foreach (float yaw in yaws)
            {
                Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * -view;
                Vector3 pos = target + (dir * Mathf.Cos(pitch * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(pitch * Mathf.Deg2Rad)) * dist;
                // bị che: tia từ camera tới mục tiêu chạm vật khác ở xa mục tiêu
                bool blocked = Physics.Linecast(pos, target, out var hit, ~0, QueryTriggerInteraction.Ignore) && (hit.point - target).magnitude > Mathf.Max(0.06f, size * 0.4f)
                               && (_player == null || !hit.collider.transform.IsChildOf(_player.transform));
                float score = -Mathf.Abs(yaw) * 0.02f - Mathf.Abs(pitch - 42f) * 0.01f - (blocked ? 100f : 0f);
                if (score > bestScore) { bestScore = score; best = pos; }
            }
        _inspectFov = 34f;
        _inspectCam.fieldOfView = _inspectFov;
        _inspectCam.transform.position = best;
        _inspectCam.transform.rotation = Quaternion.LookRotation(target - best, Vector3.up);
        // đèn pin: làm rõ chỗ hư hỏng trong ảnh cận cảnh (và tại hiện trường, như soi đèn thật)
        if (_inspectLight == null)
        {
            var lg = new GameObject("DenPinKiemTra");
            lg.transform.SetParent(_inspectCam.transform, false);
            _inspectLight = lg.AddComponent<Light>();
            _inspectLight.type = LightType.Spot; _inspectLight.spotAngle = 40f; _inspectLight.range = 4f;
            _inspectLight.intensity = 1.3f; _inspectLight.color = new Color(1f, 0.97f, 0.9f); _inspectLight.shadows = LightShadows.None;
        }
        _inspectLight.enabled = true;
        _inspectTarget = target;
    }

    Vector3 _inspectTarget;

    void InspectFxUpdate()
    {
        if (_inspectLight != null && _inspectCam != null) _inspectLight.enabled = _inspectCam.enabled;
    }

    // ---------------------------------------------------------------- mô hình dụng cụ (khối đơn giản, vật liệu có trong build)
    GameObject ToolModel(int kind)
    {
        var root = new GameObject("DungCu_" + kind);
        root.transform.SetParent(transform, false);
        Material steel = TintMat(new Color(0.72f, 0.74f, 0.78f), 0.8f), dark = TintMat(new Color(0.12f, 0.12f, 0.14f), 0.2f),
                 red = TintMat(new Color(0.85f, 0.18f, 0.12f), 0.2f), yellow = TintMat(new Color(1f, 0.78f, 0.1f), 0.2f), blue = TintMat(new Color(0.15f, 0.35f, 0.8f), 0.2f);
        void P(PrimitiveType t, Vector3 pos, Vector3 size, Material m, Vector3 euler = default)
        {
            var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(root.transform, false); g.transform.localPosition = pos; g.transform.localScale = size; g.transform.localEulerAngles = euler;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }
        switch (kind)
        {
            case 0: // đèn pin
                P(PrimitiveType.Cylinder, new Vector3(0, 0, 0), new Vector3(0.035f, 0.09f, 0.035f), dark, new Vector3(90, 0, 0));
                P(PrimitiveType.Cylinder, new Vector3(0, 0, 0.1f), new Vector3(0.05f, 0.02f, 0.05f), yellow, new Vector3(90, 0, 0));
                break;
            case 1: // cờ lê lực: khẩu cắm vào đầu bu lông + cán dài
                P(PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0), new Vector3(0.05f, 0.03f, 0.05f), steel);
                P(PrimitiveType.Cylinder, new Vector3(0, 0.075f, 0), new Vector3(0.025f, 0.02f, 0.025f), steel);
                P(PrimitiveType.Cube, new Vector3(0.23f, 0.085f, 0), new Vector3(0.46f, 0.022f, 0.03f), steel);
                P(PrimitiveType.Cube, new Vector3(0.44f, 0.085f, 0), new Vector3(0.12f, 0.035f, 0.04f), red);
                break;
            case 2: // thước lá: bó lá thép mỏng
                for (int i = 0; i < 4; i++) P(PrimitiveType.Cube, new Vector3(0.09f, 0.002f * i, 0), new Vector3(0.18f, 0.0012f, 0.018f), steel, new Vector3(0, i * 6f, 0));
                P(PrimitiveType.Cube, new Vector3(0.2f, 0.004f, 0), new Vector3(0.05f, 0.012f, 0.022f), dark);
                break;
            case 3: // thước kẹp
                P(PrimitiveType.Cube, new Vector3(0.1f, 0, 0), new Vector3(0.22f, 0.008f, 0.02f), steel);
                P(PrimitiveType.Cube, new Vector3(0, -0.02f, 0), new Vector3(0.008f, 0.05f, 0.02f), steel);
                P(PrimitiveType.Cube, new Vector3(0.06f, -0.02f, 0), new Vector3(0.008f, 0.05f, 0.02f), steel);
                P(PrimitiveType.Cube, new Vector3(0.06f, 0.012f, 0), new Vector3(0.04f, 0.016f, 0.024f), dark);
                break;
            case 4: // máy siêu âm: đầu dò trên mặt ray + dây
                P(PrimitiveType.Cube, new Vector3(0, 0.02f, 0), new Vector3(0.05f, 0.03f, 0.04f), blue);
                P(PrimitiveType.Cylinder, new Vector3(0, 0.12f, 0), new Vector3(0.012f, 0.08f, 0.012f), dark);
                break;
            case 5: // chổi sắt
                P(PrimitiveType.Cube, new Vector3(0, 0.03f, 0), new Vector3(0.12f, 0.02f, 0.05f), red);
                P(PrimitiveType.Cube, new Vector3(0, 0.01f, 0), new Vector3(0.11f, 0.02f, 0.045f), steel);
                P(PrimitiveType.Cylinder, new Vector3(0.12f, 0.08f, 0), new Vector3(0.02f, 0.1f, 0.02f), dark, new Vector3(0, 0, -60));
                break;
            case 6: // kích nâng ray
                P(PrimitiveType.Cube, new Vector3(0, 0.04f, 0), new Vector3(0.12f, 0.08f, 0.1f), yellow);
                P(PrimitiveType.Cylinder, new Vector3(0, 0.1f, 0), new Vector3(0.05f, 0.05f, 0.05f), steel);
                break;
            case 7: // máy mài
                P(PrimitiveType.Cylinder, new Vector3(0, 0.02f, 0), new Vector3(0.12f, 0.006f, 0.12f), dark);
                P(PrimitiveType.Cube, new Vector3(0.12f, 0.05f, 0), new Vector3(0.2f, 0.05f, 0.06f), blue);
                break;
            default: // bút sơn / tay
                P(PrimitiveType.Cylinder, new Vector3(0, 0.06f, 0), new Vector3(0.02f, 0.06f, 0.02f), yellow);
                break;
        }
        foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return root;
    }

    /// <summary>Dụng cụ kiểm tra (chỉ số CheckToolNames) → mô hình.</summary>
    static int ModelForCheck(int tool) => tool;

    /// <summary>Thao tác kiểm tra tại chỗ, xong mới gọi done (ghi kết quả đo).</summary>
    IEnumerator InspectToolRoutine(int tool, Vector3 target, Action done)
    {
        _toolAnimating = true;
        if (_fxTool != null) Destroy(_fxTool);
        _fxTool = ToolModel(ModelForCheck(tool));
        Vector3 side = _inspectCam != null ? Vector3.ProjectOnPlane(_inspectCam.transform.right, Vector3.up).normalized : Vector3.right;
        Quaternion baseRot = Quaternion.LookRotation(Vector3.Cross(side, Vector3.up), Vector3.up);
        float fov0 = _inspectFov, t0 = Time.time, dur = tool == 0 ? 1.2f : 1.6f;
        while (Time.time - t0 < dur)
        {
            float u = (Time.time - t0) / dur, e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 2f));
            if (_inspectCam != null) _inspectCam.fieldOfView = Mathf.Lerp(fov0, fov0 * 0.6f, e); // zoom vào chỗ kiểm tra
            Vector3 pos = target; Quaternion rot = baseRot;
            switch (tool)
            {
                case 0: pos = target + Vector3.up * 0.18f - side * 0.12f; rot = Quaternion.LookRotation(target + side * Mathf.Sin(u * 9f) * 0.08f - pos); break;
                case 1: pos = target + Vector3.up * Mathf.Lerp(0.12f, 0f, e); rot = baseRot * Quaternion.Euler(0f, Mathf.Max(0f, u - 0.45f) * 160f, 0f); break;
                case 2: pos = target - side * Mathf.Lerp(0.22f, 0.04f, e) + Vector3.up * 0.005f; rot = Quaternion.LookRotation(side, Vector3.up) * Quaternion.Euler(0, -90, 0); break;
                case 3: pos = target + Vector3.up * Mathf.Lerp(0.1f, 0.02f, e) - side * 0.05f; break;
                case 4: pos = target + Vector3.up * 0.005f + forward * Mathf.Sin(u * Mathf.PI * 2f) * 0.12f; rot = Quaternion.LookRotation(forward, Vector3.up); break;
            }
            _fxTool.transform.SetPositionAndRotation(pos, rot);
            yield return null;
        }
        if (_inspectCam != null) _inspectCam.fieldOfView = fov0;
        if (_fxTool != null) Destroy(_fxTool, 0.6f);
        _fxTool = null;
        _toolAnimating = false;
        done?.Invoke();
    }

    // ---------------------------------------------------------------- bảo trì: dụng cụ tại vị trí xử lý
    static int ModelForStep(string label)
    {
        string l = label.ToLowerInvariant();
        if (l.Contains("chổi") || l.Contains("làm sạch")) return 5;
        if (l.Contains("kích")) return 6;
        if (l.Contains("mài")) return 7;
        if (l.Contains("siết") || l.Contains("nới") || l.Contains("cờ lê")) return 1;
        return 8;
    }

    void ProcToolUpdate()
    {
        var st = _proc != null ? _proc.Cur : null;
        bool want = st != null && (st.kind == StepKind.Hold || st.kind == StepKind.Click);
        if (!want) { if (_fxTool != null && !_toolAnimating) { Destroy(_fxTool); _fxTool = null; } return; }
        int kind = ModelForStep(st.label);
        if (_fxTool == null || _fxTool.name != "DungCu_" + kind) { if (_fxTool != null) Destroy(_fxTool); _fxTool = ToolModel(kind); }
        Vector3 target = _proc.rec.point;
        var cam = Camera.main;
        Vector3 side = cam != null ? Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized : Vector3.right;
        Quaternion baseRot = Quaternion.LookRotation(Vector3.Cross(side, Vector3.up), Vector3.up);
        float p = _proc.progress, t = Time.time;
        Vector3 pos = target + Vector3.up * 0.1f; Quaternion rot = baseRot;
        switch (kind)
        {
            case 1: pos = target + Vector3.up * (p > 0f ? 0f : 0.08f); rot = baseRot * Quaternion.Euler(0f, p * 540f, 0f); break;            // vặn theo tiến độ
            case 5: pos = target + Vector3.up * 0.01f + side * Mathf.Sin(t * 14f) * (p > 0f ? 0.05f : 0f); break;                              // chà qua lại
            case 6: pos = target - side * 0.18f + Vector3.up * Mathf.Lerp(-0.05f, 0.02f, p); break;                                           // kích nâng dần
            case 7: pos = target + Vector3.up * 0.02f + forward * Mathf.Sin(t * 6f) * (p > 0f ? 0.06f : 0f); rot = baseRot * Quaternion.Euler(0, t * 900f * (p > 0f ? 1f : 0f), 0); break;
            default: pos = target + Vector3.up * (0.06f + Mathf.Sin(t * 4f) * 0.01f); break;
        }
        _fxTool.transform.SetPositionAndRotation(pos, rot);
    }
}
