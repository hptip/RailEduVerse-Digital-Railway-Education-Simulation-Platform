using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Quy trình bảo trì có thao tác thật: chọn đúng biện pháp xong, người học phải tự làm từng bước –
/// chụp ảnh trước, chuẩn bị dụng cụ/vật tư, tháo/nới, cầm-xoay-lắp cấu kiện vào đúng vị trí (điểm lắp),
/// giữ dụng cụ để siết/mài/kích, kiểm tra lại bằng dụng cụ đo, chụp ảnh sau, xác nhận và lập hồ sơ.
/// Mỗi bước chỉ hoàn thành khi thao tác đúng (không có nút "Tiếp tục"). Web: chuột trái / R xoay / Enter;
/// VR: cò phải trỏ-bấm-giữ, nút trên bảng (dùng chung logic).
/// Trình tự kỹ thuật bám theo RepairSteps – cần chuyên môn xác minh trước khi dùng làm hướng dẫn thực tế.
/// </summary>
public partial class RailPracticeManager
{
    enum StepKind { PhotoBefore, Prepare, Hold, Click, Place, Remove, Verify, PhotoAfter }

    sealed class ProcStep
    {
        public StepKind kind; public string label; public float seconds; public int tool = -1; public bool torque;
        public ProcStep(StepKind k, string l, float s = 0f) { kind = k; label = l; seconds = s; }
    }

    sealed class Procedure
    {
        public DefectRec rec; public int method; public Action onDone;
        public List<ProcStep> steps = new List<ProcStep>();
        public int idx; public float progress; public int errors; public float start;
        public Texture2D before, after; public bool restored;
        public GameObject held, ghost, ring;
        public int rotOffset;               // 0..3 × 90°: hướng sai của cấu kiện đang cầm
        public Quaternion heldBaseRot;
        public ProcStep Cur => idx < steps.Count ? steps[idx] : null;
    }

    static readonly string[] ItemNames =
    {
        "Kẹp SKL mới", "Bu lông (vít đường) mới", "Cờ lê lực", "Chổi sắt làm sạch", "Sơn đánh dấu",
        "Kích nâng ray", "Kẹp ray khẩn cấp", "Máy mài ray", "Thước kẹp / thước biên dạng", "Găng tay, kính bảo hộ",
    };
    /// <summary>Dụng cụ, vật tư cần chuẩn bị theo từng loại hư hỏng (luôn kèm đồ bảo hộ).</summary>
    static readonly int[][] ItemsFor =
    {
        new[] { 0, 2, 3, 9 }, new[] { 2, 9 }, new[] { 1, 2, 3, 9 }, new[] { 2, 4, 9 },
        new[] { 2, 5, 9 }, new[] { 6, 2, 9 }, new[] { 7, 8, 9 }, new[] { 9 },
    };
    /// <summary>Dụng cụ đo để kiểm tra lại sau xử lý (chỉ số trong CheckToolNames).</summary>
    static readonly int[] VerifyTool = { 2, 2, 1, 1, 3, 4, 3, 0 };

    Procedure _proc;
    readonly List<(string what, string where, int errors, float secs, Texture2D before, Texture2D after)> _repairLog =
        new List<(string, string, int, float, Texture2D, Texture2D)>();
    int _procErrorsTotal;

