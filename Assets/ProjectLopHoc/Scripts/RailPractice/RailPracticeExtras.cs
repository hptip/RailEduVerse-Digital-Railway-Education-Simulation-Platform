using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using Random = UnityEngine.Random;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Phần mở rộng của bài thực hành bảo trì đường ray:
///  - Bảng nhiệm vụ (bảng trong khu vực + bảng M): trạng thái, điểm cao nhất từng bài, bài được giao.
///  - Dịch chuyển (nút trong bảng nhiệm vụ) tới đầu khu vực và tới chỗ cần làm; bấm lên sơ đồ để tới điểm bất kỳ.
///  - Sơ đồ khu vực: vị trí người chơi, đoạn đã tuần tra, cờ đánh dấu, mục tiêu.
///  - Sổ tay tra cứu lỗi (nút trong bảng nhiệm vụ và trong bảng chọn lỗi).
///  - Đốc công (NPC): giao việc, nhắc an toàn, phản ứng khi làm sai, mở trợ lý AI.
///  - Lưu kết quả theo tài khoản lên backend; giảng viên xem bảng điểm lớp và ra đề cho cả lớp.
///  - Cầm dụng cụ và thao tác ngắn (hoạt cảnh + âm thanh) khi sửa chữa.
/// </summary>
public sealed partial class RailPracticeManager
{
    // =====================================================================
    // Dữ liệu tra cứu
    // =====================================================================
    static readonly string[] ModeTitles =
    {
        "", "Khảo sát – Hướng dẫn", "Khảo sát – Ngẫu nhiên", "Bảo trì – Hướng dẫn", "Bảo trì – Theo kết quả khảo sát", "Bài được giao",
    };

    static readonly string[] Severity =
    {
        "Xử lý trong ca: ray mất lực giữ tại cụm liên kết. Mất kẹp ở nhiều cụm liền nhau thì báo hạn chế tốc độ.",
        "Xử lý trong ca hoặc trong đợt bảo dưỡng gần nhất: kẹp có thể bật ra khi tàu chạy qua.",
        "Xử lý trong ca: kẹp không được siết xuống nên không giữ được ray.",
        "Đợt bảo dưỡng gần nhất; lỏng nhiều hoặc nhiều bu lông liền nhau thì xử lý trong ca.",
        "Đợt bảo dưỡng gần nhất: để lâu gây va đập, hỏng khối đỡ và kẹp.",
        "<color=#FF9C8A><b>Khẩn cấp</b></color>: báo ngay, hạn chế tốc độ hoặc ngừng chạy tàu cho tới khi lắp kẹp ray khẩn cấp.",
        "Theo kế hoạch; vỡ sâu hoặc lan rộng thì xử lý sớm vì có thể phát triển thành nứt.",
        "<color=#FF9C8A><b>Khẩn cấp</b></color>: dọn ngay trước khi cho tàu chạy.",
    };

    static readonly string[] ToolNames =
    {
        "Dụng cụ lắp kẹp SKL, bàn chải sắt",
        "Cờ lê, dụng cụ lắp kẹp SKL",
        "Cờ lê lực, bu lông và vòng đệm mới, bút sơn",
        "Cờ lê lực, bút sơn",
        "Kích nâng ray, cờ lê",
        "Kẹp ray khẩn cấp, cờ lê; thiết bị cắt và hàn ray (đội chuyên trách)",
        "Máy mài ray, thước biên dạng; thiết bị hàn đắp",
        "Găng tay, xà beng",
    };

    static readonly string[] SafetyNotes =
    {
        "Chỉ làm khi đường đã phong tỏa, có người cảnh giới; mặc áo phản quang, đội mũ, đi găng.",
        "Kẹp lò xo có lực đàn hồi lớn: giữ tay ngoài hướng bật của kẹp khi tháo lắp.",
        "Đánh dấu sơn sau khi siết để lần tuần đường sau phát hiện bu lông bị nới.",
        "Dùng cờ lê lực đúng mô-men quy định, không siết quá tay làm hỏng ren.",
        "Kích phải đặt vững trên khối đỡ; không đưa tay xuống dưới đế ray khi ray đang được nâng.",
        "Đặt biển báo, báo điều độ hạn chế tốc độ trước khi làm; cắt và hàn ray do đội chuyên trách thực hiện.",
        "Đeo kính bảo hộ khi mài; không mài gần vật dễ cháy.",
        "Kiểm tra lại ray và phụ kiện tại chỗ vật cản nằm; báo cáo nguồn gốc vật cản.",
    };

    static readonly string[] ToolShort =
    {
        "dụng cụ lắp kẹp", "cờ lê", "cờ lê lực", "cờ lê lực", "kích nâng ray", "kẹp ray khẩn cấp", "máy mài", "găng tay",
    };

    // =====================================================================
    // Trạng thái
    // =====================================================================
    bool _assignActive;
    PracticeAssignment _assign;          // đề đang làm
    PracticeAssignment _latestAssign;    // đề mới nhất lấy được (máy chủ hoặc lưu trên máy)
    float _nextMissionFetch;
    readonly Dictionary<int, int> _serverBest = new Dictionary<int, int>();
    readonly Dictionary<int, int> _serverAttempts = new Dictionary<int, int>();

    // Panels
    GameObject _bookPanel, _npcPanel, _assignPanel, _scorePanel, _mapPanel;
    TextMeshProUGUI _bookText, _npcText, _npcAnswer, _assignText, _scoreText;
    bool _bookReturnPick;                 // sổ tay mở từ bảng chọn lỗi: đóng thì quay lại bảng đó
    readonly List<GameObject> _modeButtons = new List<GameObject>();
    readonly List<(GameObject go, TextMeshProUGUI label)> _boardActions = new List<(GameObject, TextMeshProUGUI)>();
    readonly List<Action> _boardActionFns = new List<Action>();
    (GameObject go, TextMeshProUGUI label) _resPrimary, _resSecond, _resClose;
    Action _resPrimaryFn, _resSecondFn;
    int _bookSel;
    int[] _draftCounts = new int[8];
    int _draftLimit = 15;
    static readonly int[] LimitSteps = { 0, 5, 10, 15, 20, 30, 45 };
    int _scoreFilter;
    PracticeRow[] _scoreRows;
    string _scoreError = "";
    bool _scoreLoading;
    readonly List<(GameObject go, TextMeshProUGUI label)> _menuExtraButtons = new List<(GameObject, TextMeshProUGUI)>();

    // Sơ đồ
    RectTransform _mapArea, _mapPlayer, _mapPlayerDir, _mapTarget, _mapHome;
    readonly List<Image> _mapBins = new List<Image>();
    readonly List<Image> _mapMarks = new List<Image>();
    int _binsPerTrack;

    // Đốc công và bảng nhiệm vụ trong khu vực
    GameObject _npc, _worldBoard;
    Transform _npcBody, _npcBubbleRoot;
    TextMeshPro _npcBubble, _worldBoardText;
    float _npcBubbleUntil;
    string _lastNpcSay = "";
    float _lastNpcSayTime;

    // Dụng cụ
    bool _toolBusy;
    AudioSource _audio;

    bool ExtraUiOpen =>
        _bookPanel != null && _bookPanel.activeSelf ||
        _npcPanel != null && _npcPanel.activeSelf || _assignPanel != null && _assignPanel.activeSelf ||
        _scorePanel != null && _scorePanel.activeSelf || SurveyUiOpen || ProcUiModal;

    int CurrentModeNumber => _assignActive ? 5 : _phase == Phase.Survey ? (_mode == Mode.Tutorial ? 1 : 2) : (_mode == Mode.Tutorial ? 3 : 4);

    // =====================================================================
    // Dựng
    // =====================================================================
    void BuildExtras()
    {
        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.spatialBlend = 0f;
        _audio.volume = 0.5f;

        BuildBook();
        BuildNpcPanel();
        BuildAssignPanel();
        BuildScorePanel();
        BuildMap();
        BuildWorldObjects();
        LoadLocalAssignment();
        RefreshMissionData();
    }

    void BuildMenuExtraButtons(RectTransform menu, float y)
    {
        for (int i = 0; i < 3; i++)
        {
            int n = 5 + i;
            var b = MakeButton(menu, "", new Vector2(24f, y), new Vector2(520f, 42f), () => MenuExtra(n));
            _menuExtraButtons.Add(b);
            y -= 52f;
        }
    }

    /// <summary>Cột phải của bảng nhiệm vụ: các thao tác. Nút đầu (màu cam) đổi theo tình huống, Enter / nút A của VR bấm nút này.</summary>
    void BuildBoardActions(RectTransform menu)
    {
        var title = Label(menu, 17, TextAlignmentOptions.TopLeft);
        title.rectTransform.offsetMin = new Vector2(580f, 0f); title.rectTransform.offsetMax = new Vector2(-40f, -236f);
        title.text = "<color=#B8B8D8><b>Thao tác</b></color>";
        float y = -266f;
        for (int i = 0; i < 8; i++)
        {
            int k = i;
            var b = MakeButton(menu, "", new Vector2(580f, y), new Vector2(500f, 42f), () => { if (k < _boardActionFns.Count) _boardActionFns[k]?.Invoke(); }, i == 0);
            _boardActions.Add(b);
            _boardActionFns.Add(null);
            y -= 52f;
        }
    }

    void SetAction(int i, string label, Action fn)
    {
        if (i >= _boardActions.Count) return;
        _boardActions[i].go.SetActive(fn != null);
        _boardActions[i].label.text = label;
        _boardActionFns[i] = fn;
        // Xếp lại các nút đang hiện cho liền nhau, không để lỗ trống
        float y = -266f;
        foreach (var b in _boardActions)
        {
            if (!b.go.activeSelf) continue;
            ((RectTransform)b.go.transform).anchoredPosition = new Vector2(580f, y);
            y -= 52f;
        }
    }

    // =====================================================================
    // Camera cận cảnh cho bảng chọn lỗi / biện pháp
    // =====================================================================
    Camera _inspectCam;
    RenderTexture _inspectRT;

    RenderTexture InspectTexture()
    {
        if (_inspectRT != null) return _inspectRT;
        _inspectRT = new RenderTexture(640, 480, 24) { name = "RailPracticeCanCanh" };
        var go = new GameObject("CameraCanCanh");
        go.transform.SetParent(transform, false);
        _inspectCam = go.AddComponent<Camera>();
        _inspectCam.targetTexture = _inspectRT;
        _inspectCam.fieldOfView = 38f;
        _inspectCam.nearClipPlane = 0.02f;
        _inspectCam.farClipPlane = 40f;
        _inspectCam.clearFlags = CameraClearFlags.Skybox;
        _inspectCam.cullingMask &= ~(1 << 5); // bỏ lớp UI
        _inspectCam.enabled = false;
        return _inspectRT;
    }

    /// <summary>Đặt camera cận cảnh nhìn vào chi tiết: chếch từ trên xuống, cách ~0,6 m.</summary>
    void AimInspect(PartKey part)
    {
        InspectTexture();
        Vector3 target = _pickPoint;
        var mod = FindModule(part.module);
        if (mod != null && part.kind != Kind.Rail)
        {
            Transform[] arr = part.kind == Kind.Clip ? mod.clips : part.kind == Kind.Bolt ? mod.bolts : mod.pads;
            if (arr != null && part.index >= 0 && part.index < arr.Length && arr[part.index] != null) target = Center(arr[part.index]);
        }
        else if (part.kind == Kind.Rail)
        {
            // Thanh ray: nhìn vào chỗ có lỗi nếu bấm trúng đoạn có lỗi, không thì nhìn chỗ vừa bấm
            foreach (var d in _defects)
                if (!d.repaired && Matches(d, part) && (d.point - _pickPoint).sqrMagnitude < 4f) { target = d.point; break; }
        }
        PlaceInspectCamera(part, target); // góc nhìn rõ, không bị che, không có mũi tên, có đèn pin (RailPracticeInspectFx.cs)
        _inspectCam.enabled = true;
    }

