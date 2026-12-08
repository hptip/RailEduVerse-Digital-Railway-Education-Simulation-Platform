using System;
using System.IO;
using System.Text;
using SQLite;
using UnityEditor;
using UnityEngine;

public sealed class Aim2BusinessPreview : EditorWindow
{
    public const string CandidateName = "AIM2_CP02_BusinessProbe.sqlite";
    string assetId = "";
    string profile = "";
    Vector2 scroll;

    public static string CandidatePath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp", CandidateName));

    [MenuItem("Tools/UTT/BIM/AIM 2.0 · Xem thử hồ sơ")]
    static void Open() => GetWindow<Aim2BusinessPreview>("Hồ sơ AIM 2.0");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Dữ liệu đào tạo. Cửa sổ đọc bản thử SQLite trong Temp.", MessageType.Info);
        assetId = EditorGUILayout.TextField("Mã tài sản", assetId);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Đọc hồ sơ"))
                LoadProfile(assetId);
            if (GUILayout.Button("Đọc lựa chọn BIM hiện tại"))
            {
                var controller = FindFirstObjectByType<RailwayBimController>();
                var selected = Selection.activeGameObject;
                var id = controller?.SelectedBridge?.assetId ?? controller?.SelectedID;
                if (string.IsNullOrWhiteSpace(id) && selected != null)
                    id = selected.name;
                if (string.IsNullOrWhiteSpace(id))
                    profile = "Chưa có mã tài sản từ lựa chọn. Hãy chọn cấu kiện hoặc nhập mã.";
                else
                {
                    assetId = id;
                    LoadProfile(id);
                }
            }
        }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.SelectableLabel(profile, EditorStyles.wordWrappedLabel,
            GUILayout.MinHeight(EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(profile),
                Mathf.Max(position.width - 32f, 180f))));
        EditorGUILayout.EndScrollView();
    }

    void LoadProfile(string identity)
    {
        try { profile = ReadProfile(identity.Trim()); }
        catch (Exception error) { profile = error.Message; }
    }

    public static string ReadProfile(string identity)
    {
        if (!File.Exists(CandidatePath))
            throw new FileNotFoundException("Thiếu bản thử AIM 2.0.", CandidatePath);

        using var db = new SQLiteConnection(CandidatePath, SQLiteOpenFlags.ReadOnly);
        if (db.ExecuteScalar<int>("PRAGMA user_version") != 2)
            throw new InvalidDataException("Bản thử AIM 2.0 cần schema v2.");

        var matches = db.Query<AssetInfo>(
            "SELECT a.AssetKey,a.AssetId,a.DisplayName,a.Level,a.Section,a.System,p.AssetId AS ParentId," +
            "t.Name AS TypeName,s.Scope FROM Assets a LEFT JOIN Assets p ON a.ParentKey=p.AssetKey " +
            "JOIN ScopeAssets s ON s.Asset=a.AssetKey " +
            "JOIN AssetTypeAssignments x ON x.AssetKey=a.AssetKey JOIN AssetTypes t USING(AssetTypeKey) " +
            "WHERE a.AssetId=? OR a.LegacyId=? OR a.AssetKey=? LIMIT 2", identity, identity, identity);
        if (matches.Count != 1)
            throw new InvalidOperationException("Không có một hồ sơ duy nhất cho mã đã chọn.");
        var a = matches[0];
        var text = new StringBuilder()
            .AppendLine(a.DisplayName).AppendLine(a.AssetId)
            .AppendLine($"Đoạn {a.Section} · Hệ {a.System} · Cấp {a.Level}")
            .AppendLine($"Cấp cha {a.ParentId ?? "—"}")
            .AppendLine($"Mẫu đào tạo {a.TypeName}");
        Lines(db, text, "Kích thước bao mô hình",
            "SELECT Axis||' = '||round(ExtentMm,3)||' mm' AS Value FROM GeometryMeasurements WHERE AssetKey=? ORDER BY Axis",
            a.AssetKey);
        Lines(db, text, "Thông số và quan sát",
            "SELECT p.Label||' · '||coalesce(v.TextValue,cast(v.NumberValue AS TEXT)," +
            "CASE v.BoolValue WHEN 0 THEN 'Không' WHEN 1 THEN 'Có' END)||coalesce(' '||p.Unit,'') AS Value " +
            "FROM PropertyValues v JOIN PropertyDefinitions p USING(PropertyKey) " +
            "WHERE v.OwnerKey=? AND v.State='Known' ORDER BY p.Label", a.AssetKey);
        Lines(db, text, "Vòng đời theo phạm vi",
            "SELECT 'Thiết kế '||d.Approved||' · Bàn giao '||h.HandedOver||' · Vận hành '||o.Commissioned AS Value " +
            "FROM DesignPackages d JOIN WorkPackages w ON w.Design=d.Id " +
            "JOIN HandoverPackages h ON h.Work=w.Id JOIN OperationalRecords o ON o.Work=w.Id WHERE d.Scope=?", a.Scope);
        Lines(db, text, "Nhật ký cấu kiện",
            "SELECT Date||' · '||Subject AS Value FROM LifecycleEvents WHERE Asset=? ORDER BY Date DESC LIMIT 32", a.AssetKey);
        Lines(db, text, "Hư hỏng và bảo trì",
            "SELECT t.Label||' · '||CASE w.Status WHEN 'Completed' THEN 'Đã hoàn thành' " +
            "WHEN 'AwaitingReview' THEN 'Chờ xác nhận' WHEN 'InProgress' THEN 'Đang thực hiện' " +
            "ELSE 'Chưa giao' END||coalesce(' · '||r.Result,'') AS Value FROM Defects d " +
            "JOIN DefectTypes t ON t.Method=d.Method JOIN Inspections i ON i.Id=d.Inspection " +
            "JOIN InspectionPlans p ON p.Id=i.Plan JOIN MaintenancePlans m ON m.Defect=d.Id " +
            "JOIN WorkOrders w ON w.Plan=m.Id LEFT JOIN MaintenanceResults r ON r.WorkOrder=w.Id " +
            "WHERE p.Asset=? ORDER BY w.Opened DESC LIMIT 32", a.AssetKey);
        return text.ToString();
    }

    static void Lines(SQLiteConnection db, StringBuilder text, string title, string query, string key)
    {
        text.AppendLine().AppendLine(title);
        var rows = db.Query<ProfileLine>(query, key);
        if (rows.Count == 0)
            text.AppendLine("Chưa có bản ghi trong phạm vi hồ sơ.");
        else
            foreach (var row in rows)
                text.AppendLine(row.Value);
    }

    public sealed class AssetInfo
    {
        public string AssetKey { get; set; }
        public string AssetId { get; set; }
        public string DisplayName { get; set; }
        public string Level { get; set; }
        public string Section { get; set; }
        public string System { get; set; }
        public string ParentId { get; set; }
        public string TypeName { get; set; }
        public string Scope { get; set; }
    }

    public sealed class ProfileLine
    {
        public string Value { get; set; }
    }
}
