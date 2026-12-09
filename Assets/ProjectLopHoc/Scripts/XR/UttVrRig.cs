using System;
using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;

/// <summary>
/// Lớp VR dùng chung cho mọi scene (Meta Quest 3/3S, OpenXR + XR Interaction Toolkit có sẵn):
/// 1) Mọi giao diện Web dạng Screen Space Overlay tự chuyển thành bảng nổi trong không gian (XRWorldSpaceCanvas),
///    trỏ – bấm bằng tia tay phải (cò phải) như chuột trái.
/// 2) Nút tay cầm được chuyển thành phím ảo, nên toàn bộ logic phím của bản Web dùng lại nguyên vẹn
///    (Web và VR chung logic, chỉ khác cách nhập): A = Enter (nút chính), B = Esc (đóng/quay lại),
///    cần phải đẩy lên/kéo xuống = W/S (lái tàu, bay trong BIM).
/// 3) Nút ☰ tay trái mở MENU NỔI theo từng scene (bảng nhiệm vụ, bản đồ, chụp ảnh, giơ tay, trình chiếu…).
/// Giữ nguyên các nút đang dùng: cần trái đi lại, cần phải quay, cò phải trỏ/bấm, Y = menu chuyển khu vực, X = nhảy / bảng tài sản (BIM).
/// Không chạy trên bản Web và khi không đeo kính.
/// </summary>
public sealed class UttVrRig : MonoBehaviour
{
    public static bool Active => !UttWebPresentation.Active && (XRSettings.isDeviceActive || EditorVrPreview);

