using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Điều khiển (gọn để gán được cho tay cầm VR Meta Quest):
///   Chuột trái  = chọn: kiểm tra chi tiết, hỏi đốc công, bấm bảng nhiệm vụ, bấm nút   (VR: cò tay phải)
///   N           = mở / đóng bảng nhiệm vụ – mọi việc khác (chọn bài, nộp, sổ tay, dịch chuyển…) nằm trong đó (VR: X)
///   Esc         = đóng bảng đang mở / quay lại                                         (VR: B)
///   Enter       = nút chính của bảng đang mở (nút màu cam)                             (VR: A)
///   Phím số 1–9 chỉ là phím tắt cho các nút đang hiện, không bắt buộc.
/// Thực hành bảo trì đường ray (scene ThucHanhBaoTri) – 2 giai đoạn, mỗi giai đoạn 2 chế độ:
///  1. Khảo sát – Hướng dẫn: đủ 8 loại lỗi theo lộ trình cố định, mũi tên chỉ chỗ, giải thích từng bước.
///  2. Khảo sát – Ngẫu nhiên: số lỗi, loại, đường, vị trí khác nhau mỗi lần; nộp bài → phiếu báo cáo.
///  3. Bảo trì – Hướng dẫn: sửa 8 lỗi mẫu, hướng dẫn biện pháp / dụng cụ từng loại.
///  4. Bảo trì – Theo kết quả khảo sát: sửa theo phiếu báo cáo của lần khảo sát ngẫu nhiên vừa nộp.
/// (Phần mô tả cũ bên dưới vẫn đúng cho chế độ khảo sát.)
/// Kịch bản 1 – Tuần đường kiểm tra ray và phụ kiện (scene ThucHanhBaoTri).
///  - Mỗi lượt đặt ngẫu nhiên vài lỗi trên đoạn đường thực hành: mất / lỏng kẹp SKL, mất / lỏng bu lông,
///    đệm ray xô lệch, nứt ray, sứt mẻ đầu ray, vật cản trên ray.
///  - Người học nhìn vào chi tiết nghi lỗi, bấm chuột trái rồi chọn loại lỗi (phím 1–8).
///  - K: nộp bài và chấm điểm · R: làm lượt mới · I: hướng dẫn.
///  - Ra gần mép khu vực thi công thì có cảnh báo; tường vô hình chặn không cho ra ngoài.
/// Số liệu hình học (đường tim, lý trình, vị trí ray) do công cụ Editor dựng scene ghi vào.
/// </summary>
public sealed partial class RailPracticeManager : MonoBehaviour
{
    public enum Kind { Clip, Bolt, Pad, Rail }
    public enum Defect { MissingClip, LooseClip, MissingBolt, LooseBolt, PadShifted, RailCrack, RailSpalling, Obstacle }

    static readonly string[] DefectNames =
    {
        "Mất kẹp SKL", "Kẹp SKL lỏng / lệch", "Thiếu bu lông", "Bu lông lỏng",
        "Đệm ray xô lệch", "Nứt ray", "Sứt mẻ đầu ray", "Vật cản trên ray",
    };
    static readonly Kind[] DefectKind =
    {
        Kind.Clip, Kind.Clip, Kind.Bolt, Kind.Bolt, Kind.Pad, Kind.Rail, Kind.Rail, Kind.Rail,
    };
    static readonly string[] KindNames = { "Kẹp SKL", "Bu lông", "Đệm ray", "Thanh ray" };

    public enum Phase { Survey, Repair }
    public enum Mode { Tutorial, Random }

    /// <summary>Dấu hiệu nhận biết từng loại lỗi (chế độ hướng dẫn khảo sát).</summary>
    static readonly string[] DefectHints =
    {
        "Tại cụm liên kết <b>không thấy kẹp lò xo SKL</b> ôm lên đế ray – chỉ còn bản đỡ và bu lông. Ray mất lực giữ, dễ bị xô ngang/dọc khi tàu chạy qua.",
        "Kẹp SKL <b>bị xoay lệch và nhô lên</b> khỏi đế ray, hai càng kẹp không ép đều. Lực giữ ray giảm, kẹp có thể bật ra.",
        "Lỗ bắt vít đường <b>trống, không có bu lông (vít đường)</b>. Kẹp không được siết xuống nên không giữ được ray.",
        "Đầu bu lông <b>nhô cao và nghiêng</b> so với các bu lông bên cạnh. Kẹp bị nới, ray rung và mòn phụ kiện.",
        "Tấm đệm cao su dưới đế ray <b>bị xô lệch, lộ mép</b> ra ngoài. Ray tựa không đều, gây va đập và hỏng khối đỡ.",
        "Vết <b>nứt ngang trên mặt lăn</b> kéo xuống má ray. Nguy cơ gãy ray – lỗi nguy hiểm nhất, phải báo khẩn cấp.",
        "<b>Mảng vỡ ở mép trong đầu ray</b> (má làm việc, phía bánh xe tì). Làm va đập bánh xe, phát triển thành nứt.",
        "Vật lạ (thanh gỗ…) <b>nằm vắt ngang ray</b>. Phải dọn ngay trước khi cho tàu chạy.",
    };

    /// <summary>Các dạng (biến thể) của từng loại lỗi – cùng cách phân loại và cùng biện pháp sửa.</summary>
    static readonly string[][] VariantNames =
    {
        new[] { "mất 1 kẹp", "mất kẹp, kẹp rơi nằm cạnh đường", "mất cả 2 kẹp ở một cụm liên kết" },
        new[] { "kẹp xoay lệch, nhô lên", "kẹp trượt ra ngoài, không ôm đế ray", "kẹp bật một càng, nghiêng lên" },
        new[] { "mất 1 bu lông", "mất bu lông, bu lông rơi cạnh đường", "mất cả 2 bu lông ở một cụm liên kết" },
        new[] { "bu lông nhô cao 3–4 cm", "bu lông lỏng nhẹ, nhô ~1,5 cm (khó thấy)", "bu lông lỏng và nghiêng mạnh" },
        new[] { "đệm xô ngang ra ngoài", "đệm xô dọc theo tuyến", "đệm xoay lệch, lộ mép 2 bên" },
        new[] { "nứt ngang mặt lăn xuống má ray", "nứt dọc thân ray", "nứt chéo đầu ray, có vệt gỉ chảy" },
        new[] { "sứt mẻ mép trong đầu ray", "nhiều vết lõm, bong tróc nhỏ trên mặt lăn", "vết cháy do bánh xe trượt, kéo dài trên mặt lăn" },
        new[] { "thanh gỗ vắt ngang ray", "hòn đá trên mặt ray", "thanh thép nằm ngang qua 2 ray", "cành cây đổ lên đường" },
    };

    /// <summary>Biện pháp bảo trì (phím 1–8) tương ứng từng loại lỗi; 9 = chi tiết bình thường.</summary>
    static readonly string[] RepairNames =
    {
        "Lắp kẹp SKL mới", "Chỉnh lại và siết kẹp SKL", "Lắp bu lông (vít đường) mới", "Siết bu lông bằng cờ lê lực",
        "Nắn chỉnh đệm ray về vị trí", "Lắp kẹp ray khẩn cấp, thay đoạn ray nứt", "Mài sửa / hàn đắp đầu ray", "Dọn vật cản khỏi đường",
    };
    static readonly string[] RepairSteps =
    {
        "Làm sạch bản đệm góc và lỗ vít → đặt kẹp SKL mới lên bản đệm góc → bắt vít đường qua kẹp → siết bằng cờ lê lực tới khi nhánh giữa kẹp áp sát đế ray (đúng mô-men quy định) → kiểm tra hai nhánh kẹp ép đều.",
        "Nới vít đường, tháo kẹp kiểm tra nứt, biến dạng (thay kẹp mới nếu hỏng) → đặt lại đúng vị trí trên bản đệm góc → siết vít đến mô-men quy định → đánh dấu sơn.",
        "Kiểm tra chốt nhựa trong lỗ vít còn tốt (hỏng thì thay) → làm sạch lỗ → lắp vít đường (bu lông) mới → siết bằng cờ lê lực đúng mô-men → đánh dấu sơn.",
        "Dùng cờ lê lực siết bu lông đến mô-men quy định → kiểm tra kẹp đã ép sát → đánh dấu sơn để lần sau phát hiện bu lông bị nới.",
        "Nới kẹp hai bên → nâng nhẹ ray bằng kích → đẩy tấm đệm về đúng vị trí dưới đế ray → hạ ray, lắp và siết lại kẹp.",
        "Báo hạn chế tốc độ ngay → lắp kẹp ray khẩn cấp (thanh nối tạm) ôm qua vết nứt → sau đó cắt bỏ đoạn nứt, hàn thay đoạn ray mới.",
        "Mài phẳng mép vỡ theo biên dạng đầu ray → nếu vỡ sâu thì hàn đắp rồi mài lại → kiểm tra bằng thước biên dạng.",
        "Dọn vật cản ra khỏi phạm vi đường → kiểm tra ray và phụ kiện tại chỗ va chạm → báo cáo nguồn gốc vật cản.",
    };

    [Header("Hình học (công cụ dựng scene ghi vào)")]
    public Vector3 origin;          // điểm trên đường tim tại đầu khu vực, cao độ mặt đệm ray
    public Vector3 forward = Vector3.forward;
    public float moduleLength = 2.4f;
    public float length = 60f;
    public float railTopY;
    public float railHeight = 0.149f;
    public float[] railOffsets = { -0.75f, 0.75f }; // độ lệch ngang tim ray so với tim đường phải (dương = bên phải); 2 ray mỗi đường
    [Tooltip("Độ lệch ngang tim từng đường so với tim đường phải (đường 0 = 0).")]
    public float[] trackOffsets = { 0f };
    public float zoneHalfWidth = 10f;
    public float zoneCenterLat = 0f;
    [Tooltip("Độ lệch ngang của tim đường so với đường chuẩn thẳng: a + b·s + c·s² + d·s³ (đường cong nhẹ của tuyến).")]
    public float[] centerPoly = { 0f, 0f, 0f, 0f };
    public RailPracticeModule[] modules;

    [Header("Vật liệu")]
    public Material markerMaterial;
    public Material crackMaterial;
    public Material spallMaterial;
    public Material obstacleMaterial;

    [Header("Lượt chơi")]
    [Range(3, 8)] public int defectsPerRound = 6;
    public float pickDistance = 7f;

    struct PartKey
    {
        public int module; public Kind kind; public int index;
        public bool Same(PartKey o) => module == o.module && kind == o.kind && index == o.index;
    }

    sealed class DefectRec
    {
        public PartKey part; public Defect type;
        public Transform target; public Vector3 pos; public Quaternion rot; public bool active;
        public readonly List<GameObject> spawned = new List<GameObject>();
        public float station;
        public Vector3 point;          // vị trí lỗi (để mũi tên chỉ dẫn)
        public bool repaired;          // đã sửa (giai đoạn bảo trì)
        public bool reported;          // có trong phiếu báo cáo khảo sát
        public Defect reportedType;    // loại lỗi người khảo sát ghi
        public int variant;            // dạng lỗi (VariantNames)
        public readonly List<int> alt = new List<int>();   // chi tiết cùng loại cũng thuộc lỗi này (vd. mất cả 2 kẹp)
        public readonly List<(Transform t, Vector3 p, Quaternion r, bool a)> extras = new List<(Transform, Vector3, Quaternion, bool)>();
    }

