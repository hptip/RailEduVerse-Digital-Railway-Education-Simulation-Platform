using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Quy trình khảo sát theo nghiệp vụ: nhận nhiệm vụ → quan sát, đánh dấu nghi vấn → kiểm tra bằng dụng cụ đo →
/// xác nhận hư hỏng (loại, mức độ, đề xuất) → chụp ảnh tổng thể / chi tiết → xem lại và nộp hồ sơ.
/// Bấm vào cấu kiện KHÔNG tự xác nhận hư hỏng: phải kiểm tra bằng dụng cụ rồi mới ghi được vào hồ sơ.
/// Số liệu đo trong bài chỉ để minh hoạ, cần đối chiếu quy trình bảo dưỡng của đơn vị trước khi dùng làm hướng dẫn thực tế.
/// </summary>
public partial class RailPracticeManager
{
    // ---------------------------------------------------------------- dữ liệu nghiệp vụ
    static readonly string[] CheckToolNames =
    {
        "Quan sát (đèn pin, kính lúp)", "Cờ lê lực – đo mô-men", "Thước lá – đo khe kẹp",
        "Thước thép / thước kẹp", "Máy siêu âm dò khuyết tật",
    };
    /// <summary>Dụng cụ cho kết luận chắc chắn với từng loại hư hỏng (căn cứ xác nhận).</summary>
    static readonly int[] EvidenceTool = { 0, 2, 0, 1, 3, 4, 3, 0 };
    static readonly string[] SevNames = { "Nhẹ – theo dõi, xử lý định kỳ", "Trung bình – lập kế hoạch xử lý sớm", "Nặng – xử lý ngay / hạn chế tốc độ" };
    static readonly string[] SevShort = { "Nhẹ", "Trung bình", "Nặng" };
    /// <summary>Mức độ đúng theo [loại lỗi][dạng lỗi].</summary>
    static readonly int[][] SevOf =
    {
        new[] { 1, 1, 2 }, new[] { 1, 1, 1 }, new[] { 1, 1, 2 }, new[] { 1, 0, 1 },
        new[] { 1, 1, 1 }, new[] { 2, 2, 2 }, new[] { 1, 0, 1 }, new[] { 2, 2, 2, 2 },
    };
    const string DataNote = "<size=14><color=#8C8CB0>* Số liệu minh hoạ cho bài tập – đối chiếu quy trình bảo dưỡng của đơn vị.</color></size>";

    static int TrueSev(DefectRec d) => SevOf[(int)d.type][Mathf.Clamp(d.variant, 0, SevOf[(int)d.type].Length - 1)];

    // ---------------------------------------------------------------- trạng thái phiên khảo sát
    readonly Dictionary<string, HashSet<int>> _toolsUsed = new Dictionary<string, HashSet<int>>();
    readonly Dictionary<string, List<string>> _measureLog = new Dictionary<string, List<string>>();
    readonly Dictionary<string, Texture2D> _detailPhoto = new Dictionary<string, Texture2D>();
    readonly List<(Texture2D tex, string label)> _widePhotos = new List<(Texture2D, string)>();
    readonly List<Mark> _suspects = new List<Mark>();
    string _sessionStamp = "";

    static string Key(PartKey p) => $"{p.module}.{(int)p.kind}.{p.index}";

    void ResetSurveySession()
    {
        _toolsUsed.Clear(); _measureLog.Clear();
        foreach (var t in _detailPhoto.Values) if (t != null) Destroy(t);
        _detailPhoto.Clear();
        foreach (var w in _widePhotos) if (w.tex != null) Destroy(w.tex);
        _widePhotos.Clear();
        foreach (var s in _suspects) if (s.flag != null) Destroy(s.flag);
        _suspects.Clear();
        _sessionStamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
    }

    bool HasEvidence(PartKey p, Defect type) =>
        _toolsUsed.TryGetValue(Key(p), out var set) && set.Contains(EvidenceTool[(int)type]);

    bool AnyMeasured(PartKey p) => _toolsUsed.TryGetValue(Key(p), out var set) && set.Count > 0;