    // Chỉ trong Editor: công cụ chụp ảnh UI (UttUiShots) giả lập đang đeo kính để xem trước bảng nổi.
#if UNITY_EDITOR
    static bool EditorVrPreview => UnityEditor.SessionState.GetBool("UttUiShots.vr", false);
#else
    const bool EditorVrPreview = false;
#endif
    static UttVrRig _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (UttWebPresentation.Active || _instance != null) return;
        // Kính qua Link: cửa sổ Unity thường không được chọn khi đang đeo kính → vẫn nhận tay cầm
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        var go = new GameObject("UTT VR Rig (chung)");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<UttVrRig>();
    }

    // ------------------------------------------------------------ phím ảo
    readonly HashSet<Key> _down = new HashSet<Key>();
    UnityEngine.XR.InputDevice _left, _right;
    bool _menuPrev, _ctlPrev;

    /// <summary>Bấm nhanh một phím (một khung hình) – dùng cho nút trên menu nổi.</summary>
    public static void Pulse(Key k) => UttKeyPulse.Press(k); // một bàn phím ảo dùng chung

    static bool Btn(UnityEngine.XR.InputDevice d, InputFeatureUsage<bool> u) => d.isValid && d.TryGetFeatureValue(u, out bool v) && v;

    void Update()
    {
        if (!Active) { if (_menu != null && _menu.activeSelf) _menu.SetActive(false); return; }
        if (!_left.isValid) _left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        if (!_right.isValid) _right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

        // Menu nổi: nút ☰ tay trái
        // Y (hoặc ☰) tay trái: MENU TỔNG (cá nhân, chuyển khu vực, cài đặt) – bấm lại để đóng
        bool menu = Btn(_left, UnityEngine.XR.CommonUsages.menuButton) || Btn(_left, UnityEngine.XR.CommonUsages.secondaryButton);
        if (menu && !_menuPrev)
        {
            if (UttActionPanel.IsOpen) UttActionPanel.Close();
            UttProfilePanel.Toggle(); // menu tổng dùng chung bản Web (menu E)
        }
        _menuPrev = menu;

        // B tay phải: BẢNG ĐIỀU KHIỂN (các nút chức năng của scene) – bấm lại để đóng; đang mở bảng khác thì đóng bảng đó trước
        bool ctl = Btn(_right, UnityEngine.XR.CommonUsages.secondaryButton);
        if (ctl && !_ctlPrev)
        {
            if (UttActionPanel.IsOpen) UttActionPanel.Close();
            else if (OtherPanelOpen()) UttKeyPulse.Press(Key.Escape);
            else UttActionPanel.Toggle();
        }
        _ctlPrev = ctl;

        // Nút → phím
        var keys = new List<Key>();
        // A, B không gán nữa: bấm nút trên bảng bằng tia + cò; đóng / mở bảng bằng Y
        if (_right.isValid && _right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 rs) && Mathf.Abs(rs.x) < 0.5f)
        {
            if (rs.y > 0.7f) keys.Add(Key.W);
            else if (rs.y < -0.7f) keys.Add(Key.S);
        }
        UttKeyPulse.SetHeld(keys); // giữ phím theo nút tay cầm (cùng bàn phím ảo với Bảng điều khiển)

        EnsureSharedPanels();
        UpdateLoading();
        ConvertCanvases();
        if (_menu != null && _menu.activeSelf) KeepMenuInView();
    }


    /// <summary>Có bảng nào (ngoài Bảng điều khiển) đang mở – để Y đóng nó.</summary>
    static bool OtherPanelOpen() =>
        (UttOverlay.BlocksGameplay && !UttProfilePanel.IsOpen) || RailPracticeManager.UiOpen || TrainInfoPopupUI.IsOpen || SceneQuickMenu.IsOpen;

    // ------------------------------------------------------------ màn chờ khi chuyển khu vực (VR)
    Canvas _loadingCanvas;
    TextMeshProUGUI _loadingText;
    AsyncOperation _loadingOp;
    string _loadingTitle;
    float _loadingSince, _loadingHideAt;

    /// <summary>Màn chờ nổi trước mắt khi chuyển khu vực trên kính (che tối tầm nhìn, tên khu vực, % tải). Gọi từ UttLoadingScreen.Begin.</summary>
    public static void ShowLoading(string title)
    {
        if (_instance == null || !Active) return;
        _instance._loadingTitle = title; _instance._loadingSince = Time.unscaledTime; _instance._loadingHideAt = 0f; _instance._loadingOp = null;
        _instance.BuildLoading();
        _instance._loadingCanvas.gameObject.SetActive(true);
        _instance.UpdateLoading();
    }

    public static void TrackLoading(AsyncOperation op) { if (_instance != null) _instance._loadingOp = op; }

    void BuildLoading()
    {
        if (_loadingCanvas != null) return;
        var go = new GameObject("VR Man Cho", typeof(RectTransform), typeof(Canvas));
        DontDestroyOnLoad(go);
        _loadingCanvas = go.GetComponent<Canvas>(); _loadingCanvas.renderMode = RenderMode.WorldSpace; _loadingCanvas.sortingOrder = 7000;
        var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(3000f, 2000f); rt.localScale = Vector3.one * 0.001f;
        var bg = new GameObject("Toi", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(rt, false);
        var brt = (RectTransform)bg.transform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.12f, 0.97f);
        _loadingText = NewText(rt, 64, new Vector2(0f, -760f), new Vector2(2400f, 480f));
        _loadingText.alignment = TextAlignmentOptions.Center;
        KeepOnTop(go);
        go.SetActive(false);
        SceneManager.sceneLoaded += (_, __) => { if (_loadingCanvas != null && _loadingCanvas.gameObject.activeSelf) _loadingHideAt = Time.unscaledTime + 1.2f; };
    }

    void UpdateLoading()
    {
        if (_loadingCanvas == null || !_loadingCanvas.gameObject.activeSelf) return;
        float now = Time.unscaledTime;
        if (_loadingHideAt > 0f && now >= _loadingHideAt || now - _loadingSince > 60f) { _loadingCanvas.gameObject.SetActive(false); return; }
        var cam = Camera.main;
        if (cam != null)
        {
            _loadingCanvas.transform.SetPositionAndRotation(cam.transform.position + cam.transform.forward * 0.6f, Quaternion.LookRotation(cam.transform.forward, Vector3.up));
            _loadingCanvas.worldCamera = cam;
        }
        int pct = _loadingOp != null ? Mathf.RoundToInt(Mathf.Clamp01(_loadingOp.progress / 0.9f) * 100f) : -1;
        string dots = new string('.', 1 + (int)(now * 2f) % 3);
        _loadingText.text = $"<size=40><color=#B8B8D8>Đang chuyển tới</color></size>\n<b>{_loadingTitle}</b>\n<size=44><color=#FFB347>{(pct >= 0 ? pct + "%" : "Đang tải")}{dots}</color></size>";
    }

    // ------------------------------------------------------------ các bảng dùng chung với bản Web
    GameObject _panels;

    /// <summary>
    /// Bản Web tạo các bảng dùng chung trong UttWebView.Init (chỉ WebGL). Khi đeo kính, tạo đúng các bảng đó
    /// (menu E: cá nhân / khu vực / cài đặt, bản đồ M, chat T, bảng lớp học L, trình chiếu, quiz trực tiếp) –
    /// cùng một mã, cùng dữ liệu; ConvertCanvases biến chúng thành bảng nổi, phím mở bảng bấm từ menu ☰.
    /// </summary>
    void EnsureSharedPanels()
    {
        if (_panels != null || UttWebPresentation.Active) return;
        _panels = new GameObject("UTT VR Panels (dùng chung bản Web)");
        DontDestroyOnLoad(_panels);
        _panels.AddComponent<UttProfilePanel>();
        _panels.AddComponent<UttMinimap>();
        _panels.AddComponent<UttChat>();
        _panels.AddComponent<UttPresenter>();
        _panels.AddComponent<UttClassPanel>();
        _panels.AddComponent<UttQuizLive>();
        _panels.AddComponent<UttActionPanel>(); // bảng điều khiển chung (thay menu ☰ riêng và menu Y cũ)
    }

    // ------------------------------------------------------------ giao diện Web → bảng nổi
    float _nextScan;

    // ------------------------------------------------------------ giao diện luôn nằm trên cảnh 3D
    readonly List<Canvas> _converted = new List<Canvas>();
    readonly Dictionary<Material, Material> _onTop = new Dictionary<Material, Material>();
    readonly HashSet<int> _done = new HashSet<int>();
    static readonly int ZTestId = Shader.PropertyToID("unity_GUIZTestMode");

    static Shader _uiTop, _tmpTop, _tmpMobileTop;
    static Shader LoadTop(ref Shader cache, string res, string name)
    {
        if (cache != null) return cache;
        if (res.EndsWith(".mat")) { var mat = Resources.Load<Material>(res.Substring(0, res.Length - 4)); if (mat != null) cache = mat.shader; }
        else cache = Resources.Load<Shader>(res);
        if (cache == null) cache = Shader.Find(name);
        return cache;
    }

    /// <summary>Bản sao material dùng shader ZTest Always viết cứng (UI thường → UTT/UI On Top; chữ TMP → TMP Overlay).
    /// Trước đây đặt unity_GUIZTestMode qua material nhưng shader không khai báo thuộc tính này nên không có tác dụng.</summary>
    Material OnTop(Material m)
    {
        if (m == null || m.shader == null) return m;
        if (_onTop.TryGetValue(m, out var o)) return o;
        string sn = m.shader.name; Shader top = null;
        if (sn.Contains("Overlay") || sn == "UTT/UI On Top") { _onTop[m] = m; return m; }
        if (sn.StartsWith("TextMeshPro/"))
            top = sn.Contains("Mobile") || sn.Contains("Bitmap") ? LoadTop(ref _tmpMobileTop, "UttTmpMobileOverlay.mat", "TextMeshPro/Mobile/Distance Field Overlay")
                                                                 : LoadTop(ref _tmpTop, "UttTmpOverlay.mat", "TextMeshPro/Distance Field Overlay");
        else if (sn == "UI/Default") top = LoadTop(ref _uiTop, "UttUiOnTop", "UTT/UI On Top");
        if (top == null || sn.Contains("Bitmap")) { _onTop[m] = m; return m; }
        o = new Material(m) { name = m.name + " (VR trên cùng)", shader = top };
        o.renderQueue = 3100;
        _onTop[m] = o; _onTop[o] = o;
        return o;
    }

    /// <summary>Bảng nổi không bị người, cột, tường… ở gần che: vẽ giao diện với ZTest Always.</summary>
    void KeepOnTop(GameObject root)
    {
        foreach (var g in root.GetComponentsInChildren<Graphic>(true))
        {
            // Bản VR không nhập / xuất Excel (không có hộp chọn tệp trong kính): ẩn 2 nút này
            if (g is TMP_Text et && (et.text == "Nhập Excel" || et.text == "Xuất Excel"))
            {
                var btn = et.GetComponentInParent<Button>(true);
                if (btn != null && btn.gameObject.activeSelf) btn.gameObject.SetActive(false);
            }
            if (!_done.Add(g.GetInstanceID())) continue;
            if (g is TMP_Text t)
            {
                var m = OnTop(t.fontSharedMaterial);
                if (m != null && m != t.fontSharedMaterial) t.fontSharedMaterial = m;
            }
            else
            {
                var m = OnTop(g.material != null ? g.material : Graphic.defaultGraphicMaterial);
                if (m != null && m != g.material) g.material = m;
            }
        }
    }

    void ConvertCanvases()
    {
        if (Time.unscaledTime < _nextScan) return;
        _nextScan = Time.unscaledTime + 0.5f;
        _converted.RemoveAll(x => x == null);
        foreach (var cv in _converted) KeepOnTop(cv.gameObject);   // bảng dựng thêm phần tử sau khi mở cũng được xử lý
        if (_menu != null) KeepOnTop(_menu);
        if (_loadingCanvas != null) KeepOnTop(_loadingCanvas.gameObject);
        if (FindFirstObjectByType<XROrigin>() == null) return;
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            // The credit anchors itself at the edge of the view, independently of floating menus.
            if (c.TryGetComponent<UttCreditWatermark>(out _))
            {
                if (c.renderMode == RenderMode.WorldSpace && !_converted.Contains(c)) _converted.Add(c);
                continue;
            }
            // menu chuyển khu vực (nút Y) vốn là bảng nổi: cũng cho nằm trên cùng
            if (c.name == "Scene Selector Canvas" && !_converted.Contains(c)) { _converted.Add(c); continue; }
            // bảng nổi có sẵn trong scene (XRWorldSpaceCanvas / XRRigFollowPanel – vd. Yên Tử, Showroom): cũng cho nằm trên cùng, không bị tàu che
            if (c.isRootCanvas && c.renderMode == RenderMode.WorldSpace && (c.GetComponent<XRWorldSpaceCanvas>() != null || c.GetComponent<XRRigFollowPanel>() != null))
            { if (!_converted.Contains(c)) _converted.Add(c); continue; }
            // Overlay hoặc Screen Space – Camera (camera màn hình bị tắt khi đeo kính, vd. bảng BIM) → bảng nổi
            if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace || c == _loadingCanvas) continue;
            if (c.GetComponent<XRWorldSpaceCanvas>() != null) continue;
            var rt = (RectTransform)c.transform;
            var scaler = c.GetComponent<CanvasScaler>();
            Vector2 size = scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize ? scaler.referenceResolution : new Vector2(1920f, 1080f);
            if (scaler != null) { scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.scaleFactor = 1f; }
            c.renderMode = RenderMode.WorldSpace;
            rt.sizeDelta = size;
            rt.pivot = new Vector2(0.5f, 0.5f);
            var ws = c.gameObject.AddComponent<XRWorldSpaceCanvas>();