    static List<ProcStep> BuildSteps(Defect t)
    {
        var s = new List<ProcStep> { new ProcStep(StepKind.PhotoBefore, "Chụp ảnh hiện trạng trước khi xử lý"), new ProcStep(StepKind.Prepare, "Chuẩn bị dụng cụ, vật tư (xe dụng cụ)") };
        switch (t)
        {
            case Defect.MissingClip:
                s.Add(new ProcStep(StepKind.Hold, "Làm sạch bản đệm góc và lỗ vít bằng chổi sắt", 1.5f));
                s.Add(new ProcStep(StepKind.Place, "Cầm kẹp SKL mới, xoay đúng hướng, đặt lên bản đệm góc"));
                s.Add(new ProcStep(StepKind.Hold, "Siết vít đường bằng cờ lê lực đến mô-men quy định", 3f) { torque = true });
                break;
            case Defect.LooseClip:
                s.Add(new ProcStep(StepKind.Hold, "Nới vít đường để tháo kẹp", 1.5f));
                s.Add(new ProcStep(StepKind.Place, "Cầm kẹp, kiểm tra rồi đặt lại đúng vị trí trên bản đệm góc"));
                s.Add(new ProcStep(StepKind.Hold, "Siết vít đường bằng cờ lê lực đến mô-men quy định", 3f) { torque = true });
                break;
            case Defect.MissingBolt:
                s.Add(new ProcStep(StepKind.Click, "Kiểm tra chốt nhựa trong lỗ vít (bấm vào lỗ vít)"));
                s.Add(new ProcStep(StepKind.Hold, "Làm sạch lỗ vít bằng chổi sắt", 1.5f));
                s.Add(new ProcStep(StepKind.Place, "Cầm bu lông mới, xoay đúng hướng, lắp vào lỗ vít"));
                s.Add(new ProcStep(StepKind.Hold, "Siết bu lông bằng cờ lê lực đến mô-men quy định", 3f) { torque = true });
                break;
            case Defect.LooseBolt:
                s.Add(new ProcStep(StepKind.Hold, "Siết bu lông bằng cờ lê lực đến mô-men quy định", 3f) { torque = true });
                s.Add(new ProcStep(StepKind.Click, "Đánh dấu sơn lên đầu bu lông (bấm vào bu lông)"));
                break;
            case Defect.PadShifted:
                s.Add(new ProcStep(StepKind.Hold, "Nới kẹp hai bên đế ray", 1.5f));
                s.Add(new ProcStep(StepKind.Hold, "Kích nâng nhẹ ray (giữ kích)", 2f));
                s.Add(new ProcStep(StepKind.Place, "Cầm tấm đệm, đẩy về đúng vị trí dưới đế ray"));
                s.Add(new ProcStep(StepKind.Hold, "Hạ kích, siết lại kẹp bằng cờ lê lực", 2.5f) { torque = true });
                break;
            case Defect.RailCrack:
                s.Add(new ProcStep(StepKind.Click, "Báo hạn chế tốc độ: đặt biển cảnh báo cạnh vị trí nứt (bấm vào ray)"));
                s.Add(new ProcStep(StepKind.Place, "Cầm kẹp ray khẩn cấp, đặt ôm qua vết nứt"));
                s.Add(new ProcStep(StepKind.Hold, "Siết bu lông kẹp ray khẩn cấp", 3f) { torque = true });
                break;
            case Defect.RailSpalling:
                s.Add(new ProcStep(StepKind.Hold, "Mài phẳng mép vỡ theo biên dạng đầu ray (giữ máy mài)", 4f));
                break;
            case Defect.Obstacle:
                s.Add(new ProcStep(StepKind.Remove, "Nhấc vật cản, mang ra khỏi phạm vi đường, đặt vào vị trí tập kết"));
                break;
        }
        s.Add(new ProcStep(StepKind.Verify, "Kiểm tra lại bằng dụng cụ đo") { tool = VerifyTool[(int)t] });
        s.Add(new ProcStep(StepKind.PhotoAfter, "Chụp ảnh sau khi xử lý"));
        return s;
    }

    // ---------------------------------------------------------------- bắt đầu / kết thúc
    void StartProcedure(DefectRec rec, int method, Action onDone)
    {
        CancelProcedure(false);
        _proc = new Procedure { rec = rec, method = method, onDone = onDone, steps = BuildSteps(rec.type), start = Time.time };
        _procPanel.transform.SetAsLastSibling();
        _procPanel.SetActive(true);
        EnterStep();
        Toast($"Bắt đầu quy trình: <b>{RepairNames[method - 1]}</b> – làm theo bảng bên phải.");
    }

    void CancelProcedure(bool notify)
    {
        if (_proc == null) return;
        if (_proc.restored)
        {
            // Đã sửa xong (chỉ còn kiểm tra lại / chụp ảnh): không "huỷ" về trạng thái lỗi được → kết thúc quy trình, ghi nhận thiếu bước.
            // Trước đây huỷ ở bước này làm chi tiết coi như đã sửa nhưng bài hướng dẫn kẹt ở bước cũ (mũi tên vẫn chỉ, bấm báo "không cần xử lý").
            _proc.errors++;
            if (notify) Toast("<color=#FFD77A>Kết thúc quy trình:</color> chi tiết đã sửa nhưng thiếu bước kiểm tra lại / chụp ảnh (ghi nhận thao tác sai).");
            CompleteProcedure();
            return;
        }
        CleanupStepObjects();
        // cấu kiện đang cầm/đã nhấc mà chưa lắp xong: trả về hiện trạng có lỗi
        if (!_proc.restored)
        {
            if (_proc.rec.target != null && _proc.rec.type != Defect.MissingClip && _proc.rec.type != Defect.MissingBolt) _proc.rec.target.gameObject.SetActive(true);
            foreach (var g in _proc.rec.spawned) if (g != null) g.SetActive(true);
        }
        _proc = null;
        if (_procPanel != null) _procPanel.SetActive(false);
        if (_prepPanel != null) _prepPanel.SetActive(false);
        if (notify) Toast("Đã huỷ quy trình – chi tiết vẫn còn lỗi.");
    }

    void CleanupStepObjects()
    {
        if (_proc == null) return;
        if (_proc.held != null) Destroy(_proc.held);
        if (_proc.ghost != null) Destroy(_proc.ghost);
        if (_proc.ring != null) Destroy(_proc.ring);
        _proc.held = _proc.ghost = _proc.ring = null;
    }

