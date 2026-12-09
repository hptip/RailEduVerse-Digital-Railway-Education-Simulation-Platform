using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Bảng điều khiển dùng chung cho Web và VR: mỗi dòng là một NÚT bấm được ngay (chuột / tia tay cầm), kèm phím tắt Web.
/// Thay cho bảng phím H (Web), menu ☰ và menu chuyển khu vực cũ (VR). Nội dung theo từng scene và tình huống.
/// Web: phím H bật/tắt. VR: nút ☰ tay trái hoặc Y.
/// Các thao tác chạy đúng logic đang có (bấm phím ảo hoặc gọi thẳng bảng tương ứng) nên Web và VR dùng chung một luồng.
/// </summary>
public sealed class UttActionPanel : MonoBehaviour
{
    static UttActionPanel _inst;
    public static bool IsOpen => _inst != null && _inst._root != null && _inst._root.activeSelf;
    public static void Toggle() { if (_inst != null) _inst.Show(!IsOpen); }
    public static void Close() { if (_inst != null) _inst.Show(false); }

    Canvas _canvas;
    GameObject _root;
    RectTransform _list;
    TextMeshProUGUI _title;
    readonly List<GameObject> _rows = new List<GameObject>();
    int _sig;
    float _nextRefresh;

    struct Act { public string key, label; public Action run; public Act(string k, string l, Action r) { key = k; label = l; run = r; } }

    void Awake()
    {
        if (_inst != null && _inst != this) { Destroy(this); return; }
        _inst = this;
        Build();
        Show(false);
    }

    // ---------------------------------------------------------------- nội dung theo scene
    static List<Act> Actions()
    {
        // Đủ các chức năng của bảng phím bản Web, theo tình huống (có ghế lái, đang lái, có bảng bài giảng, đang trình chiếu…)
        var a = new List<Act>();
        string s = SceneManager.GetActiveScene().name;
        if (s == "Login") return a;
        bool vr = UttVrRig.Active;
        bool driving = false;
        foreach (var fp in UnityEngine.Object.FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None))
            if (fp != null && fp.isActiveAndEnabled && fp.isDriving) { driving = true; break; }
        bool hasSeat = UnityEngine.Object.FindFirstObjectByType<TrainSeatInteractable>() != null;
        bool hasBoard = UnityEngine.Object.FindFirstObjectByType<ProjectLopHoc.UI.DashboardManager>() != null || s == "Classroom";

        // --- Thực hành bảo trì
        var rp = RailPracticeManager.Instance;
        if (rp != null)
        {
            a.Add(new Act("N", "Bảng nhiệm vụ: chọn bài, nộp, dịch chuyển", () => UttKeyPulse.Press(Key.N)));
            a.Add(new Act("", "Hướng dẫn bài đang làm", rp.PanelGuide));
            a.Add(new Act("", "Sổ tay tra cứu các loại hư hỏng", rp.PanelBook));
            a.Add(new Act("P", "Chụp ảnh tổng thể", () => UttKeyPulse.Press(Key.P)));
            a.Add(new Act("", "Hồ sơ khảo sát", rp.OpenDossier));
            if (rp.PanelHasNpc) a.Add(new Act("", "Hỏi đốc công", rp.PanelNpc));
        }

        // --- Tàu: ghế lái, lái tàu, nhìn từ ngoài
        if (driving)
        {
            a.Add(new Act("Space", "Dừng tàu", () => UttKeyPulse.Press(Key.Space)));
            a.Add(new Act("F", "Rời ghế lái", () => UttKeyPulse.Press(Key.F)));
        }
        else if (hasSeat) a.Add(new Act("F", "Ngồi ghế lái (khi đứng gần)", () => UttKeyPulse.Press(Key.F)));
        if (s == "YenTuHaLongXanh" || s == "Showroom" || s == "YenTuHaLongXanh_SaBan")
        {
            if (!driving) a.Add(new Act("Space", "Dừng tàu", () => UttKeyPulse.Press(Key.Space)));
            a.Add(new Act("B", "Xem tàu từ bên ngoài / vào lại", () => UttKeyPulse.Press(Key.B)));
            a.Add(new Act("Home", "Về góc nhìn tàu ban đầu", () => UttKeyPulse.Press(Key.Home)));
        }