ws.WorldScale = Mathf.Min(0.0012f, 2.3f / Mathf.Max(1f, size.x)); // to hơn ~40%: 1920 px ≈ 2,3 m ở 1,5 m (chữ 18 px ≈ 2 cm); bảng rộng hơn thu lại
            _converted.Add(c);
        }
    }

    // ------------------------------------------------------------ menu nổi theo scene
    GameObject _menu;
    RectTransform _menuList;
    TextMeshProUGUI _menuTitle;
    readonly List<GameObject> _menuButtons = new List<GameObject>();

    struct Item { public string label; public Action act; public Item(string l, Action a) { label = l; act = a; } }

    static List<Item> ItemsForScene()
    {
        var list = new List<Item>();
        string s = SceneManager.GetActiveScene().name;
        switch (s)
        {
            case "ThucHanhBaoTri":
                list.Add(new Item("Bảng nhiệm vụ (bài, hồ sơ, nộp)", () => Pulse(Key.N)));
                list.Add(new Item("Chụp ảnh tổng thể", () => Pulse(Key.P)));
                list.Add(new Item("Xoay cấu kiện đang cầm 90°", () => Pulse(Key.R)));
                list.Add(new Item("Hồ sơ khảo sát", () => RailPracticeManager.Instance?.OpenDossier()));
                break;
            case "Classroom":
                list.Add(new Item("Bảng lớp học (bài giảng, quiz)", () => Pulse(Key.L)));
                list.Add(new Item("Giơ tay / hạ tay", () => Pulse(Key.G)));
                list.Add(new Item("Phóng to bảng chiếu", () => Pulse(Key.Z)));
                list.Add(new Item("Giảng viên: bắt đầu / dừng trình chiếu", () => Pulse(Key.P)));
                list.Add(new Item("Slide sau", () => Pulse(Key.PageDown)));
                list.Add(new Item("Slide trước", () => Pulse(Key.PageUp)));
                break;
            case "YenTuHaLongXanh":
            case "Showroom":
            case "YenTuHaLongXanh_SaBan":
                list.Add(new Item("Dừng tàu khẩn cấp", () => Pulse(Key.Space)));
                list.Add(new Item("Về góc nhìn tàu ban đầu", () => Pulse(Key.Home)));
                break;
            case "QuanLyVongDoiTaiSan":
                list.Add(new Item("Bảng tài sản (bật / tắt)", () => Pulse(Key.F2)));
                list.Add(new Item("Phóng tới cấu kiện đang chọn", () => Pulse(Key.F)));
                break;
        }
        list.Add(new Item("Bản đồ", () => Pulse(Key.M)));
        list.Add(new Item("Chat", () => Pulse(Key.T)));
        list.Add(new Item("Menu: cá nhân, khu vực, cài đặt", () => Pulse(Key.E)));
        list.Add(new Item("Đồ hoạ: " + UttRenderProfile.LevelName + " (bấm để đổi)", () => UttRenderProfile.Cycle()));
        return list;
    }

    void ToggleMenu()
    {
        if (_menu == null) BuildMenu();
        bool show = !_menu.activeSelf;
        if (show) { FillMenu(); PlaceMenu(); KeepOnTop(_menu); }
        _menu.SetActive(show);
    }

    void BuildMenu()
    {
        _menu = new GameObject("VR Menu Noi", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(_menu);
        var c = _menu.GetComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace; c.sortingOrder = 6000;
        var rt = (RectTransform)_menu.transform; rt.sizeDelta = new Vector2(640f, 820f); rt.localScale = Vector3.one * 0.0011f;
        _menu.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
        var bg = new GameObject("Nen", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(rt, false);
        var brt = (RectTransform)bg.transform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
        UttGlass.Panel(bg.GetComponent<Image>());
        _menuTitle = NewText(rt, 30, new Vector2(0, -20), new Vector2(600, 90));
        var list = new GameObject("DanhSach", typeof(RectTransform));
        list.transform.SetParent(rt, false);
        _menuList = (RectTransform)list.transform;
        _menuList.anchorMin = _menuList.anchorMax = _menuList.pivot = new Vector2(0.5f, 1f);
        _menuList.anchoredPosition = new Vector2(0, -120); _menuList.sizeDelta = new Vector2(600, 680);
        _menu.SetActive(false);
    }

    TextMeshProUGUI NewText(RectTransform parent, float size, Vector2 pos, Vector2 dim)
    {
        var go = new GameObject("Chu", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = pos; r.sizeDelta = dim;
        var t = go.AddComponent<TextMeshProUGUI>();
        if (UttGlass.Font != null) t.font = UttGlass.Font;
        t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.color = Color.white; t.raycastTarget = false; t.richText = true;
        return t;
    }

    void FillMenu()
    {
        foreach (var b in _menuButtons) Destroy(b);
        _menuButtons.Clear();
        _menuTitle.text = "<b>Menu</b>\n<size=20><color=#B8B8D8>Cò phải: chọn · B: đóng · Y: chuyển khu vực</color></size>";
        float y = 0f;
        foreach (var it in ItemsForScene())
        {
            var item = it;
            var go = new GameObject("Nut", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_menuList, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0, y); r.sizeDelta = new Vector2(580, 72);
            var b = go.GetComponent<Button>(); b.targetGraphic = go.GetComponent<Image>();
            b.onClick.AddListener(() => { _menu.SetActive(false); item.act?.Invoke(); });
            UttGlass.GlassButton(b);
            var t = NewText(r, 24, new Vector2(0, -8), new Vector2(560, 56));
            t.text = item.label;
            _menuButtons.Add(go);
            y -= 82f;
        }
    }

    void PlaceMenu()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 f = cam.transform.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
        _menu.transform.position = cam.transform.position + f * 0.75f + Vector3.down * 0.12f;
        _menu.transform.rotation = Quaternion.LookRotation(f, Vector3.up);
        _menu.GetComponent<Canvas>().worldCamera = cam;
    }

    void KeepMenuInView()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 to = _menu.transform.position - cam.transform.position;
        if (to.magnitude > 1.6f || Vector3.Angle(cam.transform.forward, to) > 70f) PlaceMenu(); // đi xa / quay đi: đưa menu lại trước mặt
    }
}