    // ---------------------------------------------------------------- đo đạc
    /// <summary>Kết quả kiểm tra chi tiết bằng dụng cụ, theo đúng tình trạng thật của chi tiết.</summary>
    string Measure(int tool, PartKey part)
    {
        var d = FindDefect(part);
        int v = d != null ? d.variant : 0;
        int h = Mathf.Abs(part.module * 7 + part.index * 13) % 10; // dao động nhỏ cho số đo
        const string BAD = "<color=#FF9C8A><b>KHÔNG ĐẠT</b></color>", OK = "<color=#3DDC97><b>đạt</b></color>";
        string na = "<color=#B8B8D8>Dụng cụ này không dùng để kiểm tra chi tiết này.</color>";
        switch (part.kind)
        {
            case Kind.Clip:
                bool miss = d != null && d.type == Defect.MissingClip, loose = d != null && d.type == Defect.LooseClip;
                if (tool == 0)
                    return miss ? "Không có kẹp SKL tại vị trí này – chỉ còn bản đệm góc và vít đường. " + BAD
                         : loose ? "Kẹp lệch / nhô lên so với các kẹp bên cạnh. <color=#FFD77A>Nghi kẹp lỏng – đo khe bằng thước lá để kết luận.</color>"
                         : "Kẹp đủ, đúng vị trí, không thấy nứt hay biến dạng.";
                if (tool == 2)
                    return miss ? "Không có kẹp để đo."
                         : loose ? $"Khe giữa nhánh giữa kẹp và đế ray: <b>{3.5f + v * 2f + h * 0.1f:0.0} mm</b> (yêu cầu áp sát, ≤ 0,5 mm*) → {BAD}"
                         : $"Khe giữa nhánh giữa kẹp và đế ray: <b>{h * 0.03f:0.0} mm</b> (≤ 0,5 mm*) → {OK}";
                if (tool == 1) return "Cờ lê lực dùng để kiểm tra <b>bu lông (vít đường)</b> – bấm vào bu lông để đo.";
                return na;
            case Kind.Bolt:
                bool bMiss = d != null && d.type == Defect.MissingBolt, bLoose = d != null && d.type == Defect.LooseBolt;
                if (tool == 0)
                    return bMiss ? "Lỗ vít trống, không có vít đường – kẹp không được siết xuống. " + BAD
                         : bLoose ? (v == 1 ? "Đầu bu lông hơi cao hơn bu lông bên cạnh – <color=#FFD77A>chưa kết luận được bằng mắt, cần đo mô-men.</color>"
                                            : "Đầu bu lông nhô cao / nghiêng. <color=#FFD77A>Nghi bu lông lỏng – đo bằng cờ lê lực để kết luận.</color>")
                         : "Bu lông đủ, đầu bu lông ngang bằng các bu lông khác.";
                if (tool == 1)
                    return bMiss ? "Không có bu lông để đo."
                         : bLoose ? $"Mô-men đo được: <b>{(v == 1 ? 120 : 45) + h * 4} N·m</b> (yêu cầu ≥ 200 N·m*) → {BAD}"
                         : $"Mô-men đo được: <b>{215 + h * 3} N·m</b> (≥ 200 N·m*) → {OK}";
                return na;
            case Kind.Pad:
                bool shifted = d != null && d.type == Defect.PadShifted;
                if (tool == 0)
                    return shifted ? "Mép tấm đệm lộ ra ngoài đế ray. <color=#FFD77A>Nghi đệm xô lệch – đo độ xô bằng thước để kết luận.</color>"
                                   : "Tấm đệm nằm đều dưới đế ray.";
                if (tool == 3)
                    return shifted ? $"Độ xô lệch của tấm đệm: <b>{18 + v * 6 + h} mm</b> (cho phép ≤ 5 mm*) → {BAD}"
                                   : $"Độ xô lệch của tấm đệm: <b>{h % 3} mm</b> (≤ 5 mm*) → {OK}";
                return na;
            default: // Thanh ray
                if (d != null && d.type == Defect.Obstacle)
                    return tool == 0 ? $"Có vật lạ trên ray ({VariantNames[(int)Defect.Obstacle][Mathf.Clamp(v, 0, 3)]}) – phải dọn ngay trước khi cho tàu chạy. {BAD}"
                                     : "Không cần đo – vật cản nhìn thấy rõ, phải dọn ngay.";
                bool crack = d != null && d.type == Defect.RailCrack, spall = d != null && d.type == Defect.RailSpalling;
                if (tool == 0)
                    return crack ? "Thấy vệt nứt trên đầu / thân ray. <color=#FFD77A>Cần dò siêu âm để xác định chiều sâu vết nứt.</color>"
                         : spall ? "Mép / mặt lăn đầu ray bị sứt, bong tróc. <color=#FFD77A>Đo kích thước vết sứt bằng thước kẹp.</color>"
                         : "Mặt lăn và má ray bình thường.";
                if (tool == 3)
                    return crack ? "Thước không đo được chiều sâu vết nứt – <color=#FFD77A>dùng máy siêu âm</color>."
                         : spall ? $"Vết sứt dài <b>{25 + v * 15 + h} mm</b>, sâu <b>{(v == 1 ? 1.2f : 3.5f) + h * 0.1f:0.0} mm</b> (theo dõi khi sâu > 2 mm*) → {(v == 1 ? "<color=#FFD77A><b>cần theo dõi</b></color>" : BAD)}"
                         : $"Biên dạng đầu ray bình thường, không có vết sứt → {OK}";
                if (tool == 4)
                    return crack ? $"Phát hiện phản xạ khuyết tật: vết nứt sâu ~<b>{12 + v * 5 + h} mm</b>, dài ~<b>{30 + h * 3} mm</b> → <color=#FF5A5A><b>NGUY HIỂM</b></color>"
                         : spall ? "Không thấy khuyết tật bên trong – tổn thương chỉ ở bề mặt."
                         : $"Không phát hiện khuyết tật → {OK}";
                return na;
        }
    }

    void UseTool(int tool)
    {
        if (!_pickOpen || _phase != Phase.Survey && _proc == null || _toolAnimating) return;
        var part = _pickPart;
        if (SkipToolAnimation) { ApplyTool(tool, part); return; }
        // thao tác tại chỗ (zoom vào, dụng cụ cắm / áp / trượt lên chỗ hư hỏng) rồi mới có kết quả đo
        StartCoroutine(InspectToolRoutine(tool, _inspectTarget, () => { if (_pickOpen && _pickPart.Same(part)) ApplyTool(tool, part); }));
    }

    void ApplyTool(int tool, PartKey part)
    {
        string k = Key(part);
        if (!_toolsUsed.TryGetValue(k, out var set)) _toolsUsed[k] = set = new HashSet<int>();
        set.Add(tool);
        if (!_measureLog.TryGetValue(k, out var log)) _measureLog[k] = log = new List<string>();
        string line = $"<b>{CheckToolNames[tool]}:</b> {Measure(tool, part)}";
        log.Remove(line); log.Add(line);
        RefreshInspect();
        if (_phase == Phase.Repair) ProcOnTool(tool); // kiểm tra lại sau bảo trì
    }

