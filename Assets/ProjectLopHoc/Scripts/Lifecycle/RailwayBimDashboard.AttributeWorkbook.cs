using System;
using System.Collections.Generic;
using System.Linq;

public sealed partial class RailwayBimDashboard
{
    sealed class AttributeImport
    {
        internal int Revision;
        internal readonly List<RailwayAttribute> Changes = new();
        internal readonly List<string> Summary = new();
        internal RailwayBimWorkbook.Preview Legacy;
    }

    AttributeImport pendingAttributes;

    AttributeImport PreviewAttributes(string path)
    {
        var plan = new AttributeImport { Revision = AttributeStore.Revision };
        var sheets = RailwayBimWorkbook.Read(path);
        var legacy = new List<RailwayBimWorkbook.Sheet>();
        foreach (var sheet in sheets)
        {
            bool technical = sheet.name == "Technical";
            string stage = technical ? RailwayBimAttributes.Technical :
                RailwayBimStages.All.FirstOrDefault(item => item.sheet == sheet.name)?.key;
            if (stage == null)
            {
                foreach (var row in sheet.rows)
                {
                    if (row.Values.Contains(RailwayBimAttributes.DeleteToken))
                        throw new ArgumentException("#DELETE chỉ dùng cho thông số hoặc một trong sáu sheet vòng đời.");
                    if (sheet.name != "Assets") continue;
                    if (!row.TryGetValue("AssetID", out var assetId) || !controller.Store.Assets.TryGetValue(assetId, out var asset))
                        throw new ArgumentException("AssetID trong sheet Assets không tồn tại.");
                    foreach (var cell in row.Where(c => c.Key != "DisplayName" && c.Key != "AssetID" &&
                        !string.IsNullOrWhiteSpace(c.Value)))
                    {
                        var property = typeof(BimAsset).GetProperty(cell.Key);
                        if (property == null || Convert.ToString(property.GetValue(asset),
                            System.Globalization.CultureInfo.InvariantCulture) != cell.Value)
                            throw new ArgumentException("Cột định danh hoặc liên kết không được thay đổi: " + cell.Key);
                    }
                }
                legacy.Add(sheet);
                continue;
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in sheet.rows)
            {
                if (!row.TryGetValue("AssetID", out string id) || !seen.Add(id))
                    throw new ArgumentException(sheet.name + ": AssetID thiếu, trùng hoặc nằm ngoài danh mục cấu kiện.");
                if (!AttributeStore.Contains(id))
                {
                    if (controller.Store.Assets.TryGetValue(id, out var group) && group.AssetType != "Component") continue;
                    throw new ArgumentException("AssetID không thuộc danh mục: " + id);
                }
                if (!controller.Store.Assets.ContainsKey(id) && id != controller.SelectedBridge?.assetId)
                    throw new ArgumentException("Chọn đúng cấu kiện cầu hoặc hạ tầng khi nhập workbook của cấu kiện đó: " + id);
                var current = AttributeSnapshot(id, stage);
                var changedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var cell in row)
                {
                    if (string.IsNullOrWhiteSpace(cell.Value) || cell.Key == "AssetID" || cell.Key.StartsWith("Unit:"))
                        continue;
                    if (cell.Key == "SchemaVersion" && cell.Value == "1" || cell.Key == "StageKey" && cell.Value == stage)
                        continue;
                    var parts = cell.Key.Split('|');
                    if (parts.Length > 4) throw new ArgumentException("Cột không đúng định dạng: " + cell.Key);
                    string alias = parts[0];
                    bool oldParameter = technical && alias.StartsWith("Parameter:", StringComparison.Ordinal);
                    if (oldParameter) alias = alias.Substring(10);
                    if (!technical && alias == "Status") alias = "ProfileStatus";
                    if (!technical && alias == "Notes" && controller.SelectedBridge?.assetId == id) alias = "ProfileNotes";
                    string key = AttributeStore.Resolve(id, stage, alias);
                    var matches = current.Where(a => string.Equals(a.FieldKey, key, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a.Label, alias, StringComparison.CurrentCultureIgnoreCase)).Take(2).ToArray();
                    if (matches.Length > 1) throw new ArgumentException("Cột không xác định duy nhất: " + alias);
                    var before = matches.FirstOrDefault();
                    key = before?.FieldKey ?? key;
                    if (!changedKeys.Add(key)) throw new ArgumentException("Nhiều cột cùng ánh xạ đến " + key);
                    bool delete = cell.Value == RailwayBimAttributes.DeleteToken;
                    if (!RailwayBimAttributes.CanEdit(stage, key, before?.Label ?? key))
                    {
                        if (!delete && before?.Value == cell.Value) continue;
                        throw new ArgumentException("Trường được bảo vệ: " + key);
                    }
                    if (delete && before == null) continue;
                    var type = parts.Length > 1 ? parts[1] : before?.DataType ?? "Text";
                    var unit = parts.Length > 2 ? parts[2] : before?.Unit ?? "";
                    if (oldParameter && row.TryGetValue("Unit:" + alias, out var oldUnit) && !string.IsNullOrWhiteSpace(oldUnit))
                        unit = oldUnit;
                    var label = parts.Length > 3 ? parts[3] : before?.Label ?? AttributeStore.Label(id, stage, key);
                    if (!delete && before != null && before.Value == cell.Value && before.DataType == type &&
                        before.Unit == unit && before.Label == label) continue;
                    var change = AttributeStore.Make(id, stage, key, label, cell.Value, type, unit, delete);
                    plan.Changes.Add(change);
                    plan.Summary.Add(id + " · " + sheet.name + " · " + label + "\n" +
                        (string.IsNullOrEmpty(before?.Value) ? "Chưa cập nhật" : before.Value) + " → " +
                        (delete ? "Xóa thuộc tính" : change.Value + (unit.Length == 0 ? "" : " [" + unit + "]")));
                }
            }
        }
        if (legacy.Any(s => s.name == "Lifecycle") && sheets.Any(s => RailwayBimStages.IsSheet(s.name)))
            throw new ArgumentException("Chỉ dùng sheet Lifecycle cũ hoặc bộ sáu sheet giai đoạn trong một lần nhập.");
        if (legacy.Count != 0)
        {
            plan.Legacy = RailwayBimWorkbook.Validate(controller.Store, legacy);
            if (!plan.Legacy.CanApply) throw new ArgumentException(plan.Legacy.ToString());
        }
        return plan;
    }

    void ShowAttributeImport(AttributeImport plan)
    {
        int page = 0, pageCount = Math.Max(1, (plan.Summary.Count + 2) / 3);
        var panel = OpenAttributeDialog("Xem trước Excel");
        var detail = DialogText(panel, "", .19f, .85f, 17);
        detail.overflowMode = TMPro.TextOverflowModes.Ellipsis;
        detail.richText = false;
        void Page()
        {
            detail.text = $"{plan.Changes.Count:N0} thay đổi · {plan.Changes.Select(a => a.AssetID).Distinct().Count():N0} cấu kiện" +
                (plan.Legacy == null ? "" : $"\n{plan.Legacy.sheets.Count} sheet định danh / nhật ký đã kiểm tra") +
                $"\nTrang {page + 1}/{pageCount}\n\n" + string.Join("\n\n", plan.Summary.Skip(page * 3).Take(3));
        }
        Page();
        AttributeButton(panel, "Trước", .04f, .19f, () => { page = Math.Max(page - 1, 0); Page(); }, .03f, .14f);
        AttributeButton(panel, "Sau", .20f, .35f, () => { page = Math.Min(page + 1, pageCount - 1); Page(); }, .03f, .14f);
        AttributeButton(panel, "Xác nhận nhập", .37f, .73f, Apply, .03f, .14f);
        AttributeButton(panel, "Hủy", .75f, .96f, () =>
        {
            pendingAttributes = null;
            applyButton.interactable = false;
            CloseAttributeDialog();
        }, .03f, .14f);
    }

    List<RailwayBimWorkbook.Sheet> ExportAttributes()
    {
        string selected = DisplayedID;
        var bridge = controller.SelectedBridge;
        var sheets = bridge != null
            ? RailwayInfrastructureWorkbook.Export(controller.BridgeStore, bridge)
            : RailwayBimWorkbook.ExportData(controller.Store, new[] { selected });
        if (!AttributeStore.Contains(selected)) return sheets;
        foreach (var sheet in sheets)
        {
            string stage = sheet.name == "Technical" ? RailwayBimAttributes.Technical :
                RailwayBimStages.All.FirstOrDefault(item => item.sheet == sheet.name)?.key;
            if (stage == null) continue;
            sheet.headers = new List<string> { "AssetID" };
            var row = new Dictionary<string, string> { ["AssetID"] = selected };
            foreach (var a in AttributeSnapshot(selected, stage))
            {
                string header = a.FieldKey + "|" + a.DataType + "|" + a.Unit + "|" + a.Label.Replace("|", " ");
                sheet.headers.Add(header);
                row.Add(header, a.Value);
            }
            sheet.rows = new List<Dictionary<string, string>> { row };
        }
        return sheets;
    }
}