    void EnterStep()
    {
        CleanupStepObjects();
        _proc.progress = 0f;
        var st = _proc.Cur;
        if (st == null) { CompleteProcedure(); return; }
        // Bước cuối trước "kiểm tra lại": đã thao tác xong phần sửa → chi tiết trở về trạng thái tốt
        if (st.kind == StepKind.Verify && !_proc.restored) { RestoreDefect(_proc.rec); _proc.restored = true; }
        if (st.kind == StepKind.Hold || st.kind == StepKind.Click) _proc.ring = MakeRing(_proc.rec.point);
        if (st.kind == StepKind.Place) SetupPlace();
        if (st.kind == StepKind.Remove) SetupRemove();
        RefreshProc();
    }

    void NextProcStep(string feedback = null)
    {
        if (feedback != null) Toast("<color=#3DDC97>Đúng.</color> " + feedback);
        _proc.idx++;
        EnterStep();
    }

    void CompleteProcedure()
    {
        var p = _proc;
        if (!p.restored) RestoreDefect(p.rec);
        _repairLog.Add((DefectNames[(int)p.rec.type] + " → " + RepairNames[p.method - 1], StripTags(PartLabel(p.rec.part)), p.errors, Time.time - p.start, p.before, p.after));
        _procErrorsTotal += p.errors;
        _proc = null;
        _procPanel.SetActive(false);
        p.onDone?.Invoke();
    }

    void ProcError(string msg)
    {
        _proc.errors++;
        Toast("<color=#FF9C8A>Chưa đúng:</color> " + msg);
        RefreshProc();
    }

    // ---------------------------------------------------------------- đối tượng trong cảnh
    GameObject MakeRing(Vector3 p)
    {
        var r = Shape(PrimitiveType.Cylinder, "VongChiDan", p + Vector3.up * 0.01f, Quaternion.identity, new Vector3(0.22f, 0.003f, 0.22f), TintMat(new Color(1f, 0.85f, 0.1f), 0f));
        return r;
    }

    Transform PlaceSource()
    {
        var r = _proc.rec;
        if (r.type == Defect.RailCrack) return null;
        return r.target;
    }

    void SetupPlace()
    {
        var r = _proc.rec;
        Vector3 gPos; Quaternion gRot; GameObject model;
        if (r.type == Defect.RailCrack)
        {
            // kẹp ray khẩn cấp: 2 má thép ôm qua vết nứt
            model = new GameObject("KepRayKhanCap");
            var mat = TintMat(new Color(0.85f, 0.35f, 0.1f), 0.6f);
            Vector3 n = Vector3.Cross(Vector3.up, forward).normalized;
            Piece2(model.transform, new Vector3(0.07f, 0f, 0f), new Vector3(0.025f, 0.09f, 0.5f), mat);
            Piece2(model.transform, new Vector3(-0.07f, 0f, 0f), new Vector3(0.025f, 0.09f, 0.5f), mat);
            Piece2(model.transform, new Vector3(0f, -0.06f, 0f), new Vector3(0.17f, 0.02f, 0.5f), mat);
            gPos = r.point + Vector3.down * 0.06f; gRot = Quaternion.LookRotation(forward, Vector3.up);
        }
        else
        {
            var t = r.target;
            gPos = t.parent != null ? t.parent.TransformPoint(r.pos) : r.pos;
            gRot = t.parent != null ? t.parent.rotation * r.rot : r.rot;
            model = Instantiate(t.gameObject, t.parent);
            model.SetActive(true);
            model.transform.SetParent(transform, true);
            t.gameObject.SetActive(false); // cấu kiện lệch/rơi: nhấc lên tay
            foreach (var g in r.spawned) if (g != null && g.name.Contains("rơi")) g.SetActive(false);
        }
        foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
        // bóng mờ xanh: vị trí và hướng lắp đúng
        _proc.ghost = Instantiate(model, transform);
        _proc.ghost.name = "DiemLap";
        _proc.ghost.transform.SetPositionAndRotation(gPos, gRot);
        _proc.ghost.transform.localScale = model.transform.localScale * 1.04f;
        var gm = TintMat(new Color(0.2f, 1f, 0.55f), 0f);
        foreach (var rr in _proc.ghost.GetComponentsInChildren<Renderer>()) rr.sharedMaterial = gm;
        _proc.held = model;
        _proc.heldBaseRot = gRot;
        _proc.rotOffset = 1 + UnityEngine.Random.Range(0, 3);
    }

    void Piece2(Transform parent, Vector3 local, Vector3 size, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = local; g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = mat;
    }