    void FitStepPanel()
    {
        if (_stepText == null || _stepPanel == null) return;
        var rt = (RectTransform)_stepPanel.transform;
        float w = rt.sizeDelta.x - 56f;
        float h = _stepText.GetPreferredValues(_stepText.text, w, 0f).y;
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Clamp(h + 60f, 150f, 600f));
    }

    int SuggestedMode()
    {
        if (Best(1) < 0) return 1;
        if (Best(3) < 0) return 3;
        if (_haveReport) return 4;
        if (_latestAssign != null && _latestAssign.Valid && !UttSession.IsLecturer && Best(5) < 0) return 5;
        return 2;
    }

    void StartSuggested()
    {
        int n = SuggestedMode();
        if (n == 5) StartAssignment(); else StartMode(n);
    }

    void UpdateMenuExtraButtons()
    {
        // Cột trái: bài + trạng thái ngay trên nút
        string[] names = { "", "Khảo sát – Hướng dẫn", "Khảo sát – Ngẫu nhiên", "Bảo trì – Hướng dẫn", "Bảo trì – Theo phiếu" };
        for (int i = 0; i < _modeButtons.Count && i < 4; i++)
        {
            var t = _modeButtons[i].GetComponentInChildren<TextMeshProUGUI>();
            int m = i + 1;
            string st = m == 4 && !_haveReport ? "<color=#B8B8D8>cần phiếu khảo sát</color>" : ModeStatus(m);
            if (t != null) t.text = $"<b>{m}</b>   {names[m]}<pos=58%><size=15>{st}</size>";
        }
        if (_menuExtraButtons.Count >= 3)
        {
            bool lec = UttSession.IsLecturer;
            bool has = _latestAssign != null && _latestAssign.Valid;
            _menuExtraButtons[0].label.text = lec ? "<b>5</b>   Ra đề cho cả lớp"
                : "<b>5</b>   Bài được giao<pos=58%><size=15>" + (has ? ModeStatus(5) : "<color=#B8B8D8>chưa có đề</color>") + "</size>";
            _menuExtraButtons[1].go.SetActive(lec);
            _menuExtraButtons[1].label.text = "<b>6</b>   Bảng điểm lớp";
            _menuExtraButtons[2].go.SetActive(lec && has);
            _menuExtraButtons[2].label.text = "<b>7</b>   Làm thử đề đã giao";
        }
        UpdateBoardActions();
    }

    void UpdateBoardActions()
    {
        if (_boardActions.Count == 0) return;
        bool active = _defects.Count > 0;
        // 0. Nút chính
        if (!active)
        {
            int n = SuggestedMode();
            SetAction(0, $"<b>Enter</b>   Bắt đầu: {n}. {ModeTitles[n]}", () => StartSuggested());
        }
        else if (_mode == Mode.Tutorial)
        {
            if (CurrentStep() == null) { int n = SuggestedMode(); SetAction(0, $"<b>Enter</b>   Bài tiếp: {n}. {ModeTitles[n]}", () => StartSuggested()); }
            else SetAction(0, "<b>Enter</b>   Tiếp tục bài đang làm", () => ShowMenu(false));
        }
        else if (_phase == Phase.Survey)
        {
            if (_submitted) SetAction(0, "<b>Enter</b>   Sang bảo trì theo phiếu (bài 4)", () => StartMode(4));
            else
            {
                int c = 0, total = _covered != null ? _covered.Length : 0;
                if (total > 0) foreach (bool x in _covered) if (x) c++;
                int pct = total > 0 ? Mathf.RoundToInt(100f * c / total) : 0;
                SetAction(0, $"<b>Enter</b>   Hồ sơ khảo sát – xem lại, nộp <size=15>(tuần {pct}%, {_marks.Count} mục)</size>", OpenDossier);
            }
        }
        else
        {
            SetAction(0, _repairDone ? "<b>Enter</b>   Xem kết quả nghiệm thu" : "<b>Enter</b>   Nghiệm thu, trả đường",
                () => { ShowMenu(false); FinishRepair(); });
        }
        // 1. Làm lại / lượt mới
        Action again = null; string againLabel = "";
        if (active && !_assignActive)
        {
            if (_mode == Mode.Tutorial) { int m = CurrentModeNumber; again = () => StartMode(m); againLabel = "Làm lại bài hướng dẫn từ đầu"; }
            else if (_phase == Phase.Survey) { again = () => StartMode(2); againLabel = "Lượt khảo sát mới (lỗi khác)"; }
        }
        SetAction(1, againLabel, again);
        SetAction(2, "Tới chỗ cần làm tiếp theo", TryNextTarget(out _, out _) ? () => TeleportChoice(6) : (Action)null);
        SetAction(3, "Về đầu khu vực (đốc công)", () => TeleportChoice(1));
        SetAction(4, "Sổ tay tra cứu lỗi", () => OpenBook(-1));
        if (active && _phase == Phase.Survey && !_submitted)
            SetAction(5, "Chụp ảnh tổng thể tại chỗ đứng (P)", () => { ShowMenu(false); TakeWidePhoto(); });
        else SetAction(5, "Hướng dẫn bài đang làm", active ? () => { ShowMenu(false); ShowGuide(true); } : (Action)null);
        SetAction(6, _mapPanel != null && _mapPanel.activeSelf ? "Ẩn sơ đồ khu vực" : "Hiện sơ đồ khu vực",
            () => { _mapPanel.SetActive(!_mapPanel.activeSelf); UpdateBoardActions(); });
        SetAction(7, "<b>Esc</b>   Đóng bảng", () => ShowMenu(false));
    }

    void BoardPrimary()
    {
        if (_boardActionFns.Count > 0 && _boardActionFns[0] != null) _boardActionFns[0]();
    }

    // =====================================================================
    // Bảng chọn lỗi / biện pháp, bảng kết quả
    // =====================================================================
    GameObject BuildChoicePanel(Transform parent, string name, out TextMeshProUGUI title, string[] names, Action<int> onPick, string normalLabel, Action onNormal)
    {
        var p = Box(parent, name, new Vector2(0.5f, 0.5f), new Vector2(250f, -20f), new Vector2(1260f, 512f), true); // lệch phải: không che bảng hướng dẫn bên trái
        title = PanelText(p, 20, 34f, 402f, 34f, 20f);
        // Ô xem cận cảnh chi tiết vừa bấm (camera riêng): nhìn rõ lỗi mà không cần cúi sát
        var view = new GameObject("CanCanh", typeof(RectTransform), typeof(RawImage));
        view.transform.SetParent(p, false);
        var vr = (RectTransform)view.transform;
        vr.anchorMin = vr.anchorMax = vr.pivot = new Vector2(0f, 1f);
        vr.anchoredPosition = new Vector2(30f, -118f); vr.sizeDelta = new Vector2(400f, 300f);
        var raw = view.GetComponent<RawImage>(); raw.texture = InspectTexture(); raw.raycastTarget = false;
        var cap = Label(p, 15, TextAlignmentOptions.TopLeft);
        cap.rectTransform.anchorMin = cap.rectTransform.anchorMax = cap.rectTransform.pivot = new Vector2(0f, 1f);
        cap.rectTransform.anchoredPosition = new Vector2(30f, -424f); cap.rectTransform.sizeDelta = new Vector2(440f, 24f);
        cap.text = "<color=#B8B8D8>Ảnh cận cảnh chi tiết bạn vừa bấm</color>";
        for (int i = 0; i < names.Length; i++)
        {
            int k = i;
            MakeButton(p, $"<b>{i + 1}</b>   {names[i]}", new Vector2(i % 2 == 0 ? 500f : 865f, -118f - (i / 2) * 72f), new Vector2(350f, 60f), () => onPick(k));
        }
        MakeButton(p, $"<b>9</b>   {normalLabel}", new Vector2(500f, -406f), new Vector2(350f, 60f), () => onNormal());
        MakeButton(p, "Sổ tay lỗi", new Vector2(865f, -406f), new Vector2(170f, 60f), OpenBookFromPick);
        MakeButton(p, "<b>Esc</b>   Đóng", new Vector2(1045f, -406f), new Vector2(185f, 60f), ClosePick);
        p.gameObject.SetActive(false);
        return p.gameObject;
    }

    string MarkNote(PartKey part)
    {
        foreach (var m in _marks) if (m.part.Same(part)) return $"\n<color=#FFD77A>Đã ghi: {DefectNames[(int)m.type]}</color>";
        return "";
    }

    string ReportedNote(PartKey part)
    {
        if (_mode != Mode.Random) return "";
        foreach (var d in _defects) if (d.reported && !d.repaired && Matches(d, part)) return $"\n<color=#FFD77A>Phiếu ghi: {DefectNames[(int)d.reportedType]} – kiểm tra lại thực tế</color>";
        foreach (var m in _falseReports) if (m.part.Same(part) && !_clearedFalse.Contains(m)) return $"\n<color=#FFD77A>Phiếu ghi: {DefectNames[(int)m.type]} – kiểm tra lại thực tế</color>";
        return "\n<color=#B8B8D8>Không có trong phiếu</color>";
    }

    void OpenBookFromPick()
    {
        var part = _pickPart;
        int sel = _bookSel;
        if (_phase == Phase.Repair) { var d = FindDefect(part); if (d != null && d.reported) sel = (int)d.reportedType; }
        OpenBook(sel);
        _bookReturnPick = true;
    }

    void CloseBook()
    {
        _bookPanel.SetActive(false);
        if (_bookReturnPick) { _bookReturnPick = false; OpenPick(_pickPart); }
    }

    void BuildResultButtons(RectTransform res)
    {
        _resPrimary = MakeButton(res, "", new Vector2(44f, -560f), new Vector2(430f, 52f), () => _resPrimaryFn?.Invoke(), true);
        _resSecond = MakeButton(res, "", new Vector2(490f, -560f), new Vector2(240f, 52f), () => _resSecondFn?.Invoke());
        _resClose = MakeButton(res, "<b>Esc</b>   Đóng", new Vector2(746f, -560f), new Vector2(190f, 52f), () => _resultPanel.SetActive(false));
    }

    void ShowResult(bool survey)
    {
        ClosePick();
        ShowGuide(false);
        CloseExtraPanels();
        if (survey)
        {
            _resPrimary.label.text = "<b>Enter</b>   Sang bảo trì theo phiếu";
            _resPrimaryFn = () => StartMode(4);
            bool again = !_assignActive && CurrentModeNumber == 2;
            _resSecond.go.SetActive(true);
            _resSecond.label.text = "Lượt khảo sát mới";
            _resSecondFn = () => StartMode(2);
            if (!again && _assignActive) { _resSecond.label.text = "Bảng nhiệm vụ"; _resSecondFn = () => ShowMenu(true); }
        }
        else
        {
            _resPrimary.label.text = "<b>Enter</b>   Khảo sát lượt mới";
            _resPrimaryFn = () => StartMode(2);
            _resSecond.go.SetActive(true);
            _resSecond.label.text = "Bảng nhiệm vụ";
            _resSecondFn = () => ShowMenu(true);
        }
        _resultPanel.SetActive(true);
    }

    void ResultPrimary() => _resPrimaryFn?.Invoke();

    /// <summary>Phím 5–7 trong bảng nhiệm vụ.</summary>
    bool MenuExtra(int n)
    {
        bool lec = UttSession.IsLecturer;
        if (n == 5 && !lec) { StartAssignment(); return true; }
        if (n == 5 && lec) { OpenAssignEditor(); return true; }
        if (n == 6 && lec) { OpenScoreboard(); return true; }
        if (n == 7 && lec) { StartAssignment(); return true; }
        return false;
    }

    (GameObject go, TextMeshProUGUI label) MakeButton(RectTransform parent, string text, Vector2 topLeft, Vector2 size, UnityEngine.Events.UnityAction onClick, bool primary = false)
    {
        var go = new GameObject("Button", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = topLeft; r.sizeDelta = size;
        var img = go.AddComponent<Image>();
        var b = go.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(onClick);
        var t = Label(go.transform, 18, TextAlignmentOptions.MidlineLeft);
        t.text = text;
        if (primary) UttGlass.PrimaryButton(b); else UttGlass.GlassButton(b);
        return (go, t);
    }

    TextMeshProUGUI PanelText(RectTransform panel, float size, float left, float bottom, float right, float top)
    {
        var t = Label(panel, size, TextAlignmentOptions.TopLeft);
        t.rectTransform.offsetMin = new Vector2(left, bottom);
        t.rectTransform.offsetMax = new Vector2(-right, -top);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    void CloseExtraPanels()
    {
        if (_bookPanel != null) _bookPanel.SetActive(false);
        if (_npcPanel != null) _npcPanel.SetActive(false);
        if (_assignPanel != null) _assignPanel.SetActive(false);
        if (_scorePanel != null) _scorePanel.SetActive(false);
    }

    void OpenExtra(GameObject panel)
    {
        ClosePick();
        ShowGuide(false);
        if (_resultPanel != null) _resultPanel.SetActive(false);
        CloseExtraPanels();
        panel.SetActive(true);
    }

    // =====================================================================
    // Điều khiển
    // =====================================================================
#if ENABLE_INPUT_SYSTEM
    bool HandleExtraKeys(Keyboard kb)
    {
        if (_toolBusy) return true;
        bool esc = kb.escapeKey.wasPressedThisFrame;
        bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;

        if (_bookPanel.activeSelf)
        {
            int d = DigitPressed(kb);
            if (d >= 1 && d <= 8) ShowBookEntry(d - 1);
            if (esc || enter) CloseBook();
            return true;
        }
        if (_npcPanel.activeSelf)
        {
            int d = DigitPressed(kb);
            if (d >= 1 && d <= 5) NpcChoice(d);
            else if (enter) NpcChoice(1);
            if (esc) _npcPanel.SetActive(false);
            return true;
        }
        if (_assignPanel.activeSelf)
        {
            int d = DigitPressed(kb);
            if (d >= 1 && d <= 8) CycleDraft(d - 1);
            if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) StepLimit(1);
            if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) StepLimit(-1);
            if (enter) PublishAssignment();
            if (esc) { _assignPanel.SetActive(false); ShowMenu(true); }
            return true;
        }
        if (_scorePanel.activeSelf)
        {
            if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame) { _scoreFilter = 0; LoadScores(); }
            int d = DigitPressed(kb);
            if (d >= 1 && d <= 5) { _scoreFilter = d; LoadScores(); }
            if (esc || enter) { _scorePanel.SetActive(false); ShowMenu(true); }
            return true;
        }
        return false;
    }
