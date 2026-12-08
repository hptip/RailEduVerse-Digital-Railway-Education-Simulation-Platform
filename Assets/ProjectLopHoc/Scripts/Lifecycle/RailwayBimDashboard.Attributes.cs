using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UttVr.BridgePilot;

public sealed partial class RailwayBimDashboard
{
    readonly Dictionary<RailwayAttribute, TMP_InputField> editableAttributes = new();
    RectTransform attributeDialog;
    string attributeDialogContext;
    RailwayBimAttributes AttributeStore => controller.Attributes;

    RailwayAttribute Inherited(string id, string stage, string key, string value, string type = "Text",
        string unit = "", string label = null) => new RailwayAttribute
    {
        AssetID = id, Stage = stage, FieldKey = key, Value = value ?? "", DataType = type ?? "Text",
        Unit = unit ?? "", Label = label ?? AttributeStore.Label(id, stage, key)
    };

    List<RailwayAttribute> AttributeSnapshot(string id, string stage)
    {
        var inherited = new List<RailwayAttribute>();
        bool technical = stage == RailwayBimAttributes.Technical;
        if (controller.Store.Assets.ContainsKey(id))
        {
            if (technical)
                inherited.AddRange(controller.Store.Properties(id).Select(p =>
                    Inherited(id, stage, p.Name, p.Value, p.DataType, p.Unit)));
            else
            {
                var values = controller.Store.StageFields(id, stage);
                inherited.Add(Inherited(id, stage, "ProfileStatus", controller.Store.Stage(id, stage).Status,
                    label: "Trạng thái hồ sơ"));
                inherited.AddRange(RailwayBimStages.Get(stage).fields.Select(f =>
                    Inherited(id, stage, f.key, values[f.key], f.type, f.unit, f.label)));
            }
        }
        else if (controller.SelectedBridge is { } bridge && bridge.assetId == id)
        {
            var store = controller.BridgeStore;
            if (technical)
            {
                inherited.Add(Inherited(id, stage, "TechnicalNote", store.TechnicalNote(bridge.globalId),
                    label: "Ghi chú kỹ thuật"));
                inherited.AddRange(store.Parameters(bridge.globalId).Select(p =>
                    Inherited(id, stage, p.Name, p.Value, unit: p.Unit, label: p.Name)));
            }
            else
            {
                var saved = store.Stage(bridge.globalId, stage);
                inherited.Add(Inherited(id, stage, "ProfileStatus", saved.Status, label: "Trạng thái hồ sơ"));
                inherited.Add(Inherited(id, stage, "ProfileNotes", saved.Notes, label: "Ghi chú giai đoạn"));
                inherited.AddRange(RailwayBimStages.Get(stage).fields.Where(f => !f.readOnly).Select(f =>
                    Inherited(id, stage, f.key, store.StageField(bridge.globalId, stage, f.key), f.type, f.unit, f.label)));
            }
        }
        return AttributeStore.Merge(id, stage, inherited);
    }