    void SetupRemove()
    {
        // điểm tập kết ngoài phạm vi đường (bên ngoài ray, trong rào)
        LateralOf(_proc.rec.point, out float s);
        int tr = NearestTrack(LateralOf(_proc.rec.point, out _));
        float side = HomeSide();
        Vector3 drop = PointAt(s, TrackOff(tr) + side * 2.4f, origin.y + 0.02f);
        _proc.ghost = Shape(PrimitiveType.Cylinder, "DiemTapKet", drop, Quaternion.identity, new Vector3(0.9f, 0.01f, 0.9f), TintMat(new Color(0.2f, 1f, 0.55f), 0f));
        _proc.ring = MakeRing(_proc.rec.point);
    }

    Ray AimRay(Vector2 screen)
    {
        var cam = Camera.main;
        return UttWebView.MouseLookActive || cam == null
            ? new Ray(cam != null ? cam.transform.position : Vector3.zero, cam != null ? cam.transform.forward : Vector3.forward)
            : cam.ScreenPointToRay(screen);
    }

    static float RayDist(Ray r, Vector3 p)
    {
        Vector3 v = p - r.origin; float t = Mathf.Max(0f, Vector3.Dot(v, r.direction));
        return (r.origin + r.direction * t - p).magnitude;
    }

    bool InReach(Vector3 p) => (CameraPosition() - p).magnitude <= pickDistance + 0.5f;

    // ---------------------------------------------------------------- mỗi khung hình
    void ProcUpdate()
    {
        // bảng Quy trình (bên phải) tạm ẩn khi mở bảng kiểm tra / xe dụng cụ (cùng phía) – không chồng lên nhau
        if (_procPanel != null) { bool show = _proc != null && !_pickOpen && !ProcUiModal; if (_procPanel.activeSelf != show) _procPanel.SetActive(show); }
        InspectFxUpdate();
        ProcToolUpdate();
        if (_proc == null) return;
        if (_proc.ring != null)
        {
            float k = 1f + 0.15f * Mathf.Sin(Time.unscaledTime * 6f);
            _proc.ring.transform.localScale = new Vector3(0.22f * k, 0.003f, 0.22f * k);
        }
        if (_proc.held != null && _proc.held.activeSelf && _proc.Cur != null && (_proc.Cur.kind == StepKind.Place || _proc.Cur.kind == StepKind.Remove && _proc.progress > 0.5f))
        {
            var cam = Camera.main;
            var hand = UttVrRig.Active ? VrRayOrigin() : null; // VR: cấu kiện nằm trong tay phải
            if (hand != null)
            {
                _proc.held.transform.position = hand.position + hand.forward * 0.12f;
                _proc.held.transform.rotation = Quaternion.Euler(0f, 90f * _proc.rotOffset, 0f) * _proc.heldBaseRot;
            }
            else if (cam != null)
            {
                _proc.held.transform.position = cam.transform.position + cam.transform.forward * 0.55f + Vector3.down * 0.18f;
                _proc.held.transform.rotation = Quaternion.Euler(0f, 90f * _proc.rotOffset, 0f) * _proc.heldBaseRot;
            }
        }
    }