    sealed class Mark
    {
        public PartKey part; public Defect type; public GameObject flag;
        // Hồ sơ khảo sát: mức độ, đề xuất xử lý, căn cứ đo, ảnh chi tiết
        public int sev = -1, proposal = -1; public bool evidence; public string measure = ""; public Texture2D photo; public Vector3 point;
    }

    readonly List<DefectRec> _defects = new List<DefectRec>();
    Phase _phase = Phase.Survey;
    Mode _mode = Mode.Tutorial;
    int _step;                      // bước hướng dẫn hiện tại (-1: phần giới thiệu)
    bool _menuOpen;
    bool _haveReport;               // đã có phiếu báo cáo khảo sát ngẫu nhiên để bảo trì
    bool _repairDone;
    float _repairScore;
    int _repairWrong, _repairExtra, _repairCleared;
    readonly List<Mark> _falseReports = new List<Mark>();  // đánh dấu nhầm trong phiếu (chi tiết không lỗi)
    readonly HashSet<Mark> _clearedFalse = new HashSet<Mark>();
    int _lastSignature;
    GameObject _arrow;
    // Thanh tiến độ
    RectTransform _progFill;
    TextMeshProUGUI _progText;
    bool[] _covered;                // ô 3 m dọc mỗi đường đã đi tuần (khảo sát ngẫu nhiên)
    const float CoverBin = 3f;
    GameObject _menuPanel, _stepPanel, _repairPanel;
    TextMeshProUGUI _menuText, _stepText, _repairTitle;
    readonly List<Mark> _marks = new List<Mark>();
    readonly Dictionary<Transform, Vector3> _centers = new Dictionary<Transform, Vector3>();

    Vector3 _right;
    float _startTime;
    bool _submitted;
    bool _guideOpen = true;
    bool _pickOpen;
    PartKey _pickPart;
    Vector3 _pickPoint;
    float _warnUntil;
    FirstPersonController _player;
    float _nextFind;

    // UI
    Canvas _canvas;
    TextMeshProUGUI _hud, _warn, _pickTitle, _guideText, _resultText, _toast;
    GameObject _pickPanel, _guidePanel, _resultPanel, _warnBox, _toastBox;
    float _toastUntil;

    public static RailPracticeManager Instance { get; private set; }
    /// <summary>Bảng chọn lỗi / hướng dẫn / kết quả đang mở (các phím khác nên tạm bỏ qua).</summary>
    public static bool UiOpen => Instance != null && (Instance._pickOpen || Instance._guideOpen || Instance._menuOpen || Instance._resultPanel != null && Instance._resultPanel.activeSelf || Instance.ExtraUiOpen);

    void Awake()
    {
        Instance = this;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
        _right = Vector3.Cross(Vector3.up, forward).normalized;
        if (modules == null) modules = new RailPracticeModule[0];
        foreach (var m in modules)
        {
            if (m == null) continue;
            CacheCenters(m.clips); CacheCenters(m.bolts); CacheCenters(m.pads);
        }
    }

    void OnDestroy()
    {
        if (_npcBodyMesh != null) Destroy(_npcBodyMesh);
        if (Instance == this) Instance = null;
    }

    void CacheCenters(Transform[] parts)
    {
        if (parts == null) return;
        foreach (var t in parts)
        {
            if (t == null) continue;
            var r = t.GetComponentInChildren<Renderer>(true);
            _centers[t] = r != null ? r.bounds.center : t.position;
        }
    }

    void Start()
    {
        BuildUi();
        BuildExtras();
        _arrow = MakeArrow();
        _arrow.SetActive(false);
        ShowMenu(true);
    }

    // =====================================================================
    // Lượt chơi
    // =====================================================================
    void NewRound()
    {
        ClearDefects();
        ClearMarks();
        _submitted = false;
        if (_resultPanel != null) _resultPanel.SetActive(false);
        _startTime = Time.time;
        ResetCoverage();

        int n = modules.Length;
        if (n < 4) { Debug.LogWarning("[RailPractice] Không có đủ module để đặt lỗi."); return; }

        _seedCounter++;
        Random.InitState(unchecked(System.Environment.TickCount * 31 + _seedCounter * 7919 + (int)(Time.realtimeSinceStartup * 1000f)));
        var types = new List<Defect>((Defect[])System.Enum.GetValues(typeof(Defect)));
        Shuffle(types);
        // Mỗi lượt khác nhau: số lỗi 5–8, có thể lặp loại lỗi, rải trên cả 2 đường.
        int count = Random.Range(5, 9);
        types = types.GetRange(0, count);
        int repeats = Random.Range(0, 3);
        for (int r = 0; r < repeats; r++) types[Random.Range(0, types.Count)] = (Defect)Random.Range(0, DefectNames.Length);

        // Chọn các module cách nhau ít nhất 2 module, bỏ 2 module đầu (chỗ đứng xuất phát).
        var candidates = new List<int>();
        for (int i = 0; i < n; i++)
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
            if (chosen.Count >= count) break;
        }