        // --- Lớp học / bài giảng
        if (hasBoard)
        {
            a.Add(new Act("L", "Bảng lớp học: bài giảng, quiz", UttClassPanel.Toggle));
            a.Add(new Act("Z", "Phóng to bảng chiếu", () => UttKeyPulse.Press(Key.Z)));
            if (UttSession.IsLecturer)
            {
                a.Add(new Act("P", "Bắt đầu / dừng trình chiếu", () => UttKeyPulse.Press(Key.P)));
                a.Add(new Act("PgDn", "Slide sau", () => UttKeyPulse.Press(Key.PageDown)));
                a.Add(new Act("PgUp", "Slide trước", () => UttKeyPulse.Press(Key.PageUp)));
                a.Add(new Act("B", "Ẩn / hiện thanh trình chiếu", () => UttKeyPulse.Press(Key.B)));
            }
            else a.Add(new Act("G", "Giơ tay / hạ tay", () => UttKeyPulse.Press(Key.G)));
        }

        // --- Quản lý vòng đời tài sản
        if (s == "QuanLyVongDoiTaiSan")
        {
            a.Add(new Act("F2", "Ẩn / hiện bảng tài sản BIM", () => UttKeyPulse.Press(Key.F2)));
            a.Add(new Act("F", "Phóng tới cấu kiện đang chọn", () => UttKeyPulse.Press(Key.F)));
            a.Add(new Act("Esc", "Bỏ chọn cấu kiện", () =>
            {
                var c = UnityEngine.Object.FindFirstObjectByType<RailwayBimController>();
                if (c != null) c.ClearSelection();
            }));
        }