    /// <summary>Thao tác của người học trong quy trình. Trả về true nếu đã xử lý input.</summary>
    bool ProcPointer(bool down, bool held, bool up, Vector2 screen, bool rotate, bool confirm, Ray? rayOverride = null)
    {
        if (_proc == null || _proc.Cur == null) return false;
        var st = _proc.Cur;
        if (rotate && st.kind == StepKind.Place && _proc.held != null) { _proc.rotOffset = (_proc.rotOffset + 1) % 4; RefreshProc(); return true; }
        if (confirm)
        {
            if (st.kind == StepKind.PhotoBefore || st.kind == StepKind.PhotoAfter) { ProcPhoto(); return true; }
            if (st.kind == StepKind.Prepare) { OpenPrep(); return true; }
        }
        Ray ray = rayOverride ?? AimRay(screen);
        Vector3 target = _proc.rec.point;
        switch (st.kind)
        {
            case StepKind.Hold:
                if (held && RayDist(ray, target) < 0.45f && InReach(target))
                {
                    _proc.progress += Time.deltaTime / Mathf.Max(0.3f, st.seconds);
                    if (_proc.progress >= 1f) NextProcStep(st.torque ? "Đã siết đủ mô-men quy định." : "Xong thao tác."); // dụng cụ thao tác tại chỗ (ProcToolUpdate)
                    else RefreshProc();
                    return true;
                }
                if (up && _proc.progress > 0.05f && _proc.progress < 1f) { Toast(st.torque ? $"Mới đạt {Mathf.RoundToInt(_proc.progress * 220)} N·m – chưa đủ, giữ tiếp để siết." : "Chưa xong – giữ chuột (VR: giữ cò) tiếp."); return true; }
                if (down && RayDist(ray, target) >= 0.45f) { Toast("Hãy nhắm đúng vào <color=#FFD77A>vòng vàng</color> rồi giữ chuột (VR: giữ cò)."); return true; }
                if (down && !InReach(target)) { Toast("Lại gần hơn để thao tác."); return true; }
                return down || held;
            case StepKind.Click:
                if (!down) return false;
                if (RayDist(ray, target) < 0.45f && InReach(target)) NextProcStep();
                else Toast("Bấm đúng vào <color=#FFD77A>vòng vàng</color> (lại gần nếu ở xa).");
                return true;
            case StepKind.Place:
                if (!down) return false;
                if (_proc.ghost == null) return true;
                Vector3 gp = _proc.ghost.transform.position;
                if (RayDist(ray, gp) > 0.18f || !InReach(gp)) { Toast("Nhắm vào <color=#3DDC97>bóng xanh</color> (vị trí lắp) rồi bấm để đặt."); return true; }
                if (_proc.rotOffset != 0) { ProcError("sai hướng lắp – bấm <b>R</b> (VR: nút xoay trên bảng) để xoay cấu kiện cho trùng bóng xanh."); return true; }
                // lắp đúng: cấu kiện về vị trí chuẩn
                if (_proc.rec.type == Defect.RailCrack)
                {
                    _proc.held.transform.SetPositionAndRotation(gp, _proc.ghost.transform.rotation);
                    _proc.rec.spawned.Add(_proc.held); // kẹp tạm ở lại đến khi xong quy trình
                    _proc.held = null;
                }
                else
                {
                    var t = _proc.rec.target;
                    t.localPosition = _proc.rec.pos; t.localRotation = _proc.rec.rot; t.gameObject.SetActive(true);
                    foreach (var e in _proc.rec.extras) if (e.t != null) { e.t.localPosition = e.p; e.t.localRotation = e.r; e.t.gameObject.SetActive(e.a); }
                }
                NextProcStep("Đã lắp đúng vị trí, đúng hướng.");
                return true;
            case StepKind.Remove:
                if (!down) return false;
                if (_proc.progress < 0.5f)
                {
                    if (RayDist(ray, target) > 0.4f || !InReach(target)) { Toast("Bấm vào vật cản để nhấc lên."); return true; }
                    var first = _proc.rec.spawned.Count > 0 ? _proc.rec.spawned[0] : null;
                    if (first != null)
                    {
                        _proc.held = Instantiate(first, transform);
                        _proc.heldBaseRot = first.transform.rotation; _proc.rotOffset = 0;
                        foreach (var c in _proc.held.GetComponentsInChildren<Collider>()) Destroy(c);
                    }
                    foreach (var g in _proc.rec.spawned) if (g != null) g.SetActive(false);
                    _proc.progress = 0.6f;
                    if (_proc.ring != null) Destroy(_proc.ring);
                    Toast("Đã nhấc vật cản – mang tới <color=#3DDC97>vòng xanh</color> ngoài đường và bấm để đặt xuống.");
                    RefreshProc();
                    return true;
                }
                if (_proc.ghost != null && (RayDist(ray, _proc.ghost.transform.position) < 0.6f && InReach(_proc.ghost.transform.position)))
                {
                    if (_proc.held != null) { _proc.held.transform.position = _proc.ghost.transform.position + Vector3.up * 0.05f; _proc.rec.spawned.Add(_proc.held); _proc.held = null; }
                    NextProcStep("Đã đưa vật cản ra khỏi phạm vi đường.");
                }
                else Toast("Đặt vật cản vào <color=#3DDC97>vòng xanh</color> ngoài phạm vi đường.");
                return true;
            case StepKind.Verify:
                return false; // bấm vào chi tiết → bảng kiểm tra (OpenPick xử lý)
        }
        return false;
    }

    void ProcPhoto()
    {
        if (!InReach(_proc.rec.point)) { Toast("Lại gần vị trí xử lý để chụp ảnh."); return; }
        _pickPart = _proc.rec.part; _pickPoint = _proc.rec.point;
        AimInspect(_proc.rec.part);
        var tex = CaptureInspect();
        if (_inspectCam != null && !_pickOpen) _inspectCam.enabled = false;
        if (_proc.Cur.kind == StepKind.PhotoBefore) _proc.before = tex; else _proc.after = tex;
        NextProcStep("Đã chụp ảnh.");
    }

    /// <summary>Kiểm tra lại (bước Verify): gọi từ bảng kiểm tra khi dùng dụng cụ.</summary>
    void ProcOnTool(int tool)
    {
        if (_proc == null || _proc.Cur == null || _proc.Cur.kind != StepKind.Verify) return;
        if (!Matches(_proc.rec, _pickPart) && !_proc.rec.part.Same(_pickPart)) { Toast("Đây không phải chi tiết vừa xử lý – bấm vào đúng chi tiết ở <color=#FFD77A>vòng chỉ dẫn</color> rồi đo lại."); return; }
        if (tool != _proc.Cur.tool) { ProcError($"\"{CheckToolNames[tool]}\" không phải dụng cụ để nghiệm thu lỗi này."); return; }
        ClosePick();
        NextProcStep("Kết quả kiểm tra lại đạt yêu cầu.");
    }