        int sig = 17;
        for (int k = 0; k < chosen.Count; k++) sig = sig * 31 + chosen[k] * 8 + (int)types[k];
        if (sig == _lastSignature && _retry++ < 3) { NewRound(); return; } // tránh lặp lại đúng lượt trước
        _retry = 0; _lastSignature = sig;
        for (int k = 0; k < chosen.Count; k++)
            ApplyDefect(modules[chosen[k]], types[k], Random.Range(0, VariantNames[(int)types[k]].Length));
        UpdateHud();
    }
    int _retry;
    static int _seedCounter;

    /// <summary>Kịch bản mẫu cho chế độ hướng dẫn: đủ 8 loại lỗi, xếp theo lộ trình đi dọc đường phải rồi quay về theo đường trái.</summary>
    void SetupTutorialScenario()
    {
        ClearDefects();
        ClearMarks();
        _submitted = false;
        if (_resultPanel != null) _resultPanel.SetActive(false);
        _startTime = Time.time;
        Random.InitState(20261205);
        int perTrack = trackOffsets != null && trackOffsets.Length > 1 ? modules.Length / 2 : modules.Length;
        int[] slots = { 3, 7, 11, 15 };
        var order = new[] { Defect.MissingClip, Defect.LooseClip, Defect.MissingBolt, Defect.LooseBolt,
                            Defect.PadShifted, Defect.RailCrack, Defect.RailSpalling, Defect.Obstacle };
        for (int k = 0; k < order.Length; k++)
        {
            bool second = k >= 4 && perTrack < modules.Length;
            int slot = Mathf.Min(perTrack - 2, slots[k % 4] * Mathf.Max(1, perTrack / 20));
            if (second) slot = Mathf.Min(perTrack - 2, slots[3 - k % 4] * Mathf.Max(1, perTrack / 20));
            int idx = (second ? perTrack : 0) + Mathf.Clamp(slot, 2, perTrack - 2);
            ApplyDefect(modules[Mathf.Clamp(idx, 0, modules.Length - 1)], order[k], 0);
        }
        Random.InitState(System.Environment.TickCount);
    }

    void ApplyDefect(RailPracticeModule m, Defect type, int variant)
    {
        if (m == null) return;
        var rec = new DefectRec { type = type, variant = Mathf.Clamp(variant, 0, VariantNames[(int)type].Length - 1) };
        int v = rec.variant;
        rec.part.module = m.index;
        rec.part.kind = DefectKind[(int)type];
        rec.station = m.station;

        switch (type)
        {
            case Defect.MissingClip:
            case Defect.LooseClip:
                rec.part.index = Random.Range(0, m.clips.Length);
                rec.target = m.clips[rec.part.index];
                break;
            case Defect.MissingBolt:
            case Defect.LooseBolt:
                rec.part.index = Random.Range(0, m.bolts.Length);
                rec.target = m.bolts[rec.part.index];
                break;
            case Defect.PadShifted:
                rec.part.index = Random.Range(0, m.pads.Length);
                rec.target = m.pads[rec.part.index];
                break;
            default:
                rec.part.index = Mathf.Clamp(m.track, 0, railOffsets.Length / 2 - 1) * 2 + Random.Range(0, 2);
                break;
        }

        if (rec.target != null)
        {
            rec.point = Center(rec.target);
            rec.pos = rec.target.localPosition;
            rec.rot = rec.target.localRotation;
            rec.active = rec.target.gameObject.activeSelf;
            Vector3 c = Center(rec.target);
            float side = Mathf.Sign(LateralOf(c, out float sc) - TrackOff(m.track));
            if (side == 0f) side = 1f;
            // phía ngoài của ray chứa chi tiết (xa tim đường)
            float railLat = LateralOf(c, out _) - TrackOff(m.track);
            Vector3 outward = _right * Mathf.Sign(railLat == 0f ? 1f : railLat);
            Vector3 along = TangentAt(sc);
            var rb0 = rec.target.GetComponentInChildren<Renderer>(true);
            Bounds bb = rb0 != null && rb0.enabled && rec.target.gameObject.activeInHierarchy ? rb0.bounds : new Bounds(c, Vector3.one * 0.06f);
            switch (type)
            {
                case Defect.MissingClip:
                case Defect.MissingBolt:
                {
                    var arr = type == Defect.MissingClip ? m.clips : m.bolts;
                    if (v == 1) DropCopy(rec, rec.target, c + outward * 0.42f + along * Random.Range(-0.25f, 0.25f));
                    if (v == 2)
                    {
                        // chi tiết cùng loại gần nhất trong cùng module (cùng cụm liên kết)
                        int best = -1; float bd = 0.6f;
                        for (int i = 0; i < arr.Length; i++)
                        {
                            if (i == rec.part.index || arr[i] == null) continue;
                            float dd = Vector3.Distance(Center(arr[i]), c);
                            if (dd < bd) { bd = dd; best = i; }
                        }
                        if (best >= 0)
                        {
                            var o = arr[best];
                            rec.extras.Add((o, o.localPosition, o.localRotation, o.gameObject.activeSelf));
                            rec.alt.Add(best);
                            o.gameObject.SetActive(false);
                        }
                    }
                    rec.target.gameObject.SetActive(false);
                    AddMissingCue(rec, type, bb, along);
                    foreach (var e in rec.extras) AddMissingCue(rec, type, new Bounds(Center(e.t), bb.size), along);
                    break;
                }
                case Defect.LooseClip:
                    if (v == 0)
                    {
                        rec.target.RotateAround(c, Vector3.up, Random.value < 0.5f ? 48f : -48f);
                        rec.target.position += Vector3.up * 0.045f;
                    }
                    else if (v == 1)
                    {
                        rec.target.position += outward * 0.11f + Vector3.up * 0.02f;
                        rec.target.RotateAround(c, Vector3.up, Random.value < 0.5f ? 14f : -14f);
                    }
                    else
                    {
                        rec.target.RotateAround(c, along, (Random.value < 0.5f ? 1f : -1f) * 40f);
                        rec.target.position += Vector3.up * 0.05f;
                    }
                    break;
                case Defect.LooseBolt:
                    float lift = v == 0 ? 0.075f : v == 1 ? 0.045f : 0.065f;
                    if (v == 0) rec.target.RotateAround(c, _right, 12f);
                    else if (v == 1) rec.target.RotateAround(c, Vector3.up, 30f);
                    else rec.target.RotateAround(c, Random.value < 0.5f ? _right : along, 28f);
                    rec.target.position += Vector3.up * lift;
                    // thân bu lông sáng lộ ra dưới đầu bu lông: nhìn rõ là bị nới
                    rec.spawned.Add(Shape(PrimitiveType.Cylinder, "Thân bu lông lộ ra", new Vector3(c.x, bb.min.y + lift * 0.5f, c.z), Quaternion.identity,
                        new Vector3(0.032f, lift * 0.5f + 0.004f, 0.032f), TintMat(new Color(0.85f, 0.85f, 0.88f), 0.85f)));
                    break;
                case Defect.PadShifted:
                    if (v == 0) { rec.target.position += _right * side * 0.17f; rec.target.RotateAround(c, Vector3.up, 10f); }
                    else if (v == 1) rec.target.position += along * (Random.value < 0.5f ? 0.18f : -0.18f);
                    else rec.target.RotateAround(c, Vector3.up, Random.value < 0.5f ? 34f : -34f);
                    break;
            }
        }
        else
        {
            // Lỗi trên thanh ray: đặt ở một vị trí ngẫu nhiên trong phạm vi module.
            float s = Mathf.Clamp(m.station + Random.Range(-0.3f, 0.3f) * moduleLength, 0.5f, length - 0.5f);
            float lat = railOffsets[rec.part.index];
            Vector3 top = PointAt(s, lat, railTopY);
            float inner = -Mathf.Sign(lat - TrackOff(rec.part.index / 2)); // phía trong lòng đường (má làm việc)
            Quaternion rot = Quaternion.LookRotation(TangentAt(s), Vector3.up);
            rec.point = top;
            Vector3 sideV = _right * inner;
            switch (type)
            {
                case Defect.RailCrack:
                    // Vết nứt mảnh dán sát bề mặt ray (RailPracticeCrackFx.cs) – không dùng khối hộp lồi ra ngoài
                    {
                        Vector3 fwd = rot * Vector3.forward, acr = rot * Vector3.right;
                        if (v == 0)
                        {
                            // nứt ngang mặt lăn, chạy tiếp xuống má ray
                            CrackWithBranches(rec.spawned, "Vết nứt ngang (mặt ray)", top, acr, Vector3.down, 0.07f, 0.0023f, crackMaterial, 1);
                            var s2 = CrackLine("Vết nứt (má ray)", top + sideV * 0.06f - Vector3.up * 0.018f, Vector3.up, -sideV, 0.032f, 0.002f, crackMaterial);
                            if (s2 != null) rec.spawned.Add(s2);
                        }
                        else if (v == 1)
                        {
                            // nứt dọc thân ray (bụng ray), có nhánh
                            CrackWithBranches(rec.spawned, "Vết nứt dọc thân ray", top - Vector3.up * 0.075f + sideV * 0.06f, fwd, -sideV, 0.24f, 0.0025f, crackMaterial, 2);
                        }
                        else
                        {
                            // nứt chéo mặt lăn + vệt gỉ chảy mờ trên má ray
                            CrackWithBranches(rec.spawned, "Vết nứt chéo (mặt ray)", top, Quaternion.AngleAxis(35f, Vector3.up) * acr, Vector3.down, 0.085f, 0.0023f, crackMaterial, 1);
                            var rust = CrackLine("Vệt gỉ chảy", top + sideV * 0.06f - Vector3.up * 0.028f, Vector3.up, -sideV, 0.04f, 0.012f, spallMaterial, 0.0015f);
                            if (rust != null) rec.spawned.Add(rust);
                        }
                    }
                    break;
                case Defect.RailSpalling:
                    if (v == 0)
                    {
                        rec.spawned.Add(Piece("Sứt mẻ đầu ray", top + sideV * 0.022f + Vector3.up * 0.001f,
                            rot * Quaternion.Euler(0f, 18f, 0f), new Vector3(0.045f, 0.008f, 0.1f), spallMaterial));
                        rec.spawned.Add(Piece("Sứt mẻ đầu ray (cạnh)", top + sideV * 0.034f - Vector3.up * 0.008f,
                            rot, new Vector3(0.006f, 0.024f, 0.08f), spallMaterial));
                    }
                    else if (v == 1)
                    {
                        int n = Random.Range(4, 7);
                        for (int q = 0; q < n; q++)
                            rec.spawned.Add(Piece("Vết lõm / bong tróc", top + Vector3.up * 0.0012f + rot * new Vector3(Random.Range(-0.015f, 0.015f), 0f, Random.Range(-0.22f, 0.22f)),
                                rot * Quaternion.Euler(0f, Random.Range(0f, 90f), 0f), new Vector3(Random.Range(0.02f, 0.034f), 0.004f, Random.Range(0.024f, 0.045f)), q % 2 == 0 ? spallMaterial : crackMaterial));
                    }
                    else
                    {
                        rec.spawned.Add(Piece("Vết cháy bánh xe", top + Vector3.up * 0.0012f, rot, new Vector3(0.05f, 0.003f, 0.18f), spallMaterial));
                        rec.spawned.Add(Piece("Vết cháy bánh xe (lõi)", top + Vector3.up * 0.0018f, rot, new Vector3(0.03f, 0.003f, 0.1f), crackMaterial));
                    }
                    break;
                case Defect.Obstacle:
                {
                    GameObject ob;
                    if (v == 0)
                        ob = Piece("Vật cản: thanh gỗ", top + Vector3.up * 0.045f,
                            rot * Quaternion.Euler(0f, 90f + Random.Range(-25f, 25f), Random.Range(-4f, 4f)), new Vector3(0.9f, 0.08f, 0.14f), obstacleMaterial);
                    else if (v == 1)
                    {
                        ob = Piece("Vật cản: hòn đá", top + Vector3.up * 0.055f, Random.rotation, new Vector3(0.16f, 0.11f, 0.13f), TintMat(new Color(0.45f, 0.44f, 0.42f), 0f));
                    }
                    else if (v == 2)
                    {
                        Vector3 mid = PointAt(s, TrackOff(rec.part.index / 2), railTopY + 0.028f);
                        ob = Shape(PrimitiveType.Cylinder, "Vật cản: thanh thép", mid,
                            rot * Quaternion.Euler(0f, Random.Range(-12f, 12f), 90f), new Vector3(0.05f, 1.05f, 0.05f), TintMat(new Color(0.32f, 0.33f, 0.35f), 0.7f));
                    }
                    else
                    {
                        ob = Shape(PrimitiveType.Cylinder, "Vật cản: cành cây", top + Vector3.up * 0.04f,
                            rot * Quaternion.Euler(0f, 60f + Random.Range(-20f, 20f), 90f), new Vector3(0.06f, 0.65f, 0.06f), TintMat(new Color(0.33f, 0.22f, 0.12f), 0f));
                        for (int q = 0; q < 3; q++)
                        {
                            var tw = Shape(PrimitiveType.Cylinder, "Cành nhỏ", ob.transform.position + rot * new Vector3(Random.Range(-0.3f, 0.3f), 0.03f, Random.Range(-0.15f, 0.15f)),
                                Random.rotation, new Vector3(0.025f, 0.2f, 0.025f), TintMat(new Color(0.3f, 0.36f, 0.16f), 0f));
                            rec.spawned.Add(tw);
                        }
                    }
                    ob.AddComponent<BoxCollider>();
                    rec.spawned.Add(ob);
                    break;
                }
            }
        }
        _defects.Add(rec);
    }

    /// <summary>
    /// Chi tiết bị mất thì chỗ trống phải thấy được bằng mắt từ 3–5 m (cả Web và VR):
    /// mất kẹp để lại vệt gỉ hình kẹp trên bản đệm; mất bu lông để lại lỗ vít đen có viền gỉ.
    /// </summary>
    void AddMissingCue(DefectRec rec, Defect type, Bounds bb, Vector3 along)
    {
        Vector3 c = bb.center;
        float y = bb.min.y;
        if (Physics.Raycast(c + Vector3.up * 0.25f, Vector3.down, out var hit, 0.6f, ~0, QueryTriggerInteraction.Ignore)) y = hit.point.y;
        Quaternion rot = Quaternion.LookRotation(along, Vector3.up);
        var rust = TintMat(new Color(0.62f, 0.27f, 0.07f), 0f);
        if (type == Defect.MissingClip)
        {
            rec.spawned.Add(Shape(PrimitiveType.Cube, "Vệt gỉ chỗ mất kẹp", new Vector3(c.x, y + 0.003f, c.z), rot, new Vector3(0.16f, 0.004f, 0.2f), rust));
            rec.spawned.Add(Shape(PrimitiveType.Cylinder, "Lỗ vít trống", new Vector3(c.x, y + 0.006f, c.z), Quaternion.identity, new Vector3(0.05f, 0.003f, 0.05f), TintMat(new Color(0.04f, 0.04f, 0.05f), 0f)));
        }
        else
        {
            rec.spawned.Add(Shape(PrimitiveType.Cylinder, "Viền gỉ lỗ vít", new Vector3(c.x, y + 0.003f, c.z), Quaternion.identity, new Vector3(0.12f, 0.003f, 0.12f), rust));
            rec.spawned.Add(Shape(PrimitiveType.Cylinder, "Lỗ vít trống", new Vector3(c.x, y + 0.006f, c.z), Quaternion.identity, new Vector3(0.065f, 0.003f, 0.065f), TintMat(new Color(0.03f, 0.03f, 0.035f), 0f)));
        }
    }

    readonly Dictionary<Color, Material> _tints = new Dictionary<Color, Material>();
    Material TintMat(Color c, float metallic)
    {
        if (_tints.TryGetValue(c, out var m) && m != null) return m;
        m = obstacleMaterial != null ? new Material(obstacleMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.name = "VatCan_" + ColorUtility.ToHtmlStringRGB(c);
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", metallic > 0.5f ? 0.55f : 0.15f);
        _tints[c] = m;
        return m;
    }

    GameObject Shape(PrimitiveType type, string name, Vector3 pos, Quaternion rot, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(transform, true);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    /// <summary>Bản sao chi tiết (kẹp/bu lông) rơi nằm trên mặt đường gần vị trí cho trước.</summary>
    void DropCopy(DefectRec rec, Transform src, Vector3 near)
    {
        var copy = Instantiate(src.gameObject, transform, true);
        copy.name = src.name + " (rơi)";
        copy.SetActive(true);
        foreach (var c in copy.GetComponentsInChildren<Collider>()) Destroy(c);
        Vector3 p = near;
        if (Physics.Raycast(near + Vector3.up * 0.8f, Vector3.down, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
        var b = copy.GetComponentInChildren<Renderer>();
        copy.transform.rotation = Quaternion.Euler(Random.Range(70f, 110f), Random.Range(0f, 360f), 0f) * src.rotation;
        if (b != null)
        {
            Vector3 off = copy.transform.position - b.bounds.center;
            copy.transform.position = p + off + Vector3.up * (b.bounds.extents.y + 0.002f);
        }
        else copy.transform.position = p;
        rec.spawned.Add(copy);
    }

    GameObject Piece(string name, Vector3 pos, Quaternion rot, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(transform, true);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    void ClearDefects()
    {
        foreach (var d in _defects)
        {
            if (d.target != null)
            {
                d.target.localPosition = d.pos;
                d.target.localRotation = d.rot;
                d.target.gameObject.SetActive(d.active);
            }
            foreach (var e in d.extras) if (e.t != null) { e.t.localPosition = e.p; e.t.localRotation = e.r; e.t.gameObject.SetActive(e.a); }
            foreach (var g in d.spawned) if (g != null) Destroy(g);
        }
        _defects.Clear();
    }

    void RestoreDefect(DefectRec d)
    {
        if (d.target != null)
        {
            d.target.localPosition = d.pos;
            d.target.localRotation = d.rot;
            d.target.gameObject.SetActive(d.active);
        }
        foreach (var e in d.extras) if (e.t != null) { e.t.localPosition = e.p; e.t.localRotation = e.r; e.t.gameObject.SetActive(e.a); }
        foreach (var g in d.spawned) if (g != null) Destroy(g);
        d.spawned.Clear();
        d.repaired = true;
    }

    void ClearMarks()
    {
        foreach (var m in _marks) if (m.flag != null) Destroy(m.flag);
        _marks.Clear();
    }

    Vector3 Center(Transform t)
    {
        return _centers.TryGetValue(t, out var c) ? c : t.position;
    }

    float TrackOff(int track) => trackOffsets != null && track >= 0 && track < trackOffsets.Length ? trackOffsets[track] : 0f;
    static readonly string[] TrackNames = { "đường phải", "đường trái" };
    string TrackName(int track) => trackOffsets != null && trackOffsets.Length > 1 ? " · " + TrackNames[Mathf.Clamp(track, 0, 1)] : "";

    float CenterLat(float s)
    {
        var c = centerPoly;
        if (c == null || c.Length < 4) return 0f;
        return c[0] + s * (c[1] + s * (c[2] + s * c[3]));
    }

    Vector3 TangentAt(float s)
    {
        var c = centerPoly;
        float d = c == null || c.Length < 4 ? 0f : c[1] + s * (2f * c[2] + s * 3f * c[3]);
        return (forward + _right * d).normalized;
    }

    /// <summary>Độ lệch ngang của điểm p so với tim đường (dương = bên phải), và lý trình s.</summary>
    float LateralOf(Vector3 p, out float s)
    {
        s = Vector3.Dot(p - origin, forward);
        return Vector3.Dot(p - origin, _right) - CenterLat(s);
    }

    /// <summary>Điểm cách tim đường 'lateral' m tại lý trình s.</summary>
    Vector3 PointAt(float s, float lateral, float y)
    {
        Vector3 t = TangentAt(s);
        Vector3 n = Vector3.Cross(Vector3.up, t).normalized;
        var p = origin + forward * s + _right * CenterLat(s) + n * lateral;
        p.y = y;
        return p;
    }

    static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // =====================================================================
    // Điều khiển
    // =====================================================================
    void Update()
    {
        FindPlayer();
        UpdateBoundary();
        UpdateHud();
        UpdateArrow();
        UpdateCoverage();
        UpdateProgress();
        if (_toastBox != null && _toastBox.activeSelf && Time.unscaledTime > _toastUntil) _toastBox.SetActive(false);
        UpdateExtras();
        ProcUpdate();

        if (BlockedByOtherUi()) return;
        VrPointerUpdate(); // kính VR: tia tay phải thay chuột (RailPracticeVr.cs)

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null) return;
        if (HandleExtraKeys(kb)) return;
        if (HandleSurveyKeys(kb)) return;

        bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
        bool esc = kb.escapeKey.wasPressedThisFrame;
        if (_menuOpen)
        {
            int md = DigitPressed(kb);
            if (md >= 1 && md <= 4) { StartMode(md); return; }
            if (md >= 5 && MenuExtra(md)) return;
            if (enter) { BoardPrimary(); return; }
            if (esc || kb.nKey.wasPressedThisFrame) ShowMenu(false);
            return;
        }
        if (kb.nKey.wasPressedThisFrame) { ShowMenu(true); return; }
        if (_guideOpen)
        {
            if (esc || enter) ShowGuide(false);
            return;
        }
        if (_resultPanel != null && _resultPanel.activeSelf)
        {
            if (enter) { ResultPrimary(); return; }
            if (esc) _resultPanel.SetActive(false);
            return;
        }

        if (ProcKeys(kb, mouse)) return; // quy trình bảo trì đang làm (RailPracticeProcedure.cs)

        if (_pickOpen)
        {
            if (esc) { ClosePick(); return; }
            int d = DigitPressed(kb);
            if (_phase == Phase.Survey)
            {
                if (SurveyPickKeys(d, enter)) return;
            }
            else if (d >= 1 && d <= 9) { ChooseRepair(d); return; }
            if (_player != null && (CameraPosition() - _pickPoint).sqrMagnitude > pickDistance * pickDistance * 2.2f) ClosePick();
            return;
        }

        if (mouse != null && mouse.leftButton.wasPressedThisFrame && !_toolBusy)
        {
            if (Time.frameCount == UttWebView.LockClickFrame) return;
            if (UttWebView.MouseLookActive && Cursor.lockState != CursorLockMode.Locked) return; // cú click đầu để khóa chuột
            if (!UttWebView.MouseLookActive && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            TryPick(mouse.position.ReadValue());
        }
#endif
    }

#if ENABLE_INPUT_SYSTEM
    static int DigitPressed(Keyboard kb)
    {
        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 1;
        if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 2;
        if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 3;
        if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 4;
        if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) return 5;
        if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) return 6;
        if (kb.digit7Key.wasPressedThisFrame || kb.numpad7Key.wasPressedThisFrame) return 7;
        if (kb.digit8Key.wasPressedThisFrame || kb.numpad8Key.wasPressedThisFrame) return 8;
        if (kb.digit9Key.wasPressedThisFrame || kb.numpad9Key.wasPressedThisFrame) return 9;
        return 0;
    }
#endif

    static bool BlockedByOtherUi()
    {
        return UttChat.IsTyping || UttProfilePanel.IsOpen || SceneQuickMenu.IsOpen || UttMinimap.WorldMapOpen;
    }

    void FindPlayer()
    {
        if (_player != null || Time.unscaledTime < _nextFind) return;
        _nextFind = Time.unscaledTime + 0.5f;
        foreach (var p in FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None))
        {
            if (p != null && p.Object != null && p.Object.IsValid && p.HasStateAuthority) { _player = p; break; }
        }
    }

    Vector3 CameraPosition()
    {
        var cam = Camera.main;
        return cam != null ? cam.transform.position : (_player != null ? _player.transform.position : origin);
    }

    void TryPick(Vector2 screen)
    {
        var cam = Camera.main;
        if (cam == null) return;
        TryPickRay(UttWebView.MouseLookActive ? new Ray(cam.transform.position, cam.transform.forward) : cam.ScreenPointToRay(screen));
    }

    /// <summary>Kiểm tra chi tiết theo một tia (chuột trên Web, tia tay phải trên VR).</summary>
    void TryPickRay(Ray ray)
    {
        var cam = Camera.main;
        if (cam == null) return;

        var hits = Physics.RaycastAll(ray, pickDistance + 4f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        bool found = false;
        RaycastHit hit = default;
        foreach (var h in hits)
        {
            if (h.collider == null) continue;
            if (_player != null && h.collider.transform.IsChildOf(_player.transform)) continue;
            hit = h; found = true; break;
        }
        if (!found) return;
        if (TryPickExtras(hit, cam)) return;
        if (_defects.Count == 0) { Toast("Chưa nhận bài: bấm <b>N</b> (hoặc bấm vào bảng nhiệm vụ) để chọn bài."); return; }
        if (_phase == Phase.Survey ? _submitted : _repairDone)
        {
            Toast(_phase == Phase.Survey ? "Đã nộp phiếu. Bấm <b>N</b> để sang bảo trì hoặc làm lượt mới." : "Đã nghiệm thu. Bấm <b>N</b> để chọn bài khác.");
            return;
        }

        if ((hit.point - cam.transform.position).magnitude > pickDistance)
        {
            Toast("Hãy lại gần hơn để kiểm tra chi tiết.");
            return;
        }

        if (!ResolvePart(hit.point, out var part))
        {
            Toast("Không xác định được chi tiết. Hãy nhìn thẳng vào ray, kẹp, bu lông hoặc đệm ray.");
            return;
        }

        _pickPart = part;
        _pickPoint = hit.point;
        OpenPick(part);
    }

    /// <summary>
    /// Chi tiết ứng với điểm vừa bấm. Bấm vào chỗ có lỗi (kể cả chỗ chi tiết đã MẤT, chỉ còn vệt gỉ / lỗ vít trống,
    /// hay chỗ kẹp bị xô lệch) thì nhận đúng chi tiết có lỗi đó, không bị bắt nhầm sang bu lông hay kẹp bên cạnh.
    /// </summary>
    bool ResolvePart(Vector3 p, out PartKey part)
    {
        // Bước "kiểm tra lại": chi tiết vừa sửa không còn lỗi nên không được ưu tiên → bấm gần đó dễ trúng chi tiết bên cạnh.
        // Bấm trong phạm vi vị trí xử lý thì luôn chọn đúng chi tiết đang nghiệm thu.
        if (_proc != null && _proc.Cur != null && _proc.Cur.kind == StepKind.Verify && (p - _proc.rec.point).magnitude < 0.6f)
        { part = _proc.rec.part; return true; }
        DefectRec snap = null; float sd = float.MaxValue;
        foreach (var d in _defects)
        {
            if (d.repaired) continue;
            float r = d.part.kind == Kind.Rail ? (d.type == Defect.Obstacle ? 0.8f : 0.45f) : 0.32f; // vùng bấm trúng rộng hơn
            float dist = (p - d.point).magnitude;
            if (d.target != null) dist = Mathf.Min(dist, (p - Center(d.target)).magnitude);
            foreach (var e in d.extras) if (e.t != null) dist = Mathf.Min(dist, (p - Center(e.t)).magnitude);
            if (dist < r && dist < sd) { sd = dist; snap = d; }
        }
        if (snap != null)
        {
            part = snap.part;
            if (snap.part.kind == Kind.Rail && NearestPart(p, out var rp, out _) && rp.kind == Kind.Rail) part = rp;
            return true;
        }
        return NearestPart(p, out part, out float dd) && dd <= 0.45f;
    }

    bool NearestPart(Vector3 p, out PartKey best, out float bestDist)
    {
        best = default; bestDist = float.MaxValue;
        if (modules.Length == 0) return false;
        float lat = LateralOf(p, out float s);
        if (s < -0.5f || s > length + 0.5f) return false;
        for (int k = 0; k < modules.Length; k++)
        {
            var m = modules[k];
            if (m == null || Mathf.Abs(m.station - s) > 1.6f * moduleLength) continue;
            Consider(m.clips, Kind.Clip, m.index, p, ref best, ref bestDist);
            Consider(m.bolts, Kind.Bolt, m.index, p, ref best, ref bestDist);
            Consider(m.pads, Kind.Pad, m.index, p, ref best, ref bestDist);
        }

        // Thanh ray: khoảng cách tới đường tim đầu ray.
        for (int r = 0; r < railOffsets.Length; r++)
        {
            float dl = Mathf.Max(0f, Mathf.Abs(lat - railOffsets[r]) - 0.034f);
            float dy = Mathf.Max(0f, Mathf.Abs(p.y - (railTopY - railHeight * 0.5f)) - railHeight * 0.5f);
            float d = Mathf.Sqrt(dl * dl + dy * dy) + 0.01f; // ưu tiên phụ kiện khi khoảng cách gần bằng nhau
            if (d < bestDist)
            {
                bestDist = d;
                best = new PartKey { module = ModuleAt(r / 2, s), kind = Kind.Rail, index = r };
            }
        }
        return bestDist < float.MaxValue;
    }

    int ModuleAt(int track, float s)
    {
        int best = 0; float bd = float.MaxValue;
        foreach (var m in modules)
        {
            if (m == null || m.track != track) continue;
            float d = Mathf.Abs(m.station - s);
            if (d < bd) { bd = d; best = m.index; }
        }
        return best;
    }

    void Consider(Transform[] parts, Kind kind, int module, Vector3 p, ref PartKey best, ref float bestDist)
    {
        if (parts == null) return;
        for (int i = 0; i < parts.Length; i++)
        {
            var t = parts[i];
            if (t == null) continue;
            float d = Vector3.Distance(Center(t), p);
            if (d < bestDist) { bestDist = d; best = new PartKey { module = module, kind = kind, index = i }; }
        }
    }

    string PartLabel(PartKey part)
    {
        string side = "";
        var mod = FindModule(part.module);
        int track = mod != null ? mod.track : 0;
        if (part.kind == Kind.Rail) { track = part.index / 2; side = railOffsets[part.index] - TrackOff(track) > 0f ? " phải" : " trái"; }
        else
        {
            Transform[] arr = part.kind == Kind.Clip ? mod?.clips : part.kind == Kind.Bolt ? mod?.bolts : mod?.pads;
            if (arr != null && part.index < arr.Length && arr[part.index] != null)
                side = LateralOf(Center(arr[part.index]), out _) - TrackOff(track) > 0f ? " · ray phải" : " · ray trái";
        }
        float st = mod != null ? mod.station : (part.module + 0.5f) * moduleLength;
        int perTrack = trackOffsets != null && trackOffsets.Length > 1 ? Mathf.Max(1, modules.Length / trackOffsets.Length) : int.MaxValue;
        int num = part.module % perTrack + 1;
        return $"{KindNames[(int)part.kind]}{side}{TrackName(track)} · Mô-đun {num:00} · cách đầu khu vực {st:0.0} m";
    }

    RailPracticeModule FindModule(int index)
    {
        foreach (var m in modules) if (m != null && m.index == index) return m;
        return null;
    }

    void ChooseDefect(Defect type)
    {
        if (_phase == Phase.Survey) { SurveyChooseType(type); return; } // quy trình khảo sát nghiệp vụ (RailPracticeSurvey.cs)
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
                ClosePick();
                Toast($"Chưa đúng – đây không phải \"{DefectNames[(int)type]}\". Đọc lại dấu hiệu ở bảng bên trái.");
                NpcReact("Nhìn kỹ lại dấu hiệu. Chưa chắc thì mở sổ tay (O).");
                return;
            }
            RemoveMark(_pickPart);
            _marks.Add(new Mark { part = _pickPart, type = type, flag = MakeFlag(_pickPoint) });
            ClosePick();
            Toast($"<color=#3DDC97>Chính xác!</color> {DefectNames[(int)type]}");
            NextStep();
            return;
        }
        RemoveMark(_pickPart);
        var mark = new Mark { part = _pickPart, type = type, flag = MakeFlag(_pickPoint) };
        _marks.Add(mark);
        ClosePick();
        Toast($"Đã đánh dấu: {DefectNames[(int)type]}");
    }

    void RemoveMark(PartKey part)
    {
        for (int i = _marks.Count - 1; i >= 0; i--)
        {
            if (!_marks[i].part.Same(part)) continue;
            if (_marks[i].flag != null) Destroy(_marks[i].flag);
            _marks.RemoveAt(i);
        }
    }

    GameObject MakeFlag(Vector3 point)
    {
        var root = new GameObject("Cờ đánh dấu");
        root.transform.SetParent(transform, true);
        root.transform.position = point;
        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(pole.GetComponent<Collider>());
        pole.transform.SetParent(root.transform, false);
        pole.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        pole.transform.localScale = new Vector3(0.012f, 0.2f, 0.012f);
        var flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(flag.GetComponent<Collider>());
        flag.transform.SetParent(root.transform, false);
        flag.transform.localPosition = new Vector3(0.06f, 0.35f, 0f);
        flag.transform.localScale = new Vector3(0.12f, 0.08f, 0.004f);
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            if (markerMaterial != null) r.sharedMaterial = markerMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 look = cam.transform.position - point; look.y = 0f;
            if (look.sqrMagnitude > 1e-4f) root.transform.rotation = Quaternion.LookRotation(look) * Quaternion.Euler(0f, 90f, 0f);
        }
        return root;
    }

    void Submit()
    {
        if (_mode == Mode.Tutorial) { Toast("Chế độ hướng dẫn: làm lần lượt theo bảng bên trái (không cần nộp bài)."); return; }
        if (_submitted) { ShowResult(true); return; }
        _submitted = true;
        ClosePick();

        float per = _defects.Count > 0 ? 100f / _defects.Count : 0f;
        float score = 0f;
        int right = 0, half = 0;
        var used = new HashSet<Mark>();
        var lines = new System.Text.StringBuilder();
        for (int i = 0; i < _defects.Count; i++)
        {
            var d = _defects[i];
            Mark hitMark = null;
            foreach (var m in _marks)
            {
                if (used.Contains(m)) continue;
                if (Matches(d, m.part)) { hitMark = m; break; }
            }
            string loc = PartLabel(d.part);
            d.reported = hitMark != null;
            if (hitMark != null) d.reportedType = hitMark.type;
            if (hitMark == null)
                lines.AppendLine($"<color=#FF9C8A><b>BỎ SÓT</b></color>  {DefectNames[(int)d.type]} – {VariantNames[(int)d.type][d.variant]} <color=#B8B8D8>({loc})</color>");
            else
            {
                used.Add(hitMark);
                if (hitMark.type == d.type)
                {
                    right++;
                    int ts = TrueSev(d);
                    float sevPart = hitMark.sev == ts ? 0.15f : Mathf.Abs(hitMark.sev - ts) == 1 ? 0.07f : 0f;
                    bool prop = hitMark.proposal == (int)d.type;
                    // 50% đúng loại + 20% có căn cứ đo + 15% mức độ + 10% đề xuất + 5% ảnh chi tiết
                    score += per * (0.5f + (hitMark.evidence ? 0.2f : 0f) + sevPart + (prop ? 0.1f : 0f) + (hitMark.photo != null ? 0.05f : 0f));
                    lines.AppendLine($"<color=#3DDC97><b>ĐÚNG</b></color>  {DefectNames[(int)d.type]} – {VariantNames[(int)d.type][d.variant]} <color=#B8B8D8>({loc})</color>\n" +
                        $"      <size=15>{Tick(hitMark.evidence, "căn cứ đo")} · {Tick(hitMark.sev == ts, "đúng mức độ (" + SevShort[ts] + ")")} · {Tick(prop, "đúng đề xuất")} · {Tick(hitMark.photo != null, "ảnh")}</size>");
                }
                else
                {
                    score += per * 0.2f; half++;
                    lines.AppendLine($"<color=#FFD77A><b>SAI LOẠI</b></color>  {DefectNames[(int)d.type]} – bạn chọn \"{DefectNames[(int)hitMark.type]}\" <color=#B8B8D8>({loc})</color>");
                }
            }
        }
        int wrong = 0;
        _falseReports.Clear(); _clearedFalse.Clear();
        foreach (var m in _marks)
        {
            if (used.Contains(m)) continue;
            bool sameDefect = false;
            foreach (var d in _defects) if (Matches(d, m.part)) { sameDefect = true; break; }
            if (sameDefect) continue; // đánh dấu thêm chi tiết khác của cùng một lỗi (vd. kẹp thứ 2 bị mất): không trừ điểm
            wrong++; _falseReports.Add(m);
        }
        _haveReport = true;
        score = Mathf.Clamp(score - wrong * 5f, 0f, 100f);
        float secs = Time.time - _startTime;
        if (wrong > 0) lines.AppendLine($"<color=#FF9C8A><b>NHẦM</b></color>  {wrong} chi tiết không có lỗi (-5 điểm mỗi chi tiết)");

        _resultText.text =
            $"<size=46><b>{score:0}</b></size><size=22>/100 điểm</size>\n" +
            $"<color=#B8B8D8>Phát hiện đúng {right}/{_defects.Count} lỗi · {half} lỗi sai loại · đã tuần {CoveragePct()}% · {_widePhotos.Count} ảnh tổng thể · thời gian {(int)secs / 60:00}:{(int)secs % 60:00}</color>\n\n" +
            lines +
            "\n<color=#FFD77A>Hồ sơ khảo sát đã lưu (trên máy và máy chủ nếu đang đăng nhập). Các chi tiết lỗi vẫn để nguyên trên đường để sửa ở bước sau.</color>";
        ShowResult(true);
        UpdateHud();
        OnSurveySubmitted(score, right, wrong, secs);
        SaveSurveyDossier(score);
    }

    // =====================================================================
    // Chế độ chơi: khảo sát / bảo trì × hướng dẫn / ngẫu nhiên
    // =====================================================================
    void ShowMenu(bool show)
    {
        _menuOpen = show;
        if (show) { ClosePick(); ShowGuide(false); if (_resultPanel != null) _resultPanel.SetActive(false); }
        if (show) { RefreshMissionData(); if (_toastBox != null) _toastBox.SetActive(false); }
        if (_menuText != null)
            _menuText.text = MissionBoardText();
        if (_menuPanel != null) _menuPanel.SetActive(show);
        if (_stepPanel != null && show) _stepPanel.SetActive(false);
    }

    void StartMode(int n)
    {
        if (n == 4 && !_haveReport)
        {
            Toast("Chưa có phiếu báo cáo: hãy làm <b>Khảo sát ngẫu nhiên</b> và nộp phiếu trước.");
            return;
        }
        ClosePick();
        ResetRepairSession();
        _repairDone = false; _repairScore = 0f; _repairWrong = 0; _repairExtra = 0; _repairCleared = 0;
        _step = 0;
        if (n != 5) _assignActive = false;
        switch (n)
        {
            case 5: _phase = Phase.Survey; _mode = Mode.Random; SetupAssignment(); _haveReport = false; break;
            case 1: _phase = Phase.Survey; _mode = Mode.Tutorial; SetupTutorialScenario(); _haveReport = false; break;
            case 2: _phase = Phase.Survey; _mode = Mode.Random; NewRound(); _haveReport = false; break;
            case 3: _phase = Phase.Repair; _mode = Mode.Tutorial; SetupTutorialScenario(); _haveReport = false; break;
            case 4:
                _phase = Phase.Repair; _mode = Mode.Random; _startTime = Time.time;
                if (_resultPanel != null) _resultPanel.SetActive(false);
                break;
        }
        ShowMenu(false);
        ShowGuide(false);
        UpdateStepPanel();
        UpdateHud();
        OnModeStarted(n);
        if (_phase == Phase.Survey) { ResetSurveySession(); ShowBrief(); }
    }

    string GuideText()
    {
        string head = "<size=30><b>Thực hành bảo trì · ";
        string common = "\n<b>Điều khiển:</b> <b>chuột trái</b> kiểm tra chi tiết (đứng cách ≤ " + $"{pickDistance:0}" + " m), hỏi đốc công, bấm nút · " +
                        "<b>N</b> bảng nhiệm vụ (nộp bài, sổ tay, dịch chuyển…) · <b>Esc</b> đóng bảng · <b>Enter</b> nút màu cam.\n\n" +
                        "<color=#FFD77A>Enter hoặc Esc để đóng.</color>";
        if (_phase == Phase.Survey && _mode == Mode.Tutorial)
            return head + "Khảo sát – Hướng dẫn</b></size>\n\n" +
                   "Bạn sẽ lần lượt gặp <b>đủ 8 loại lỗi</b> thường gặp trên đường không đá ba lát. Ở mỗi bước:\n" +
                   "- Đi tới chỗ <color=#FFD77A><b>mũi tên vàng</b></color> đang chỉ.\n" +
                   "- Đọc <b>dấu hiệu nhận biết</b> ở bảng bên trái, quan sát kỹ chi tiết.\n" +
                   "- Bấm vào chi tiết → <b>kiểm tra bằng dụng cụ</b> phù hợp (bảng trái ghi dụng cụ cần dùng) → chụp ảnh chi tiết.\n" +
                   "- <b>Xác nhận hư hỏng</b>: chọn loại, mức độ, đề xuất xử lý. Sai sẽ có gợi ý, đúng thì sang bước tiếp.\n" + common;
        if (_phase == Phase.Survey)
            return head + "Khảo sát – Ngẫu nhiên</b></size>\n\n" +
                   "Mỗi lượt có <b>5–8 lỗi</b> đặt ngẫu nhiên trên <b>cả 2 đường</b> – loại lỗi, số lượng và vị trí đều khác nhau, có thể có nhiều lỗi cùng loại. Mỗi loại lỗi lại có <b>nhiều dạng khác nhau</b> (mức độ, hình dạng, vị trí). Không có mũi tên chỉ dẫn.\n" +
                   "- Bấm vào chi tiết nghi ngờ → kiểm tra bằng dụng cụ → <b>xác nhận hư hỏng</b> (loại, mức độ, đề xuất). Chưa chắc: cắm <b>cờ vàng nghi vấn</b>.\n" +
                   "- Chụp ảnh chi tiết và ảnh tổng thể (<b>P</b>). Điểm mỗi lỗi: đúng loại 50%, có căn cứ đo 20%, mức độ 15%, đề xuất 10%, ảnh 5%. Ghi nhầm: −5 điểm.\n" +
                   "- Xong mở bảng nhiệm vụ (<b>N</b>) → <b>Hồ sơ khảo sát</b> → nộp: hồ sơ dùng cho bài 4.\n" + common;
        if (_mode == Mode.Tutorial)
            return head + "Bảo trì – Hướng dẫn</b></size>\n\n" +
                   "Đoạn đường có <b>8 lỗi mẫu</b> (giống phần khảo sát hướng dẫn). Ở mỗi bước, bảng bên trái nêu <b>biện pháp, dụng cụ và trình tự</b> xử lý.\n" +
                   "- Đi tới chỗ <color=#FFD77A><b>mũi tên vàng</b></color>, bấm chuột trái vào chi tiết lỗi.\n" +
                   "- Chọn đúng <b>biện pháp</b>, rồi tự làm từng bước của <b>quy trình xử lý</b> (bảng bên phải): chụp ảnh trước, chuẩn bị dụng cụ, tháo – lắp – siết (giữ chuột / R xoay cấu kiện), kiểm tra lại, chụp ảnh sau.\n" +
                   "- <b>Bình thường – không cần sửa</b> dùng cho mục báo nhầm trong phiếu.\n" + common;
        return head + "Bảo trì – Theo kết quả khảo sát</b></size>\n\n" +
               "Bảng bên trái là <b>phiếu công việc</b> lập từ phiếu báo cáo của lần khảo sát vừa nộp; cờ cam đánh dấu các vị trí đã báo.\n" +
               "- Tới từng vị trí, <b>kiểm tra lại tình trạng thực tế</b> rồi chọn biện pháp. Phiếu có thể ghi <b>sai loại lỗi</b>: hãy sửa theo lỗi thực tế.\n" +
               "- Vị trí <b>báo nhầm</b>: chọn <b>Bình thường</b> để xác nhận đóng mục.\n" +
               "- Biện pháp sai -10 điểm, sửa chi tiết không lỗi -5 điểm. Lỗi <b>bị bỏ sót khi khảo sát</b> vẫn còn trên đường – tìm thêm được thì càng tốt.\n" +
               "- Xong mở bảng nhiệm vụ (<b>N</b>) → <b>Nghiệm thu</b>.\n" + common;
    }

    DefectRec CurrentStep() => _mode == Mode.Tutorial && _step >= 0 && _step < _defects.Count ? _defects[_step] : null;

    static bool Matches(DefectRec d, PartKey part)
    {
        if (d.part.kind == Kind.Rail)
        {
            if (part.kind != Kind.Rail || Mathf.Abs(part.module - d.part.module) > 1) return false;
            // vật cản có thể nằm ngang cả 2 ray của cùng một đường
            return d.type == Defect.Obstacle ? part.index / 2 == d.part.index / 2 : part.index == d.part.index;
        }
        if (d.part.Same(part)) return true;
        return part.kind == d.part.kind && part.module == d.part.module && d.alt.Contains(part.index);
    }

    DefectRec FindDefect(PartKey part)
    {
        foreach (var d in _defects) if (!d.repaired && Matches(d, part)) return d;
        return null;
    }

    void RemoveMarksOf(DefectRec d)
    {
        for (int i = _marks.Count - 1; i >= 0; i--)
        {
            if (!Matches(d, _marks[i].part)) continue;
            if (_marks[i].flag != null) Destroy(_marks[i].flag);
            _marks.RemoveAt(i);
        }
    }

    void NextStep()
    {
        _step++;
        UpdateStepPanel();
        if (CurrentStep() == null) OnTutorialDone();
        if (CurrentStep() == null)
            Toast(_phase == Phase.Survey
                ? "<color=#3DDC97>Hoàn thành!</color> Đã nhận biết đủ 8 loại lỗi. Bấm <b>N</b> để chọn bài tiếp."
                : "<color=#3DDC97>Hoàn thành!</color> Đã xử lý đủ 8 loại lỗi. Bấm <b>N</b> để chọn bài tiếp.");
    }

    void UpdateStepPanel()
    {
        if (_stepPanel == null) return;
        bool show = !_menuOpen;
        _stepPanel.SetActive(show);
        if (!show) return;
        var sb = new System.Text.StringBuilder();
        if (_defects.Count == 0)
            sb.Append("<size=24><b>Chưa nhận bài</b></size>\n\nBấm <b>N</b> hoặc bấm vào <b>bảng nhiệm vụ</b> cạnh đốc công để chọn bài.\nMới vào: làm <b>bài 1</b> trước.");
        else if (_phase == Phase.Survey && _mode == Mode.Random)
        {
            sb.Append(_assignActive ? "<size=24><b>Bài được giao</b></size>\n" : "<size=24><b>Khảo sát – Ngẫu nhiên</b></size>\n");
            sb.Append($"<size=16><color=#B8B8D8>{_defects.Count} lỗi trên cả {TrackCount} đường, không có mũi tên</color></size>\n\n");
            sb.Append("1. Đi tuần dọc cả hai đường, quan sát kẹp, bu lông, đệm, mặt ray.\n2. Bấm vào chi tiết nghi ngờ → <b>kiểm tra bằng dụng cụ</b> (hoặc cắm cờ vàng nghi vấn).\n3. Có kết quả đo → <b>Xác nhận hư hỏng</b>: loại, mức độ, đề xuất.\n4. Chụp ảnh chi tiết (trong bảng kiểm tra) và ảnh tổng thể (<b>P</b>).\n5. <b>N</b> → Hồ sơ khảo sát → xem lại, nộp.\n<size=15><color=#B8B8D8>Ghi nhầm chi tiết bình thường: −5 điểm.</color></size>\n\n");
            sb.Append($"Hồ sơ: <b>{_marks.Count}</b> hư hỏng · <b>{_suspects.Count}</b> nghi vấn · <b>{_widePhotos.Count}</b> ảnh tổng thể · đã tuần <b>{CoveragePct()}%</b>\n");
            sb.Append(_submitted ? "<color=#3DDC97>Đã nộp hồ sơ.</color> Bấm N → bài 4 để bảo trì theo hồ sơ." : "<color=#FFD77A>Tuần xong: N → Hồ sơ khảo sát → nộp.</color>");
        }
        else if (_mode == Mode.Tutorial)
        {
            var cur = CurrentStep();
            if (cur == null)
            {
                sb.Append(_phase == Phase.Survey
                    ? "<size=24><b>Xong khảo sát hướng dẫn</b></size>\n\nĐã nhận biết đủ <b>8 loại lỗi</b>.\nTiếp theo: <b>3. Bảo trì – Hướng dẫn</b>."
                    : "<size=24><b>Xong bảo trì hướng dẫn</b></size>\n\nĐã xử lý đủ <b>8 loại lỗi</b>.\nTiếp theo: <b>2. Khảo sát – Ngẫu nhiên</b> → nộp phiếu → <b>4</b>.");
                sb.Append("\n\n<color=#FFD77A>Bấm N để mở bảng nhiệm vụ.</color>");
            }
            else
            {
                int i = (int)cur.type;
                sb.Append($"<size=16><color=#B8B8D8>{(_phase == Phase.Survey ? "KHẢO SÁT" : "BẢO TRÌ")} · BƯỚC {_step + 1}/{_defects.Count}</color></size>\n");
                sb.Append($"<size=26><b>{DefectNames[i]}</b></size>\n");
                sb.Append($"<size=17><color=#B8B8D8>{PartLabel(cur.part)}</color></size>\n\n");
                sb.Append($"<b>Dấu hiệu:</b> {DefectHints[i]}\n");
                sb.Append($"<size=16><color=#B8B8D8>Các dạng có thể gặp: {string.Join("; ", VariantNames[i])}.</color></size>\n\n");
                if (_phase == Phase.Survey)
                    sb.Append(SurveyTutorialHint(cur));
                else
                {
                    sb.Append($"<b>Biện pháp ({i + 1}):</b> {RepairNames[i]}\n<b>Trình tự:</b> {RepairSteps[i]}\n\n");
                    sb.Append($"<color=#FFD77A>Tới mũi tên vàng → bấm vào chi tiết → chọn <b>{RepairNames[i]}</b>, rồi tự làm từng bước trong bảng <b>Quy trình xử lý</b> bên phải.</color>");
                }
            }
        }
        else
        {
            sb.Append("<size=24><b>Phiếu công việc</b></size>\n<size=16><color=#B8B8D8>Lập từ phiếu báo cáo khảo sát (cờ cam trên đường)</color></size>\n\n");
            int n = 0;
            foreach (var d in _defects)
            {
                if (!d.reported) continue;
                n++;
                string st = d.repaired ? "<color=#3DDC97>đã xử lý</color>" : "<color=#FFD77A>chưa xử lý</color>";
                sb.Append($"{n}. <size=17>{PartLabel(d.part)}</size>\n    Báo: <b>{DefectNames[(int)d.reportedType]}</b> · {st}\n");
            }
            foreach (var m in _falseReports)
            {
                n++;
                string st = _clearedFalse.Contains(m) ? "<color=#3DDC97>đã xác nhận</color>" : "<color=#FFD77A>chưa kiểm tra</color>";
                sb.Append($"{n}. <size=17>{PartLabel(m.part)}</size>\n    Báo: <b>{DefectNames[(int)m.type]}</b> · {st}\n");
            }
            if (n == 0) sb.Append("<color=#FFD77A>Phiếu báo cáo trống – lần khảo sát trước không ghi nhận lỗi nào. Hãy tự tuần tra lại.</color>\n");
            sb.Append(_repairDone ? "\n<color=#3DDC97>Đã nghiệm thu.</color>" : "\n<color=#FFD77A>Xong hết: N → Nghiệm thu.</color>");
        }
        _stepText.text = sb.ToString();
        FitStepPanel();
    }

    void ChooseRepair(int d)
    {
        var rec = FindDefect(_pickPart);
        ClosePick();
        if (_mode == Mode.Tutorial)
        {
            var cur = CurrentStep();
            if (cur == null) return;
            if (rec == null && cur.repaired && Matches(cur, _pickPart))
            {
                // lưới an toàn: lỗi của bước này đã được sửa (quy trình bị ngắt giữa chừng) → qua bước, không để kẹt
                RemoveMarksOf(cur);
                Toast("<color=#3DDC97>Chi tiết đã được xử lý.</color> Chuyển sang bước tiếp theo.");
                NextStep();
                return;
            }
            if (rec != cur) { Toast("Chi tiết này không cần xử lý. Hãy tới chỗ <color=#FFD77A>mũi tên vàng</color> chỉ."); return; }
            if (d - 1 != (int)cur.type)
            {
                Toast(d == 9 ? "Chi tiết này đang có lỗi – không được bỏ qua." : $"Biện pháp \"{RepairNames[d - 1]}\" chưa phù hợp. Xem lại bảng bên trái.");
                NpcReact("Biện pháp chưa đúng. Đọc lại trình tự ở bảng bên trái.");
                return;
            }
            StartProcedure(cur, d, () =>
            {
                RestoreDefect(cur);
                RemoveMarksOf(cur);
                Toast($"<color=#3DDC97>Đã xử lý:</color> {RepairNames[d - 1]}");
                NextStep();
            });
            return;
        }
        if (rec == null)
        {
            if (d == 9)
            {
                Mark fm = null;
                foreach (var m in _falseReports) if (m.part.Same(_pickPart) && !_clearedFalse.Contains(m)) { fm = m; break; }
                if (fm != null)
                {
                    _clearedFalse.Add(fm);
                    if (fm.flag != null) Destroy(fm.flag);
                    _marks.Remove(fm);
                    _repairCleared++;
                    Toast("<color=#3DDC97>Đã xác nhận:</color> chi tiết bình thường – đóng mục báo nhầm trong phiếu.");
                }
                else Toast("Chi tiết bình thường, không cần xử lý.");
            }
            else
            {
                _repairExtra++;
                Toast("<color=#FF9C8A>Làm việc thừa:</color> chi tiết này không có lỗi (-5 điểm).");
                NpcReact("Chi tiết đó còn tốt, đừng tháo lắp thừa.");
            }
            UpdateStepPanel();
            return;
        }
        if (d == 9)
        {
            _repairWrong++;
            Toast("<color=#FF9C8A>Sai:</color> chi tiết này đang có lỗi, không được bỏ qua (-10 điểm).");
            NpcReact("Có lỗi mà bỏ qua là nguy hiểm cho tàu!");
            return;
        }
        if (d - 1 != (int)rec.type)
        {
            _repairWrong++;
            Toast("<color=#FF9C8A>Biện pháp không phù hợp</color> với tình trạng thực tế (-10 điểm). Quan sát lại chi tiết.");
            NpcReact("Xem lại tình trạng thực tế rồi hãy chọn biện pháp.");
            return;
        }
        StartProcedure(rec, d, () =>
        {
            RestoreDefect(rec);
            RemoveMarksOf(rec);
            Toast($"<color=#3DDC97>Đã xử lý:</color> {RepairNames[d - 1]}" +
                  (!rec.reported ? "  <color=#FFD77A>(lỗi bị bỏ sót khi khảo sát – phát hiện thêm!)</color>"
                   : rec.reportedType != rec.type ? "  <color=#FFD77A>(phiếu ghi sai loại – đã sửa theo thực tế)</color>" : ""));
            UpdateStepPanel();
        });
    }

    void FinishRepair()
    {
        if (_mode == Mode.Tutorial) { Toast("Chế độ hướng dẫn: làm lần lượt theo bảng bên trái (không cần nghiệm thu)."); return; }
        if (_repairDone) { ShowResult(false); return; }
        _repairDone = true;
        ClosePick();
        int total = _defects.Count, fixedN = 0;
        var lines = new System.Text.StringBuilder();
        foreach (var d in _defects)
        {
            string loc = PartLabel(d.part);
            if (d.repaired) { fixedN++; lines.AppendLine($"<color=#3DDC97><b>ĐÃ SỬA</b></color>  {DefectNames[(int)d.type]} <color=#B8B8D8>({loc})</color>"); }
            else if (d.reported) lines.AppendLine($"<color=#FF9C8A><b>CHƯA SỬA</b></color>  {DefectNames[(int)d.type]} – có trong phiếu nhưng chưa xử lý <color=#B8B8D8>({loc})</color>");
            else lines.AppendLine($"<color=#FF9C8A><b>CÒN TỒN TẠI</b></color>  {DefectNames[(int)d.type]} – bị bỏ sót khi khảo sát, vẫn còn trên đường <color=#B8B8D8>({loc})</color>");
        }
        int openFalse = _falseReports.Count - _clearedFalse.Count;
        if (openFalse > 0) lines.AppendLine($"<color=#FFD77A><b>CHƯA KIỂM TRA</b></color>  {openFalse} mục báo nhầm trong phiếu chưa được xác nhận");
        CancelProcedure(false);
        _repairScore = Mathf.Clamp((total > 0 ? 100f * fixedN / total : 100f) - _repairWrong * 10f - _repairExtra * 5f - openFalse * 3f - Mathf.Min(20, _procErrorsTotal * 2), 0f, 100f);
        if (_procErrorsTotal > 0) lines.AppendLine($"<color=#FFD77A><b>THAO TÁC SAI</b></color>  {_procErrorsTotal} lần trong các quy trình (−2 điểm/lần, tối đa −20)");
        float secs = Time.time - _startTime;
        bool safe = true;
        foreach (var d in _defects) if (!d.repaired && (d.type == Defect.RailCrack || d.type == Defect.Obstacle)) safe = false;
        _resultText.text =
            $"<size=46><b>{_repairScore:0}</b></size><size=22>/100 điểm · nghiệm thu bảo trì</size>\n" +
            $"<color=#B8B8D8>Đã sửa {fixedN}/{total} lỗi · biện pháp sai {_repairWrong} · sửa thừa {_repairExtra} · xác nhận báo nhầm {_repairCleared} · thời gian {(int)secs / 60:00}:{(int)secs % 60:00}</color>\n" +
            (safe ? "<color=#3DDC97>Đường đủ điều kiện cho tàu chạy.</color>\n\n" : "<color=#FF9C8A><b>Chưa đủ điều kiện cho tàu chạy:</b> còn nứt ray hoặc vật cản chưa xử lý.</color>\n\n") +
            lines;
        ShowResult(false);
        _haveReport = false;
        UpdateStepPanel();
        UpdateHud();
        OnRepairFinished(fixedN, total, secs);
        SaveRepairDossier(_repairScore);
    }

    // Mũi tên vàng chỉ vị trí lỗi (chế độ hướng dẫn).
    GameObject MakeArrow()
    {
        var root = new GameObject("MuiTenChiDan");
        root.transform.SetParent(transform, false);
        const int seg = 14; const float r = 0.09f, h = 0.22f;
        var v = new List<Vector3> { Vector3.zero };
        var t = new List<int>();
        for (int i = 0; i <= seg; i++) { float a = i * Mathf.PI * 2f / seg; v.Add(new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r)); }
        for (int i = 1; i <= seg; i++) { t.Add(0); t.Add(i + 1); t.Add(i); }
        int c = v.Count; v.Add(new Vector3(0f, h, 0f));
        for (int i = 1; i <= seg; i++) { t.Add(c); t.Add(i); t.Add(i + 1); }
        var mesh = new Mesh { name = "MuiTen" };
        mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var head = new GameObject("Dau");
        head.transform.SetParent(root.transform, false);
        head.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = head.AddComponent<MeshRenderer>();
        mr.sharedMaterial = markerMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(stem.GetComponent<Collider>());
        stem.transform.SetParent(root.transform, false);
        stem.transform.localPosition = new Vector3(0f, 0.42f, 0f);
        stem.transform.localScale = new Vector3(0.05f, 0.2f, 0.05f);
        var sr = stem.GetComponent<Renderer>();
        sr.sharedMaterial = markerMaterial;
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return root;
    }

    void UpdateArrow()
    {
        if (_arrow == null) return;
        var cur = CurrentStep();
        bool show = cur != null && !_menuOpen;
        if (_arrow.activeSelf != show) _arrow.SetActive(show);
        if (!show) return;
        float bob = Mathf.Sin(Time.time * 3.2f) * 0.06f;
        _arrow.transform.position = cur.point + Vector3.up * (0.16f + bob);
        _arrow.transform.rotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
    }

    // =====================================================================
    // Khu vực thi công
    // =====================================================================
    void UpdateBoundary()
    {
        if (_warnBox == null) return;
        bool warn = false;
        if (_player != null)
        {
            Vector3 p = _player.transform.position;
            float lat = LateralOf(p, out float s);
            const float margin = 1.6f;
            warn = s < margin || s > length - margin || Mathf.Abs(lat - zoneCenterLat) > zoneHalfWidth - margin;
        }
        if (warn && Time.unscaledTime > _warnUntil) NpcReact("Đứng trong khu vực thi công, không ra sát rào!");
        if (warn) _warnUntil = Time.unscaledTime + 1.2f;
        bool show = Time.unscaledTime < _warnUntil;
        if (_warnBox.activeSelf != show) _warnBox.SetActive(show);
    }

    // =====================================================================
    // Giao diện (bộ kính UttGlass)
    // =====================================================================
    void BuildUi()
    {
        var go = new GameObject("RailPracticeCanvas");
        go.transform.SetParent(transform, false);
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 4500;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        // Thanh trạng thái trên cùng
        var hudBox = Box(go.transform, "Hud", new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(860f, 46f), true);
        _hud = Label(hudBox, 19, TextAlignmentOptions.Center);
        _hud.textWrappingMode = TextWrappingModes.NoWrap;
        _hud.overflowMode = TextOverflowModes.Ellipsis;

        // Cảnh báo ra khỏi khu vực
        // Thanh tiến độ
        var prog = Box(go.transform, "Progress", new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(860f, 38f), true);
        var track = new GameObject("Nen", typeof(RectTransform));
        track.transform.SetParent(prog, false);
        var trt = (RectTransform)track.transform;
        trt.anchorMin = new Vector2(0f, 0f); trt.anchorMax = new Vector2(1f, 0f); trt.pivot = new Vector2(0.5f, 0f);
        trt.offsetMin = new Vector2(16f, 6f); trt.offsetMax = new Vector2(-16f, 14f);
        var timg = track.AddComponent<Image>(); timg.sprite = UttGlass.Pill; timg.type = Image.Type.Sliced; timg.color = new Color(1f, 1f, 1f, 0.18f); timg.raycastTarget = false;
        var fill = new GameObject("Muc", typeof(RectTransform));
        fill.transform.SetParent(track.transform, false);
        _progFill = (RectTransform)fill.transform;
        _progFill.anchorMin = Vector2.zero; _progFill.anchorMax = new Vector2(0f, 1f); _progFill.offsetMin = _progFill.offsetMax = Vector2.zero;
        var fimg = fill.AddComponent<Image>(); fimg.sprite = UttGlass.Pill; fimg.type = Image.Type.Sliced; fimg.color = new Color32(0x3D, 0xDC, 0x97, 0xFF); fimg.raycastTarget = false;
        _progText = Label(prog, 16, TextAlignmentOptions.Top);
        _progText.rectTransform.offsetMin = new Vector2(16f, 12f); _progText.rectTransform.offsetMax = new Vector2(-16f, -3f);

        _warnBox = Box(go.transform, "Warn", new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(620f, 52f), false).gameObject;
        var wimg = _warnBox.GetComponent<Image>();
        wimg.sprite = UttGlass.Pill; wimg.type = Image.Type.Sliced; wimg.color = new Color32(0xC6, 0x28, 0x28, 0xE6);
        _warn = Label(_warnBox.transform, 19, TextAlignmentOptions.Center);
        _warn.text = "<b>!</b>  Bạn đang ở mép khu vực thi công – không ra ngoài dây cảnh giới";
        _warnBox.SetActive(false);

        // Thông báo ngắn
        _toastBox = Box(go.transform, "Toast", new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(860f, 52f), true).gameObject;
        _toast = Label(_toastBox.transform, 18, TextAlignmentOptions.Center);
        _toastBox.SetActive(false);

        // Bảng chọn loại lỗi / biện pháp: giữa màn hình, nút to 2 cột (bấm được bằng tia trỏ khi sang VR)
        _pickPanel = BuildChoicePanel(go.transform, "Pick", out _pickTitle, DefectNames, i => ChooseDefect((Defect)i),
            "Bình thường / bỏ đánh dấu", () => { RemoveMark(_pickPart); ClosePick(); });
        _repairPanel = BuildChoicePanel(go.transform, "Repair", out _repairTitle, RepairNames, i => ChooseRepair(i + 1),
            "Bình thường – không cần sửa", () => ChooseRepair(9));
        BuildSurveyUi(go.transform);
        BuildProcedureUi(go.transform);

        // Bảng bước hướng dẫn / phiếu công việc (bên trái)
        var step = Box(go.transform, "Step", new Vector2(0f, 0.5f), new Vector2(24f, 40f), new Vector2(480f, 520f), true);
        _stepPanel = step.gameObject;
        _stepText = Label(step, 17, TextAlignmentOptions.TopLeft);
        var sr2 = _stepText.rectTransform; sr2.offsetMin = new Vector2(28f, 20f); sr2.offsetMax = new Vector2(-28f, -24f);
        _stepText.textWrappingMode = TextWrappingModes.Normal;
        _stepText.overflowMode = TextOverflowModes.Ellipsis;
        _stepPanel.SetActive(false);

        // Bảng nhiệm vụ (trung tâm): cột trái chọn bài, cột phải thao tác
        var menu = Box(go.transform, "Menu", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120f, 690f), true);
        _menuPanel = menu.gameObject;
        _menuText = Label(menu, 18, TextAlignmentOptions.TopLeft);
        var mt = _menuText.rectTransform; mt.offsetMin = new Vector2(40f, 454f); mt.offsetMax = new Vector2(-40f, -26f);
        _menuText.textWrappingMode = TextWrappingModes.Normal;
        string[] modeNames =
        {
            "<b>1</b>   Khảo sát – Hướng dẫn",
            "<b>2</b>   Khảo sát – Ngẫu nhiên",
            "<b>3</b>   Bảo trì – Hướng dẫn",
            "<b>4</b>   Bảo trì – Theo phiếu khảo sát",
        };
        var colTitleL = Label(menu, 17, TextAlignmentOptions.TopLeft);
        colTitleL.rectTransform.offsetMin = new Vector2(40f, 0f); colTitleL.rectTransform.offsetMax = new Vector2(-600f, -236f);
        colTitleL.text = "<color=#B8B8D8><b>Chọn bài</b></color>";
        float my = -266f;
        _modeButtons.Clear();
        for (int i = 0; i < 4; i++)
        {
            int idx = i + 1;
            _modeButtons.Add(Button(menu, modeNames[i], my, () => StartMode(idx), 520f));
            my -= 52f;
        }
        BuildMenuExtraButtons(menu, my);
        BuildBoardActions(menu);
        _menuPanel.SetActive(false);

        // Hướng dẫn
        var guide = Box(go.transform, "Guide", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 560f), true);
        _guidePanel = guide.gameObject;
        _guideText = Label(guide, 20, TextAlignmentOptions.TopLeft);
        var gr = _guideText.rectTransform; gr.offsetMin = new Vector2(40f, 30f); gr.offsetMax = new Vector2(-40f, -34f);
        _guideText.textWrappingMode = TextWrappingModes.Normal;
        _guideText.text = "";

        // Kết quả
        var res = Box(go.transform, "Result", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 640f), true);
        _resultPanel = res.gameObject;
        _resultText = Label(res, 19, TextAlignmentOptions.TopLeft);
        var rr = _resultText.rectTransform; rr.offsetMin = new Vector2(44f, 96f); rr.offsetMax = new Vector2(-44f, -30f);
        _resultText.textWrappingMode = TextWrappingModes.Normal;
        _resultText.overflowMode = TextOverflowModes.Ellipsis;
        BuildResultButtons(res);
        _resultPanel.SetActive(false);
    }

    RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, bool glass)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = anchor; r.pivot = anchor;
        r.anchoredPosition = pos; r.sizeDelta = size;
        var img = go.AddComponent<Image>();
        if (glass) UttGlass.Panel(img);
        img.raycastTarget = true;
        return r;
    }

    TextMeshProUGUI Label(Transform parent, float size, TextAlignmentOptions align)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(18f, 6f); r.offsetMax = new Vector2(-18f, -6f);
        var t = go.AddComponent<TextMeshProUGUI>();
        var f = UttGlass.Font;
        if (f != null) t.font = f;
        t.fontSize = size; t.color = Color.white; t.alignment = align; t.raycastTarget = false;
        t.richText = true;
        return t;
    }

    GameObject Button(RectTransform panel, string text, float y, UnityEngine.Events.UnityAction onClick, float width = 472f)
    {
        var go = new GameObject("Button", typeof(RectTransform));
        go.transform.SetParent(panel, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(24f, y); r.sizeDelta = new Vector2(width, 42f);
        var img = go.AddComponent<Image>();
        var b = go.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(onClick);
        var t = Label(go.transform, 18, TextAlignmentOptions.MidlineLeft);
        t.text = text;
        UttGlass.GlassButton(b);
        return go;
    }

    void OpenPick(PartKey part)
    {
        if (_proc != null && _phase == Phase.Repair)
        {
            bool same = Matches(_proc.rec, part) || _proc.rec.part.Same(part);
            if (_proc.Cur != null && _proc.Cur.kind == StepKind.Verify && same)
            {
                _pickOpen = true; AimInspect(part); OpenInspect(part); // kiểm tra lại sau xử lý
                return;
            }
            Toast(same ? "Làm theo bước đang sáng trong bảng <b>Quy trình xử lý</b> bên phải." : "Đang xử lý một vị trí khác – hoàn thành hoặc huỷ quy trình trước.");
            return;
        }
        _pickOpen = true;
        AimInspect(part);
        if (_phase == Phase.Repair)
        {
            _repairTitle.text = $"<size=26><b>Chọn biện pháp xử lý</b></size>\n<color=#B8B8D8><size=17>{PartLabel(part)}{ReportedNote(part)}</size></color>";
            _repairPanel.SetActive(true);
            return;
        }
        OpenInspect(part); // khảo sát: kiểm tra bằng dụng cụ trước, rồi mới xác nhận hư hỏng
    }

    void ClosePick()
    {
        _pickOpen = false;
        if (_pickPanel != null) _pickPanel.SetActive(false);
        if (_repairPanel != null) _repairPanel.SetActive(false);
        CloseSurveyPanels();
    }

    void ShowGuide(bool show)
    {
        _guideOpen = show;
        if (show && _guideText != null) _guideText.text = GuideText();
        if (_guidePanel != null) _guidePanel.SetActive(show);
        if (show) ClosePick();
    }

    void Toast(string text)
    {
        if (_toast == null) return;
        _toast.text = text;
        _toastBox.SetActive(true);
        _toastUntil = Time.unscaledTime + 2.6f;
    }

    int TrackCount => trackOffsets != null && trackOffsets.Length > 1 ? trackOffsets.Length : 1;

    void ResetCoverage()
    {
        int bins = Mathf.Max(1, Mathf.CeilToInt(length / CoverBin));
        _covered = new bool[bins * TrackCount];
    }

    // Đánh dấu đoạn đường người chơi đã đi qua (đứng trên hoặc sát đường, nhìn được phụ kiện).
    void UpdateCoverage()
    {
        if (_covered == null || _player == null || _phase != Phase.Survey || _mode != Mode.Random || _submitted) return;
        Vector3 p = _player.transform.position;
        float lat = LateralOf(p, out float s);
        int bins = _covered.Length / TrackCount;
        int b = Mathf.FloorToInt(s / CoverBin);
        for (int t = 0; t < TrackCount; t++)
        {
            if (Mathf.Abs(lat - TrackOff(t)) > 2.8f) continue;
            for (int k = b - 1; k <= b + 1; k++)
                if (k >= 0 && k < bins) _covered[t * bins + k] = true;
        }
    }

    void UpdateProgress()
    {
        if (_progFill == null) return;
        float pct; string label;
        if (_mode == Mode.Tutorial)
        {
            int total = Mathf.Max(1, _defects.Count);
            pct = Mathf.Clamp01((float)Mathf.Max(0, _step) / total);
            label = $"Tiến độ hướng dẫn: {Mathf.Min(_step, total)}/{total} bước";
        }
        else if (_phase == Phase.Survey)
        {
            int c = 0, n = _covered != null ? _covered.Length : 0;
            if (n > 0) foreach (bool x in _covered) if (x) c++;
            pct = _submitted ? 1f : n > 0 ? (float)c / n : 0f;
            label = _submitted ? "Đã nộp bài khảo sát" : $"Đã tuần tra {pct * length * TrackCount:0} / {length * TrackCount:0} m đường (cả {TrackCount} đường)";
        }
        else
        {
            int total = 0, done = 0;
            foreach (var d in _defects) if (d.reported) { total++; if (d.repaired) done++; }
            total += _falseReports.Count; done += _clearedFalse.Count;
            pct = total > 0 ? (float)done / total : 1f;
            label = _repairDone ? "Đã nghiệm thu" : $"Phiếu công việc: đã xử lý {done}/{total} mục";
        }
        if (_defects.Count == 0) { pct = 0f; label = "Chưa nhận bài – bấm N để chọn bài"; }
        _progFill.anchorMax = new Vector2(pct, 1f);
        _progText.text = $"<b>{pct * 100f:0}%</b>   <color=#D8D8F0>{label}</color>";
    }

    void UpdateHud()
    {
        if (_hud == null) return;
        float secs = Time.time - _startTime;
        string time = $"{(int)secs / 60:00}:{(int)secs % 60:00}";
        if (_defects.Count == 0) { _hud.text = "<b>Thực hành bảo trì đường ray</b>  ·  bấm <color=#FFD77A>N</color> để chọn bài"; return; }
        if (_phase == Phase.Survey && _mode == Mode.Tutorial)
            _hud.text = $"<b>Khảo sát · Hướng dẫn</b>  ·  bước {Mathf.Min(_step + 1, _defects.Count)}/{_defects.Count}  ·  đi theo mũi tên vàng";
        else if (_phase == Phase.Survey)
            _hud.text = $"<b>Khảo sát · Ngẫu nhiên</b>  ·  hồ sơ {_marks.Count} mục  ·  " + (_submitted ? "<color=#3DDC97>đã nộp</color>" : time);
        else if (_mode == Mode.Tutorial)
            _hud.text = $"<b>Bảo trì · Hướng dẫn</b>  ·  bước {Mathf.Min(_step + 1, _defects.Count)}/{_defects.Count}  ·  đi theo mũi tên vàng";
        else
        {
            int done = 0; foreach (var d in _defects) if (d.repaired) done++;
            _hud.text = $"<b>Bảo trì · Theo phiếu</b>  ·  đã sửa {done} lỗi  ·  " + (_repairDone ? "<color=#3DDC97>đã nghiệm thu</color>" : time);
        }
    }
}