    // ---------------------------------------------------------------- ảnh chụp
    Texture2D CaptureInspect()
    {
        if (_inspectRT == null || _inspectCam == null) return null;
        _inspectCam.Render();
        var prev = RenderTexture.active; RenderTexture.active = _inspectRT;
        var tex = new Texture2D(_inspectRT.width, _inspectRT.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, _inspectRT.width, _inspectRT.height), 0, 0); tex.Apply();
        RenderTexture.active = prev;
        return tex;
    }

    Texture2D CaptureView(int w, int hgt)
    {
        var cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
        if (cam == null) return null;
        var rt = RenderTexture.GetTemporary(w, hgt, 24);
        var old = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(w, hgt, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, hgt), 0, 0); tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return tex;
    }

    void TakeDetailPhoto()
    {
        var tex = CaptureInspect();
        if (tex == null) return;
        string k = Key(_pickPart);
        if (_detailPhoto.TryGetValue(k, out var old) && old != null) Destroy(old);
        _detailPhoto[k] = tex;
        Toast("Đã chụp ảnh chi tiết – ảnh sẽ gắn vào mục hồ sơ của chi tiết này.");
        RefreshInspect();
    }

    /// <summary>Chụp ảnh tổng thể từ góc nhìn hiện tại (phím P, hoặc nút trên bảng nhiệm vụ / menu VR).</summary>
    public void TakeWidePhoto()
    {
        if (_phase != Phase.Survey || _defects.Count == 0) { Toast("Chụp ảnh dùng trong bài khảo sát."); return; }
        if (_widePhotos.Count >= 12) { Toast("Đã đủ 12 ảnh tổng thể cho phiên này."); return; }
        var tex = CaptureView(640, 360);
        if (tex == null) return;
        LateralOf(CameraPosition(), out float s);
        _widePhotos.Add((tex, $"Ảnh tổng thể {_widePhotos.Count + 1} · cách đầu khu vực {Mathf.Clamp(s, 0f, length):0} m"));
        Toast($"Đã chụp ảnh tổng thể ({_widePhotos.Count}).");
    }

    // ---------------------------------------------------------------- giao diện
    GameObject _inspectPanel, _confirmPanel, _briefPanel, _dossierPanel;
    TextMeshProUGUI _inspectTitle, _inspectLog, _confirmTitle, _confirmInfo, _briefText, _dossierText, _dossierCaption;
    UnityEngine.UI.Button _confirmBtn, _saveBtn;
    TextMeshProUGUI _photoBtnLabel;
    readonly List<(GameObject go, TextMeshProUGUI label)> _sevBtns = new List<(GameObject, TextMeshProUGUI)>();
    readonly List<(GameObject go, TextMeshProUGUI label)> _propBtns = new List<(GameObject, TextMeshProUGUI)>();
    RawImage _dossierPhoto;
    readonly List<GameObject> _surveyOnlyBtns = new List<GameObject>();
    Defect _pendingType;
    int _pendingSev = -1, _pendingProp = -1, _dossierSel;

    bool SurveyUiOpen =>
        _inspectPanel != null && _inspectPanel.activeSelf || _confirmPanel != null && _confirmPanel.activeSelf ||
        _briefPanel != null && _briefPanel.activeSelf || _dossierPanel != null && _dossierPanel.activeSelf;

    void BuildSurveyUi(Transform root)
    {
        // --- Bảng kiểm tra chi tiết
        var p = Box(root, "KiemTra", new Vector2(0.5f, 0.5f), new Vector2(250f, -10f), new Vector2(1260f, 580f), true);
        _inspectTitle = PanelText(p, 20, 30f, 490f, 170f, 18f);
        MakeButton(p, "<b>Esc</b>   Đóng", new Vector2(1100f, -20f), new Vector2(140f, 46f), ClosePick);
        var view = new GameObject("CanCanh", typeof(RectTransform), typeof(RawImage));
        view.transform.SetParent(p, false);
        var vr = (RectTransform)view.transform;
        vr.anchorMin = vr.anchorMax = vr.pivot = new Vector2(0f, 1f);
        vr.anchoredPosition = new Vector2(30f, -104f); vr.sizeDelta = new Vector2(400f, 300f);
        var raw = view.GetComponent<RawImage>(); raw.texture = InspectTexture(); raw.raycastTarget = false;
        _photoBtnLabel = MakeButton(p, "", new Vector2(30f, -416f), new Vector2(400f, 52f), TakeDetailPhoto).label;
        var tt = Label(p, 17, TextAlignmentOptions.TopLeft);
        tt.rectTransform.anchorMin = tt.rectTransform.anchorMax = tt.rectTransform.pivot = new Vector2(0f, 1f);
        tt.rectTransform.anchoredPosition = new Vector2(460f, -100f); tt.rectTransform.sizeDelta = new Vector2(760f, 26f);
        tt.text = "<color=#B8B8D8><b>Dụng cụ kiểm tra</b> – chọn dụng cụ phù hợp để đo, kết quả ghi bên dưới</color>";
        for (int i = 0; i < CheckToolNames.Length; i++)
        {
            int k = i;
            MakeButton(p, $"<b>{i + 1}</b>   {CheckToolNames[i]}", new Vector2(i % 2 == 0 ? 460f : 850f, -132f - (i / 2) * 58f), new Vector2(375f, 50f), () => UseTool(k));
        }
        var logBox = Box(p, "KetQuaDo", new Vector2(0f, 1f), new Vector2(460f, -304f), new Vector2(770f, 184f), false);
        logBox.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.28f);
        _inspectLog = PanelText(logBox, 16, 14f, 8f, 14f, 8f);
        var cb = MakeButton(p, "<b>Enter</b>   Xác nhận hư hỏng…", new Vector2(460f, -500f), new Vector2(300f, 56f), OpenTypeChoice, true);
        _confirmBtn = cb.go.GetComponent<UnityEngine.UI.Button>();
        _surveyOnlyBtns.Add(cb.go);
        _surveyOnlyBtns.Add(MakeButton(p, "Đánh dấu nghi vấn", new Vector2(775f, -500f), new Vector2(220f, 56f), MarkSuspect).go);
        _surveyOnlyBtns.Add(MakeButton(p, "Bình thường / bỏ ghi", new Vector2(1010f, -500f), new Vector2(220f, 56f), () => { ClearPartRecords(_pickPart); ClosePick(); Toast("Đã ghi nhận: chi tiết bình thường."); }).go);
        _inspectPanel = p.gameObject; _inspectPanel.SetActive(false);

        // --- Bảng xác nhận: mức độ + đề xuất xử lý
        var c = Box(root, "XacNhan", new Vector2(0.5f, 0.5f), new Vector2(250f, -10f), new Vector2(1260f, 540f), true);
        _confirmTitle = PanelText(c, 20, 30f, 450f, 30f, 18f);
        var sl = Label(c, 17, TextAlignmentOptions.TopLeft);
        sl.rectTransform.anchorMin = sl.rectTransform.anchorMax = sl.rectTransform.pivot = new Vector2(0f, 1f);
        sl.rectTransform.anchoredPosition = new Vector2(30f, -92f); sl.rectTransform.sizeDelta = new Vector2(800f, 26f);
        sl.text = "<color=#B8B8D8><b>Mức độ hư hỏng</b></color>";
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            _sevBtns.Add(MakeButton(c, "", new Vector2(30f + i * 405f, -122f), new Vector2(395f, 54f), () => { _pendingSev = k; RefreshConfirm(); }));
        }
        var pl = Label(c, 17, TextAlignmentOptions.TopLeft);
        pl.rectTransform.anchorMin = pl.rectTransform.anchorMax = pl.rectTransform.pivot = new Vector2(0f, 1f);
        pl.rectTransform.anchoredPosition = new Vector2(30f, -190f); pl.rectTransform.sizeDelta = new Vector2(800f, 26f);
        pl.text = "<color=#B8B8D8><b>Đề xuất xử lý</b></color>";
        for (int i = 0; i < RepairNames.Length; i++)
        {
            int k = i;
            _propBtns.Add(MakeButton(c, "", new Vector2(30f + (i % 4) * 302f, -220f - (i / 4) * 62f), new Vector2(294f, 54f), () => { _pendingProp = k; RefreshConfirm(); }));
            _propBtns[i].label.fontSize = 15;
        }
        var infoBox = Box(c, "CanCu", new Vector2(0f, 1f), new Vector2(30f, -352f), new Vector2(1200f, 96f), false);
        infoBox.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.28f);
        _confirmInfo = PanelText(infoBox, 15, 14f, 6f, 14f, 6f);
        var sb = MakeButton(c, "<b>Enter</b>   Lưu vào hồ sơ", new Vector2(30f, -462f), new Vector2(400f, 56f), SaveRecord, true);
        _saveBtn = sb.go.GetComponent<UnityEngine.UI.Button>();
        MakeButton(c, "Quay lại", new Vector2(445f, -462f), new Vector2(240f, 56f), () => { _confirmPanel.SetActive(false); _pickPanel.SetActive(true); });
        MakeButton(c, "<b>Esc</b>   Đóng", new Vector2(700f, -462f), new Vector2(200f, 56f), ClosePick);
        _confirmPanel = c.gameObject; _confirmPanel.SetActive(false);

        // --- Phiếu giao nhiệm vụ
        var b = Box(root, "PhieuGiao", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 600f), true);
        _briefText = PanelText(b, 18, 36f, 96f, 36f, 26f);
        MakeButton(b, "<b>Enter</b>   Nhận nhiệm vụ, bắt đầu khảo sát", new Vector2(36f, -520f), new Vector2(520f, 56f), () => _briefPanel.SetActive(false), true);
        _briefPanel = b.gameObject; _briefPanel.SetActive(false);

        // --- Hồ sơ khảo sát
        var dp = Box(root, "HoSo", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1320f, 660f), true);
        _dossierText = PanelText(dp, 16, 30f, 96f, 560f, 22f);
        var ph = new GameObject("Anh", typeof(RectTransform), typeof(RawImage));
        ph.transform.SetParent(dp, false);
        var prt = (RectTransform)ph.transform;
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0f, 1f);
        prt.anchoredPosition = new Vector2(790f, -70f); prt.sizeDelta = new Vector2(500f, 300f);
        _dossierPhoto = ph.GetComponent<RawImage>(); _dossierPhoto.raycastTarget = false;
        _dossierCaption = Label(dp, 15, TextAlignmentOptions.TopLeft);
        _dossierCaption.rectTransform.anchorMin = _dossierCaption.rectTransform.anchorMax = _dossierCaption.rectTransform.pivot = new Vector2(0f, 1f);
        _dossierCaption.rectTransform.anchoredPosition = new Vector2(790f, -376f); _dossierCaption.rectTransform.sizeDelta = new Vector2(500f, 120f);
        _dossierCaption.textWrappingMode = TextWrappingModes.Normal;
        MakeButton(dp, "<  Mục trước", new Vector2(790f, -500f), new Vector2(245f, 50f), () => { _dossierSel--; RefreshDossier(); });
        MakeButton(dp, "Mục sau  >", new Vector2(1045f, -500f), new Vector2(245f, 50f), () => { _dossierSel++; RefreshDossier(); });
        MakeButton(dp, "Tới vị trí này", new Vector2(790f, -558f), new Vector2(245f, 50f), GoToSelected);
        MakeButton(dp, "Xoá mục này", new Vector2(1045f, -558f), new Vector2(245f, 50f), DeleteSelected);
        MakeButton(dp, "<b>Enter</b>   Lưu và nộp hồ sơ", new Vector2(30f, -590f), new Vector2(420f, 54f), SubmitDossier, true);
        MakeButton(dp, "<b>Esc</b>   Đóng, khảo sát tiếp", new Vector2(465f, -590f), new Vector2(300f, 54f), () => _dossierPanel.SetActive(false));
        _dossierPanel = dp.gameObject; _dossierPanel.SetActive(false);
    }

    void CloseSurveyPanels()
    {
        if (_inspectPanel != null) _inspectPanel.SetActive(false);
        if (_confirmPanel != null) _confirmPanel.SetActive(false);
    }

    // ---------------------------------------------------------------- bước 1: nhận nhiệm vụ
    void ShowBrief()
    {
        if (_briefPanel == null) return;
        int perTrack = TrackCount > 0 ? modules.Length / TrackCount : modules.Length;
        var sb = new StringBuilder();
        sb.Append("<size=28><b>Phiếu giao nhiệm vụ khảo sát</b></size>\n");
        sb.Append(_mode == Mode.Tutorial ? "<color=#B8B8D8>Bài hướng dẫn – làm theo từng bước ở bảng bên trái</color>\n\n"
                                         : "<color=#B8B8D8>Khảo sát định kỳ – vị trí và số lượng hư hỏng chưa biết trước</color>\n\n");
        sb.Append($"<b>Phạm vi:</b> {TrackCount} đường (đường phải và đường trái), dài {length:0} m, {perTrack} mô-đun mỗi đường – trong khu vực rào chắn.\n");
        sb.Append("<b>Đối tượng:</b> thanh ray, kẹp SKL, bu lông (vít đường), tấm đệm ray; vật cản trên đường.\n\n");
        sb.Append("<b>Trình tự:</b>\n");
        sb.Append("1. Đi tuần dọc cả hai đường, quan sát từng cụm liên kết.\n");
        sb.Append("2. Thấy dấu hiệu bất thường: bấm vào chi tiết → <b>đánh dấu nghi vấn</b> hoặc kiểm tra ngay.\n");
        sb.Append("3. <b>Kiểm tra bằng dụng cụ phù hợp</b> (cờ lê lực, thước lá, thước kẹp, máy siêu âm…). Chỉ xác nhận hư hỏng khi đã có kết quả kiểm tra.\n");
        sb.Append("4. Xác nhận: <b>loại hư hỏng, mức độ, đề xuất xử lý</b>.\n");
        sb.Append("5. <b>Chụp ảnh</b>: ảnh chi tiết trong bảng kiểm tra, ảnh tổng thể bằng phím <b>P</b> (VR: menu).\n");
        sb.Append("6. Mở bảng nhiệm vụ <b>N</b> → <b>Hồ sơ khảo sát</b>: xem lại, sửa, rồi <b>lưu và nộp</b>.\n\n");
        sb.Append("<color=#FFD77A>An toàn: luôn ở trong rào chắn, không đứng trên ray khi có tàu.</color>");
        _briefText.text = sb.ToString();
        _briefPanel.transform.SetAsLastSibling();
        _briefPanel.SetActive(true);
    }

    // ---------------------------------------------------------------- bước 2–3: kiểm tra chi tiết
    void OpenInspect(PartKey part)
    {
        _pickPanel.SetActive(false);
        _confirmPanel.SetActive(false);
        foreach (var g in _surveyOnlyBtns) g.SetActive(_phase == Phase.Survey);
        _inspectPanel.transform.SetAsLastSibling();
        _inspectPanel.SetActive(true);
        RefreshInspect();
    }

    void RefreshInspect()
    {
        if (_inspectPanel == null || !_inspectPanel.activeSelf) return;
        string k = Key(_pickPart);
        string status = MarkNote(_pickPart);
        foreach (var s in _suspects) if (s.part.Same(_pickPart)) status += "\n<color=#FFD77A>Đang đánh dấu nghi vấn</color>";
        _inspectTitle.text = $"<size=26><b>Kiểm tra chi tiết</b></size>\n<color=#B8B8D8><size=17>{PartLabel(_pickPart)}</size></color><size=17>{status}</size>";
        var sb = new StringBuilder();
        if (_measureLog.TryGetValue(k, out var log) && log.Count > 0) foreach (var l in log) sb.Append("• ").Append(l).Append('\n');
        else sb.Append("<color=#B8B8D8>Chưa kiểm tra. Quan sát ảnh cận cảnh, chọn dụng cụ phù hợp để đo.\nChỉ xác nhận hư hỏng được sau khi đã kiểm tra.</color>\n");
        sb.Append(DataNote);
        _inspectLog.text = sb.ToString();
        _confirmBtn.interactable = AnyMeasured(_pickPart);
        _photoBtnLabel.text = _detailPhoto.ContainsKey(k) ? "<b>6</b>   Chụp lại ảnh chi tiết <color=#3DDC97>(đã có ảnh)</color>" : "<b>6</b>   Chụp ảnh chi tiết";
        var cur = CurrentStep();
        if (_mode == Mode.Tutorial && cur != null && Matches(cur, _pickPart) && !HasEvidence(_pickPart, cur.type))
            _inspectLog.text += $"\n<color=#FFD77A>Gợi ý: dùng <b>{CheckToolNames[EvidenceTool[(int)cur.type]]}</b>.</color>";
    }

    void MarkSuspect()
    {
        foreach (var s in _suspects) if (s.part.Same(_pickPart)) { Toast("Chi tiết này đã được đánh dấu nghi vấn."); return; }
        var flag = MakeFlag(_pickPoint + Vector3.up * 0.02f);
        foreach (var r in flag.GetComponentsInChildren<Renderer>()) r.sharedMaterial = TintMat(new Color(1f, 0.82f, 0.1f), 0f);
        flag.name = "Cờ nghi vấn";
        _suspects.Add(new Mark { part = _pickPart, type = Defect.MissingClip, flag = flag });
        ClosePick();
        Toast("Đã cắm <color=#FFD77A>cờ vàng nghi vấn</color> – quay lại kiểm tra bằng dụng cụ để kết luận.");
    }

    void ClearPartRecords(PartKey part)
    {
        RemoveMark(part);
        for (int i = _suspects.Count - 1; i >= 0; i--)
            if (_suspects[i].part.Same(part)) { if (_suspects[i].flag != null) Destroy(_suspects[i].flag); _suspects.RemoveAt(i); }
    }

    // ---------------------------------------------------------------- bước 4: xác nhận hư hỏng
    void OpenTypeChoice()
    {
        if (!AnyMeasured(_pickPart)) { Toast("Chưa có căn cứ: hãy kiểm tra bằng dụng cụ trước khi xác nhận hư hỏng."); return; }
        _inspectPanel.SetActive(false);
        _pickTitle.text = $"<size=26><b>Xác nhận hư hỏng · Bước 1/2: loại hư hỏng</b></size>\n<color=#B8B8D8><size=17>{PartLabel(_pickPart)}</size></color>";
        _pickPanel.SetActive(true);
    }

    /// <summary>Gọi từ bảng chọn loại lỗi trong giai đoạn khảo sát.</summary>
    void SurveyChooseType(Defect type)
    {
        if (_mode == Mode.Tutorial)
        {
            var cur = CurrentStep();
            if (cur == null) { ClosePick(); return; }
            if (!Matches(cur, _pickPart))
            {
                ClosePick();
                Toast("Chi tiết này không có lỗi. Hãy tới chỗ <color=#FFD77A>mũi tên vàng</color> chỉ.");
                NpcReact("Chỗ đó bình thường. Đi theo mũi tên vàng nhé!");
                return;
            }
            if (type != cur.type)
            {
                Toast($"Chưa đúng – kết quả kiểm tra không phải \"{DefectNames[(int)type]}\". Đọc lại kết quả đo và dấu hiệu ở bảng bên trái.");
                NpcReact("Xem lại kết quả đo. Chưa chắc thì mở sổ tay.");
                return;
            }
            if (!HasEvidence(_pickPart, type))
            {
                _pickPanel.SetActive(false); _inspectPanel.SetActive(true); RefreshInspect();
                Toast($"Chưa đủ căn cứ: kiểm tra bằng <b>{CheckToolNames[EvidenceTool[(int)type]]}</b> trước khi xác nhận.");
                return;
            }
        }
        _pendingType = type; _pendingSev = -1; _pendingProp = -1;
        _pickPanel.SetActive(false);
        _confirmTitle.text = $"<size=26><b>Xác nhận hư hỏng · Bước 2/2: mức độ và đề xuất</b></size>\n<color=#B8B8D8><size=17>{DefectNames[(int)type]} · {PartLabel(_pickPart)}</size></color>";
        _confirmPanel.transform.SetAsLastSibling();
        _confirmPanel.SetActive(true);
        RefreshConfirm();
    }

    void RefreshConfirm()
    {
        for (int i = 0; i < _sevBtns.Count; i++)
            _sevBtns[i].label.text = (i == _pendingSev ? "<color=#3DDC97><b>[chọn]</b></color>  " : "") + SevNames[i];
        for (int i = 0; i < _propBtns.Count; i++)
            _propBtns[i].label.text = (i == _pendingProp ? "<color=#3DDC97><b>[chọn]</b></color> " : "") + RepairNames[i];
        string k = Key(_pickPart);
        bool ev = HasEvidence(_pickPart, _pendingType);
        var sb = new StringBuilder();
        sb.Append(ev ? "<color=#3DDC97>Có kết quả kiểm tra phù hợp</color>" : $"<color=#FFD77A>Chưa kiểm tra bằng {CheckToolNames[EvidenceTool[(int)_pendingType]]} – hồ sơ thiếu căn cứ</color>");
        sb.Append("   ·   ");
        sb.Append(_detailPhoto.ContainsKey(k) ? "<color=#3DDC97>Có ảnh chi tiết</color>" : "<color=#FFD77A>Chưa có ảnh chi tiết (Quay lại → chụp)</color>");
        if (_measureLog.TryGetValue(k, out var log) && log.Count > 0) sb.Append("\n<size=14>").Append(log[log.Count - 1]).Append("</size>");
        _confirmInfo.text = sb.ToString();
        _saveBtn.interactable = _pendingSev >= 0 && _pendingProp >= 0;
    }

    void SaveRecord()
    {
        if (_pendingSev < 0 || _pendingProp < 0) { Toast("Chọn mức độ và đề xuất xử lý trước khi lưu."); return; }
        if (_mode == Mode.Tutorial)
        {
            var cur = CurrentStep();
            if (cur != null)
            {
                int want = TrueSev(cur);
                if (_pendingSev != want) { Toast($"Mức độ chưa phù hợp. Gợi ý: <b>{SevShort[want]}</b> – xem mức nguy hiểm trong bảng bên trái."); return; }
                if (_pendingProp != (int)cur.type) { Toast($"Đề xuất chưa đúng. Với lỗi này cần: <b>{RepairNames[(int)cur.type]}</b>."); return; }
            }
        }
        string k = Key(_pickPart);
        ClearPartRecords(_pickPart);
        var m = new Mark
        {
            part = _pickPart, type = _pendingType, flag = MakeFlag(_pickPoint), sev = _pendingSev, proposal = _pendingProp,
            evidence = HasEvidence(_pickPart, _pendingType), point = _pickPoint,
            measure = _measureLog.TryGetValue(k, out var log) ? string.Join("\n", log) : "",
        };
        if (_detailPhoto.TryGetValue(k, out var ph)) m.photo = ph;
        _marks.Add(m);
        ClosePick();
        if (_mode == Mode.Tutorial)
        {
            Toast($"<color=#3DDC97>Chính xác!</color> Đã ghi hồ sơ: {DefectNames[(int)_pendingType]}{(m.photo == null ? " · nhớ chụp ảnh chi tiết ở các lỗi sau" : "")}");
            NextStep();
        }
        else Toast($"Đã ghi vào hồ sơ: {DefectNames[(int)_pendingType]} · {SevShort[_pendingSev]} ({_marks.Count} mục)");
        UpdateStepPanel();
    }

    // ---------------------------------------------------------------- bước 5–6: hồ sơ
    public void OpenDossier()
    {
        if (_phase != Phase.Survey || _defects.Count == 0) { Toast("Chưa có phiên khảo sát."); return; }
        ShowMenu(false);
        ClosePick();
        _dossierSel = 0;
        _dossierPanel.transform.SetAsLastSibling();
        _dossierPanel.SetActive(true);
        RefreshDossier();
    }

    int CoveragePct()
    {
        if (_covered == null || _covered.Length == 0) return 100;
        int c = 0; foreach (bool x in _covered) if (x) c++;
        return Mathf.RoundToInt(100f * c / _covered.Length);
    }

    void RefreshDossier()
    {
        int n = _marks.Count + _widePhotos.Count;
        if (n == 0) _dossierSel = 0; else _dossierSel = (_dossierSel % n + n) % n;
        var sb = new StringBuilder();
        sb.Append($"<size=26><b>Hồ sơ khảo sát</b></size>\n<color=#B8B8D8>Phiên {_sessionStamp} · đã tuần {CoveragePct()}% phạm vi · {_marks.Count} hư hỏng · {_suspects.Count} nghi vấn chưa kết luận · {_widePhotos.Count} ảnh tổng thể</color>\n\n");
        if (_marks.Count == 0) sb.Append("<color=#FFD77A>Chưa ghi nhận hư hỏng nào.</color>\n");
        for (int i = 0; i < _marks.Count; i++)
        {
            var m = _marks[i];
            string sel = i == _dossierSel ? "<color=#FFB347>>></color> " : "   ";
            sb.Append($"{sel}<b>{i + 1}. {DefectNames[(int)m.type]}</b> · {SevShort[Mathf.Clamp(m.sev, 0, 2)]}  ");
            sb.Append(m.evidence ? "<color=#3DDC97>[có đo]</color> " : "<color=#FFD77A>[chưa đo]</color> ");
            sb.Append(m.photo != null ? "<color=#3DDC97>[có ảnh]</color>\n" : "<color=#FFD77A>[chưa ảnh]</color>\n");
            sb.Append($"<size=14><color=#B8B8D8>     {PartLabel(m.part)}\n     Đề xuất: {(m.proposal >= 0 ? RepairNames[m.proposal] : "—")}</color></size>\n");
        }
        if (_suspects.Count > 0) sb.Append($"\n<color=#FFD77A>Còn {_suspects.Count} cờ vàng nghi vấn chưa kết luận – kiểm tra lại hoặc bỏ đánh dấu.</color>\n");
        if (CoveragePct() < 80 && _mode == Mode.Random) sb.Append("<color=#FFD77A>Chưa tuần hết phạm vi (< 80%).</color>\n");
        _dossierText.text = sb.ToString();

        Texture tex = null; string cap = "";
        if (_dossierSel < _marks.Count && _marks.Count > 0)
        {
            var m = _marks[_dossierSel];
            tex = m.photo;
            cap = $"<b>Mục {_dossierSel + 1}</b>{(m.photo == null ? " – chưa có ảnh chi tiết" : " – ảnh chi tiết")}\n<size=13>{m.measure}</size>";
        }
        else if (_widePhotos.Count > 0 && _dossierSel - _marks.Count < _widePhotos.Count)
        {
            var w = _widePhotos[_dossierSel - _marks.Count];
            tex = w.tex; cap = w.label;
        }
        _dossierPhoto.texture = tex;
        _dossierPhoto.color = tex != null ? Color.white : new Color(0f, 0f, 0f, 0.3f);
        _dossierCaption.text = cap;
    }

    void GoToSelected()
    {
        if (_dossierSel >= _marks.Count) return;
        var m = _marks[_dossierSel];
        _dossierPanel.SetActive(false);
        float lat = LateralOf(m.point, out float s);
        float side = lat >= TrackOff(NearestTrack(lat)) ? 1f : -1f;
        TeleportTo(PointAt(Mathf.Clamp(s - 2.2f, 0f, length), lat + side * 1.4f, origin.y), m.point, $"mục hồ sơ {_dossierSel + 1}");
    }

    void DeleteSelected()
    {
        if (_dossierSel < _marks.Count)
        {
            var m = _marks[_dossierSel];
            if (m.flag != null) Destroy(m.flag);
            _marks.RemoveAt(_dossierSel);
        }
        else if (_dossierSel - _marks.Count < _widePhotos.Count)
        {
            int i = _dossierSel - _marks.Count;
            if (_widePhotos[i].tex != null) Destroy(_widePhotos[i].tex);
            _widePhotos.RemoveAt(i);
        }
        RefreshDossier();
        UpdateStepPanel();
    }

    void SubmitDossier()
    {
        if (_mode == Mode.Tutorial) { _dossierPanel.SetActive(false); Toast("Bài hướng dẫn: hồ sơ được ghi theo từng bước, không cần nộp."); return; }
        if (_submitted) { _dossierPanel.SetActive(false); ShowResult(true); return; }
        _dossierPanel.SetActive(false);
        Submit();
    }

    /// <summary>Lưu hồ sơ khảo sát: trên máy (JSON + ảnh JPG) và gửi lên máy chủ khi đang đăng nhập.</summary>
    void SaveSurveyDossier(float score)
    {
        var rep = new DossierReport
        {
            loai = "khao_sat", phien = _sessionStamp, nguoi_lam = UttSession.HasToken ? UttSession.FullName : "",
            pham_vi = $"{TrackCount} đường × {length:0} m", da_tuan_pct = CoveragePct(), diem = Mathf.RoundToInt(score),
        };
        var photos = new List<DossierPhoto>();
        var items = new List<DossierItem>();
        for (int i = 0; i < _marks.Count; i++)
        {
            var m = _marks[i];
            string ph = m.photo != null ? $"chitiet_{i + 1:00}.jpg" : "";
            items.Add(new DossierItem
            {
                stt = i + 1, vi_tri = StripTags(PartLabel(m.part)), loai_hu_hong = DefectNames[(int)m.type], muc_do = SevShort[Mathf.Clamp(m.sev, 0, 2)],
                de_xuat = m.proposal >= 0 ? RepairNames[m.proposal] : "", ket_qua_kiem_tra = StripTags(m.measure), co_can_cu = m.evidence, anh = ph,
            });
            if (m.photo != null) photos.Add(new DossierPhoto { name = ph, b64 = Convert.ToBase64String(m.photo.EncodeToJPG(72)) });
        }
        for (int i = 0; i < _widePhotos.Count; i++)
            photos.Add(new DossierPhoto { name = $"tongthe_{i + 1:00}.jpg", b64 = Convert.ToBase64String(_widePhotos[i].tex.EncodeToJPG(72)) });
        rep.muc = items.ToArray();
        rep.anh_tong_the = _widePhotos.Count;
        string json = JsonUtility.ToJson(rep, true);
        try
        {
            string dir = Path.Combine(Application.persistentDataPath, "HoSoThucHanh", _sessionStamp + "_khaosat");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "hoso.json"), json);
            foreach (var p in photos) File.WriteAllBytes(Path.Combine(dir, p.name), Convert.FromBase64String(p.b64));
        }
        catch (Exception e) { Debug.LogWarning("[RailPractice] Không lưu được hồ sơ trên máy: " + e.Message); }
        PlayerPrefs.SetString(PrefKey("last_dossier"), json);
        PlayerPrefs.Save();
        if (!Online) return;
        var payload = new DossierPayload { kind = "khaosat", report = json, photos = photos.ToArray() };
        StartCoroutine(Post("/practice/dossier", JsonUtility.ToJson(payload), (ok, body) =>
        {
            if (ok) Debug.Log("[RailPractice] Đã lưu hồ sơ khảo sát lên máy chủ.");
            else UttChat.Notice("Chưa gửi được hồ sơ khảo sát lên máy chủ – hồ sơ vẫn được lưu trên máy này.");
        }));
    }

    static string Tick(bool ok, string s) => ok ? $"<color=#3DDC97>có {s}</color>" : $"<color=#FFD77A>thiếu {s}</color>";

    static string StripTags(string s) => string.IsNullOrEmpty(s) ? "" : System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "");

    [Serializable] public class DossierItem
    {
        public int stt; public string vi_tri, loai_hu_hong, muc_do, de_xuat, ket_qua_kiem_tra, anh; public bool co_can_cu;
    }
    [Serializable] public class DossierReport
    {
        public string loai, phien, nguoi_lam, pham_vi; public int da_tuan_pct, diem, anh_tong_the; public DossierItem[] muc;
    }
    [Serializable] public class DossierPhoto { public string name, b64; }
    [Serializable] public class DossierPayload { public string kind, report; public DossierPhoto[] photos; }

    // ---------------------------------------------------------------- phím tắt Web (VR dùng nút trên bảng)