    // ---------------------------------------------------------------- giao diện
    GameObject _procPanel, _prepPanel;
    TextMeshProUGUI _procText, _prepTitle;
    GameObject _procActionBtn, _procRotBtn;
    TextMeshProUGUI _procActionLabel;
    readonly List<(GameObject go, TextMeshProUGUI label)> _itemBtns = new List<(GameObject, TextMeshProUGUI)>();
    readonly HashSet<int> _picked = new HashSet<int>();

    void BuildProcedureUi(Transform root)
    {
        var p = Box(root, "QuyTrinh", new Vector2(1f, 0.5f), new Vector2(-24f, 40f), new Vector2(540f, 640f), true);
        _procText = PanelText(p, 16, 22f, 150f, 22f, 18f);
        var a = MakeButton(p, "", new Vector2(22f, -500f), new Vector2(496f, 52f), () => ProcPointer(false, false, false, Vector2.zero, false, true), true);
        _procActionBtn = a.go; _procActionLabel = a.label;
        _procRotBtn = MakeButton(p, "<b>R</b>   Xoay cấu kiện đang cầm 90°", new Vector2(22f, -500f), new Vector2(496f, 52f), () => ProcPointer(false, false, false, Vector2.zero, true, false)).go;
        MakeButton(p, "Huỷ quy trình (chi tiết vẫn còn lỗi)", new Vector2(22f, -568f), new Vector2(496f, 48f), () => CancelProcedure(true));
        _procPanel = p.gameObject; _procPanel.SetActive(false);

        var q = Box(root, "XeDungCu", new Vector2(0.5f, 0.5f), new Vector2(250f, 0f), new Vector2(960f, 560f), true);
        _prepTitle = PanelText(q, 20, 30f, 470f, 30f, 18f);
        for (int i = 0; i < ItemNames.Length; i++)
        {
            int k = i;
            _itemBtns.Add(MakeButton(q, "", new Vector2(i % 2 == 0 ? 30f : 490f, -96f - (i / 2) * 62f), new Vector2(440f, 54f), () => { if (!_picked.Remove(k)) _picked.Add(k); RefreshPrep(); }));
        }
        MakeButton(q, "<b>Enter</b>   Xác nhận đã chuẩn bị đủ", new Vector2(30f, -480f), new Vector2(460f, 56f), ConfirmPrep, true);
        MakeButton(q, "<b>Esc</b>   Đóng", new Vector2(505f, -480f), new Vector2(200f, 56f), () => _prepPanel.SetActive(false));
        _prepPanel = q.gameObject; _prepPanel.SetActive(false);
    }

    bool ProcUiModal => _prepPanel != null && _prepPanel.activeSelf;

    void RefreshProc()
    {
        if (_proc == null || _procText == null) return;
        var sb = new StringBuilder();
        sb.Append($"<size=22><b>Quy trình xử lý</b></size>\n<color=#B8B8D8>{RepairNames[_proc.method - 1]}\n{StripTags(PartLabel(_proc.rec.part))}</color>\n\n");
        for (int i = 0; i < _proc.steps.Count; i++)
        {
            var s = _proc.steps[i];
            string mark = i < _proc.idx ? "<color=#3DDC97>[xong]</color>" : i == _proc.idx ? "<color=#FFB347><b>>></b></color>" : "<color=#8C8CB0>[  ]</color>";
            string txt = i == _proc.idx ? $"<b>{s.label}</b>" : i < _proc.idx ? $"<color=#B8B8D8>{s.label}</color>" : s.label;
            sb.Append($"{mark} {i + 1}. {txt}\n");
        }
        var st = _proc.Cur;
        sb.Append("\n");
        if (st != null)
        {
            switch (st.kind)
            {
                case StepKind.PhotoBefore: case StepKind.PhotoAfter: sb.Append("<color=#FFD77A>Đứng gần vị trí, bấm nút Chụp ảnh (Enter).</color>"); break;
                case StepKind.Prepare: sb.Append("<color=#FFD77A>Mở xe dụng cụ (Enter), chọn đủ và đúng dụng cụ, vật tư.</color>"); break;
                case StepKind.Hold:
                    sb.Append("<color=#FFD77A>Nhắm vào vòng vàng, <b>giữ chuột trái</b> (VR: giữ cò) đến khi đủ.</color>\n");
                    sb.Append(st.torque ? $"Mô-men: <b>{Mathf.RoundToInt(_proc.progress * 220)}</b> / 220 N·m*" : $"Tiến độ: <b>{Mathf.RoundToInt(_proc.progress * 100)}%</b>");
                    break;
                case StepKind.Click: sb.Append("<color=#FFD77A>Bấm vào vòng vàng tại vị trí xử lý.</color>"); break;
                case StepKind.Place:
                    sb.Append("<color=#FFD77A>Nhắm vào bóng xanh (vị trí lắp) và bấm để đặt.</color>\n");
                    sb.Append(_proc.rotOffset == 0 ? "Hướng lắp: <color=#3DDC97>đúng</color>" : $"Hướng lắp: <color=#FF9C8A>lệch {_proc.rotOffset * 90}°</color> – bấm <b>R</b> (VR: bấm cần phải) để xoay");
                    if (UttVrRig.Active) sb.Append("\n<size=14>VR: đưa tay tới bóng xanh, bóp <b>nắm (grip)</b> hoặc cò để lắp.</size>");
                    break;
                case StepKind.Remove: sb.Append(_proc.progress < 0.5f ? "<color=#FFD77A>Bấm vào vật cản (vòng vàng) để nhấc lên.</color>" : "<color=#FFD77A>Mang tới vòng xanh ngoài đường, bấm để đặt.</color>"); break;
                case StepKind.Verify: sb.Append($"<color=#FFD77A>Bấm vào chi tiết vừa xử lý, kiểm tra bằng <b>{CheckToolNames[st.tool]}</b>.</color>"); break;
            }
        }
        sb.Append($"\n\n<size=14><color=#B8B8D8>Thao tác sai: {_proc.errors}</color></size>\n{DataNote}");
        _procText.text = sb.ToString();
        bool action = st != null && (st.kind == StepKind.PhotoBefore || st.kind == StepKind.PhotoAfter || st.kind == StepKind.Prepare);
        _procActionBtn.SetActive(action);
        _procRotBtn.SetActive(st != null && st.kind == StepKind.Place);
        if (action) _procActionLabel.text = st.kind == StepKind.Prepare ? "<b>Enter</b>   Mở xe dụng cụ" : "<b>Enter</b>   Chụp ảnh";
    }

