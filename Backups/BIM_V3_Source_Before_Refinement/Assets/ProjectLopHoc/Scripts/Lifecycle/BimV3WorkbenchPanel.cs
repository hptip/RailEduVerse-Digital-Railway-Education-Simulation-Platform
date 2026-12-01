using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class BimV3WorkbenchPanel
{
    readonly RailwayBimDashboard dashboard;
    readonly RailwayBimController controller;
    readonly RectTransform root, content;
    readonly TMP_Text heading, feedback;
    readonly Button close;
    readonly List<GameObject> rows = new();
    BimV3AssetKey? asset;
    string stage, term;
    BimV3OperationKind? filter;
    int offset;
    Action returnToPage;
    bool editing;
    const int PageSize = 20;
    internal string Workspace { get; set; } = BimV3Operations.Official;
    internal BimV3Operations Store => controller.Operations;
    internal event Action<BimV3Operation> Committed;
    internal event Action<string, string> WorkbookAction;
    internal bool Editing => editing;
    static readonly Color Surface = new Color32(32, 44, 57, 255);
    static readonly Color TextColor = new Color32(220, 231, 240, 255);

    internal BimV3WorkbenchPanel(RailwayBimDashboard ui)
    {
        dashboard = ui;
        controller = ui.controller;
        var canvas = ui.GetComponent<RailwayBimVrPresentation>().dashboardCanvas;
        bool web = UttWebPresentation.Active;
        root = RailwayBimExplorer.Rect("BIM V3 · Nghiệp vụ", canvas.transform);
        root.anchorMin = new Vector2(web ? .015f : .08f, .035f);
        root.anchorMax = new Vector2(web ? .60f : .92f, .94f);
        root.offsetMin = root.offsetMax = Vector2.zero;
        root.gameObject.AddComponent<Image>().color = new Color32(20, 28, 37, 255);
        heading = RailwayBimExplorer.Text("Tiêu đề", root, ui.itemTemplate, 23);
        RailwayBimExplorer.Top(heading.rectTransform, 10, 38, 15, 136);
        heading.fontStyle = FontStyles.Bold;
        close = MakeButton(root, "Đóng", () => { if (!editing) Hide(); else Report("Hãy lưu hoặc hủy biểu mẫu trước khi đóng."); });
        var closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = Vector2.one;
        closeRect.anchoredPosition = new Vector2(-15, -10);
        closeRect.sizeDelta = new Vector2(108, 36);
        feedback = RailwayBimExplorer.Text("Thông báo", root, ui.itemTemplate, 16);
        RailwayBimExplorer.Bottom(feedback.rectTransform, 4, 43, 15, 15);
        feedback.textWrappingMode = TextWrappingModes.Normal;
        var scroll = RailwayBimExplorer.Rect("Cuộn hồ sơ", root);
        RailwayBimExplorer.Fill(scroll, 14, 57, 14, 52);
        var scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
        var viewport = RailwayBimExplorer.Rect("Vùng hiển thị", scroll);
        RailwayBimExplorer.Fill(viewport);
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        content = RailwayBimExplorer.Rect("Nội dung", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 5;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scrollRect.viewport = viewport;
        scrollRect.content = content;
        scrollRect.horizontal = false;
        scrollRect.scrollSensitivity = 24;
        root.gameObject.SetActive(false);
    }

    internal void Open(BimV3AssetKey? key = null, string stageKey = null,
        BimV3OperationKind? kind = null, string dateMode = null)
    {
        if (editing) { Report("Hãy lưu hoặc hủy biểu mẫu đang mở."); return; }
        if (Store == null) { dashboard.SetStatus("Đang chuẩn bị dữ liệu BIM."); return; }
        asset = key; stage = stageKey; offset = 0; term = ""; filter = kind; dueMode = dateMode;
        List();
    }

    string dueMode;
    string sort;
    internal void Hide() { if (!editing) root.gameObject.SetActive(false); }
    internal void OpenPage(string title, Action<BimV3WorkbenchPanel> paint)
    {
        if (editing) { Report("Hãy lưu hoặc hủy biểu mẫu đang mở."); return; }
        Reset(title);
        paint(this);
    }

    void List()
    {
        Reset(asset.HasValue ? (stage == null ? "Hồ sơ cấu kiện" : RailwayBimStages.Get(stage).name) : "Công việc và hồ sơ");
        Label(Workspace == BimV3Operations.Official ? "Quản lý chính thức" : "Thực hành · lưu riêng");
        if (asset.HasValue) Label(asset.Value.AssetID);
        var kinds = Enum.GetValues(typeof(BimV3OperationKind)).Cast<BimV3OperationKind>().ToArray();
        for (int index = 0; index < kinds.Length; index += 3) Group(() =>
        {
            foreach (var kind in kinds.Skip(index).Take(3))
            {
                if (asset.HasValue) Action("+ " + Kind(kind), () => Edit(kind));
                else Action(Kind(kind), () => { filter = kind; offset = 0; List(); });
            }
        });
        if (!asset.HasValue) Action("Hiện tất cả", () => { filter = null; dueMode = null; offset = 0; List(); });
        Label(filter.HasValue ? "Đang lọc · " + Kind(filter.Value) : "Tất cả loại hồ sơ");
        var query = Input("Tìm theo tiêu đề hoặc AssetID", term);
        Group(() =>
        {
            Action("Tìm", () => { term = query.text; offset = 0; List(); });
            Action("Xuất Excel", Export);
            Action("Nhập bản nháp", () => dashboard.PickOperationsWorkbook(PreviewWorkbook));
        });
        Action(sort == "due" ? "Sắp xếp · theo hạn" : "Sắp xếp · mới cập nhật", () =>
        { sort = sort == "due" ? null : "due"; offset = 0; List(); });
        var page = Store.Page(Workspace, asset, stage, filter, term, offset, PageSize + 1, dueMode, sort);
        if (page.Count == 0) Label("Chưa có hồ sơ trong phạm vi này.");
        foreach (var record in page.Take(PageSize))
            Action($"{record.Title} · {State(record.State)}\n{record.AssetId} · {Kind(ParseKind(record.Kind))}", () => Details(record));
        Group(() =>
        {
            if (offset > 0) Action("Trang trước", () => { offset -= PageSize; List(); });
            if (page.Count > PageSize) Action("Trang sau", () => { offset += PageSize; List(); });
        });
    }

    void PreviewWorkbook(string path)
    {
        var scope = Workspace;
        var edits = Store.PreviewDraftWorkbook(scope, path);
        Reset("Xem trước thay đổi Excel");
        Label($"{edits.Count} hồ sơ nháp đúng phiên bản");
        foreach (var edit in edits.Take(20)) Label(edit.Item.AssetId + " · " + edit.Data.Title);
        Group(() =>
        {
            Action("Hủy nhập", List);
            Action("Xác nhận nhập", () =>
            {
                if (Workspace != scope) throw new InvalidOperationException("Phạm vi lưu đã thay đổi.");
                Store.ApplyDraftWorkbook(scope, edits);
                Details(edits[0].Item);
                Report($"Đã nhập {edits.Count} hồ sơ nháp và ghi lịch sử.");
                foreach (var edit in edits) WorkbookAction?.Invoke("import", edit.Item.AssetId);
            });
        });
        WorkbookAction?.Invoke("preview", edits[0].Item.AssetId);
    }

    void Details(BimV3Operation item, int historyOffset = 0)
    {
        item = Store.Read(Workspace, item.Id) ?? throw new InvalidOperationException("Hồ sơ đã thay đổi.");
        var data = item.Read();
        var kind = ParseKind(item.Kind);
        Reset(item.Title);
        Label($"{item.AssetId} · {Kind(kind)} · {State(item.State)} · phiên bản {item.Revision}");
        Label("Mã hồ sơ · " + item.Id);
        Group(() =>
        {
            Action("Danh sách hồ sơ", List);
            Action("Định vị cấu kiện", () => { controller.Locate(item.AssetId); Hide(); });
            Action(item.State == "Confirmed" ? "Đính chính" : "Chỉnh sửa", () => Edit(kind, item));
        });
        foreach (string next in BimV3Operations.Next(kind, item.State))
            Action(next == "Assigned" && item.State == "Done" || next == "Open" ? "Mở lại" : State(next),
                () => Edit(kind, item, next));
        if (kind == BimV3OperationKind.Inspection && item.State == "Confirmed")
            Action("Ghi khiếm khuyết", () => Edit(BimV3OperationKind.Defect, parent: item));
        if (kind == BimV3OperationKind.Defect && item.State != "Closed")
            Action("Lập công việc", () => Edit(BimV3OperationKind.WorkOrder, parent: item));
        if (kind == BimV3OperationKind.WorkOrder)
        {
            Action("Ghi bảo trì", () => Edit(BimV3OperationKind.Maintenance, parent: item));
            Action("Hồ sơ thay thế", () => Edit(BimV3OperationKind.Replacement, parent: item));
        }
        if (kind != BimV3OperationKind.Document)
            Action("Liên kết tài liệu", () => Edit(BimV3OperationKind.Document, parent: item));
        foreach (var field in new[] { data.Date, data.Category, data.SourceRef, data.Person, data.Location, data.Condition, data.Notes, data.Due, data.Result,
            data.Priority, data.Materials, data.Successor, data.RelatedId, data.DocumentUri }.Where(s => !string.IsNullOrWhiteSpace(s)))
            Label(field);
        foreach (var measure in data.Measurements ?? Array.Empty<BimV3Measurement>())
            Label(FormattableString.Invariant($"{measure.Name} · {measure.Value:G} {measure.Unit}"));
        foreach (var field in data.Fields ?? Array.Empty<BimV3ProfileField>())
            Label($"{field.Key} · {field.Value} {field.Unit}");
        if (kind == BimV3OperationKind.Document && item.State == "Confirmed")
            Action("Mở tài liệu HTTPS", () => Application.OpenURL(data.DocumentUri));
        Label("LỊCH SỬ HỒ SƠ");
        var history = Store.History(Workspace, item.Id, historyOffset, 11);
        foreach (var ev in history.Take(10))
            Action($"{ev.Recorded.Substring(0, 10)} · {ev.Action} · {State(ev.State)}", () =>
            {
                var snapshot = JsonUtility.FromJson<BimV3OperationData>(ev.Payload);
                Report($"Phiên bản {ev.Revision} · {snapshot.Title} · {snapshot.Notes} · {snapshot.Result}");
                WorkbookAction?.Invoke("history", item.AssetId);
            });
        Group(() =>
        {
            if (historyOffset > 0) Action("Mới hơn", () => Details(item, historyOffset - 10));
            if (history.Count > 10) Action("Cũ hơn", () => Details(item, historyOffset + 10));
        });
    }

    void Edit(BimV3OperationKind kind, BimV3Operation item = null, string state = null, BimV3Operation parent = null)
    {
        var key = item?.Asset ?? parent?.Asset ?? asset ?? throw new InvalidOperationException("Chọn một cấu kiện lá.");
        var stageKey = item?.Stage ?? parent?.Stage ?? stage ?? DefaultStage(kind);
        var data = item?.Read() ?? new BimV3OperationData { Date = Today(), RelatedId = parent?.Id };
        returnToPage = item != null ? () => Details(item) : parent != null ? () => Details(parent) : List;
        Reset(Kind(kind) + " · " + (state == null ? "Nội dung hồ sơ" : State(state)));
        editing = true;
        Label(key.AssetID + " · " + RailwayBimStages.Get(stageKey).name + " · " +
            (Workspace == BimV3Operations.Official ? "Chính thức" : "Thực hành"));
        Group(() =>
        {
            Action("Hủy biểu mẫu", () => { editing = false; returnToPage(); });
            Action("Lưu", () =>
            {
                foreach (var write in writes) write();
                var current = Store.Save(Workspace, key, stageKey, kind, data, item?.Id, item?.Revision ?? 0, state);
                editing = false;
                Details(current);
                Report("Đã lưu " + State(current.State).ToLowerInvariant() + ".");
                Committed?.Invoke(current);
                dashboard.Refresh();
            });
        });
        EditText("Tiêu đề", data.Title, v => data.Title = v);
        if (kind is BimV3OperationKind.Inspection or BimV3OperationKind.Defect)
            EditText("Loại hồ sơ", data.Category, v => data.Category = v);
        EditText("Ngày · yyyy-MM-dd", data.Date, v => data.Date = v);
        if (kind != BimV3OperationKind.Document)
        {
            EditText("Người thực hiện / phụ trách", data.Person, v => data.Person = v);
            EditText("Vị trí quan sát", data.Location, v => data.Location = v);
            EditText("Hạn tiếp theo · yyyy-MM-dd", data.Due, v => data.Due = v);
        }
        if (kind == BimV3OperationKind.Inspection) EditText("Tình trạng", data.Condition, v => data.Condition = v);
        EditText("Ghi nhận", data.Notes, v => data.Notes = v, true);
        EditText("Nguồn hoặc hồ sơ đối chiếu", data.SourceRef, v => data.SourceRef = v);
        if (kind != BimV3OperationKind.Inspection)
            EditText("Mã hồ sơ liên kết", data.RelatedId, v => data.RelatedId = v);
        if (kind == BimV3OperationKind.Defect && (state == "Closed" || item?.State == "Closed"))
            EditText("Mã phiếu kiểm tra lại đã xác nhận", data.VerificationId, v => data.VerificationId = v);
        if (kind is BimV3OperationKind.Defect or BimV3OperationKind.WorkOrder)
            EditText("Mức ưu tiên", data.Priority, v => data.Priority = v);
        if (kind is BimV3OperationKind.WorkOrder or BimV3OperationKind.Maintenance or BimV3OperationKind.Replacement)
        {
            EditText("Kết quả thực hiện", data.Result, v => data.Result = v, true);
            EditText("Vật tư", data.Materials, v => data.Materials = v);
            EditText("Chi phí dự kiến · VND", Number(data.EstimatedCost), v => data.EstimatedCost = Parse(v));
            EditText("Chi phí thực tế · VND", Number(data.ActualCost), v => data.ActualCost = Parse(v));
        }
        if (kind == BimV3OperationKind.Replacement)
            EditText("Mã vật tư hoặc hồ sơ kế nhiệm", data.Successor, v => data.Successor = v);
        if (kind == BimV3OperationKind.Document)
        {
            EditText("Nguồn / đơn vị phát hành", data.Person, v => data.Person = v);
            EditText("Địa chỉ HTTPS", data.DocumentUri, v => data.DocumentUri = v);
            EditText("Loại MIME · ví dụ application/pdf", data.MediaType, v => data.MediaType = v);
            EditText("Dung lượng khai báo · byte", data.DocumentBytes.ToString(CultureInfo.InvariantCulture),
                v => data.DocumentBytes = long.Parse(v, CultureInfo.InvariantCulture));
            EditText("Phiên bản tài liệu", data.DocumentRevision, v => data.DocumentRevision = v);
        }
        else if (kind is BimV3OperationKind.TechnicalProfile or BimV3OperationKind.StageRecord)
            EditText("Thông số · mỗi dòng: khóa | giá trị | đơn vị",
                string.Join("\n", (data.Fields ?? Array.Empty<BimV3ProfileField>()).Select(field => $"{field.Key} | {field.Value} | {field.Unit}")),
                value => data.Fields = value.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line =>
                {
                    var cells = line.Split('|').Select(cell => cell.Trim()).ToArray();
                    if (cells.Length != 3) throw new ArgumentException("Cần đúng ba cột: khóa | giá trị | đơn vị.");
                    return new BimV3ProfileField { Key = cells[0], Value = cells[1], Unit = cells[2] };
                }).ToArray(), true);
        else EditText("Phép đo · mỗi dòng: tên | số | đơn vị",
            string.Join("\n", (data.Measurements ?? Array.Empty<BimV3Measurement>()).Select(m => $"{m.Name} | {Number(m.Value)} | {m.Unit}")),
            v => data.Measurements = Measurements(v), true);
    }

    readonly List<Action> writes = new();
    void EditText(string label, string value, Action<string> write, bool multiline = false)
    {
        var input = Input(label, value, multiline);
        writes.Add(() => write(input.text.Trim()));
    }

    static BimV3Measurement[] Measurements(string value) => value.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line =>
    {
        var cells = line.Split('|').Select(cell => cell.Trim()).ToArray();
        if (cells.Length != 3) throw new ArgumentException("Mỗi phép đo gồm tên | số | đơn vị.");
        return new BimV3Measurement { Name = cells[0], Value = Parse(cells[1]), Unit = cells[2] };
    }).ToArray();

    void Export()
    {
        int cursor = 0;
        var sheet = new RailwayBimWorkbook.Sheet { name = "BimOperations", headers = new List<string> {
            "RecordID", "Namespace", "AssetID", "Stage", "Kind", "State", "Day", "Due", "Title", "Responsible",
            "Condition", "Notes", "Result", "RelatedID", "Workspace", "Revision" } };
        while (true)
        {
            var page = Store.Page(Workspace, asset, stage, filter, term, cursor, 100, dueMode, sort);
            foreach (var item in page)
            {
                var d = item.Read();
                var values = new[] { item.Id, item.Namespace, item.AssetId, item.Stage, item.Kind, item.State, d.Date,
                    d.Due, item.Title, d.Person, d.Condition, d.Notes, d.Result, d.RelatedId, item.Workspace, item.Revision.ToString() };
                sheet.rows.Add(sheet.headers.Select((field, index) => (field, index))
                    .ToDictionary(entry => entry.field, entry => values[entry.index] ?? ""));
            }
            if (page.Count < 100) break;
            cursor += page.Count;
        }
        dashboard.ExportOperations(new List<RailwayBimWorkbook.Sheet> { sheet });
        WorkbookAction?.Invoke("export", asset?.AssetID);
    }

    void Reset(string title)
    {
        foreach (var row in rows) { row.SetActive(false); UnityEngine.Object.Destroy(row); }
        rows.Clear();
        writes.Clear();
        destination = content;
        root.SetAsLastSibling();
        root.gameObject.SetActive(true);
        content.anchoredPosition = Vector2.zero;
        heading.text = title;
        feedback.text = "";
    }

    RectTransform destination;
    internal void Group(Action paint)
    {
        var row = RailwayBimExplorer.Rect("Nhóm lệnh", content);
        rows.Add(row.gameObject);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 4;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        destination = row;
        try { paint(); } finally { destination = content; }
    }

    internal void Label(string text)
    {
        var label = RailwayBimExplorer.Text("Thông tin", content, dashboard.itemTemplate, 18);
        label.text = text;
        label.color = TextColor;
        label.richText = false;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.gameObject.AddComponent<LayoutElement>().minHeight = 25;
        rows.Add(label.gameObject);
    }

    internal void Action(string text, Action action)
    {
        var button = MakeButton(destination, text, action);
        rows.Add(button.gameObject);
        button.gameObject.GetComponent<LayoutElement>().minHeight = text.Contains('\n') ? 56 : 40;
    }

    Button MakeButton(RectTransform parent, string text, Action action)
    {
        var button = UnityEngine.Object.Instantiate(dashboard.itemTemplate, parent, false);
        button.gameObject.SetActive(true);
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() =>
        {
            try { action(); } catch (Exception error) { Report(error.Message); }
        });
        button.interactable = true;
        var layout = button.GetComponent<LayoutElement>() ?? button.gameObject.AddComponent<LayoutElement>();
        layout.ignoreLayout = false;
        layout.minHeight = 36;
        var label = button.GetComponentInChildren<TMP_Text>(true);
        label.text = text; label.fontSize = 17; label.richText = false;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.Normal;
        RailwayBimExplorer.Fill(label.rectTransform, 5, 1, 5, 1);
        RailwayBimExplorer.ColorButton(button, false);
        return button;
    }

    internal TMP_InputField Input(string label, string value, bool multiline = false)
    {
        Label(label);
        var field = UnityEngine.Object.Instantiate(dashboard.inputTemplate, content, false);
        field.gameObject.SetActive(true);
        field.onValueChanged = new TMP_InputField.OnChangeEvent();
        field.onEndEdit = new TMP_InputField.SubmitEvent();
        field.lineType = multiline ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
        field.textComponent.fontSize = 19;
        field.textComponent.color = TextColor;
        if (field.targetGraphic != null) field.targetGraphic.color = Surface;
        field.SetTextWithoutNotify(value ?? "");
        var height = field.GetComponent<LayoutElement>() ?? field.gameObject.AddComponent<LayoutElement>();
        height.minHeight = multiline ? 83 : 36;
        rows.Add(field.gameObject);
        return field;
    }

    internal void Slider(string name, float value, float min, float max, Action<float> changed)
    {
        var label = RailwayBimExplorer.Text("Valeur", content, dashboard.itemTemplate, 18);
        label.text = FormattableString.Invariant($"{name} · {value:F2}");
        label.gameObject.AddComponent<LayoutElement>().minHeight = 24;
        rows.Add(label.gameObject);
        var host = RailwayBimExplorer.Rect(name, content);
        host.gameObject.AddComponent<LayoutElement>().minHeight = 35;
        rows.Add(host.gameObject);
        var track = RailwayBimExplorer.Rect("Trục", host);
        RailwayBimExplorer.Fill(track, 18, 11, 18, 11);
        track.gameObject.AddComponent<Image>().color = Surface;
        var thumb = RailwayBimExplorer.Rect("Núm", track);
        thumb.sizeDelta = new Vector2(24, 24);
        var style = thumb.gameObject.AddComponent<Image>();
        style.color = new Color32(59, 130, 181, 255);
        var slider = host.gameObject.AddComponent<Slider>();
        slider.minValue = min; slider.maxValue = max;
        slider.handleRect = thumb;
        slider.targetGraphic = style;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(next =>
        {
            label.text = FormattableString.Invariant($"{name} · {next:F2}");
            changed(next);
        });
    }

    internal void Progress(int value, int total, string name)
    {
        float share = total > 0 ? Mathf.Clamp01((float)value / total) : 0;
        Label($"{name} · {share:P1}");
        var row = RailwayBimExplorer.Rect("Tiến độ", content);
        row.gameObject.AddComponent<LayoutElement>().minHeight = 8;
        row.gameObject.AddComponent<Image>().color = Surface;
        var bar = RailwayBimExplorer.Rect("Phần hoàn thành", row);
        bar.anchorMin = Vector2.zero; bar.anchorMax = new Vector2(share, 1);
        bar.offsetMin = bar.offsetMax = Vector2.zero;
        var image = bar.gameObject.AddComponent<Image>();
        image.color = new Color32(59, 130, 181, 255);
        image.raycastTarget = false;
        rows.Add(row.gameObject);
    }

    internal void Report(string value) { feedback.text = value; dashboard.SetStatus(value); }
    static double Parse(string value) => string.IsNullOrWhiteSpace(value) ? 0 :
        double.Parse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);
    static string Number(double value) => value.ToString("G", CultureInfo.InvariantCulture);
    internal static string Today() => DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    static BimV3OperationKind ParseKind(string kind) => Enum.Parse<BimV3OperationKind>(kind);
    static string DefaultStage(BimV3OperationKind kind) => kind switch
    {
        BimV3OperationKind.Replacement => "Upgrade", BimV3OperationKind.WorkOrder or BimV3OperationKind.Maintenance => "Maintenance",
        _ => "Operation"
    };
    internal static string Kind(BimV3OperationKind kind) => kind switch
    {
        BimV3OperationKind.Inspection => "Kiểm tra", BimV3OperationKind.Defect => "Khiếm khuyết",
        BimV3OperationKind.WorkOrder => "Công việc", BimV3OperationKind.Maintenance => "Bảo trì",
        BimV3OperationKind.Replacement => "Thay thế", BimV3OperationKind.TechnicalProfile => "Hồ sơ kỹ thuật",
        BimV3OperationKind.StageRecord => "Hồ sơ giai đoạn", _ => "Tài liệu"
    };
    internal static string State(string value) => value switch
    {
        "Draft" => "Bản nháp", "Confirmed" => "Xác nhận", "Open" => "Mở", "Monitoring" => "Theo dõi",
        "Handling" => "Đang xử lý", "Closed" => "Đóng", "Planned" => "Dự kiến", "Assigned" => "Được giao",
        "InProgress" => "Đang thực hiện", "Review" => "Chờ xác nhận", "Done" => "Hoàn thành", _ => value
    };
}