        // --- Chung
        a.Add(new Act("M", "Bản đồ khu vực", () => UttKeyPulse.Press(Key.M)));
        a.Add(new Act("+", "Phóng to bản đồ nhỏ", () => UttKeyPulse.Press(Key.Equals)));
        a.Add(new Act("−", "Thu nhỏ bản đồ nhỏ", () => UttKeyPulse.Press(Key.Minus)));
        a.Add(new Act("T", "Chat", () => UttKeyPulse.Press(Key.T)));
        if (!vr) // VR: chuyển khu vực, cá nhân, cài đặt nằm ở menu tổng (nút Y)
        {
            a.Add(new Act("F1", "Chuyển khu vực", UttProfilePanel.ToggleAreas));
            a.Add(new Act("E", "Menu tổng: cá nhân, khu vực, cài đặt", () => UttKeyPulse.Press(Key.E)));
        }
        if (UttWebPresentation.Active && UttWebView.SceneAllowsFirstPerson)
            a.Add(new Act("V", "Đổi góc nhìn (thứ nhất / thứ ba / chuột tự do)", () => UttKeyPulse.Press(Key.V)));
        a.Add(new Act("F9", "Đồ hoạ: " + UttRenderProfile.LevelName + " (bấm để đổi)", UttRenderProfile.Cycle));
        return a;
    }

    // ---------------------------------------------------------------- giao diện
    void Build()
    {
        var go = new GameObject("UttActionPanelCanvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 4900;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        _root = new GameObject("BangDieuKhien", typeof(RectTransform), typeof(Image));
        _root.transform.SetParent(go.transform, false);
        var r = (RectTransform)_root.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0.5f);
        r.anchoredPosition = new Vector2(-28f, 0f);
        r.sizeDelta = new Vector2(560f, 820f);
        UttGlass.Panel(_root.GetComponent<Image>());

        _title = NewText(r, 24, new Vector2(24f, -18f), new Vector2(420f, 70f), TextAlignmentOptions.TopLeft);
        var close = NewButton(r, new Vector2(456f, -20f), new Vector2(80f, 40f), "Đóng", () => Show(false), false);

        var list = new GameObject("DanhSach", typeof(RectTransform));
        list.transform.SetParent(r, false);
        _list = (RectTransform)list.transform;
        _list.anchorMin = _list.anchorMax = _list.pivot = new Vector2(0f, 1f);
        _list.anchoredPosition = new Vector2(20f, -96f);
        _list.sizeDelta = new Vector2(520f, 700f);
    }

    TextMeshProUGUI NewText(RectTransform parent, float size, Vector2 pos, Vector2 dim, TextAlignmentOptions align)
    {
        var go = new GameObject("Chu", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos; rt.sizeDelta = dim;
        if (UttGlass.Font != null) t.font = UttGlass.Font;
        t.fontSize = size; t.color = Color.white; t.alignment = align; t.richText = true; t.raycastTarget = false;
        return t;
    }

    GameObject NewButton(RectTransform parent, Vector2 pos, Vector2 dim, string text, Action onClick, bool primary)
    {
        var go = new GameObject("Nut", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos; rt.sizeDelta = dim;
        var b = go.GetComponent<Button>(); b.targetGraphic = go.GetComponent<Image>();
        b.onClick.AddListener(() => onClick?.Invoke());
        if (primary) UttGlass.PrimaryButton(b); else UttGlass.GlassButton(b);
        var t = NewText(rt, 20, new Vector2(16f, 0f), new Vector2(dim.x - 24f, dim.y), TextAlignmentOptions.MidlineLeft);
        t.text = text;
        return go;
    }

    void Fill()
    {
        var acts = Actions();
        int sig = SceneManager.GetActiveScene().handle * 31 + acts.Count;
        foreach (var x in acts) sig = sig * 17 + x.label.GetHashCode();
        if (sig == _sig && _rows.Count > 0) return;
        _sig = sig;
        foreach (var g in _rows) Destroy(g);
        _rows.Clear();
        bool vr = UttVrRig.Active;
        _title.text = "<b>Bảng điều khiển</b>\n<size=16><color=#B8B8D8>" +
                      (vr ? "Trỏ tia, bóp cò để chọn · B bật / tắt bảng này · Y menu tổng" : "Bấm nút hoặc dùng phím tắt · H ẩn/hiện") + "</color></size>";
        float y = 0f, h = acts.Count > 12 ? 48f : 56f;
        foreach (var act in acts)
        {
            var a = act;
            string chip = !vr && a.key.Length > 0 ? $"<color=#FFD54F><b>{a.key}</b></color>  " : "";
            _rows.Add(NewButton(_list, new Vector2(0f, y), new Vector2(520f, h - 6f), chip + a.label, () =>
            {
                Show(false);
                a.run?.Invoke();
            }, false));
            y -= h;
        }
        ((RectTransform)_root.transform).sizeDelta = new Vector2(560f, 110f - y);
    }

    public void Show(bool show)
    {
        if (_root == null) return;
        if (show)
        {
            Fill();
            // VR: bảng nổi giữa tầm nhìn; Web: sát mép phải như bảng phím cũ
            var r = (RectTransform)_root.transform;
            bool vr = UttVrRig.Active;
            r.anchorMin = r.anchorMax = r.pivot = vr ? new Vector2(0.5f, 0.5f) : new Vector2(1f, 0.5f);
            r.anchoredPosition = vr ? Vector2.zero : new Vector2(-28f, 0f);
        }
        _root.SetActive(show);
    }

    void Update()
    {
        if (IsOpen && Time.unscaledTime > _nextRefresh) { _nextRefresh = Time.unscaledTime + 1f; Fill(); }
        if (IsOpen && SceneManager.GetActiveScene().name == "Login") Show(false);
    }
}

/// <summary>
/// MỘT bàn phím ảo dùng chung (Web + VR): bấm nhanh một phím (nút trên Bảng điều khiển) và giữ phím theo nút tay cầm
/// (A = Enter, B = Esc, cần phải = W/S). Các script đọc Keyboard.current nên chỉ được có một thiết bị ảo, tránh giành nhau.
/// </summary>
public static class UttKeyPulse
{
    static Keyboard _kb;
    static readonly HashSet<Key> _held = new HashSet<Key>();
    static readonly HashSet<Key> _pulse = new HashSet<Key>();
    static Runner _runner;

    static void Ensure()
    {
        if (_kb == null) _kb = InputSystem.AddDevice<Keyboard>("UttVirtualKeys");
        if (_runner == null)
        {
            var go = new GameObject("UttKeyPulse");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }
    }

    static void Flush()
    {
        var all = new HashSet<Key>(_held); all.UnionWith(_pulse);
        var arr = new Key[all.Count]; all.CopyTo(arr);
        InputSystem.QueueStateEvent(_kb, new KeyboardState(arr));
    }

    /// <summary>Bấm nhanh (nhấn rồi nhả sau 2 khung hình).</summary>
    public static void Press(Key k)
    {
        Ensure();
        _pulse.Add(k);
        Flush();
        _runner.release = 2;
    }

    /// <summary>Đặt các phím đang giữ (gọi mỗi khung hình từ UttVrRig); chỉ gửi khi có thay đổi.</summary>
    public static void SetHeld(ICollection<Key> keys)
    {
        if (keys.Count == 0 && _held.Count == 0) return;
        Ensure();
        if (_held.SetEquals(keys)) return;
        _held.Clear(); _held.UnionWith(keys);
        Flush();
    }

    sealed class Runner : MonoBehaviour
    {
        public int release;
        void Update()
        {
            if (release <= 0) return;
            if (--release == 0 && _kb != null) { _pulse.Clear(); Flush(); }
        }
    }
}