    bool RenderManagedAttributes(string id, string stage)
    {
        if (!controller.Ready || !AttributeStore.Contains(id)) return false;
        Field("AttributeActions", "", displayLabel: "Thuộc tính", section: true);
        var row = rows[usedRows - 1];
        if (row.actions == null)
        {
            var actions = RailwayBimExplorer.Rect("Thuộc tính", row.view.transform);
            Place(actions, .35f, .06f, .98f, .94f);
            row.actions = actions.gameObject;
            AttributeButton(actions, "Thêm", 0f, .32f, () => StartAttributeDialog("Thêm"));
            AttributeButton(actions, "Sửa", .34f, .66f, () => StartAttributeDialog("Sửa"));
            AttributeButton(actions, "Xóa", .68f, 1f, () => StartAttributeDialog("Xóa"));
        }
        row.actions.SetActive(true);
        if (AttributeStore.ProfileIds.Contains(id))
            Field("AttributeProvenance", "Giá trị từ mô hình và hồ sơ hiện có. Hạng mục tham chiếu dùng để lập kế hoạch. Dữ liệu chưa có nguồn để trống.",
                displayLabel: "Nguồn dữ liệu");
        foreach (var attr in AttributeSnapshot(id, stage))
        {
            bool editable = RailwayBimAttributes.CanEdit(stage, attr.FieldKey, attr.Label);
            Field("Attribute/" + attr.FieldKey, editable || attr.Value.Length > 0 ? attr.Value : "Chưa cập nhật",
                editable, attr.Unit, attr.Label);
            if (!editable) continue;
            var input = rows[usedRows - 1].input;
            if (input.placeholder is TMP_Text placeholder)
                placeholder.text = attr.DataType == "Date" ? "Chưa cập nhật · YYYY-MM-DD" :
                    attr.DataType == "Boolean" ? "Chưa cập nhật · Có / Không" : "Chưa cập nhật";
            editableAttributes.Add(attr, input);
        }
        return true;
    }

    bool SaveManagedAttributes()
    {
        string id = DisplayedID;
        if (!controller.Ready || !AttributeStore.Contains(id) ||
            !(ActiveTab == "Technical" || ActiveTab == "Lifecycle" && StageView == "Profile")) return false;
        var changes = editableAttributes.Where(pair => pair.Value.text != pair.Key.Value).Select(pair =>
        {
            var a = pair.Key;
            return AttributeStore.Make(id, a.Stage, a.FieldKey, a.Label, pair.Value.text, a.DataType, a.Unit, false);
        }).ToArray();
        var name = Inputs.TryGetValue("DisplayName", out var nameInput) ? nameInput.text : null;
        bool renamed = name != null && controller.Store.Assets.TryGetValue(id, out var asset) && asset.DisplayName != name;
        AttributeStore.Commit(changes, AttributeStore.Revision, renamed ? () => controller.Store.Rename(id, name) : null);
        if (renamed) explorer?.NamesChanged(id);
        Refresh();
        SetStatus("Đã lưu " + changes.Length + " thuộc tính.");
        return true;
    }