#if ENABLE_INPUT_SYSTEM
    bool HandleSurveyKeys(Keyboard kb)
    {
        bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
        bool esc = kb.escapeKey.wasPressedThisFrame;
        if (_briefPanel != null && _briefPanel.activeSelf) { if (enter || esc) _briefPanel.SetActive(false); return true; }
        if (_dossierPanel != null && _dossierPanel.activeSelf)
        {
            if (esc) _dossierPanel.SetActive(false);
            else if (enter) SubmitDossier();
            return true;
        }
        if (!_pickOpen && !_menuOpen && kb.pKey.wasPressedThisFrame && _phase == Phase.Survey && _defects.Count > 0) { TakeWidePhoto(); return true; }
        return false;
    }

    /// <summary>Phím số / Enter khi đang mở các bảng khảo sát. Trả về true nếu đã xử lý.</summary>
    bool SurveyPickKeys(int d, bool enter)
    {
        if (_inspectPanel.activeSelf)
        {
            if (d >= 1 && d <= CheckToolNames.Length) { UseTool(d - 1); return true; }
            if (d == 6) { TakeDetailPhoto(); return true; }
            if (enter) { OpenTypeChoice(); return true; }
            return false;
        }
        if (_confirmPanel.activeSelf)
        {
            if (enter) { SaveRecord(); return true; }
            return false;
        }
        if (d >= 1 && d <= DefectNames.Length) { ChooseDefect((Defect)(d - 1)); return true; }
        if (d == 9) { RemoveMark(_pickPart); ClosePick(); return true; }
        return false;
    }
#endif

    /// <summary>Gợi ý trình tự cho bước khảo sát hướng dẫn.</summary>
    string SurveyTutorialHint(DefectRec cur)
    {
        int i = (int)cur.type;
        return $"<b>Kiểm tra bằng:</b> {CheckToolNames[EvidenceTool[i]]}\n<b>Mức độ:</b> {SevShort[TrueSev(cur)]} · <b>Đề xuất:</b> {RepairNames[i]}\n\n" +
               "<color=#FFD77A>Tới mũi tên vàng → bấm vào chi tiết → đo bằng dụng cụ → chụp ảnh chi tiết → Xác nhận hư hỏng.</color>";
    }
}