    void OpenPrep()
    {
        _picked.Clear();
        _prepTitle.text = $"<size=24><b>Xe dụng cụ – chuẩn bị</b></size>\n<color=#B8B8D8>{RepairNames[_proc.method - 1]}: chọn đủ dụng cụ, vật tư cần dùng (không lấy thừa)</color>";
        _prepPanel.transform.SetAsLastSibling();
        _prepPanel.SetActive(true);
        RefreshPrep();
    }

    void RefreshPrep()
    {
        if (_proc == null) return;
        var need = ItemsFor[(int)_proc.rec.type];
        for (int i = 0; i < _itemBtns.Count; i++)
        {
            bool hint = _mode == Mode.Tutorial && Array.IndexOf(need, i) >= 0;
            _itemBtns[i].label.text = (_picked.Contains(i) ? "<color=#3DDC97><b>[đã lấy]</b></color> " : "") + ItemNames[i] + (hint ? " <size=14><color=#FFD77A>(cần)</color></size>" : "");
        }
    }

    void ConfirmPrep()
    {
        if (_proc == null || _proc.Cur == null || _proc.Cur.kind != StepKind.Prepare) { _prepPanel.SetActive(false); return; }
        var need = new HashSet<int>(ItemsFor[(int)_proc.rec.type]);
        var missing = new List<string>(); var extra = new List<string>();
        foreach (int i in need) if (!_picked.Contains(i)) missing.Add(ItemNames[i]);
        foreach (int i in _picked) if (!need.Contains(i)) extra.Add(ItemNames[i]);
        if (missing.Count > 0) { ProcError("còn thiếu: " + string.Join(", ", missing)); return; }
        if (extra.Count > 0) { ProcError("không cần mang: " + string.Join(", ", extra)); return; }
        _prepPanel.SetActive(false);
        NextProcStep("Đã chuẩn bị đủ dụng cụ, vật tư và đồ bảo hộ.");
    }

#if ENABLE_INPUT_SYSTEM
    bool ProcKeys(Keyboard kb, Mouse mouse)
    {
        if (_proc == null) return false;
        if (ProcUiModal)
        {
            if (kb.escapeKey.wasPressedThisFrame) _prepPanel.SetActive(false);
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) ConfirmPrep();
            return true;
        }
        if (_pickOpen) return false;
        bool over = !UttWebView.MouseLookActive && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool down = mouse != null && mouse.leftButton.wasPressedThisFrame && !over;
        bool held = mouse != null && mouse.leftButton.isPressed && !over;
        bool up = mouse != null && mouse.leftButton.wasReleasedThisFrame;
        bool rot = kb.rKey.wasPressedThisFrame;
        bool ok = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
        if (down && Time.frameCount == UttWebView.LockClickFrame) return true;
        if (down && UttWebView.MouseLookActive && Cursor.lockState != CursorLockMode.Locked) return false;
        Vector2 pos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
        if (_proc.Cur != null && _proc.Cur.kind == StepKind.Verify) return false; // bấm chi tiết → bảng kiểm tra
        return ProcPointer(down, held, up, pos, rot, ok);
    }