#endif

    bool TryPickExtras(RaycastHit hit, Camera cam)
    {
        if (hit.collider == null) return false;
        float dist = (hit.point - cam.transform.position).magnitude;
        if (_npc != null && hit.collider.transform.IsChildOf(_npc.transform))
        {
            if (dist > 7f) { Toast("Lại gần đốc công hơn để nói chuyện."); return true; }
            OpenNpc();
            return true;
        }
        if (_worldBoard != null && hit.collider.transform.IsChildOf(_worldBoard.transform))
        {
            if (dist > 9f) { Toast("Lại gần bảng nhiệm vụ hơn."); return true; }
            ShowMenu(true);
            return true;
        }
        return false;
    }

    void UpdateExtras()
    {
        if (_inspectCam != null && _inspectCam.enabled != _pickOpen) _inspectCam.enabled = _pickOpen;
        UpdateMap();
        UpdateNpc();
        UpdateAssignmentTimer();
    }

    // =====================================================================
    // Bảng nhiệm vụ: điểm cao nhất, trạng thái
    // =====================================================================
    static string UserKey => string.IsNullOrEmpty(UttSession.Username) ? "guest" : UttSession.Username;
    static string PrefKey(string k) => "utt.rp." + UserKey + "." + k;

    int Best(int mode)
    {
        int local = PlayerPrefs.GetInt(PrefKey("best" + mode), -1);
        return _serverBest.TryGetValue(mode, out int s) ? Mathf.Max(local, s) : local;
    }

    int Attempts(int mode)
    {
        int local = PlayerPrefs.GetInt(PrefKey("n" + mode), 0);
        return _serverAttempts.TryGetValue(mode, out int s) ? Mathf.Max(local, s) : local;
    }

    void RecordLocal(int mode, int score)
    {
        string k = PrefKey("best" + mode);
        if (score > PlayerPrefs.GetInt(k, -1)) PlayerPrefs.SetInt(k, score);
        PlayerPrefs.SetInt(PrefKey("n" + mode), PlayerPrefs.GetInt(PrefKey("n" + mode), 0) + 1);
        PlayerPrefs.Save();
    }

    string ModeStatus(int mode, bool rich = true)
    {
        int best = Best(mode), n = Attempts(mode);
        if (best < 0) return rich ? "<color=#FFD77A>Chưa làm</color>" : "Chưa làm";
        if (mode == 1 || mode == 3) return rich ? "<color=#3DDC97>Đã hoàn thành</color>" : "Đã hoàn thành";
        return rich ? $"<color=#3DDC97>Cao nhất {best}/100</color> · {n} lần" : $"Cao nhất {best}/100 · {n} lần";
    }

    string NextSuggestion()
    {
        if (Best(1) < 0) return "Bắt đầu với <b>1. Khảo sát – Hướng dẫn</b> để làm quen 8 loại lỗi.";
        if (Best(3) < 0) return "Tiếp theo: <b>3. Bảo trì – Hướng dẫn</b> để học cách xử lý từng lỗi.";
        if (Best(2) < 0) return "Tiếp theo: <b>2. Khảo sát – Ngẫu nhiên</b>, nộp phiếu để làm bài 4.";
        if (_haveReport) return "Đã có phiếu báo cáo: làm <b>4. Bảo trì – Theo kết quả khảo sát</b>.";
        if (_latestAssign != null && _latestAssign.Valid && !UttSession.IsLecturer && Best(5) < 0) return "Có <b>bài được giao</b> chưa làm: chọn <b>5</b>.";
        return "Luyện thêm <b>2 → 4</b> để nâng điểm cao nhất.";
    }

    string MissionBoardText()
    {
        var sb = new StringBuilder();
        sb.Append($"<size=30><b>Bảng nhiệm vụ</b></size>   <color=#B8B8D8>Thực hành bảo trì đường ray · {TrackCount} đường × {length:0} m · {UttSession.DisplayName}</color>\n\n");
        if (_defects.Count == 0) sb.Append("Chưa nhận bài. ");
        else
        {
            sb.Append($"Đang làm: <b>{ModeTitles[CurrentModeNumber]}</b>");
            if (_mode == Mode.Tutorial) sb.Append(CurrentStep() != null ? $" – bước {_step + 1}/{_defects.Count}" : " – <color=#3DDC97>đã xong</color>");
            else if (_phase == Phase.Survey) sb.Append(_submitted ? " – <color=#3DDC97>đã nộp hồ sơ</color>" : $" – hồ sơ {_marks.Count} mục");
            else sb.Append(_repairDone ? " – <color=#3DDC97>đã nghiệm thu</color>" : "");
            sb.Append(". ");
        }
        sb.Append("<color=#D8D8F0>" + NextSuggestion() + "</color>\n");
        if (_latestAssign != null && _latestAssign.Valid)
        {
            string lim = _latestAssign.time_limit_min > 0 ? $"{_latestAssign.time_limit_min} phút" : "không giới hạn giờ";
            sb.Append($"<size=16><color=#B8B8D8>Bài được giao: {_latestAssign.title} · {_latestAssign.TotalDefects} lỗi · {lim}" +
                      (string.IsNullOrEmpty(_latestAssign.created_by) ? "" : $" · {_latestAssign.created_by}") + "</color></size>\n");
        }
        sb.Append("\n<size=16><color=#B8B8D8>Điều khiển: <b>chuột trái</b> chọn / kiểm tra chi tiết · <b>N</b> mở, đóng bảng này · <b>Esc</b> đóng bảng · <b>Enter</b> nút màu cam · bấm vào <b>đốc công</b> để hỏi việc</color></size>");
        return sb.ToString();
    }

    void RefreshMissionText()
    {
        UpdateMenuExtraButtons();
        if (_menuText != null) _menuText.text = MissionBoardText();
        RefreshWorldBoard();
    }

    void RefreshWorldBoard()
    {
        if (_worldBoardText == null) return;
        var sb = new StringBuilder();
        sb.Append("<b>BẢNG NHIỆM VỤ</b>\n<size=70%>Thực hành bảo trì đường ray</size>\n\n<size=80%>");
        for (int m = 1; m <= 4; m++) sb.Append($"{m}. {ModeTitles[m]}: {ModeStatus(m, false)}\n");
        if (_latestAssign != null && _latestAssign.Valid) sb.Append($"5. Bài được giao: {ModeStatus(5, false)}\n");
        sb.Append("\n<color=#FFD77A>Bấm vào bảng để chọn bài</color></size>");
        _worldBoardText.text = sb.ToString();
    }

    /// <summary>Tải điểm cao nhất của mình và đề mới nhất từ máy chủ (nhiều nhất 1 lần / 10 giây).</summary>
    void RefreshMissionData()
    {
        RefreshMissionText();
        if (!Online || Time.unscaledTime < _nextMissionFetch) return;
        _nextMissionFetch = Time.unscaledTime + 10f;
        StartCoroutine(Get("/practice/my", (ok, body) =>
        {
            if (!ok) return;
            var r = JsonUtility.FromJson<MyBestResponse>(body);
            if (r?.data == null) return;
            foreach (var b in r.data) { _serverBest[b.mode] = b.best; _serverAttempts[b.mode] = b.attempts; }
            RefreshMissionText();
        }));
        StartCoroutine(Get("/practice/assignment", (ok, body) =>
        {
            if (!ok) return;
            var r = JsonUtility.FromJson<AssignmentResponse>(body);
            if (r?.data != null && r.data.Valid) { _latestAssign = r.data; SaveLocalAssignment(_latestAssign); }
            RefreshMissionText();
        }));
    }

    // =====================================================================
    // Kết quả: lưu trên máy và gửi lên máy chủ
    // =====================================================================
    void OnModeStarted(int n)
    {
        string[] say =
        {
            "",
            "Đi theo mũi tên vàng, tìm đủ 8 loại lỗi nhé.",
            "Tuần hết cả 2 đường, kiểm tra bằng dụng cụ, ghi hồ sơ rồi nộp.",
            "Mỗi lỗi một biện pháp. Làm đúng trình tự!",
            "Sửa theo phiếu, nhưng nhớ kiểm tra lại tình trạng thực tế.",
            "Bài được giao: làm cẩn thận, để ý thời gian.",
        };
        if (n >= 1 && n < say.Length) NpcReact(say[n], true);
        RefreshMissionText();
        string[] tip =
        {
            "",
            "Đi theo <color=#FFD77A>mũi tên vàng</color>, bấm vào chi tiết lỗi rồi chọn đúng loại lỗi.",
            "Tuần cả hai đường, bấm vào chi tiết nghi ngờ để kiểm tra. Xong: <b>N</b> → Hồ sơ khảo sát.",
            "Đi theo <color=#FFD77A>mũi tên vàng</color>, bấm vào chi tiết lỗi rồi chọn đúng biện pháp.",
            "Sửa từng mục có cờ cam theo phiếu. Xong: <b>N</b> → Nghiệm thu.",
            "Bài được giao: tuần cả hai đường, kiểm tra và ghi hồ sơ. Xong: <b>N</b> → Hồ sơ khảo sát.",
        };
        if (n >= 1 && n < tip.Length) Toast(tip[n]);
    }

    void OnTutorialDone()
    {
        int mode = _phase == Phase.Survey ? 1 : 3;
        ReportResult(mode, 100, _defects.Count, _defects.Count, 0, Time.time - _startTime, "");
        NpcReact("Tốt lắm! Xem bảng nhiệm vụ để làm bài tiếp theo.", true);
    }

    void OnSurveySubmitted(float score, int right, int wrong, float secs)
    {
        int mode = _assignActive ? 5 : 2;
        var missed = new List<string>();
        foreach (var d in _defects) if (!d.reported) missed.Add(DefectNames[(int)d.type]);
        ReportResult(mode, Mathf.RoundToInt(score), right, _defects.Count, wrong, secs, string.Join("; ", missed),
                     _assignActive && _assign != null ? _assign.id : 0);
        _assignActive = false;
        NpcReact(score >= 80f ? "Khảo sát tốt! Sang bài 4 để sửa theo phiếu." :
                 missed.Count > 0 ? $"Còn sót {missed.Count} lỗi. Lần sau tuần chậm và kỹ hơn." :
                 "Bị đánh dấu nhầm vài chỗ. Xem lại sổ tay (O).", true);
    }

    void OnRepairFinished(int fixedN, int total, float secs)
    {
        var left = new List<string>();
        foreach (var d in _defects) if (!d.repaired) left.Add(DefectNames[(int)d.type]);
        ReportResult(4, Mathf.RoundToInt(_repairScore), fixedN, total, _repairWrong + _repairExtra, secs, string.Join("; ", left));
        NpcReact(left.Count == 0 ? "Đường đã an toàn, nghiệm thu đạt!" : "Còn lỗi trên đường, chưa cho tàu chạy được.", true);
    }

    void ReportResult(int mode, int score, int found, int total, int wrong, float secs, string missed, int assignmentId = 0)
    {
        RecordLocal(mode, score);
        RefreshMissionText();
        if (!Online) return;
        var p = new ResultPayload
        {
            mode = mode, mode_name = ModeTitles[Mathf.Clamp(mode, 0, ModeTitles.Length - 1)], score = score,
            found = found, total = total, wrong = wrong, duration_s = Mathf.RoundToInt(secs), missed = missed ?? "",
            assignment_id = assignmentId,
        };
        StartCoroutine(Post("/practice/submit", JsonUtility.ToJson(p), (ok, body) =>
        {
            if (ok) { _nextMissionFetch = 0f; Debug.Log("[RailPractice] Đã lưu kết quả lên máy chủ."); }
            else UttChat.Notice("Chưa lưu được kết quả thực hành lên máy chủ (kiểm tra kết nối). Kết quả vẫn được giữ trên máy này.");
        }));
    }

    // =====================================================================
    // Máy chủ
    // =====================================================================