    void StartAttributeDialog(string action)
    {
        pendingAttributes = null;
        applyButton.interactable = false;
        string id = DisplayedID;
        if (!AttributeStore.Contains(id)) return;
        string stage = ActiveTab == "Technical" ? RailwayBimAttributes.Technical : ActiveStage;
        var available = AttributeSnapshot(id, stage).Where(a =>
            RailwayBimAttributes.CanEdit(stage, a.FieldKey, a.Label)).ToArray();
        var panel = OpenAttributeDialog(action + " thuộc tính");
        bool adding = action == "Thêm", deleting = action == "Xóa";
        var field = DialogInput(panel, adding ? "Mã thuộc tính mới" : "Mã hoặc tên thuộc tính", .73f);
        var label = DialogInput(panel, "Tên hiển thị", .60f);
        var value = DialogInput(panel, "Giá trị", .47f);
        var unit = DialogInput(panel, "Đơn vị (nếu có)", .34f);
        int scope = 0, type = 0;
        Button scopeButton = AttributeButton(panel, RailwayBimAttributes.ScopeNames[scope], .04f, .58f, () => { }, .21f, .32f);
        Button typeButton = AttributeButton(panel, "Văn bản", .60f, .96f, () => { }, .21f, .32f);
        string[] types = { "Văn bản", "Số", "Ngày", "Có/Không" };
        scopeButton.gameObject.SetActive(action != "Sửa");
        scopeButton.onClick.AddListener(() => SetAttributeButton(scopeButton,
            RailwayBimAttributes.ScopeNames[scope = (scope + 1) % RailwayBimAttributes.ScopeNames.Length]));
        typeButton.onClick.AddListener(() => SetAttributeButton(typeButton, types[type = (type + 1) % types.Length]));
        label.gameObject.SetActive(!deleting);
        value.gameObject.SetActive(!deleting);
        unit.gameObject.SetActive(!deleting);
        typeButton.gameObject.SetActive(!deleting);
        RailwayAttribute previous = null;
        if (action == "Sửa") field.onEndEdit.AddListener(_ => Run(() =>
        {
            previous = FindAttribute(available, id, stage, field.text);
            label.text = previous.Label;
            value.text = previous.Value;
            unit.text = previous.Unit;
            type = Math.Max(0, Array.IndexOf(RailwayBimAttributes.Types, previous.DataType));
            SetAttributeButton(typeButton, types[type]);
        }));
        var message = DialogText(panel, "Nhập mã hoặc tên thuộc tính ở hàng thông số.", .12f, .20f, 18);
        AttributeButton(panel, "Xem trước", .41f, .70f, () =>
        {
            var original = adding ? null : FindAttribute(available, id, stage, field.text);
            if (action == "Sửa" && original != previous)
            {
                message.text = "Chọn thuộc tính cần sửa trước khi nhập giá trị.";
                return;
            }
            var key = original?.FieldKey ?? AttributeStore.Resolve(id, stage, field.text);
            if (adding && available.Any(a => string.Equals(a.FieldKey, key, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a.Label, label.text.Trim(), StringComparison.CurrentCultureIgnoreCase)))
                throw new ArgumentException("Thuộc tính đã tồn tại. Dùng nút Sửa.");
            int revision = AttributeStore.Revision;
            var targets = AttributeStore.Scope(id, scope);
            int scopeCount = targets.Length;
            if (adding)
            {
                var existing = AttributeStore.Existing(stage, key);
                existing.UnionWith(BridgeInfrastructureStore.ExistingAttributeIds(controller.zoneViewer.modularBridgeCatalog, stage, key));
                existing.UnionWith(BridgeInfrastructureStore.ExistingAttributeIds(controller.zoneViewer.productionLoader.catalog, stage, key));
                targets = targets.Where(target => !existing.Contains(target)).ToArray();
            }
            var changes = targets.Select(target =>
            {
                var change = AttributeStore.Make(target, stage, key,
                    deleting ? original.Label : string.IsNullOrWhiteSpace(label.text) ? key : label.text,
                    value.text, RailwayBimAttributes.Types[type], unit.text, deleting);
                if (!string.Equals(change.FieldKey, key, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Mã thuộc tính trùng với bí danh của trường khác trong phạm vi.");
                return change;
            }).ToArray();
            var confirmation = OpenAttributeDialog("Xác nhận " + action.ToLowerInvariant());
            DialogText(confirmation, action + " " + key + "\n" + RailwayBimAttributes.ScopeNames[scope] +
                "\n" + changes.Length.ToString("N0") + " tài sản sẽ cập nhật / " + scopeCount.ToString("N0") + " trong phạm vi" +
                (adding ? "\nGiữ nguyên thuộc tính đã tồn tại." : ""), .25f, .84f, 24);
            AttributeButton(confirmation, "Xác nhận", .41f, .70f, () =>
            {
                int count = AttributeStore.Commit(changes, revision, addOnly: adding);
                CloseAttributeDialog();
                Refresh();
                SetStatus("Đã cập nhật thuộc tính cho " + count.ToString("N0") + " cấu kiện.");
            }, .03f, .14f);
            AttributeButton(confirmation, "Hủy", .72f, .96f, CloseAttributeDialog, .03f, .14f);
        }, .03f, .14f);
        AttributeButton(panel, "Hủy", .72f, .96f, CloseAttributeDialog, .03f, .14f);
    }

    RailwayAttribute FindAttribute(IEnumerable<RailwayAttribute> attributes, string id, string stage, string name)
    {
        string key = AttributeStore.Resolve(id, stage, name);
        var matches = attributes.Where(a => string.Equals(a.FieldKey, key, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a.Label, name.Trim(), StringComparison.CurrentCultureIgnoreCase)).Take(2).ToArray();
        if (matches.Length != 1) throw new ArgumentException("Nhập đúng mã hoặc tên duy nhất của thuộc tính có thể chỉnh sửa.");
        return matches[0];
    }

    RectTransform OpenAttributeDialog(string heading, bool keepVisibleAcrossTabs = false)
    {
        CloseAttributeDialog();
        var parent = informationCanvas!=null?informationCanvas:fieldsContent.GetComponentInParent<ScrollRect>(true).transform.parent;
        attributeDialog = RailwayBimExplorer.Rect("BimAttributeDialog", keepVisibleAcrossTabs && explorer != null ? parent.parent : parent);
        attributeDialogContext = EditingContext;
        attributeDialog.SetAsLastSibling();
        Place(attributeDialog, .025f, .09f, .975f, .86f);
        if(informationCanvas!=null)Place(attributeDialog,0,0,1,1);
        attributeDialog.gameObject.AddComponent<Image>().color = new Color32(19, 35, 54, 255);
        DialogText(attributeDialog, heading, .86f, .99f, 26);
        return attributeDialog;
    }

    void CloseAttributeDialog()
    {
        if(trainingMediaTexture!=null)Destroy(trainingMediaTexture);
        trainingMediaTexture=null;
        informationBody = null;
        RestoreInformationCamera();
        if (attributeDialog != null)
        {
            var eventSystem=UnityEngine.EventSystems.EventSystem.current;
            var selected=eventSystem!=null?eventSystem.currentSelectedGameObject:null;
            if(selected!=null&&selected.transform.IsChildOf(attributeDialog))
                eventSystem.SetSelectedGameObject(null);
            attributeDialog.gameObject.SetActive(false);
            Destroy(attributeDialog.gameObject);
        }
        attributeDialog = null;
    }

    TMP_InputField DialogInput(RectTransform panel, string prompt, float y)
    {
        var input = Instantiate(inputTemplate, panel);
        input.onValueChanged = new TMP_InputField.OnChangeEvent();
        input.onEndEdit = new TMP_InputField.SubmitEvent();
        Place((RectTransform)input.transform, .04f, y, .96f, y + .105f);
        input.gameObject.SetActive(true);
        input.text = "";
        if (input.placeholder is TMP_Text placeholder) placeholder.text = prompt;
        if (informationBody != null && panel == informationBody)
        {
            if (input.targetGraphic != null) input.targetGraphic.color = InformationSurface;
            input.textComponent.color = InformationInk;
            if (input.placeholder != null) input.placeholder.color = InformationMuted;
        }
        return input;
    }

    TMP_Text DialogText(RectTransform panel, string value, float y, float top, float size)
    {
        var text = RailwayBimExplorer.Text("Nội dung", panel, itemTemplate, size);
        Place(text.rectTransform, .04f, y, .96f, top);
        text.text = value;
        if (informationBody != null && panel == informationBody) text.color = InformationInk;
        return text;
    }

    Button AttributeButton(RectTransform panel, string caption, float left, float right, Action action, float y = 0, float top = 1)
    {
        var button = Instantiate(itemTemplate, panel);
        button.name = caption;
        Place((RectTransform)button.transform, left, y, right, top);
        button.gameObject.SetActive(true);
        button.interactable = true;
        var hit = button.GetComponent<Image>() ?? button.gameObject.AddComponent<Image>();
        hit.enabled = true;
        hit.raycastTarget = true;
        hit.color = Color.white;
        button.targetGraphic = hit;
        RailwayBimExplorer.ColorButton(button, false);
        button.GetComponentInChildren<TMP_Text>(true).raycastTarget = false;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() => Run(action));
        SetAttributeButton(button, caption);
        if (informationBody != null && panel == informationBody) StyleInformationButton(button, false);
        return button;
    }

    static void SetAttributeButton(Button button, string caption) => button.GetComponentInChildren<TMP_Text>(true).text = caption;

    static void Place(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }
}
