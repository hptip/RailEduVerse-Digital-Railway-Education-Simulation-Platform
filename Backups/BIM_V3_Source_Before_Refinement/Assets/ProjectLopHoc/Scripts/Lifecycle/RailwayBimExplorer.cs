using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.Profiling;
using UnityEngine.UI;

// Web presentation of the existing dashboard; Android retains its serialized world-space layout.
sealed class RailwayBimExplorer
{
    public const string Empty = "Vui lòng chọn một cấu kiện trong tab Danh sách hoặc trên mô hình 3D.";
    const float PanelWidth = .38f;
    float panelWidth = PanelWidth;
    static readonly Color Background = new Color32(20, 28, 37, 255);
    static readonly Color Surface = new Color32(32, 44, 57, 255);
    static readonly Color Muted = new Color32(145, 165, 184, 255);

    readonly RailwayBimDashboard ui;
    readonly RectTransform panel, list, details, fields, breadcrumb, tools, cameraGuide;
    readonly TMP_Text count, hint, empty, selectedCaption, modelLabel;
    readonly Button expandPanel;
    bool collapsed;
    readonly RailwayBimTree tree;
    float searchAt = float.PositiveInfinity;
    bool fromTree;
    string lastSelection;
    Vector2 oldSize;
    ProfilerRecorder gcAllocations, canvasBatch;
    float nextSample;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void UttBimExplorerFillBrowser(int enabled);
#endif
    public static void FillBrowser(bool active)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        UttBimExplorerFillBrowser(active ? 1 : 0);
#endif
    }

    public RailwayBimExplorer(RailwayBimDashboard ui, Action<string, bool> select)
    {
        this.ui = ui;
        var canvas = ui.GetComponent<RailwayBimVrPresentation>().dashboardCanvas;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0;
        }
        var previousLayout = ui.leftNav.transform.parent.gameObject;
        panel = Rect("BIM Explorer", canvas.transform);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = new Vector2(PanelWidth, 1);
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        var background = panel.gameObject.AddComponent<Image>();
        background.color = Background;
        background.raycastTarget = true;

        var header = Rect("Header", panel);
        Top(header, 0, 65);
        Decoration("Header background", header, Surface);
        var name = Text("Heading", header, ui.itemTemplate, 20);
        Top(name.rectTransform, 8, 26, 15, 208);
        name.text = "Quản lý vòng đời tài sản BIM";
        name.fontStyle = FontStyles.Bold;
        var subtitle = Text("Zone", header, ui.itemTemplate, 14);
        Top(subtitle.rectTransform, 35, 20, 15, 208);
        subtitle.color = Muted;
        subtitle.text = "Tuyến Yên Tử – Hạ Long Xanh";
        HeaderButton(ui.importButton, header, 108, "Nhập Excel");
        HeaderButton(ui.exportButton, header, 10, "Xuất Excel");

        var tabs = Rect("Explorer Tabs", panel);
        Top(tabs, 74, 43, 10, 10);
        ButtonRow(tabs, ui.tabs, new[] { "Danh sách", "Thông số", "Vòng đời" });
        var navigation = Rect("BIM Workbench", panel);
        Top(navigation, 121, 34, 10, 10);
        var overview = NavButton(navigation, ShowOverview);
        var work = NavButton(navigation, () => ui.Workbench.Open());
        var quick = NavButton(navigation, ShowSelectionTools);
        var guideButton = NavButton(navigation, ShowGuided);
        var syncButton = NavButton(navigation, ShowSync);
        var collapse = NavButton(navigation, () => SetCollapsed(true));
        ButtonRow(navigation, new[] { overview, work, quick, guideButton, syncButton, collapse },
            new[] { "Tổng quan", "Công việc", "Tài sản", "Hướng dẫn", "Đồng bộ", "Thu gọn" });
        expandPanel = NavButton((RectTransform)canvas.transform, () => SetCollapsed(false));
        Top((RectTransform)expandPanel.transform, 10, 36, 10, 0, 135);
        Label(expandPanel, "Mở panel BIM", 17);
        ColorButton(expandPanel, false);
        expandPanel.gameObject.SetActive(false);

        list = Rect("Danh sách", panel);
        Fill(list, 10, 160, 10, 105);
        ui.search.transform.SetParent(list, false);
        Top((RectTransform)ui.search.transform, 0, 42, 0, 128);
        ui.search.textComponent.fontSize = 17;
        if (ui.search.placeholder is TMP_Text placeholder)
        {
            placeholder.fontSize = 17;
            placeholder.text = "Tìm theo tên, mã hoặc “hồ sơ mẫu”…";
        }
        count = Text("Tree count", list, ui.itemTemplate, 13);
        count.color = Muted;
        Top(count.rectTransform, 43, 27, 5);
        var treeScroll = ui.listContent.GetComponentInParent<ScrollRect>(true);
        treeScroll.transform.SetParent(list, false);
        Fill((RectTransform)treeScroll.transform, 0, 71);
        ConfigureTreeScroll(treeScroll);
        var profileFilter = UnityEngine.Object.Instantiate(ui.itemTemplate, list);
        profileFilter.name = "BIM Profile Filter";
        profileFilter.gameObject.SetActive(true);
        var filterRect = (RectTransform)profileFilter.transform;
        filterRect.anchorMin = filterRect.anchorMax = Vector2.one;
        filterRect.pivot = Vector2.one;
        filterRect.anchoredPosition = Vector2.zero;
        filterRect.sizeDelta = new Vector2(120, 42);

        details = Rect("Hồ sơ cấu kiện", panel);
        Fill(details, 10, 160, 10, 105);
        var crumb = ui.breadcrumb;
        crumb.transform.SetParent(details, false);
        breadcrumb = crumb.rectTransform;
        Top(breadcrumb, 0, 40, 5, 5);
        crumb.fontSize = 14;
        crumb.color = Muted;
        crumb.textWrappingMode = TextWrappingModes.Normal;
        crumb.raycastTarget = true;
        var crumbButton = crumb.gameObject.AddComponent<Button>();
        crumbButton.targetGraphic = crumb;
        crumbButton.transition = Selectable.Transition.None;
        crumbButton.onClick.AddListener(ShowBreadcrumb);
        crumb.overflowMode = TextOverflowModes.Ellipsis;

        ui.title.transform.SetParent(details, false);
        Top(ui.title.rectTransform, 42, 48, 5, 5);
        ui.title.fontSize = 21;
        ui.title.alignment = TextAlignmentOptions.MidlineLeft;
        ui.title.overflowMode = TextOverflowModes.Ellipsis;

        var stages = ui.lifecycleNavigation;
        stages.SetParent(details, false);
        Top(stages, 92, 38);
        ButtonRow(stages, ui.stageButtons, null);
        var stageViews = (RectTransform)ui.stageProfileButton.transform.parent;
        stageViews.SetParent(details, false);
        Top(stageViews, 135, 33);
        ButtonRow(stageViews, new[] { ui.stageProfileButton, ui.stageRecordsButton, ui.stageHistoryButton },
            new[] { "Hồ sơ", "Kiểm tra", "Nhật ký" });

        var infoScroll = ui.fieldsContent.GetComponentInParent<ScrollRect>(true);
        fields = (RectTransform)infoScroll.transform;
        fields.SetParent(details, false);
        Fill(fields, 0, 92, 0, 37);
        empty = Text("Empty selection", details, ui.itemTemplate, 19);
        empty.textWrappingMode = TextWrappingModes.Normal;
        Top(empty.rectTransform, 9, 80, 12, 10);
        empty.text = Empty;

        var actions = Rect("Hồ sơ · thao tác", details);
        Bottom(actions, 0, 33);
        var history = (RectTransform)ui.historyPreviousButton.transform.parent;
        history.SetParent(actions, false);
        Fill(history);
        ButtonRow(history, new[] { ui.historyPreviousButton, ui.historyNextButton }, new[] { "Mới hơn", "Cũ hơn" });
        foreach (var button in new[] { ui.saveButton, ui.addInspectionButton, ui.addMaintenanceButton })
        {
            button.transform.SetParent(actions, false);
            Fill((RectTransform)button.transform, 0, 0, 0, 0);
            ColorButton(button, false);
        }

        selectedCaption = Text("Selection", panel, ui.itemTemplate, 15);
        Bottom(selectedCaption.rectTransform, 80, 23, 14, 10);
        selectedCaption.overflowMode = TextOverflowModes.Ellipsis;
        tools = Rect("Lệnh", panel);
        Bottom(tools, 48, 29, 10, 10);
        if (ui.focusButton == null)
        {
            ui.focusButton = UnityEngine.Object.Instantiate(ui.itemTemplate, tools);
            ui.focusButton.gameObject.name = "FocusSelection";
            ui.focusButton.gameObject.SetActive(true);
        }
        var extendedTools = NavButton(tools, ShowViewTools);
        ButtonRow(tools, new[] { ui.detailButton, ui.backButton, ui.focusButton, ui.hideButton, ui.resetButton, extendedTools },
            new[] { "Tách", "Mặt cắt", "Định vị", "Cô lập", "X-ray", "3D +" });
        ui.status.transform.SetParent(panel, false);
        Bottom(ui.status.rectTransform, 2, 43, 13, 130);
        ui.status.fontSize = 13;
        ui.status.overflowMode = TextOverflowModes.Ellipsis;
        ui.status.textWrappingMode = TextWrappingModes.Normal;
        HeaderButton(ui.applyButton, panel, 10, "Xác nhận nhập");
        var apply = (RectTransform)ui.applyButton.transform;
        apply.anchorMin = apply.anchorMax = new Vector2(1, 0);
        apply.pivot = new Vector2(1, 0);
        apply.anchoredPosition = new Vector2(-10, 2);
        apply.sizeDelta = new Vector2(114, 24);

        hint = Text("Tooltip", panel, ui.itemTemplate, 14);
        hint.color = Color.white;
        hint.fontStyle = FontStyles.Bold;
        hint.textWrappingMode = TextWrappingModes.Normal;
        hint.rectTransform.SetAsLastSibling();
        Top(hint.rectTransform, 158, 43, 10, 10);
        var tooltipBackground = Decoration("Backplate", hint.transform, Surface);
        // Keep the text as the last graphic so the backplate is rendered below it.
        tooltipBackground.transform.SetParent(panel, false);
        tooltipBackground.transform.SetSiblingIndex(hint.transform.GetSiblingIndex());
        Top(tooltipBackground.rectTransform, 158, 43, 10, 10);
        var tooltipPlate = tooltipBackground.gameObject.AddComponent<RailwayBimTooltipPlate>();
        tooltipPlate.Target = hint;
        hint.gameObject.SetActive(false);
        for (var i = 0; i < ui.stageButtons.Length; i++)
        {
            string stage = RailwayBimStages.All[i].name;
            Label(ui.stageButtons[i], (i + 1).ToString(), 18);
            var tip = ui.stageButtons[i].gameObject.AddComponent<RailwayBimTooltip>();
            tip.Target = hint;
            tip.Hint = stage;
        }

        cameraGuide = Rect("Thao tác mô hình", canvas.transform);
        cameraGuide.anchorMin = cameraGuide.anchorMax = Vector2.one;
        cameraGuide.pivot = Vector2.one;
        cameraGuide.anchoredPosition = new Vector2(-16, -14);
        cameraGuide.sizeDelta = new Vector2(286, 48);
        Decoration("Camera guide background", cameraGuide, new Color32(14, 29, 45, 225));
        var guide = Text("Mouse help", cameraGuide, ui.itemTemplate, 13);
        Fill(guide.rectTransform, 10, 2, 8, 2);
        guide.textWrappingMode = TextWrappingModes.Normal;
        guide.text = "Kéo trái: xoay   ·   Kéo phải: dịch\nCuộn: zoom   ·   F: định vị   ·   Esc: bỏ chọn";
        modelLabel = Text("Chú thích cấu kiện", canvas.transform, ui.itemTemplate, 18);
        modelLabel.alignment = TextAlignmentOptions.Midline;
        modelLabel.fontStyle = FontStyles.Bold;
        modelLabel.richText = false;
        modelLabel.rectTransform.sizeDelta = new Vector2(270, 34);
        modelLabel.gameObject.SetActive(false);

        previousLayout.SetActive(false);
        tree = new RailwayBimTree(treeScroll, ui.itemTemplate, count, hint, (id, focus) =>
        {
            fromTree = true;
            try { select(id, focus); }
            finally { fromTree = false; }
        }, scope =>
        {
            fromTree = true;
            try { ui.controller.SelectGroup(scope); }
            finally { fromTree = false; }
        });
        Label(profileFilter, "Tất cả", 14);
        ColorButton(profileFilter, false);
        profileFilter.onClick.RemoveAllListeners();
        profileFilter.onClick.AddListener(() =>
        {
            tree.CycleFilter();
            var text = tree.FilterLabel;
            Label(profileFilter, text, 14);
            ColorButton(profileFilter, text != "Tất cả");
            Audit("ProfileFilter," + text + "," + tree.VisibleCount);
        });
        tree.CloseSearch += () => ui.search.SetTextWithoutNotify("");
        ui.search.onValueChanged.AddListener(_ => searchAt = Time.unscaledTime + .16f);
        Show("General", null);
        if (Auditing)
        {
            gcAllocations = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            canvasBatch = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Canvas.BuildBatch");
        }
        FillBrowser(true);
        UpdateViewport();
    }

    static void ConfigureTreeScroll(ScrollRect scroll)
    {
        var content = scroll.content;
        foreach (var child in content.GetComponents<LayoutGroup>()) child.enabled = false;
        if (content.TryGetComponent<ContentSizeFitter>(out var fitter)) fitter.enabled = false;
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(.5f, 1);
        content.anchoredPosition = Vector2.zero;
        content.localScale = Vector3.one;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
    }

    Button NavButton(RectTransform parent, Action action)
    {
        var button = UnityEngine.Object.Instantiate(ui.itemTemplate, parent, false);
        button.gameObject.SetActive(true);
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() =>
        {
            try { action(); } catch (Exception error) { ui.SetStatus(error.Message); }
        });
        return button;
    }

    void SetCollapsed(bool value)
    {
        collapsed = value;
        panel.gameObject.SetActive(!value);
        expandPanel.gameObject.SetActive(value);
        UpdateViewport();
    }

    void ShowBreadcrumb()
    {
        string id = ui.controller.GroupSelection?.Key ?? ui.SelectedElement;
        ui.Workbench.OpenPage("Đường dẫn cấu kiện", view =>
        {
            foreach (var entry in tree.Breadcrumb(id))
                view.Action(entry.Label, () =>
                {
                    if (entry.IsElement) ui.controller.Locate(entry.Id);
                    else tree.RestoreGroup(entry.Id);
                    view.Hide();
                });
        });
    }

    readonly HashSet<string> pinned = new(StringComparer.Ordinal);
    readonly List<string> recents = new();
    BimV3Guided guided;
    BimV3SyncService sync;
    bool annotations;
    Vector3? annotationPoint;

    void UpdateAnnotation()
    {
        var camera = ui.controller.cameraController.GetComponent<Camera>();
        if (!annotations || !annotationPoint.HasValue || modelLabel == null || camera == null)
        { if (modelLabel != null) modelLabel.gameObject.SetActive(false); return; }
        var screen = camera.WorldToScreenPoint(annotationPoint.Value);
        bool visible = screen.z > 0 && camera.pixelRect.Contains(screen);
        modelLabel.gameObject.SetActive(visible);
        if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(
            (RectTransform)modelLabel.transform.parent, screen, null, out var anchor))
            modelLabel.rectTransform.anchoredPosition = anchor + new Vector2(0, 25);
    }

    void SetAnnotation(string id)
    {
        annotationPoint = null;
        if (!annotations || id == null || !ui.controller.TryAnnotationPoint(out var point))
        { modelLabel.gameObject.SetActive(false); return; }
        annotationPoint = point;
        modelLabel.text = tree.Label(id);
    }

    void ShowSync()
    {
        if (!ui.controller.Ready) { ui.SetStatus("Đang nạp danh mục BIM."); return; }
        var view = ui.Workbench;
        if (view.Workspace != BimV3Operations.Official)
        { view.Report("Dữ liệu thực hành được lưu riêng trên thiết bị."); return; }
        sync ??= new BimV3SyncService(ui.controller.Operations);
        view.OpenPage("Đồng bộ hồ sơ BIM", panel =>
        {
            var store = panel.Store;
            var owner = UttSession.HasToken && !UttSession.Offline && DataBridge.Instance != null &&
                !DataBridge.Instance.Offline ? UttSession.UserId : 0;
            panel.Label(owner > 0 ? "Phiên online · " + UttSession.Username : "Ngoại tuyến");
            panel.Label(sync.Status);
            panel.Label($"Chờ đồng bộ tài khoản này · {store.Pending(owner)}");
            panel.Label($"Bản ghi cục bộ chưa gắn tài khoản · {store.LocalPending}");
            if (owner <= 0) return;
            if (store.LocalPending > 0)
                panel.Action("Xem lại trước khi gắn hàng đợi cục bộ", () => panel.OpenPage("Gắn thay đổi ngoại tuyến", confirmation =>
                {
                    confirmation.Label("Chỉ xác nhận nếu toàn bộ bản ghi ngoại tuyến của thiết bị thuộc tài khoản " + UttSession.Username + ".");
                    confirmation.Action("Quay lại", ShowSync);
                    confirmation.Action("Gắn cho tài khoản đang đăng nhập", () => { store.AssignLocalQueue(owner); ShowSync(); });
                }));
            if (!sync.Running)
                panel.Action("Đồng bộ ngay / thử lại", () =>
                {
                    panel.Report("Đang đồng bộ. Bản ghi cục bộ vẫn được lưu.");
                    ui.StartCoroutine(sync.Run(() => { ui.Refresh(); panel.Report(sync.Status); }));
                });
            foreach (var conflict in store.Conflicts(owner))
                panel.Action("Xung đột · " + conflict.OperationId, () => ShowConflict(owner, conflict));
        });
    }

    void ShowConflict(int owner, BimV3Conflict conflict, HashSet<string> preferLocal = null) =>
        ui.Workbench.OpenPage("Đối chiếu xung đột", view =>
    {
        void Version(string label, string json)
        {
            view.Label(label);
            if (string.IsNullOrWhiteSpace(json)) { view.Label("Chưa có phiên bản."); return; }
            var snapshot = JsonUtility.FromJson<BimV3Operations.SyncSnapshot>(json);
            view.Label($"{snapshot.AssetId} · phiên bản {snapshot.Revision} · {BimV3WorkbenchPanel.State(snapshot.State)}");
            var data = snapshot.Data;
            view.Label($"{data.Title}\n{data.Date} · {data.Person} · {data.Condition}\n{data.Notes}\n{data.Result}");
        }
        Version("GỐC", conflict.Baseline);
        Version("CỤC BỘ", conflict.Local);
        Version("MÁY CHỦ", conflict.Remote);
        view.Action("Quay lại", ShowSync);
        if (string.IsNullOrWhiteSpace(conflict.Remote)) return;
        var chosen = preferLocal ?? new HashSet<string>(StringComparer.Ordinal);
        var baseline = string.IsNullOrEmpty(conflict.Baseline) ? null :
            JsonUtility.FromJson<BimV3Operations.SyncSnapshot>(conflict.Baseline).Data;
        var local = JsonUtility.FromJson<BimV3Operations.SyncSnapshot>(conflict.Local).Data;
        var remote = JsonUtility.FromJson<BimV3Operations.SyncSnapshot>(conflict.Remote).Data;
        view.Action("Chọn toàn bộ phiên bản máy chủ", () => { view.Store.Resolve(owner, conflict); ShowSync(); });
        foreach (var field in BimV3ConflictFields.Compare(baseline, local, remote))
        {
            if (field.Local == field.Baseline || field.Remote == field.Baseline) continue;
            string key = field.Field.Name;
            view.Label($"{RailwayBimVietnamese.Text(key)}\nGốc · {field.Baseline}\nCục bộ · {field.Local}\nMáy chủ · {field.Remote}");
            view.Action(chosen.Contains(key) ? "Đã chọn cục bộ · đổi sang máy chủ" : "Đã chọn máy chủ · đổi sang cục bộ", () =>
            {
                if (!chosen.Add(key)) chosen.Remove(key);
                ShowConflict(owner, conflict, chosen);
            });
        }
        view.Action("Lưu hợp nhất theo từng trường", () => { view.Store.Resolve(owner, conflict, chosen); ShowSync(); });
    });

    internal void GuidedSignal(string signal, string id = null)
    {
        if (guided?.Signal(signal, id ?? ui.SelectedElement) == true) ShowProgress();
    }

    void ShowProgress()
    {
        var current = guided.Current;
        var run = guided.Run;
        ui.SetStatus(guided.Complete ? $"{current.Code} · Đã hoàn thành" :
            $"{current.Code} · {run.Step}/{current.Steps.Length} · {current.Steps[run.Step].Instructions}");
    }

    void ShowGuided()
    {
        if (!ui.controller.Ready) { ui.SetStatus("Đang nạp danh mục BIM."); return; }
        var view = ui.Workbench;
        if (guided == null)
        {
            guided = new BimV3Guided(ui.controller.Operations);
            view.Committed += item => { if (guided.Committed(item)) ShowProgress(); };
            view.WorkbookAction += (action, id) => GuidedSignal(action, id);
        }
        view.OpenPage("Hướng dẫn nghiệp vụ", panel =>
        {
            if (guided.Current is { } current)
            {
                var run = guided.Run;
                panel.Label($"{current.Code} · {current.Name} · {current.Role}");
                panel.Label($"{run.Step}/{current.Steps.Length} bước · {run.AssetId}");
                for (int i = 0; i < current.Steps.Length; i++)
                    panel.Label($"{(i < run.Step ? "✓" : i == run.Step ? "→" : "•")} {i + 1}. {current.Steps[i].Instructions}");
                panel.Group(() =>
                {
                    panel.Action("Gợi ý", () => panel.Report(guided.Complete ? "Đã hoàn thành kịch bản." : current.Steps[run.Step].Instructions));
                    panel.Action("Định vị tài sản", () =>
                    { ui.controller.Locate(run.AssetId); GuidedSignal("focus", run.AssetId); panel.Hide(); });
                });
                panel.Action("Mở nghiệp vụ thực hành", () =>
                    panel.Open(new BimV3AssetKey(run.Namespace, run.AssetId)));
                panel.Action("Thực hành lại", () =>
                { guided.Start(current, true); panel.Workspace = guided.Workspace; ui.Refresh(); ShowGuided(); });
                panel.Action("Thoát · về quản lý tự do", () =>
                { guided.Exit(); panel.Workspace = BimV3Operations.Official; ui.Refresh(); ShowGuided(); });
                return;
            }
            panel.Label("Chọn bài thực hành. Hồ sơ tạo trong hướng dẫn được lưu trong phạm vi riêng.");
            foreach (var scenario in BimV3Guided.All)
                panel.Action($"{scenario.Code} · {scenario.Name}", () =>
                {
                    guided.Start(scenario, false);
                    panel.Workspace = guided.Workspace;
                    ui.Refresh();
                    ShowGuided();
                });
        });
    }

    void ShowViewTools()
    {
        var c = ui.controller;
        if (!c.Ready) return;
        ui.Workbench.OpenPage("Công cụ quan sát 3D", view =>
        {
            var modes = c.ViewModes;
            view.Action(c.HighlightEnabled ? "Tắt làm nổi bật" : "Bật làm nổi bật", () =>
            { c.SetHighlight(!c.HighlightEnabled); ShowViewTools(); });
            view.Action(c.ConditionColors ? "Tắt màu tình trạng" : "Bật màu tình trạng", () =>
            { c.SetConditionColors(!c.ConditionColors); ShowViewTools(); });
            view.Action(annotations ? "Ẩn chú thích cấu kiện" : "Hiện chú thích cấu kiện", () =>
            { annotations = !annotations; SetAnnotation(ui.SelectedElement); ShowViewTools(); });
            if (c.ConditionColors) view.Label("Xanh · Bình thường | Vàng · Theo dõi | Đỏ · Cần xử lý | Xám · Chưa đánh giá. Nguồn: kiểm tra chính thức đã xác nhận.");
            view.Action(c.Measuring ? "Dừng đo" : "Đo hai điểm trên mô hình", () => { c.Measure(); view.Hide(); });
            if (c.LastMeasurement > 0)
            {
                view.Label(FormattableString.Invariant($"Kết quả đo · {c.LastMeasurement:F3} m trên mô hình"));
                view.Action("Xóa phép đo", () => { c.ClearMeasurement(); ShowViewTools(); });
            }
            view.Action("Lưu và mở lại góc nhìn", ShowBookmarks);
            if (c.GroupSelection != null) view.Label("Với nhóm lớn, Cô lập và Highlight theo phạm vi hình học đang tải. Chọn cấu kiện lá để đối chiếu chính xác.");
            bool assembly = c.CanExplodeAssembly;
            if (assembly)
                view.Action(modes.IsActive(RailwayBimViewMode.Exploded) ? "Khôi phục cụm" : "Tách cụm đã xác minh",
                    () => { c.ToggleAssemblyExplode(); ShowViewTools(); });
            if (c.CanExplodeSelection || assembly)
                view.Slider("Mức tách", modes.ExplodeFactor, 0, 3, value => modes.ExplodeFactor = value);
            view.Slider("Độ đục X-ray", modes.Opacity, .05f, .95f, value => modes.Opacity = value);
            view.Slider("Vị trí mặt cắt", modes.SectionOffset, -.95f, .95f, value => modes.SectionOffset = value);
            view.Group(() =>
            {
                foreach (var axis in new[] { -1, 0, 1, 2 })
                    view.Action((modes.SectionAxis == axis ? "✓ " : "") + (axis < 0 ? "Theo camera" : "XYZ"[axis].ToString()), () =>
                    { modes.SectionAxis = axis; c.RefreshScopeView(); ShowViewTools(); });
            });
            view.Action(modes.SectionReverse ? "Chiều cắt · Đảo" : "Chiều cắt · Thuận", () =>
            { modes.SectionReverse = !modes.SectionReverse; c.RefreshScopeView(); ShowViewTools(); });
            view.Action("Áp dụng thanh trượt", () => { c.RefreshScopeView(); view.Hide(); });
        });
    }

    void ShowBookmarks() => ui.Workbench.OpenPage("Góc nhìn đã lưu", view =>
    {
        var name = view.Input("Tên góc nhìn mới", "");
        view.Action("Lưu góc nhìn hiện tại", () =>
        {
            view.Store.SaveBookmark(view.Workspace, name.text, ui.controller.CaptureViewpoint());
            ShowBookmarks();
        });
        foreach (var bookmark in view.Store.Bookmarks(view.Workspace))
        {
            view.Action(bookmark.Name, () =>
            {
                ui.controller.RestoreViewpoint(JsonUtility.FromJson<BimV3Viewpoint>(bookmark.Payload), tree.RestoreGroup);
                view.Hide();
            });
            view.Group(() =>
            {
                view.Action("Đổi tên thành tên đã nhập", () =>
                { view.Store.SaveBookmark(view.Workspace, name.text, null, bookmark.Id); ShowBookmarks(); });
                view.Action("Xóa góc nhìn", () => view.OpenPage("Xóa " + bookmark.Name + "?", confirmation =>
                {
                    confirmation.Action("Giữ lại", ShowBookmarks);
                    confirmation.Action("Xác nhận xóa", () => { view.Store.DeleteBookmark(view.Workspace, bookmark.Id); ShowBookmarks(); });
                }));
            });
        }
    });

    void ShowSelectionTools()
    {
        ui.Workbench.OpenPage("Tài sản đã chọn", view =>
        {
            var id = ui.SelectedElement;
            if (id != null)
            {
                view.Action(pinned.Contains(id) ? "Bỏ ghim cấu kiện" : "Ghim cấu kiện", () =>
                {
                    if (!pinned.Add(id)) pinned.Remove(id);
                    ShowSelectionTools();
                });
                view.Action("Tra cứu cấu kiện này", () => ApplyAssetFilter(new[] { id }));
            }
            view.Action("Xóa bộ lọc Tổng quan", () => ApplyAssetFilter(null));
            view.Slider("Độ rộng panel", panelWidth, .34f, .60f, width =>
            {
                panelWidth = width;
                panel.anchorMax = new Vector2(width, 1);
                UpdateViewport();
            });
            view.Label("ĐÃ GHIM");
            foreach (var item in pinned) AddSelectionLink(view, item);
            view.Label("VỪA CHỌN");
            foreach (var item in recents) AddSelectionLink(view, item);
        });
    }

    void AddSelectionLink(BimV3WorkbenchPanel view, string id) =>
        view.Action(tree.Label(id) + "\n" + id, () =>
        {
            ui.controller.Locate(id);
            ui.ShowTab("Technical");
            view.Hide();
        });

    void ApplyAssetFilter(IEnumerable<string> ids)
    {
        tree.FilterAssets(ids);
        ui.ShowTab("General");
        ui.Workbench.Hide();
    }

    void ShowOverview()
    {
        if (!ui.controller.Ready) { ui.SetStatus("Đang nạp danh mục BIM."); return; }
        GuidedSignal("overview");
        ui.Workbench.OpenPage("Tổng quan BIM", view =>
        {
            var repository = ui.controller.Operations;
            var source = view.Workspace;
            string[] all = tree.LeafIds;
            string[] complete = tree.ProfileIds;
            string[] sample = tree.SampleIds;
            var confirmed = repository.Conditions(source);
            view.Label(source == BimV3Operations.Official ? "Quản lý chính thức · Hồ sơ đào tạo đếm riêng" : "Tiến độ thực hành · lưu riêng");
            view.Action($"Tổng tài sản · {all.Length:N0}", () => ApplyAssetFilter(null));
            view.Action($"Đủ hồ sơ lưu · {complete.Length:N0}", () => ApplyAssetFilter(complete));
            view.Action($"Hồ sơ đào tạo · {sample.Length:N0}", () => ApplyAssetFilter(sample));
            view.Progress(complete.Length, all.Length, "Tỷ lệ đủ hồ sơ lưu");
            var unassessed = all.Where(id => !confirmed.ContainsKey(id)).ToArray();
            view.Action($"Chưa đánh giá · {unassessed.Length:N0}", () => ApplyAssetFilter(unassessed));
            void Tasks(string label, BimV3OperationKind kind, string mode)
            {
                var ids = repository.MatchingAssets(source, kind, mode).ToArray();
                view.Action($"{label} · {ids.Length:N0} tài sản", () =>
                {
                    if (kind == BimV3OperationKind.WorkOrder && mode == "overdue" && ids.Length > 0) GuidedSignal("due");
                    ApplyAssetFilter(ids);
                });
            }
            Tasks("Kiểm tra sắp đến hạn", BimV3OperationKind.Inspection, "due");
            Tasks("Kiểm tra quá hạn", BimV3OperationKind.Inspection, "overdue");
            Tasks("Khiếm khuyết đang mở", BimV3OperationKind.Defect, "open");
            Tasks("Công việc bảo trì đang mở", BimV3OperationKind.WorkOrder, "open");
            Tasks("Công việc quá hạn", BimV3OperationKind.WorkOrder, "overdue");
            view.Action("Xem công việc và xuất Excel", () => view.Open());
            view.Label("TÌNH TRẠNG THEO PHIẾU KIỂM TRA ĐÃ XÁC NHẬN");
            foreach (var group in confirmed.GroupBy(pair => pair.Value).OrderBy(group => group.Key))
            {
                var ids = group.Select(pair => pair.Key).ToArray();
                view.Action($"{group.Key} · {ids.Length:N0}", () => ApplyAssetFilter(ids));
                view.Progress(ids.Length, confirmed.Count, group.Key);
            }
            view.Label("PHÂN BỐ THEO ĐOẠN TUYẾN");
            foreach (var section in tree.Sections)
                view.Action($"{section.Label} · {section.Ids.Length:N0}", () => ApplyAssetFilter(section.Ids));
            view.Label("PHÂN BỐ THEO LOẠI");
            foreach (var type in tree.Types.OrderBy(type => type.Label))
                view.Action($"{type.Label} · {type.Ids.Length:N0}", () => ApplyAssetFilter(type.Ids));
        });
    }

    internal void RefreshCoverage() => tree.RefreshCoverage(ui.controller.Store, ui.controller.zoneViewer,
        ui.controller.Operations.CompleteAssetIds(ui.controller.TechnicalType));

    public void Tick()
    {
        UpdateViewport();
        if (annotations) UpdateAnnotation();
        if (Auditing && ui.controller.Ready && Time.unscaledTime >= nextSample)
        {
            nextSample = Time.unscaledTime + 2;
            string allocation = gcAllocations.Valid && gcAllocations.Count > 0 ? gcAllocations.LastValue.ToString() : "unavailable";
            string rebuild = canvasBatch.Valid && canvasBatch.Count > 0 ? canvasBatch.LastValue.ToString() : "unavailable";
            Audit($"Frame,{Time.unscaledDeltaTime * 1000:F3},{tree.PooledCount},{allocation},{rebuild}");
        }
        if (Time.unscaledTime < searchAt) return;
        searchAt = float.PositiveInfinity;
        long started = BeginMetric();
        tree.Search(ui.search.text);
        Metric("Search", started, tree.VisibleCount, tree.PooledCount);
    }

    public void Dispose()
    {
        if (gcAllocations.Valid) gcAllocations.Dispose();
        if (canvasBatch.Valid) canvasBatch.Dispose();
        FillBrowser(false);
    }

    public void Refresh(string id)
    {
        tree.Load(ui.controller.Store, ui.controller.zoneViewer, ui.controller.TrainingProfiles,
            ui.controller.Operations.CompleteAssetIds(ui.controller.TechnicalType));
        id = ui.controller.GroupSelection?.Key ?? id;
        if (!fromTree && id != null && ui.search.text.Length > 0 && id != lastSelection)
        {
            ui.search.SetTextWithoutNotify("");
            tree.Search("");
        }
        bool selectionChanged = tree.SetSelection(id);
        if (annotations) SetAnnotation(ui.SelectedElement);
        if (selectionChanged && ui.SelectedElement is { } recent)
        {
            GuidedSignal("select", recent);
            recents.Remove(recent);
            recents.Insert(0, recent);
            if (recents.Count > 12) recents.RemoveAt(recents.Count - 1);
        }
        lastSelection = id;
        selectedCaption.text = ui.controller.GroupSelection is { } scope
            ? scope.Label + " · " + scope.AssetIds.Count.ToString("N0") + " cấu kiện"
            : id == null ? "Chọn một nhóm hoặc cấu kiện" : tree.Label(id) + "   ·   " + id;
        ui.breadcrumb.text = tree.Location(id);
        Show(ui.ActiveTab, id);
    }

    public void NamesChanged(string id = null) => tree.RefreshNames(ui.controller.Store, id);
    public string SelectionLabel(string id) => tree.Label(id);

    public void Show(string tab, string id)
    {
        bool listing = tab == "General";
        bool selected = id != null || ui.controller.GroupSelection != null;
        bool life = tab == "Lifecycle" && id != null && ui.controller.GroupSelection == null;
        list.gameObject.SetActive(listing);
        details.gameObject.SetActive(!listing);
        empty.gameObject.SetActive(!selected);
        breadcrumb.gameObject.SetActive(selected);
        ui.title.gameObject.SetActive(selected);
        fields.gameObject.SetActive(selected);
        Fill(fields, 0, life ? 173 : 92, 0, 37);
        if (listing) tree?.Render();
    }

    void UpdateViewport()
    {
        var camera = ui.controller.cameraController.GetComponent<Camera>();
        bool visible = !collapsed && panel.gameObject.activeInHierarchy;
        Rect rect = visible ? new Rect(panelWidth, 0, 1 - panelWidth, 1) : new Rect(0, 0, 1, 1);
        if (camera.rect != rect) camera.rect = rect;
        if (oldSize == panel.rect.size) return;
        oldSize = panel.rect.size;
        tree?.Render();
    }

    static readonly bool Auditing = Application.absoluteURL.Contains("bimAudit=1");
    public static void Audit(string value)
    {
        if (Auditing) Debug.Log("[BIMTree] " + value);
    }
    public static double Milliseconds(long started) => (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000d / System.Diagnostics.Stopwatch.Frequency;
    public static long BeginMetric() => Auditing ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
    public static void Metric(string action, long started, int visible, int pool)
    {
        if (started != 0) Audit($"{action},{Milliseconds(started):F3},{visible},{pool}");
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    public static void Fill(RectTransform rect, float left = 0, float top = 0, float right = 0, float bottom = 0)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    public static void Top(RectTransform rect, float top, float height, float left = 0, float right = 0, float width = 0)
    {
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(width > 0 ? 0 : 1, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(left, -top);
        rect.sizeDelta = new Vector2(width > 0 ? width : -left - right, height);
    }

    internal static void Bottom(RectTransform rect, float bottom, float height, float left = 0, float right = 0)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.right;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(left, bottom);
        rect.sizeDelta = new Vector2(-left - right, height);
    }

    public static Image Decoration(string name, Transform parent, Color color)
    {
        var rect = Rect(name, parent);
        Fill(rect);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static TMP_Text Text(string name, Transform parent, Button template, float size)
    {
        var rect = Rect(name, parent);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = template.GetComponentInChildren<TMP_Text>(true).font;
        text.fontSize = size;
        text.color = new Color32(235, 244, 255, 255);
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.overflowMode = TextOverflowModes.Ellipsis;
        return text;
    }

    static void HeaderButton(Button button, RectTransform parent, float offset, string text)
    {
        var rect = (RectTransform)button.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(1, 1);
        rect.anchoredPosition = new Vector2(-offset, -15);
        rect.sizeDelta = new Vector2(92, 36);
        Label(button, text, 15);
        ColorButton(button, false);
    }

    static void ButtonRow(RectTransform parent, Button[] buttons, string[] labels)
    {
        if (parent.TryGetComponent<LayoutGroup>(out var layout)) layout.enabled = false;
        for (int i = 0; i < buttons.Length; i++)
        {
            var button = buttons[i];
            var rect = (RectTransform)button.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2((float)i / buttons.Length, 0);
            rect.anchorMax = new Vector2((float)(i + 1) / buttons.Length, 1);
            rect.offsetMin = new Vector2(2, 0);
            rect.offsetMax = new Vector2(-2, 0);
            rect.localScale = Vector3.one;
            if (labels != null) Label(button, labels[i], 17);
            ColorButton(button, false);
        }
    }

    static void Label(Button button, string label, float size)
    {
        var text = button.GetComponentInChildren<TMP_Text>(true);
        text.text = label;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }

    public static void ColorButton(Button button, bool active, bool row = false)
    {
        var colors = button.colors;
        var image = button.GetComponent<Image>();
        image.color = Color.white;
        image.raycastTarget = true;
        colors.normalColor = active ? new Color32(9, 98, 176, 255) : row ? Background : Surface;
        colors.highlightedColor = active ? new Color32(18, 118, 207, 255) : new Color32(32, 65, 94, 255);
        colors.selectedColor = colors.normalColor;
        colors.pressedColor = new Color32(21, 86, 145, 255);
        button.colors = colors;
    }
}

sealed class RailwayBimTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public TMP_Text Target;
    public string Hint;
    public void OnPointerEnter(PointerEventData eventData) => Show();
    public void OnPointerExit(PointerEventData eventData) => Clear();
    public void OnSelect(BaseEventData eventData) => Show();
    public void OnDeselect(BaseEventData eventData) => Clear();
    void Show() { if (Target != null) { Target.text = Hint; Target.gameObject.SetActive(true); } }
    public void Clear() { if (Target != null && Target.text == Hint) Target.gameObject.SetActive(false); }
    void OnDisable() => Clear();
}

sealed class RailwayBimTooltipPlate : MonoBehaviour
{
    public TMP_Text Target;
    void LateUpdate() => GetComponent<Image>().enabled = Target != null && Target.gameObject.activeInHierarchy;
}