#if UNITY_EDITOR
    const string ApiBase = "http://127.0.0.1:5000/api";
#else
    const string ApiBase = "/api";
#endif
    static bool Online => !UttSession.Offline && UttSession.HasToken;

    IEnumerator Get(string path, Action<bool, string> done)
    {
        using (var req = UnityWebRequest.Get(ApiBase + path))
        {
            req.SetRequestHeader("Authorization", "Bearer " + UttSession.Token);
            req.timeout = 15;
            yield return req.SendWebRequest();
            bool ok = req.result == UnityWebRequest.Result.Success;
            if (!ok) Debug.LogWarning($"[RailPractice] GET {path} lỗi {req.responseCode}: {req.error}");
            done(ok, ok ? req.downloadHandler.text : (req.downloadHandler != null ? req.downloadHandler.text : ""));
        }
    }

    IEnumerator Post(string path, string json, Action<bool, string> done)
    {
        using (var req = new UnityWebRequest(ApiBase + path, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Authorization", "Bearer " + UttSession.Token);
            req.timeout = 15;
            yield return req.SendWebRequest();
            bool ok = req.result == UnityWebRequest.Result.Success;
            if (!ok) Debug.LogWarning($"[RailPractice] POST {path} lỗi {req.responseCode}: {req.error}");
            done(ok, req.downloadHandler != null ? req.downloadHandler.text : "");
        }
    }

    [Serializable] public class ResultPayload
    {
        public int mode; public string mode_name; public int score; public int found; public int total; public int wrong;
        public int duration_s; public string missed; public int assignment_id;
    }
    [Serializable] public class MyBest { public int mode; public int best; public int attempts; }
    [Serializable] public class MyBestResponse { public string status; public MyBest[] data; }
    [Serializable] public class PracticeRow
    {
        public string student_id; public string full_name; public int mode; public string mode_name; public int score;
        public int found; public int total; public int wrong; public int duration_s; public string missed; public int assignment_id; public string submitted_at;
    }
    [Serializable] public class PracticeRowsResponse { public string status; public string message; public PracticeRow[] data; }
    [Serializable] public class PracticeAssignment
    {
        public int id; public string title; public int[] counts; public int seed; public int time_limit_min; public string created_by; public string created_at;
        public bool Valid => counts != null && TotalDefects > 0 && seed != 0;
        public int TotalDefects { get { int n = 0; if (counts != null) foreach (int c in counts) n += c; return n; } }
    }
    [Serializable] public class AssignmentResponse { public string status; public string message; public PracticeAssignment data; }

    // =====================================================================
    // Đề do giảng viên giao
    // =====================================================================
    const string LocalAssignKey = "utt.rp.assignment";

    void LoadLocalAssignment()
    {
        try
        {
            string json = PlayerPrefs.GetString(LocalAssignKey, "");
            if (string.IsNullOrEmpty(json)) return;
            var a = JsonUtility.FromJson<PracticeAssignment>(json);
            if (a != null && a.Valid) _latestAssign = a;
        }
        catch (Exception ex) { Debug.LogWarning("[RailPractice] Không đọc được đề lưu trên máy: " + ex.Message); }
    }

    static void SaveLocalAssignment(PracticeAssignment a)
    {
        PlayerPrefs.SetString(LocalAssignKey, JsonUtility.ToJson(a));
        PlayerPrefs.Save();
    }

    void StartAssignment()
    {
        if (_latestAssign != null && _latestAssign.Valid) { StartMode(5); return; }
        if (!Online) { Toast("Chưa có bài được giao trên máy này."); return; }
        Toast("Đang tải bài được giao…");
        StartCoroutine(Get("/practice/assignment", (ok, body) =>
        {
            var r = ok ? JsonUtility.FromJson<AssignmentResponse>(body) : null;
            if (r?.data != null && r.data.Valid)
            {
                _latestAssign = r.data;
                SaveLocalAssignment(_latestAssign);
                StartMode(5);
            }
            else Toast(ok ? "Giảng viên chưa giao bài nào." : "Không tải được bài được giao (kiểm tra kết nối).");
        }));
    }

    /// <summary>Dựng lỗi theo đề: cùng hạt giống ngẫu nhiên nên mọi sinh viên nhận đúng một bộ lỗi, cùng vị trí.</summary>
    void SetupAssignment()
    {
        _assign = _latestAssign;
        if (_assign == null || !_assign.Valid) { _assignActive = false; NewRound(); return; }
        _assignActive = true;
        ClearDefects();
        ClearMarks();
        _submitted = false;
        if (_resultPanel != null) _resultPanel.SetActive(false);
        _startTime = Time.time;
        ResetCoverage();

        Random.InitState(_assign.seed);
        var types = new List<Defect>();
        for (int t = 0; t < DefectNames.Length && t < _assign.counts.Length; t++)
            for (int k = 0; k < _assign.counts[t]; k++) types.Add((Defect)t);
        Shuffle(types);

        var candidates = new List<int>();
        for (int i = 0; i < modules.Length; i++)
        {
            var m = modules[i];
            if (m == null || m.station < 2f * moduleLength || m.station > length - 1f * moduleLength) continue;
            candidates.Add(i);
        }
        Shuffle(candidates);
        var chosen = new List<int>();
        foreach (int c in candidates)
        {
            bool ok = true;
            foreach (int u in chosen)
                if (modules[u].track == modules[c].track && Mathf.Abs(modules[u].station - modules[c].station) < 2f * moduleLength) { ok = false; break; }
            if (ok) chosen.Add(c);
            if (chosen.Count >= types.Count) break;
        }
        for (int k = 0; k < chosen.Count; k++)
            ApplyDefect(modules[chosen[k]], types[k], Random.Range(0, VariantNames[(int)types[k]].Length));
        Random.InitState(Environment.TickCount);
        UpdateHud();
    }

    void UpdateAssignmentTimer()
    {
        if (!_assignActive || _submitted || _assign == null || _hud == null || _menuOpen) return;
        if (_hud.text.StartsWith("<b>Khảo sát · Ngẫu nhiên</b>"))
            _hud.text = "<b>Bài được giao</b>" + _hud.text.Substring("<b>Khảo sát · Ngẫu nhiên</b>".Length);
        if (_assign.time_limit_min <= 0) return;
        float left = _assign.time_limit_min * 60f - (Time.time - _startTime);
        if (left <= 0f)
        {
            Toast("<color=#FF9C8A>Hết giờ</color> – bài được tự động nộp.");
            Submit();
            return;
        }
        string col = left < 60f ? "#FF9C8A" : "#FFD77A";
        _hud.text += $"  ·  <color={col}>Còn {(int)left / 60:00}:{(int)left % 60:00}</color>";
    }

    void BuildAssignPanel()
    {
        var p = Box(_canvas.transform, "RaDe", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 800f), true);
        _assignPanel = p.gameObject;
        _assignText = PanelText(p, 19, 44f, 380f, 44f, 28f);
        float y = -440f;
        for (int i = 0; i < 8; i++)
        {
            int idx = i;
            MakeButton(p, $"<b>{i + 1}</b>   {DefectNames[i]}", new Vector2(i % 2 == 0 ? 24f : 504f, y), new Vector2(472f, 40f), () => CycleDraft(idx));
            if (i % 2 == 1) y -= 48f;
        }
        MakeButton(p, "<b>–</b>   Bớt thời gian", new Vector2(24f, y), new Vector2(230f, 40f), () => StepLimit(-1));
        MakeButton(p, "<b>+</b>   Thêm thời gian", new Vector2(264f, y), new Vector2(230f, 40f), () => StepLimit(1));
        MakeButton(p, "<b>Enter</b>   Giao đề cho cả lớp", new Vector2(504f, y), new Vector2(472f, 40f), PublishAssignment, true);
        y -= 52f;
        MakeButton(p, "<b>Esc</b>   Quay lại bảng nhiệm vụ", new Vector2(24f, y), new Vector2(472f, 40f), () => { _assignPanel.SetActive(false); ShowMenu(true); });
        _assignPanel.SetActive(false);
    }

    void OpenAssignEditor()
    {
        if (!UttSession.IsLecturer) { Toast("Chỉ giảng viên được ra đề."); return; }
        if (_latestAssign != null && _latestAssign.Valid && _latestAssign.counts.Length == 8)
        {
            Array.Copy(_latestAssign.counts, _draftCounts, 8);
            _draftLimit = _latestAssign.time_limit_min;
        }
        else _draftCounts = new[] { 1, 0, 1, 1, 1, 1, 0, 1 };
        ShowMenu(false);
        OpenExtra(_assignPanel);
        UpdateAssignText();
    }

    void CycleDraft(int i)
    {
        _draftCounts[i] = (_draftCounts[i] + 1) % 3;
        UpdateAssignText();
    }

    void StepLimit(int dir)
    {
        int k = Array.IndexOf(LimitSteps, _draftLimit);
        if (k < 0) k = 3;
        _draftLimit = LimitSteps[Mathf.Clamp(k + dir, 0, LimitSteps.Length - 1)];
        UpdateAssignText();
    }

    void UpdateAssignText()
    {
        int total = 0; foreach (int c in _draftCounts) total += c;
        var sb = new StringBuilder();
        sb.Append("<size=30><b>Ra đề thực hành cho lớp</b></size>\n");
        sb.Append("<color=#B8B8D8>Chọn số lỗi mỗi loại (phím 1–8 hoặc bấm nút: 0 → 1 → 2). Vị trí và dạng lỗi được bốc ngẫu nhiên một lần, mọi sinh viên nhận <b>cùng một đề</b>.</color>\n\n");
        for (int i = 0; i < 8; i++)
        {
            string c = _draftCounts[i] == 0 ? "<color=#B8B8D8>0</color>" : $"<color=#3DDC97><b>{_draftCounts[i]}</b></color>";
            sb.Append($"<b>{i + 1}.</b> {DefectNames[i]}<pos=45%>{c} lỗi\n");
        }
        sb.Append($"\n<b>Tổng:</b> {total} lỗi" + (total > 12 ? " <color=#FF9C8A>(nhiều quá, nên ≤ 12)</color>" : total == 0 ? " <color=#FF9C8A>(cần ít nhất 1 lỗi)</color>" : ""));
        sb.Append($"   ·   <b>Thời gian:</b> {(_draftLimit > 0 ? _draftLimit + " phút" : "không giới hạn")} <color=#B8B8D8>(phím + / –)</color>\n");
        sb.Append(Online ? "<color=#B8B8D8>Đề lưu lên máy chủ; sinh viên mở bảng nhiệm vụ → 5 để làm.</color>"
                         : "<color=#FFD77A>Đang offline: đề chỉ lưu trên máy này.</color>");
        _assignText.text = sb.ToString();
    }

    void PublishAssignment()
    {
        int total = 0; foreach (int c in _draftCounts) total += c;
        if (total == 0) { Toast("Đề cần ít nhất 1 lỗi."); return; }
        var a = new PracticeAssignment
        {
            title = $"Đề {DateTime.Now:dd/MM HH:mm} – {total} lỗi",
            counts = (int[])_draftCounts.Clone(),
            seed = new System.Random().Next(1, int.MaxValue),
            time_limit_min = _draftLimit,
            created_by = UttSession.DisplayName,
        };
        if (!Online)
        {
            _latestAssign = a;
            SaveLocalAssignment(a);
            Toast("Đã lưu đề trên máy này (offline).");
            AfterPublish();
            return;
        }
        Toast("Đang giao đề…");
        StartCoroutine(Post("/practice/assignment", JsonUtility.ToJson(a), (ok, body) =>
        {
            var r = ok ? JsonUtility.FromJson<AssignmentResponse>(body) : null;
            if (r?.data == null || !r.data.Valid) { Toast("Không giao được đề (kiểm tra kết nối hoặc quyền giảng viên)."); return; }
            _latestAssign = r.data;
            SaveLocalAssignment(_latestAssign);
            Toast($"<color=#3DDC97>Đã giao đề cho lớp:</color> {_latestAssign.title}");
            if (_player != null)
            {
                try { _player.SendChat($"[Thực hành] Đã có bài được giao mới ({_latestAssign.TotalDefects} lỗi). Mở bảng nhiệm vụ (N) → 5 để làm."); }
                catch (Exception ex) { Debug.LogWarning("[RailPractice] Không gửi được thông báo chat: " + ex.Message); }
            }
            AfterPublish();
        }));
    }

    void AfterPublish()
    {
        _assignPanel.SetActive(false);
        ShowMenu(true);
    }

    // =====================================================================
    // Bảng điểm lớp (giảng viên)
    // =====================================================================
    void BuildScorePanel()
    {
        var p = Box(_canvas.transform, "BangDiem", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 800f), true);
        _scorePanel = p.gameObject;
        _scoreText = PanelText(p, 17, 40f, 30f, 40f, 28f);
        _scoreText.overflowMode = TextOverflowModes.Truncate;
        _scorePanel.SetActive(false);
    }

    void OpenScoreboard()
    {
        if (!UttSession.IsLecturer) { Toast("Chỉ giảng viên xem được bảng điểm lớp."); return; }
        ShowMenu(false);
        OpenExtra(_scorePanel);
        LoadScores();
    }

    void LoadScores()
    {
        if (!Online) { _scoreRows = null; _scoreError = "Bảng điểm lớp cần đăng nhập online (đang chạy offline)."; UpdateScoreText(); return; }
        _scoreLoading = true; _scoreError = "";
        UpdateScoreText();
        StartCoroutine(Get("/practice/results" + (_scoreFilter > 0 ? "?mode=" + _scoreFilter : ""), (ok, body) =>
        {
            _scoreLoading = false;
            var r = ok ? JsonUtility.FromJson<PracticeRowsResponse>(body) : null;
            if (r?.data == null) { _scoreRows = null; _scoreError = ok ? "Máy chủ trả về dữ liệu lạ." : "Không tải được bảng điểm (kiểm tra kết nối)."; }
            else _scoreRows = r.data;
            UpdateScoreText();
        }));
    }

    void UpdateScoreText()
    {
        var sb = new StringBuilder();
        sb.Append("<size=28><b>Bảng điểm lớp · Thực hành bảo trì đường ray</b></size>\n");
        sb.Append($"<color=#B8B8D8>Lọc: <b>{(_scoreFilter == 0 ? "tất cả các bài" : ModeTitles[_scoreFilter])}</b> · phím 0 tất cả, 1–5 theo bài · R tải lại · Esc quay lại</color>\n\n");
        if (_scoreLoading) { sb.Append("Đang tải…"); _scoreText.text = sb.ToString(); return; }
        if (!string.IsNullOrEmpty(_scoreError)) { sb.Append($"<color=#FF9C8A>{_scoreError}</color>"); _scoreText.text = sb.ToString(); return; }
        if (_scoreRows == null || _scoreRows.Length == 0) { sb.Append("Chưa có kết quả nào."); _scoreText.text = sb.ToString(); return; }

        var students = new HashSet<string>();
        float sum = 0f;
        var missCount = new Dictionary<string, int>();
        foreach (var r in _scoreRows)
        {
            students.Add(r.student_id);
            sum += r.score;
            if (string.IsNullOrEmpty(r.missed)) continue;
            foreach (var raw in r.missed.Split(';'))
            {
                string k = raw.Trim();
                if (k.Length == 0) continue;
                missCount[k] = missCount.TryGetValue(k, out int c) ? c + 1 : 1;
            }
        }
        var top = new List<KeyValuePair<string, int>>(missCount);
        top.Sort((a, b) => b.Value.CompareTo(a.Value));
        sb.Append($"<b>{_scoreRows.Length}</b> lượt nộp · <b>{students.Count}</b> sinh viên · điểm trung bình <b>{sum / _scoreRows.Length:0.0}</b>\n");
        if (top.Count > 0)
        {
            sb.Append("<b>Lỗi hay bỏ sót / chưa xử lý:</b> ");
            for (int i = 0; i < top.Count && i < 5; i++) sb.Append((i > 0 ? " · " : "") + $"{top[i].Key} <color=#FFD77A>({top[i].Value})</color>");
            sb.Append("\n");
        }
        sb.Append("\n<color=#B8B8D8><b>Mã SV<pos=13%>Họ và tên<pos=36%>Bài<pos=64%>Điểm<pos=72%>Phát hiện / sửa<pos=84%>Nộp lúc</b></color>\n");
        for (int i = 0; i < _scoreRows.Length && i < 18; i++)
        {
            var r = _scoreRows[i];
            string col = r.score >= 80 ? "#3DDC97" : r.score >= 50 ? "#FFD77A" : "#FF9C8A";
            sb.Append($"{r.student_id}<pos=13%>{r.full_name}<pos=36%>{r.mode_name}<pos=64%><color={col}><b>{r.score}</b></color><pos=72%>{r.found}/{r.total}<pos=84%>{r.submitted_at}\n");
        }
        if (_scoreRows.Length > 18) sb.Append($"<color=#B8B8D8>… và {_scoreRows.Length - 18} lượt khác (xem đủ ở trang quản trị /admin).</color>");
        _scoreText.text = sb.ToString();
    }

    // =====================================================================
    // Sổ tay tra cứu lỗi (O)
    // =====================================================================
    void BuildBook()
    {
        var p = Box(_canvas.transform, "SoTay", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 780f), true);
        _bookPanel = p.gameObject;
        var title = PanelText(p, 28, 36f, 700f, 36f, 26f);
        title.text = "<b>Sổ tay tra cứu lỗi</b>  <size=17><color=#B8B8D8>bấm một loại lỗi để xem</color></size>";
        float y = -92f;
        for (int i = 0; i < 8; i++)
        {
            int idx = i;
            MakeButton(p, $"<b>{i + 1}</b>   {DefectNames[i]}", new Vector2(24f, y), new Vector2(330f, 44f), () => ShowBookEntry(idx));
            y -= 52f;
        }
        MakeButton(p, "<b>Esc</b>   Đóng", new Vector2(24f, -92f - 8 * 52f - 8f), new Vector2(330f, 44f), CloseBook);
        _bookText = PanelText(p, 18, 384f, 28f, 36f, 92f);
        _bookPanel.SetActive(false);
    }

    void OpenBook(int sel)
    {
        ShowMenu(false);
        OpenExtra(_bookPanel);
        _bookReturnPick = false;
        if (sel < 0)
        {
            // Đang đứng cạnh lỗi ở chế độ hướng dẫn: mở đúng mục đó.
            var cur = CurrentStep();
            sel = cur != null ? (int)cur.type : _bookSel;
        }
        ShowBookEntry(sel);
    }

    void ShowBookEntry(int i)
    {
        _bookSel = Mathf.Clamp(i, 0, DefectNames.Length - 1);
        i = _bookSel;
        var sb = new StringBuilder();
        sb.Append($"<size=26><b>{i + 1}. {DefectNames[i]}</b></size>  <color=#B8B8D8>· bộ phận: {KindNames[(int)DefectKind[i]]}</color>\n\n");
        sb.Append($"<color=#FFD77A><b>Dấu hiệu nhận biết</b></color>\n{DefectHints[i]}\n\n");
        sb.Append("<color=#FFD77A><b>Các dạng thường gặp</b></color>\n");
        foreach (var v in VariantNames[i]) sb.Append("- ").Append(v).Append('\n');
        sb.Append($"\n<color=#FFD77A><b>Mức độ</b></color>  {Severity[i]}\n");
        sb.Append($"<color=#FFD77A><b>Biện pháp ({i + 1})</b></color>  {RepairNames[i]}\n");
        sb.Append($"<color=#FFD77A><b>Trình tự</b></color>  {RepairSteps[i]}\n");
        sb.Append($"<color=#FFD77A><b>Dụng cụ</b></color>  {ToolNames[i]}\n");
        sb.Append($"<color=#FFD77A><b>An toàn</b></color>  {SafetyNotes[i]}\n\n");
        sb.Append($"<size=16><color=#B8B8D8>Xem mẫu thật trên đường: bài 1 (Khảo sát – Hướng dẫn), bước {i + 1}. " +
                  "Giới hạn cho phép cụ thể (mô-men siết, độ mòn, độ sâu vết vỡ…) áp dụng theo quy trình bảo dưỡng hiện hành của đơn vị.</color></size>");
        _bookText.text = sb.ToString();
    }

    // =====================================================================
    // Dịch chuyển nhanh (Q)
    // =====================================================================
    string NextTargetLabel()
    {
        if (TryNextTarget(out _, out string what)) return "Chỗ cần làm tiếp theo: " + what;
        return _phase == Phase.Survey && _mode == Mode.Random && !_submitted
            ? "Khảo sát ngẫu nhiên không chỉ chỗ lỗi – phải tự tuần đường."
            : "Hiện không có chỗ cần làm.";
    }

    void TeleportChoice(int n)
    {
        int tracks = TrackCount;
        float y = origin.y;
        switch (n)
        {
            case 1:
            {
                Vector3 p = PointAt(1.2f, HomeLateral() + HomeSide() * 0.8f, y);
                TeleportTo(p, PointAt(6f, TrackOff(0), y), "Đầu khu vực");
                break;
            }
            case 2: TeleportTo(PointAt(length * 0.5f, TrackOff(0), y), PointAt(length * 0.5f + 5f, TrackOff(0), y), "Giữa đường phải"); break;
            case 3: TeleportTo(PointAt(length - 1.5f, TrackOff(0), y), PointAt(length - 6f, TrackOff(0), y), "Cuối đường phải"); break;
            case 4:
            case 5:
                if (tracks < 2) return;
                float s = n == 4 ? length * 0.5f : length - 1.5f;
                TeleportTo(PointAt(s, TrackOff(1), y), PointAt(n == 4 ? s + 5f : s - 4.5f, TrackOff(1), y), n == 4 ? "Giữa đường trái" : "Cuối đường trái");
                break;
            case 6:
                if (!TryNextTarget(out Vector3 target, out string what)) { Toast(NextTargetLabel()); return; }
                LateralOf(target, out float st);
                int tr = NearestTrack(LateralOf(target, out _));
                float back = st > length - 3f ? 1.6f : -1.6f;
                TeleportTo(PointAt(Mathf.Clamp(st + back, 0.8f, length - 0.8f), TrackOff(tr), y), target, what);
                break;
        }
    }

    bool TryNextTarget(out Vector3 point, out string what)
    {
        point = default; what = "";
        if (_menuOpen) return false;
        var cur = CurrentStep();
        if (cur != null) { point = cur.point; what = $"bước {_step + 1} – {PartLabel(cur.part)}"; return true; }
        if (_phase == Phase.Repair && _mode == Mode.Random && !_repairDone)
        {
            foreach (var d in _defects)
                if (d.reported && !d.repaired) { point = d.point != default ? d.point : PointAt(d.station, 0f, railTopY); what = PartLabel(d.part); return true; }
            foreach (var m in _falseReports)
                if (!_clearedFalse.Contains(m) && m.flag != null) { point = m.flag.transform.position; what = PartLabel(m.part) + " (mục báo nhầm cần xác nhận)"; return true; }
        }
        return false;
    }

    int NearestTrack(float lat)
    {
        int best = 0; float bd = float.MaxValue;
        for (int t = 0; t < TrackCount; t++)
        {
            float d = Mathf.Abs(lat - TrackOff(t));
            if (d < bd) { bd = d; best = t; }
        }
        return best;
    }

    void TeleportTo(Vector3 pos, Vector3 lookAt, string label)
    {
        FindPlayer();
        if (_player == null) { Toast("Chưa tìm thấy nhân vật của bạn."); return; }
        pos = PlayerSpawner.SnapToGround(pos, out bool ground);
        if (!ground) pos.y = origin.y + 0.05f;
        var ncc = _player.GetComponent<NetworkCharacterController>();
        if (ncc != null)
        {
            ncc.Velocity = Vector3.zero;
            ncc.Teleport(pos);
            ncc.Velocity = Vector3.zero;
        }
        else
        {
            var cc = _player.GetComponent<CharacterController>();
            bool was = cc != null && cc.enabled;
            if (was) cc.enabled = false;
            _player.transform.position = pos;
            if (was) cc.enabled = true;
        }
        _player.FaceTowards(lookAt);
        CloseExtraPanels();
        ShowMenu(false);
        Toast("Đã tới: " + label);
    }

    // =====================================================================
    // Sơ đồ khu vực (J)
    // =====================================================================
    const float MapW = 528f, MapH = 118f;

    void BuildMap()
    {
        var p = Box(_canvas.transform, "SoDo", new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(560f, 184f), true);
        _mapPanel = p.gameObject;
        var title = PanelText(p, 15, 16f, 150f, 16f, 8f);
        title.text = "<b>Sơ đồ khu vực</b>  <color=#B8B8D8>· bấm lên đường để tới đó</color>";

        var area = new GameObject("Ve", typeof(RectTransform), typeof(Image));
        area.transform.SetParent(p, false);
        _mapArea = (RectTransform)area.transform;
        _mapArea.anchorMin = _mapArea.anchorMax = _mapArea.pivot = new Vector2(0f, 0f);
        _mapArea.anchoredPosition = new Vector2(16f, 22f);
        _mapArea.sizeDelta = new Vector2(MapW, MapH);
        var aimg = area.GetComponent<Image>();
        aimg.sprite = UttGlass.Round14; aimg.type = Image.Type.Sliced; aimg.color = new Color(1f, 1f, 1f, 0.06f);
        area.AddComponent<RailPracticeMapClick>().onClick = OnMapClick;

        var ends = Label(p, 13, TextAlignmentOptions.BottomLeft);
        ends.rectTransform.offsetMin = new Vector2(18f, 3f); ends.rectTransform.offsetMax = new Vector2(-18f, -150f);
        ends.text = "<color=#B8B8D8>Đầu khu vực ←</color><pos=78%><color=#B8B8D8>→ Cuối</color>";

        _binsPerTrack = Mathf.Max(1, Mathf.CeilToInt(length / CoverBin));
        float binW = MapW / _binsPerTrack;
        for (int t = 0; t < TrackCount; t++)
        {
            float y = MapY(TrackOff(t));
            for (int b = 0; b < _binsPerTrack; b++)
            {
                var img = MapImage("Bin", new Vector2(b * binW + binW * 0.5f, y), new Vector2(binW - 1.5f, 10f), new Color(1f, 1f, 1f, 0.22f), UttGlass.Round14);
                _mapBins.Add(img);
            }
            var lbl = Label(_mapArea, 12, TextAlignmentOptions.BottomLeft);
            lbl.rectTransform.anchorMin = lbl.rectTransform.anchorMax = lbl.rectTransform.pivot = Vector2.zero;
            lbl.rectTransform.anchoredPosition = new Vector2(4f, y + 6f);
            lbl.rectTransform.sizeDelta = new Vector2(120f, 16f);
            lbl.text = "<color=#B8B8D8>" + (t < TrackNames.Length ? TrackNames[t] : "đường " + (t + 1)) + "</color>";
        }
        _mapHome = MapImage("Home", Vector2.zero, new Vector2(10f, 10f), new Color32(0x5E, 0xD3, 0xF3, 0xFF), UttGlass.Round14).rectTransform;
        _mapTarget = MapImage("Target", Vector2.zero, new Vector2(14f, 14f), UttGlass.Amber, UttGlass.Round14).rectTransform;
        _mapPlayerDir = MapImage("Dir", Vector2.zero, new Vector2(3f, 16f), Color.white, null).rectTransform;
        _mapPlayerDir.pivot = new Vector2(0.5f, 0f);
        _mapPlayer = MapImage("Me", Vector2.zero, new Vector2(13f, 13f), Color.white, UttGlass.Round14).rectTransform;
    }

    Image MapImage(string name, Vector2 pos, Vector2 size, Color color, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(_mapArea, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos; r.sizeDelta = size;
        var img = go.GetComponent<Image>();
        if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
        img.color = color; img.raycastTarget = false;
        return img;
    }

    float LatMin => zoneCenterLat - zoneHalfWidth;
    float MapY(float lat) => Mathf.Clamp01((zoneCenterLat + zoneHalfWidth - lat) / Mathf.Max(0.1f, 2f * zoneHalfWidth)) * MapH;
    Vector2 MapPos(float s, float lat) => new Vector2(Mathf.Clamp01(s / Mathf.Max(0.1f, length)) * MapW, MapY(lat));

    void UpdateMap()
    {
        if (_mapPanel == null || !_mapPanel.activeSelf) return;
        bool showCover = _phase == Phase.Survey && _mode == Mode.Random && _covered != null;
        for (int i = 0; i < _mapBins.Count; i++)
        {
            bool cov = showCover && i < _covered.Length && _covered[i];
            _mapBins[i].color = cov ? new Color32(0x3D, 0xDC, 0x97, 0xE0) : new Color(1f, 1f, 1f, 0.22f);
        }

        // Cờ đánh dấu
        int n = 0;
        foreach (var m in _marks)
        {
            if (m.flag == null) continue;
            if (n >= _mapMarks.Count) _mapMarks.Add(MapImage("Co", Vector2.zero, new Vector2(9f, 9f), new Color32(0xF7, 0x93, 0x1E, 0xFF), UttGlass.Round14));
            float lat = LateralOf(m.flag.transform.position, out float s);
            _mapMarks[n].rectTransform.anchoredPosition = MapPos(s, lat);
            _mapMarks[n].gameObject.SetActive(true);
            n++;
        }
        for (int i = n; i < _mapMarks.Count; i++) _mapMarks[i].gameObject.SetActive(false);

        // Mục tiêu
        bool hasTarget = TryNextTarget(out Vector3 tp, out _);
        _mapTarget.gameObject.SetActive(hasTarget);
        if (hasTarget)
        {
            float lat = LateralOf(tp, out float s);
            _mapTarget.anchoredPosition = MapPos(s, lat);
            float k = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
            _mapTarget.localScale = new Vector3(k, k, 1f);
        }

        // Đầu khu vực (bảng nhiệm vụ, đốc công)
        _mapHome.anchoredPosition = MapPos(2.5f, HomeLateral());

        // Người chơi
        bool me = _player != null;
        _mapPlayer.gameObject.SetActive(me);
        _mapPlayerDir.gameObject.SetActive(me);
        if (me)
        {
            Vector3 pp = _player.transform.position;
            float lat = LateralOf(pp, out float s);
            Vector2 mp = MapPos(s, lat);
            _mapPlayer.anchoredPosition = mp;
            _mapPlayerDir.anchoredPosition = mp;
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : _player.transform.forward;
            float x = Vector3.Dot(f, forward), y = -Vector3.Dot(f, _right);
            float ang = Mathf.Atan2(x, y) * Mathf.Rad2Deg;
            _mapPlayerDir.localRotation = Quaternion.Euler(0f, 0f, -ang);
        }
    }

    void OnMapClick(Vector2 local)
    {
        if (_toolBusy || _menuOpen) return;
        float s = Mathf.Clamp(local.x / MapW * length, 0.8f, length - 0.8f);
        float lat = zoneCenterLat + zoneHalfWidth - Mathf.Clamp01(local.y / MapH) * 2f * zoneHalfWidth;
        int t = NearestTrack(lat);
        float y = origin.y;
        TeleportTo(PointAt(s, TrackOff(t), y), PointAt(Mathf.Min(s + 5f, length), TrackOff(t), y), $"{TrackNames[Mathf.Clamp(t, 0, 1)]}, cách đầu khu vực {s:0} m");
    }

    // =====================================================================
    // Đốc công (NPC) và bảng nhiệm vụ trong khu vực
    // =====================================================================
    float HomeSide()
    {
        if (TrackCount < 2) return -1f;
        return TrackOff(1) > TrackOff(0) ? -1f : 1f; // phía ngoài của đường phải
    }

    float HomeLateral() => TrackOff(0) + HomeSide() * 2.6f;

    // Dùng chung vật liệu URP Lit đã có trong build (TintMat): vật liệu mặc định của khối CreatePrimitive
    // bị loại khỏi bản WebGL nên hiện màu hồng.
    Material LitColor(Color c) => TintMat(c, 0f);


    GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
    {
        var go = GameObject.CreatePrimitive(type);
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (rot.HasValue) go.transform.localRotation = rot.Value;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        return go;
    }

    Vector3 Ground(Vector3 p)
    {
        p = PlayerSpawner.SnapToGround(p, out bool ok);
        if (!ok) p.y = origin.y;
        else p.y -= 0.05f;
        return p;
    }

    void BuildWorldObjects()
    {
        if (modules == null || modules.Length == 0) return;
        float side = HomeSide();

        // ---------- Bảng nhiệm vụ ----------
        Vector3 bp = Ground(PointAt(1.4f, TrackOff(0) + side * 3.6f, origin.y));
        _worldBoard = new GameObject("BangNhiemVu");
        _worldBoard.transform.SetParent(transform, false);
        _worldBoard.transform.position = bp;
        _worldBoard.transform.rotation = Quaternion.LookRotation(-TangentAt(1.4f), Vector3.up);
        var post = LitColor(new Color(0.32f, 0.33f, 0.36f));
        var face = LitColor(new Color(0.12f, 0.14f, 0.30f));
        var trim = LitColor(new Color(0.97f, 0.58f, 0.12f));
        Part(_worldBoard.transform, PrimitiveType.Cube, new Vector3(-0.86f, 0.95f, 0.07f), new Vector3(0.08f, 1.9f, 0.08f), post);
        Part(_worldBoard.transform, PrimitiveType.Cube, new Vector3(0.86f, 0.95f, 0.07f), new Vector3(0.08f, 1.9f, 0.08f), post);
        Part(_worldBoard.transform, PrimitiveType.Cube, new Vector3(0f, 1.45f, 0f), new Vector3(1.8f, 1.05f, 0.05f), face);
        Part(_worldBoard.transform, PrimitiveType.Cube, new Vector3(0f, 2.0f, 0f), new Vector3(1.86f, 0.07f, 0.07f), trim);
        var bcol = _worldBoard.AddComponent<BoxCollider>();
        bcol.center = new Vector3(0f, 1.2f, 0f); bcol.size = new Vector3(1.9f, 1.8f, 0.2f);
        var bt = new GameObject("Chu", typeof(RectTransform));
        bt.transform.SetParent(_worldBoard.transform, false);
        bt.transform.localPosition = new Vector3(0f, 1.45f, -0.035f);
        _worldBoardText = bt.AddComponent<TextMeshPro>();
        if (UttGlass.Font != null) _worldBoardText.font = UttGlass.Font;
        _worldBoardText.rectTransform.sizeDelta = new Vector2(1.62f, 0.92f);
        _worldBoardText.fontSize = 0.9f;
        _worldBoardText.enableAutoSizing = true; _worldBoardText.fontSizeMin = 0.3f; _worldBoardText.fontSizeMax = 0.75f;
        _worldBoardText.alignment = TextAlignmentOptions.TopLeft;
        _worldBoardText.color = Color.white;
        _worldBoardText.textWrappingMode = TextWrappingModes.Normal;
        RefreshWorldBoard();

        // ---------- Đốc công ----------
        Vector3 np = Ground(PointAt(3.4f, TrackOff(0) + side * 2.4f, origin.y));
        _npc = new GameObject("DocCong");
        _npc.transform.SetParent(transform, false);
        _npc.transform.position = np;
        _npc.transform.rotation = Quaternion.LookRotation(TangentAt(3.4f), Vector3.up);
        _npcBody = new GameObject("Than").transform;
        _npcBody.SetParent(_npc.transform, false);
        // Model ông thợ (Resources/Npc/OldWorker.glb); thiếu model thì dựng hình khối như cũ
        if (!TryBuildNpcModel(_npcBody))
        {
            var pants = LitColor(new Color(0.16f, 0.20f, 0.33f));
            var shirt = LitColor(new Color(0.22f, 0.32f, 0.52f));
            var vest = LitColor(new Color(1.0f, 0.45f, 0.05f));
            var stripe = LitColor(new Color(0.86f, 0.88f, 0.90f));
            var skin = LitColor(new Color(0.86f, 0.66f, 0.50f));
            var hat = LitColor(new Color(1.0f, 0.82f, 0.10f));
            var shoe = LitColor(new Color(0.10f, 0.10f, 0.10f));
            var b = _npcBody;
            Part(b, PrimitiveType.Cube, new Vector3(-0.1f, 0.42f, 0f), new Vector3(0.14f, 0.8f, 0.16f), pants);
            Part(b, PrimitiveType.Cube, new Vector3(0.1f, 0.42f, 0f), new Vector3(0.14f, 0.8f, 0.16f), pants);
            Part(b, PrimitiveType.Cube, new Vector3(-0.1f, 0.04f, 0.04f), new Vector3(0.15f, 0.08f, 0.26f), shoe);
            Part(b, PrimitiveType.Cube, new Vector3(0.1f, 0.04f, 0.04f), new Vector3(0.15f, 0.08f, 0.26f), shoe);
            Part(b, PrimitiveType.Cube, new Vector3(0f, 1.12f, 0f), new Vector3(0.44f, 0.62f, 0.25f), vest);
            Part(b, PrimitiveType.Cube, new Vector3(0f, 1.0f, 0f), new Vector3(0.45f, 0.045f, 0.26f), stripe);
            Part(b, PrimitiveType.Cube, new Vector3(0f, 1.22f, 0f), new Vector3(0.45f, 0.045f, 0.26f), stripe);
            Part(b, PrimitiveType.Cube, new Vector3(-0.29f, 1.12f, 0f), new Vector3(0.12f, 0.6f, 0.13f), shirt);
            Part(b, PrimitiveType.Cube, new Vector3(0.29f, 1.12f, 0f), new Vector3(0.12f, 0.6f, 0.13f), shirt);
            Part(b, PrimitiveType.Sphere, new Vector3(-0.29f, 0.78f, 0f), new Vector3(0.1f, 0.1f, 0.1f), skin);
            Part(b, PrimitiveType.Sphere, new Vector3(0.29f, 0.78f, 0f), new Vector3(0.1f, 0.1f, 0.1f), skin);
            Part(b, PrimitiveType.Cube, new Vector3(0f, 1.47f, 0f), new Vector3(0.1f, 0.08f, 0.1f), skin);
            Part(b, PrimitiveType.Sphere, new Vector3(0f, 1.6f, 0f), new Vector3(0.24f, 0.26f, 0.24f), skin);
            Part(b, PrimitiveType.Sphere, new Vector3(-0.05f, 1.62f, 0.11f), new Vector3(0.03f, 0.035f, 0.02f), shoe);
            Part(b, PrimitiveType.Sphere, new Vector3(0.05f, 1.62f, 0.11f), new Vector3(0.03f, 0.035f, 0.02f), shoe);
            Part(b, PrimitiveType.Cube, new Vector3(0f, 1.535f, 0.112f), new Vector3(0.06f, 0.008f, 0.01f), shoe);
            Part(b, PrimitiveType.Sphere, new Vector3(0f, 1.7f, 0f), new Vector3(0.28f, 0.16f, 0.3f), hat);
            Part(b, PrimitiveType.Cylinder, new Vector3(0f, 1.68f, 0.03f), new Vector3(0.33f, 0.008f, 0.36f), hat);
            // tấm bìa kẹp hồ sơ trên tay
            Part(b, PrimitiveType.Cube, new Vector3(0.3f, 0.95f, 0.12f), new Vector3(0.2f, 0.26f, 0.015f), stripe, Quaternion.Euler(-25f, 0f, 0f));
        }

        var cap = _npc.AddComponent<CapsuleCollider>();
        cap.center = new Vector3(0f, 0.9f, 0f); cap.height = 1.8f; cap.radius = 0.35f;

        var nameGo = new GameObject("Ten", typeof(RectTransform));
        nameGo.transform.SetParent(_npc.transform, false);
        nameGo.transform.localPosition = new Vector3(0f, 2.02f, 0f);
        var nameT = nameGo.AddComponent<TextMeshPro>();
        if (UttGlass.Font != null) nameT.font = UttGlass.Font;
        nameT.rectTransform.sizeDelta = new Vector2(2.0f, 0.2f);
        nameT.fontSize = 0.42f; nameT.alignment = TextAlignmentOptions.Center; nameT.color = new Color32(0xFF, 0xD7, 0x7A, 0xFF);
        nameT.text = "<b>Đốc công</b> · bấm để hỏi việc";

        _npcBubbleRoot = new GameObject("LoiNoi").transform;
        _npcBubbleRoot.SetParent(_npc.transform, false);
        _npcBubbleRoot.localPosition = new Vector3(0f, 2.38f, 0f);
        Part(_npcBubbleRoot, PrimitiveType.Quad, new Vector3(0f, 0f, 0.01f), new Vector3(1.9f, 0.42f, 1f), LitColor(new Color(0.08f, 0.09f, 0.20f)));
        var bubGo = new GameObject("Chu", typeof(RectTransform));
        bubGo.transform.SetParent(_npcBubbleRoot, false);
        _npcBubble = bubGo.AddComponent<TextMeshPro>();
        if (UttGlass.Font != null) _npcBubble.font = UttGlass.Font;
        _npcBubble.rectTransform.sizeDelta = new Vector2(1.8f, 0.36f);
        _npcBubble.enableAutoSizing = true; _npcBubble.fontSizeMin = 0.22f; _npcBubble.fontSizeMax = 0.42f;
        _npcBubble.alignment = TextAlignmentOptions.Center; _npcBubble.color = Color.white;
        _npcBubble.textWrappingMode = TextWrappingModes.Normal;
        _npcBubbleRoot.gameObject.SetActive(false);
        _nameplate = nameGo.transform;
    }

    const string NpcModelPath = "Npc/OldWorker";
    const float NpcModelHeight = 1.75f; // chiều cao đốc công (m)
    const float NpcModelYaw = 0f;       // chỉnh nếu model quay lưng/nghiêng sai hướng

    /// <summary>Nạp model đốc công từ Resources, co về đúng chiều cao, đặt chân chạm đất.</summary>
    bool TryBuildNpcModel(Transform body)
    {
        var prefab = Resources.Load<GameObject>(NpcModelPath);
        if (prefab == null) return false;
        var model = Instantiate(prefab, body, false);
        model.name = "OldWorker";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(0f, NpcModelYaw, 0f) * model.transform.localRotation;
        model.transform.localScale = Vector3.one;
        // bấm chọn đã có CapsuleCollider trên _npc; model không có animation
        foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var an in model.GetComponentsInChildren<Animator>(true)) an.enabled = false;
        foreach (var an in model.GetComponentsInChildren<Animation>(true)) an.enabled = false;
        var rs = model.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) { Destroy(model); return false; }
        foreach (var r in rs)
        {
            if (!(r is SkinnedMeshRenderer skin)) continue;
            // Old Worker (Sector347, CC BY 4.0) shares the hair bind space with the body.
            // Convert only this revision of the body mesh, leaving the imported GLB intact.
            if (skin.name == "Object_79" && skin.sharedMesh.vertexCount == 12888 && skin.bones.Length == 70)
            {
                var poses = skin.sharedMesh.bindposes;
                if (poses.Length == 70 && Mathf.Approximately(poses[6].m00, -1.631867f))
                {
                    var bodyToHair = Matrix4x4.Scale(new Vector3(-1f / 1.631867f, -1f / 3.541609f, -1f / 1.631867f))
                        * Matrix4x4.TRS(new Vector3(0, 0, 5.8f), Quaternion.identity, new Vector3(.803f, .733f, .801f));
                    for (int i = 0; i < poses.Length; i++) poses[i] *= bodyToHair;
                    _npcBodyMesh = Instantiate(skin.sharedMesh);
                    _npcBodyMesh.bindposes = poses;
                    skin.sharedMesh = _npcBodyMesh;

                    // Static pose. The conservative skin bounds extend below the soles.
                    var baked = new Mesh();
                    skin.BakeMesh(baked, false);
                    baked.RecalculateBounds();
                    var bounds = baked.bounds;
                    Destroy(baked);
                    float scale = skin.transform.lossyScale.x;
                    skin.updateWhenOffscreen = false;
                    skin.localBounds = new Bounds(bounds.center / scale, bounds.size / scale);
                }
            }
            if (skin.sharedMesh != _npcBodyMesh) skin.updateWhenOffscreen = true;
        }

        Bounds bb = NpcBounds(rs);
        if (bb.size.y < 1e-4f) { Destroy(model); return false; }
        model.transform.localScale = Vector3.one * (NpcModelHeight / bb.size.y);
        bb = NpcBounds(rs);
        Vector3 feet = body.InverseTransformPoint(new Vector3(bb.center.x, bb.min.y, bb.center.z));
        model.transform.localPosition -= feet;
        return true;
    }

    static Bounds NpcBounds(Renderer[] rs)
    {
        Bounds bb = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) bb.Encapsulate(rs[i].bounds);
        return bb;
    }

    Mesh _npcBodyMesh;
    Transform _nameplate;

    void UpdateNpc()
    {
        if (_npc == null) return;
        var cam = Camera.main;
        Vector3 eye = cam != null ? cam.transform.position : (_player != null ? _player.transform.position : origin);
        Vector3 to = eye - _npc.transform.position; to.y = 0f;
        if (to.sqrMagnitude < 144f && to.sqrMagnitude > 0.01f)
        {
            var want = Quaternion.LookRotation(to.normalized, Vector3.up);
            _npc.transform.rotation = Quaternion.Slerp(_npc.transform.rotation, want, Time.deltaTime * 3f);
        }
        if (_npcBody != null && _npcBodyMesh == null) _npcBody.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 1.6f) * 0.006f, 0f);

        bool show = Time.unscaledTime < _npcBubbleUntil;
        if (_npcBubbleRoot.gameObject.activeSelf != show) _npcBubbleRoot.gameObject.SetActive(show);
        if (cam != null)
        {
            if (show) _npcBubbleRoot.rotation = Quaternion.LookRotation(_npcBubbleRoot.position - cam.transform.position, Vector3.up);
            if (_nameplate != null) _nameplate.rotation = Quaternion.LookRotation(_nameplate.position - cam.transform.position, Vector3.up);
        }
    }

    /// <summary>Đốc công nói một câu (bong bóng lời nói trên đầu). force = nói dù vừa nói câu khác.</summary>
    void NpcReact(string text, bool force = false)
    {
        if (_npcBubble == null || string.IsNullOrEmpty(text)) return;
        if (!force && text == _lastNpcSay && Time.unscaledTime - _lastNpcSayTime < 8f) return;
        if (!force && Time.unscaledTime < _npcBubbleUntil - 2.5f) return; // đang nói câu khác
        _lastNpcSay = text; _lastNpcSayTime = Time.unscaledTime;
        _npcBubble.text = text;
        _npcBubbleUntil = Time.unscaledTime + 5f;
        // Đứng xa không thấy bong bóng: hiện kèm trong khung chat.
        var cam = Camera.main;
        if (cam != null && (cam.transform.position - _npc.transform.position).sqrMagnitude > 18f * 18f && force)
            UttChat.Notice("Đốc công: " + text);
    }

    void BuildNpcPanel()
    {
        var p = Box(_canvas.transform, "DocCongHoi", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 660f), true);
        _npcPanel = p.gameObject;
        _npcText = PanelText(p, 20, 36f, 560f, 36f, 26f);
        _npcText.text = "<size=28><b>Đốc công</b></size>  <color=#B8B8D8>· chọn câu hỏi</color>";
        string[] q =
        {
            "<b>1</b>   Bây giờ tôi cần làm gì?",
            "<b>2</b>   Nhắc lại quy định an toàn",
            "<b>3</b>   Tra cứu một loại lỗi (sổ tay)",
            "<b>4</b>   Hỏi trợ lý AI",
            "<b>5</b>   Đưa tôi tới chỗ cần làm",
        };
        MakeButton(p, "<b>Esc</b>   Đóng", new Vector2(24f, -92f - 5 * 48f), new Vector2(852f, 42f), () => _npcPanel.SetActive(false));
        float y = -92f;
        for (int i = 0; i < q.Length; i++)
        {
            int n = i + 1;
            MakeButton(p, q[i], new Vector2(24f, y), new Vector2(852f, 42f), () => NpcChoice(n));
            y -= 48f;
        }
        _npcAnswer = PanelText(p, 19, 36f, 28f, 36f, 400f);
        _npcPanel.SetActive(false);
    }

    void OpenNpc()
    {
        OpenExtra(_npcPanel);
        _npcAnswer.text = "<color=#D8D8F0>“Chào cậu! Hôm nay tổ mình tuần đường và bảo trì đoạn thực hành. Cần gì cứ hỏi.”</color>";
        NpcReact("Cần gì cứ hỏi nhé!", true);
    }

    void NpcChoice(int n)
    {
        switch (n)
        {
            case 1: _npcAnswer.text = "<color=#D8D8F0>" + NpcTaskAdvice() + "</color>"; break;
            case 2:
                _npcAnswer.text =
                    "<color=#D8D8F0><b>Quy định an toàn trong khu vực thi công</b>\n" +
                    "- Mặc áo phản quang, đội mũ, đi giày và găng tay bảo hộ.\n" +
                    "- Chỉ làm việc khi đoạn đường đã phong tỏa và có người cảnh giới; không vượt hàng rào tôn.\n" +
                    "- Lỗi nguy hiểm (nứt ray, vật cản) phải báo ngay để hạn chế tốc độ hoặc dừng tàu.\n" +
                    "- Dùng đúng dụng cụ, siết đúng mô-men; nâng ray bằng kích thì không đưa tay xuống dưới đế ray.\n" +
                    "- Làm xong phải kiểm tra lại và nghiệm thu trước khi trả đường cho tàu chạy.</color>";
                break;
            case 3: OpenBook(-1); break;
            case 4: OpenAiAssistant(); break;
            case 5: _npcPanel.SetActive(false); TeleportChoice(6); break;
        }
    }

    string NpcTaskAdvice()
    {
        if (_defects.Count == 0) return "“Chưa nhận việc à? Bấm vào bảng nhiệm vụ cạnh tôi (hoặc phím N) để chọn bài. Mới vào thì làm bài 1 trước.”";
        if (_mode == Mode.Tutorial)
        {
            var cur = CurrentStep();
            if (cur == null) return "“Xong phần hướng dẫn rồi. Mở bảng nhiệm vụ (N) chọn bài tiếp theo.”";
            string act = _phase == Phase.Survey ? "tìm và ghi nhận lỗi" : "chọn đúng biện pháp sửa";
            return $"“Bước {_step + 1}/{_defects.Count}: ra chỗ mũi tên vàng – {PartLabel(cur.part)} – rồi {act} <b>{DefectNames[(int)cur.type]}</b>. Cần thì xem sổ tay (O).”";
        }
        if (_phase == Phase.Survey)
        {
            if (_submitted) return "“Đã nộp phiếu rồi. Mở bảng nhiệm vụ (N), chọn bài 4 để sửa theo phiếu.”";
            int c = 0, total = _covered != null ? _covered.Length : 0;
            if (total > 0) foreach (bool x in _covered) if (x) c++;
            int pct = total > 0 ? Mathf.RoundToInt(100f * c / total) : 0;
            return $"“Cậu mới tuần được khoảng <b>{pct}%</b> chiều dài đường, đã ghi <b>{_marks.Count}</b> mục hồ sơ. Đi hết cả {TrackCount} đường, nhìn kỹ kẹp, bu lông, đệm và mặt ray rồi mở bảng nhiệm vụ (N) → Nộp phiếu.”";
        }
        if (_repairDone) return "“Đã nghiệm thu. Muốn luyện tiếp thì làm lại khảo sát ngẫu nhiên để có phiếu mới.”";
        int left = 0; foreach (var d in _defects) if (d.reported && !d.repaired) left++;
        int open = _falseReports.Count - _clearedFalse.Count;
        return $"“Phiếu còn <b>{left}</b> lỗi chưa xử lý và <b>{open}</b> mục báo nhầm cần xác nhận. Kiểm tra lại thực tế trước khi sửa – phiếu có thể ghi sai. Xong hết thì mở bảng nhiệm vụ (N) → Nghiệm thu.”";
    }

    void OpenAiAssistant()
    {
        AIChatbotUIController ui = null;
        foreach (var c in FindObjectsByType<AIChatbotUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c != null) { ui = c; break; }
        }
        if (ui == null)
        {
            _npcAnswer.text = "<color=#D8D8F0>“Trợ lý AI không có ở khu thực hành này. Cậu xem sổ tay (phím 3) hoặc hỏi trợ lý AI ở Lớp học nhé.”</color>";
            return;
        }
        _npcPanel.SetActive(false);
        if (!ui.gameObject.activeSelf) ui.gameObject.SetActive(true);
        ui.Open();
        ui.SetInputText("Về bảo trì đường ray không đá ba lát, kẹp SKL: ");
        ui.FocusInput();
    }

    // =====================================================================
    // Cầm dụng cụ và thao tác ngắn
    // =====================================================================
    enum ToolAnim { Lever, Ratchet, Pump, Grind, Sweep }

    /// <summary>Bỏ hoạt cảnh dụng cụ (chạy thử tự động).</summary>
    public static bool SkipToolAnimation;

    void PlayToolAction(int repair, Vector3 point, Action done)
    {
        var cam = Camera.main;
        if (SkipToolAnimation || _toolBusy || cam == null || repair < 1 || repair > 8) { done?.Invoke(); return; }
        StartCoroutine(ToolRoutine(repair - 1, cam, done));
    }

    IEnumerator ToolRoutine(int t, Camera cam, Action done)
    {
        _toolBusy = true;
        ToolAnim anim; GameObject tool = BuildTool(t, cam.transform, out anim);
        Toast($"Đang thao tác: <b>{ToolShort[t]}</b>…");
        _audio.clip = ToolSound(anim);
        _audio.Play();
        const float dur = 1.35f;
        float t0 = Time.unscaledTime;
        Vector3 basePos = tool.transform.localPosition;
        Quaternion baseRot = tool.transform.localRotation;
        while (Time.unscaledTime - t0 < dur)
        {
            float u = (Time.unscaledTime - t0) / dur;
            float inOut = Mathf.Clamp01(Mathf.Min(u / 0.15f, (1f - u) / 0.15f));
            Vector3 pos = basePos + new Vector3(0f, -0.35f * (1f - inOut), 0f);
            Quaternion rot = baseRot;
            switch (anim)
            {
                case ToolAnim.Ratchet: rot = baseRot * Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI * 8f) * 35f); break;
                case ToolAnim.Lever: rot = baseRot * Quaternion.Euler(Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)) * 40f, 0f, 0f); pos += new Vector3(0f, 0f, Mathf.Sin(u * Mathf.PI * 3f) * 0.05f); break;
                case ToolAnim.Pump: pos += new Vector3(0f, Mathf.Abs(Mathf.Sin(u * Mathf.PI * 4f)) * -0.08f, 0f); rot = baseRot * Quaternion.Euler(Mathf.Sin(u * Mathf.PI * 8f) * 12f, 0f, 0f); break;
                case ToolAnim.Grind: pos += UnityEngine.Random.insideUnitSphere * 0.006f + new Vector3(Mathf.Sin(u * Mathf.PI * 2f) * 0.05f, 0f, 0f); break;
                case ToolAnim.Sweep: pos += new Vector3(Mathf.Sin(u * Mathf.PI * 2f) * 0.12f, -Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)) * 0.08f, 0f); break;
            }
            tool.transform.localPosition = pos;
            tool.transform.localRotation = rot;
            var disc = tool.transform.Find("Dia");
            if (disc != null) disc.Rotate(0f, 1400f * Time.unscaledDeltaTime, 0f, Space.Self);
            yield return null;
        }
        Destroy(tool);
        _toolBusy = false;
        try { done?.Invoke(); }
        catch (Exception ex) { Debug.LogException(ex); }
    }

    GameObject BuildTool(int t, Transform cam, out ToolAnim anim)
    {
        var root = new GameObject("DungCu");
        root.transform.SetParent(cam, false);
        root.transform.localPosition = new Vector3(0.26f, -0.26f, 0.55f);
        root.transform.localRotation = Quaternion.Euler(10f, -15f, 0f);
        var steel = LitColor(new Color(0.62f, 0.64f, 0.68f));
        var dark = LitColor(new Color(0.18f, 0.18f, 0.20f));
        var orange = LitColor(new Color(0.97f, 0.45f, 0.08f));
        var glove = LitColor(new Color(0.95f, 0.80f, 0.20f));
        var r = root.transform;
        switch (t)
        {
            case 0: // dụng cụ lắp kẹp: đòn bẩy
                anim = ToolAnim.Lever;
                Part(r, PrimitiveType.Cube, new Vector3(0f, 0f, 0.1f), new Vector3(0.035f, 0.035f, 0.5f), steel);
                Part(r, PrimitiveType.Cube, new Vector3(0f, 0f, -0.12f), new Vector3(0.05f, 0.05f, 0.16f), orange);
                Part(r, PrimitiveType.Cube, new Vector3(0f, -0.04f, 0.35f), new Vector3(0.06f, 0.08f, 0.03f), steel);
                break;
            case 4: // kích nâng ray
                anim = ToolAnim.Pump;
                Part(r, PrimitiveType.Cube, new Vector3(0f, -0.06f, 0.08f), new Vector3(0.16f, 0.1f, 0.16f), orange);
                Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0.08f), new Vector3(0.07f, 0.06f, 0.07f), steel);
                Part(r, PrimitiveType.Cube, new Vector3(0f, 0.02f, -0.12f), new Vector3(0.03f, 0.03f, 0.3f), dark, Quaternion.Euler(-20f, 0f, 0f));
                break;
            case 5: // kẹp ray khẩn cấp: hình chữ C
                anim = ToolAnim.Ratchet;
                Part(r, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.05f), new Vector3(0.16f, 0.035f, 0.05f), orange);
                Part(r, PrimitiveType.Cube, new Vector3(-0.07f, 0f, 0.05f), new Vector3(0.035f, 0.14f, 0.05f), orange);
                Part(r, PrimitiveType.Cube, new Vector3(0f, -0.06f, 0.05f), new Vector3(0.16f, 0.035f, 0.05f), orange);
                Part(r, PrimitiveType.Cylinder, new Vector3(0.05f, 0f, 0.05f), new Vector3(0.02f, 0.08f, 0.02f), steel);
                break;
            case 6: // máy mài
                anim = ToolAnim.Grind;
                Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.07f, 0.13f, 0.07f), dark, Quaternion.Euler(90f, 0f, 0f));
                Part(r, PrimitiveType.Cube, new Vector3(0f, 0.01f, 0.13f), new Vector3(0.06f, 0.06f, 0.06f), orange);
                var disc = Part(r, PrimitiveType.Cylinder, new Vector3(0f, -0.05f, 0.15f), new Vector3(0.16f, 0.006f, 0.16f), steel);
                disc.name = "Dia";
                break;
            case 7: // găng tay
                anim = ToolAnim.Sweep;
                Part(r, PrimitiveType.Cube, new Vector3(-0.12f, 0f, 0.05f), new Vector3(0.09f, 0.04f, 0.13f), glove);
                Part(r, PrimitiveType.Cube, new Vector3(0.05f, 0f, 0.05f), new Vector3(0.09f, 0.04f, 0.13f), glove);
                break;
            default: // cờ lê / cờ lê lực
                anim = ToolAnim.Ratchet;
                Part(r, PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.03f, 0.022f, t == 1 ? 0.24f : 0.34f), steel);
                Part(r, PrimitiveType.Cube, new Vector3(0f, 0f, t == 1 ? -0.1f : -0.15f), new Vector3(0.036f, 0.03f, 0.1f), t == 1 ? dark : orange);
                Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0f, t == 1 ? 0.13f : 0.18f), new Vector3(0.06f, 0.012f, 0.06f), steel);
                break;
        }
        foreach (var rend in root.GetComponentsInChildren<Renderer>()) rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return root;
    }

    static readonly Dictionary<ToolAnim, AudioClip> _sounds = new Dictionary<ToolAnim, AudioClip>();

    /// <summary>Âm thanh thao tác tạo bằng code (không cần tệp âm thanh).</summary>
    static AudioClip ToolSound(ToolAnim a)
    {
        if (_sounds.TryGetValue(a, out var c) && c != null) return c;
        const int rate = 22050;
        int n = (int)(rate * 1.35f);
        var data = new float[n];
        var rnd = new System.Random(1234 + (int)a);
        float Noise() => (float)(rnd.NextDouble() * 2.0 - 1.0);
        switch (a)
        {
            case ToolAnim.Ratchet:
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / rate;
                    float ph = (t * 11f) % 1f;
                    float env = Mathf.Exp(-ph * 60f) * Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((1.35f - t) / 0.1f);
                    data[i] = (Noise() * 0.6f + Mathf.Sin(t * 2f * Mathf.PI * 3200f) * 0.4f) * env * 0.5f;
                }
                break;
            case ToolAnim.Lever:
                foreach (float hit in new[] { 0.12f, 0.55f, 0.98f })
                {
                    int s0 = (int)(hit * rate);
                    for (int i = s0; i < n && i < s0 + rate / 4; i++)
                    {
                        float t = (float)(i - s0) / rate;
                        float env = Mathf.Exp(-t * 22f);
                        data[i] += (Mathf.Sin(t * 2f * Mathf.PI * 880f) * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * 1370f) * 0.3f + Noise() * 0.2f) * env * 0.55f;
                    }
                }
                break;
            case ToolAnim.Pump:
                for (int k = 0; k < 4; k++)
                {
                    int s0 = (int)((0.12f + k * 0.3f) * rate);
                    for (int i = s0; i < n && i < s0 + rate / 5; i++)
                    {
                        float t = (float)(i - s0) / rate;
                        data[i] += (Mathf.Sin(t * 2f * Mathf.PI * 95f) * 0.7f + Noise() * 0.15f) * Mathf.Exp(-t * 18f) * 0.7f;
                    }
                }
                break;
            case ToolAnim.Grind:
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / rate;
                    float env = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((1.35f - t) / 0.2f);
                    float saw = (t * 190f) % 1f * 2f - 1f;
                    data[i] = (saw * 0.35f + Noise() * 0.35f + Mathf.Sin(t * 2f * Mathf.PI * 2400f) * 0.1f) * env * 0.45f;
                }
                break;
            default:
                foreach (float hit in new[] { 0.3f, 0.85f })
                {
                    int s0 = (int)(hit * rate);
                    for (int i = s0; i < n && i < s0 + rate / 3; i++)
                    {
                        float t = (float)(i - s0) / rate;
                        data[i] += Noise() * Mathf.Exp(-t * 12f) * 0.35f + Mathf.Sin(t * 2f * Mathf.PI * 70f) * Mathf.Exp(-t * 10f) * 0.4f;
                    }
                }
                break;
        }
        c = AudioClip.Create("ThaoTac_" + a, n, 1, rate, false);
        c.SetData(data, 0);
        _sounds[a] = c;
        return c;
    }
}