#endif

    // ---------------------------------------------------------------- hồ sơ bảo trì
    void SaveRepairDossier(float score)
    {
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var sb = new StringBuilder();
        sb.Append("{\"loai\":\"bao_tri\",\"phien\":\"").Append(stamp).Append("\",\"diem\":").Append(Mathf.RoundToInt(score)).Append(",\"muc\":[");
        var photos = new List<DossierPhoto>();
        for (int i = 0; i < _repairLog.Count; i++)
        {
            var e = _repairLog[i];
            if (i > 0) sb.Append(',');
            sb.Append($"{{\"stt\":{i + 1},\"cong_viec\":\"{Esc(e.what)}\",\"vi_tri\":\"{Esc(e.where)}\",\"thao_tac_sai\":{e.errors},\"thoi_gian_s\":{Mathf.RoundToInt(e.secs)},");
            sb.Append($"\"anh_truoc\":\"{(e.before != null ? $"truoc_{i + 1:00}.jpg" : "")}\",\"anh_sau\":\"{(e.after != null ? $"sau_{i + 1:00}.jpg" : "")}\"}}");
            if (e.before != null) photos.Add(new DossierPhoto { name = $"truoc_{i + 1:00}.jpg", b64 = Convert.ToBase64String(e.before.EncodeToJPG(72)) });
            if (e.after != null) photos.Add(new DossierPhoto { name = $"sau_{i + 1:00}.jpg", b64 = Convert.ToBase64String(e.after.EncodeToJPG(72)) });
        }
        sb.Append("]}");
        string json = sb.ToString();
        try
        {
            string dir = System.IO.Path.Combine(Application.persistentDataPath, "HoSoThucHanh", stamp + "_baotri");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "hoso.json"), json);
            foreach (var p in photos) System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, p.name), Convert.FromBase64String(p.b64));
        }
        catch (Exception e) { Debug.LogWarning("[RailPractice] Không lưu được hồ sơ bảo trì trên máy: " + e.Message); }
        PlayerPrefs.SetString(PrefKey("last_repair_dossier"), json);
        PlayerPrefs.Save();
        if (!Online) return;
        var payload = new DossierPayload { kind = "baotri", report = json, photos = photos.ToArray() };
        StartCoroutine(Post("/practice/dossier", JsonUtility.ToJson(payload), (ok, body) =>
        {
            if (!ok) UttChat.Notice("Chưa gửi được hồ sơ bảo trì lên máy chủ – hồ sơ vẫn được lưu trên máy này.");
        }));
    }

    static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");

    void ResetRepairSession()
    {
        CancelProcedure(false);
        foreach (var e in _repairLog) { if (e.before != null) Destroy(e.before); if (e.after != null) Destroy(e.after); }
        _repairLog.Clear();
        _procErrorsTotal = 0;
    }

    // ---------------------------------------------------------------- chạy thử tự động (RayPlaytest)
    /// <summary>Làm đúng toàn bộ quy trình đang mở (dùng cho kiểm thử tự động).</summary>
    void ProcSimulateAll()
    {
        int guard = 0;
        while (_proc != null && _proc.Cur != null && guard++ < 40) ProcSimulateStep();
    }

    /// <summary>Kiểm thử: làm đúng một bước của quy trình đang mở.</summary>
    void ProcSimulateStep()
    {
        if (_proc == null || _proc.Cur == null) return;
        {
            var st = _proc.Cur;
            switch (st.kind)
            {
                case StepKind.PhotoBefore: case StepKind.PhotoAfter:
                    _proc.idx++; EnterStep(); break;
                case StepKind.Prepare:
                    OpenPrep(); foreach (int i in ItemsFor[(int)_proc.rec.type]) _picked.Add(i); ConfirmPrep(); break;
                case StepKind.Hold: case StepKind.Click:
                    NextProcStep(); break;
                case StepKind.Place:
                    _proc.rotOffset = 0; ProcPlaceAt(); break;
                case StepKind.Remove:
                    _proc.progress = 0.6f; foreach (var g in _proc.rec.spawned) if (g != null) g.SetActive(false); NextProcStep(); break;
                case StepKind.Verify:
                    _pickPart = _proc.rec.part; _pickOpen = true; ProcOnTool(st.tool); break;
            }
        }
    }

    void ProcPlaceAt()
    {
        if (_proc.rec.type == Defect.RailCrack) { if (_proc.held != null) _proc.rec.spawned.Add(_proc.held); _proc.held = null; }
        else
        {
            var t = _proc.rec.target;
            t.localPosition = _proc.rec.pos; t.localRotation = _proc.rec.rot; t.gameObject.SetActive(true);
        }
        NextProcStep();
    }
}
