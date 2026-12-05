using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SQLite;
using UnityEngine;

[Serializable]
internal sealed class BimV3Measurement
{
    public string Name, Unit;
    public double Value;
}

[Serializable]
internal sealed class BimV3ProfileField
{
    public string Key, Value, Unit;
}

[Serializable]
internal sealed class BimV3OperationData
{
    public string Title, Category, SourceRef, Date, Person, Location, Condition, Notes, Due, Result, RelatedId, VerificationId;
    public string Priority, Materials, Successor, DocumentUri, MediaType, DocumentRevision;
    public long DocumentBytes;
    public double EstimatedCost, ActualCost;
    public BimV3Measurement[] Measurements = Array.Empty<BimV3Measurement>();
    public BimV3ProfileField[] Fields = Array.Empty<BimV3ProfileField>();
}

internal enum BimV3OperationKind { Inspection, Defect, WorkOrder, Maintenance, Replacement, Document, TechnicalProfile, StageRecord }

internal sealed class BimV3Operation
{
    public BimV3Operation() { }
    public string Id { get; set; }
    public string Workspace { get; set; }
    public string Namespace { get; set; }
    public string AssetId { get; set; }
    public string Stage { get; set; }
    public string Kind { get; set; }
    public string State { get; set; }
    public int Revision { get; set; }
    public string Payload { get; set; }
    public string Updated { get; set; }
    public string Due { get; set; }
    public string Title { get; set; }
    public BimV3AssetKey Asset => new(Namespace, AssetId);
    public BimV3OperationData Read() => JsonUtility.FromJson<BimV3OperationData>(Payload);
}

internal sealed class BimV3OperationEvent
{
    public BimV3OperationEvent() { }
    public string Id { get; set; }
    public string OperationId { get; set; }
    public string State { get; set; }
    public int Revision { get; set; }
    public string Action { get; set; }
    public string Payload { get; set; }
    public string Recorded { get; set; }
}

internal sealed partial class BimV3Operations
{
    internal const string Official = "Official";
    const int SchemaVersion = 1;
    readonly SQLiteConnection db;
    readonly Func<BimV3AssetKey, bool> assetExists;

    public BimV3Operations(SQLiteConnection database, Func<BimV3AssetKey, bool> assetExists)
    {
        db = database;
        this.assetExists = assetExists;
        db.RunInTransaction(() =>
        {
            db.Execute("CREATE TABLE IF NOT EXISTS BimV3OperationsMigration (Version INTEGER PRIMARY KEY)");
            if (db.ExecuteScalar<int>("SELECT max(Version) FROM BimV3OperationsMigration") > SchemaVersion)
                throw new InvalidOperationException("Phiên bản hồ sơ nghiệp vụ mới hơn ứng dụng.");
            db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3Operation (
                Id TEXT PRIMARY KEY NOT NULL, Workspace TEXT NOT NULL, Namespace TEXT NOT NULL, AssetId TEXT NOT NULL,
                Stage TEXT NOT NULL, Kind TEXT NOT NULL, State TEXT NOT NULL, Revision INTEGER NOT NULL, Payload TEXT NOT NULL,
                Updated TEXT NOT NULL, Due TEXT NOT NULL, Title TEXT NOT NULL)");
            db.Execute(@"CREATE INDEX IF NOT EXISTS IX_BimV3OperationAsset
                ON BimV3Operation(Workspace,Namespace,AssetId,Stage,Updated DESC,Id DESC)");
            db.Execute(@"CREATE INDEX IF NOT EXISTS IX_BimV3OperationDue
                ON BimV3Operation(Workspace,Kind,Due,State)");
            db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3OperationEvent (
                Id TEXT PRIMARY KEY NOT NULL, OperationId TEXT NOT NULL, Revision INTEGER NOT NULL, State TEXT NOT NULL,
                Action TEXT NOT NULL, Payload TEXT NOT NULL, Recorded TEXT NOT NULL, UNIQUE(OperationId,Revision))");
            db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3Outbox (
                Id TEXT PRIMARY KEY NOT NULL, OperationId TEXT NOT NULL, BaseRevision INTEGER NOT NULL,
                Snapshot TEXT NOT NULL, Queued TEXT NOT NULL, BaseSnapshot TEXT NOT NULL, Status TEXT NOT NULL DEFAULT 'Pending')");
            db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3Bookmark (
                Id TEXT PRIMARY KEY NOT NULL, Workspace TEXT NOT NULL, Name TEXT NOT NULL, Payload TEXT NOT NULL)");
            db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3ScenarioRun (
                Code TEXT PRIMARY KEY NOT NULL, Workspace TEXT NOT NULL, Namespace TEXT NOT NULL,
                AssetId TEXT NOT NULL, Step INTEGER NOT NULL)");
            PrepareSyncTables();
            db.Execute("INSERT OR IGNORE INTO BimV3OperationsMigration VALUES(?)", SchemaVersion);
        });
    }

    public static string TrainingWorkspace() => "Training:" + Guid.NewGuid().ToString("N");

    internal string FindTrainingAsset(string section, string type) =>
        db.ExecuteScalar<string>(@"SELECT AssetID FROM BimV3TrainingProfile WHERE SectionKey=? AND TypeKey=?
            ORDER BY AssetID LIMIT 1", section, type);

    internal BimV3ScenarioRun ReadScenario(string code) => db.Query<BimV3ScenarioRun>(
        "SELECT * FROM BimV3ScenarioRun WHERE Code=?", code).SingleOrDefault();

    internal void SaveScenario(BimV3ScenarioRun run) => db.Execute(@"INSERT INTO BimV3ScenarioRun VALUES(?,?,?,?,?)
        ON CONFLICT(Code) DO UPDATE SET Workspace=excluded.Workspace,Namespace=excluded.Namespace,AssetId=excluded.AssetId,Step=excluded.Step",
        run.Code, run.Workspace, run.Namespace, run.AssetId, run.Step);

    internal List<BimV3Bookmark> Bookmarks(string workspace) => db.Query<BimV3Bookmark>(
        "SELECT Id,Name,Payload FROM BimV3Bookmark WHERE Workspace=? ORDER BY Name,Id LIMIT 100", workspace);

    internal void SaveBookmark(string workspace, string name, BimV3Viewpoint view, string id = null)
    {
        ValidateWorkspace(workspace);
        name = name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new ArgumentException("Nhập tên góc nhìn từ 1 đến 100 ký tự.");
        if (id != null) db.Execute("UPDATE BimV3Bookmark SET Name=? WHERE Workspace=? AND Id=?", name, workspace, id);
        else
        {
            if (db.ExecuteScalar<int>("SELECT count(*) FROM BimV3Bookmark WHERE Workspace=?", workspace) >= 100)
                throw new InvalidOperationException("Đã lưu 100 góc nhìn. Xóa góc nhìn cũ để lưu thêm.");
            db.Execute("INSERT INTO BimV3Bookmark VALUES(?,?,?,?)", Guid.NewGuid().ToString("N"), workspace, name, JsonUtility.ToJson(view));
        }
    }

    internal void DeleteBookmark(string workspace, string id) =>
        db.Execute("DELETE FROM BimV3Bookmark WHERE Workspace=? AND Id=?", workspace, id);

    internal sealed class DraftEdit
    {
        internal BimV3Operation Item;
        internal BimV3OperationData Data;
    }

    internal List<DraftEdit> PreviewDraftWorkbook(string workspace, string path)
    {
        var sheet = RailwayBimWorkbook.ReadOperationSheet(path);
        if (sheet.rows.Count == 0 || sheet.rows.Count > 100) throw new ArgumentException("Nhập từ 1 đến 100 hồ sơ mỗi lượt.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var edits = new List<DraftEdit>();
        foreach (var row in sheet.rows)
        {
            string Cell(string field) => row.TryGetValue(field, out var value) ? value?.Trim() ?? "" :
                throw new ArgumentException("Thiếu cột " + field + ".");
            string id = Cell("RecordID");
            if (!ids.Add(id)) throw new ArgumentException("Mã hồ sơ lặp trong bảng tính.");
            var item = Read(workspace, id);
            if (item == null || item.AssetId != Cell("AssetID") || item.Namespace != Cell("Namespace") ||
                item.Kind != Cell("Kind") || item.Stage != Cell("Stage") || workspace != Cell("Workspace") ||
                item.State != "Draft" || item.State != Cell("State") ||
                item.Revision.ToString(CultureInfo.InvariantCulture) != Cell("Revision"))
                throw new ArgumentException("Chỉ nhập lại bản nháp đúng mã, phạm vi và phiên bản từ tệp đã xuất: " + id);
            var data = item.Read();
            var before = JsonUtility.ToJson(data);
            data.Title = Cell("Title"); data.Date = Cell("Day"); data.Due = Cell("Due");
            data.Person = Cell("Responsible"); data.Condition = Cell("Condition"); data.Notes = Cell("Notes");
            data.Result = Cell("Result");
            if (JsonUtility.ToJson(data) == before) continue;
            Validate(Enum.Parse<BimV3OperationKind>(item.Kind), item.State, data);
            edits.Add(new DraftEdit { Item = item, Data = data });
        }
        if (edits.Count == 0) throw new ArgumentException("Không có nội dung nháp đã chỉnh sửa.");
        return edits;
    }

    internal void ApplyDraftWorkbook(string workspace, IReadOnlyList<DraftEdit> edits)
    {
        // SQLite-net uses savepoints for nested transactions. The outer boundary preserves the whole workbook.
        db.RunInTransaction(() =>
        {
            foreach (var edit in edits)
                Save(workspace, edit.Item.Asset, edit.Item.Stage, Enum.Parse<BimV3OperationKind>(edit.Item.Kind),
                    edit.Data, edit.Item.Id, edit.Item.Revision, "Draft");
        });
    }

    public BimV3Operation Read(string workspace, string id) =>
        string.IsNullOrWhiteSpace(id) ? null : db.Query<BimV3Operation>(
            "SELECT * FROM BimV3Operation WHERE Workspace=? AND Id=?", workspace, id).SingleOrDefault();

    public List<BimV3Operation> Page(string workspace, BimV3AssetKey? key = null, string stage = null,
        BimV3OperationKind? kind = null, string term = null, int offset = 0, int limit = 25, string dueMode = null,
        string sort = null)
    {
        var sql = "SELECT * FROM BimV3Operation WHERE Workspace=?";
        var args = new List<object> { workspace };
        if (key.HasValue)
        {
            sql += " AND Namespace=? AND AssetId=?";
            args.Add(key.Value.Namespace); args.Add(key.Value.AssetID);
        }
        if (!string.IsNullOrEmpty(stage)) { sql += " AND Stage=?"; args.Add(stage); }
        if (kind.HasValue) { sql += " AND Kind=?"; args.Add(kind.ToString()); }
        AddDueFilter(ref sql, args, dueMode);
        if (!string.IsNullOrWhiteSpace(term))
        {
            sql += " AND (instr(lower(Title),lower(?))>0 OR instr(lower(AssetId),lower(?))>0)";
            args.Add(term.Trim()); args.Add(term.Trim());
        }
        sql += sort == "due" ? " ORDER BY Due='',Due,Updated DESC,Id DESC LIMIT ? OFFSET ?" :
            " ORDER BY Updated DESC,Id DESC LIMIT ? OFFSET ?";
        args.Add(Math.Clamp(limit, 1, 100)); args.Add(Math.Max(0, offset));
        return db.Query<BimV3Operation>(sql, args.ToArray());
    }

    public List<BimV3OperationEvent> History(string workspace, string id, int offset = 0, int limit = 25) =>
        db.Query<BimV3OperationEvent>(@"SELECT e.* FROM (
                SELECT * FROM BimV3OperationEvent WHERE OperationId=?
                UNION ALL SELECT * FROM BimV3RemoteEvent WHERE OperationId=?
            ) e JOIN BimV3Operation o ON o.Id=e.OperationId
            WHERE o.Workspace=? ORDER BY e.Revision DESC,e.Recorded DESC LIMIT ? OFFSET ?",
            id, id, workspace, Math.Clamp(limit, 1, 100), Math.Max(0, offset));

    public BimV3Operation LatestInspection(string workspace, BimV3AssetKey key) =>
        db.Query<BimV3Operation>(@"SELECT * FROM BimV3Operation
            WHERE Workspace=? AND Namespace=? AND AssetId=? AND State='Confirmed' AND Kind='Inspection'
            ORDER BY Updated DESC,Id DESC LIMIT 1", workspace, key.Namespace, key.AssetID).SingleOrDefault();

    public int OpenCount(string workspace, BimV3AssetKey key, BimV3OperationKind kind) =>
        db.ExecuteScalar<int>(@"SELECT count(*) FROM BimV3Operation WHERE Workspace=? AND Namespace=? AND AssetId=? AND Kind=?
           AND State NOT IN ('Closed','Done')", workspace, key.Namespace, key.AssetID, kind.ToString());

    public int Count(string workspace, BimV3OperationKind kind, string dueThrough = "", bool openOnly = true) =>
        db.ExecuteScalar<int>(@"SELECT count(*) FROM BimV3Operation WHERE Workspace=? AND Kind=?
            AND (?='' OR (Due<>'' AND Due<=?)) AND (?=0 OR State NOT IN ('Closed','Done','Confirmed'))",
            workspace, kind.ToString(), dueThrough, dueThrough, openOnly ? 1 : 0);

    public IEnumerable<string> MatchingAssets(string workspace, BimV3OperationKind kind, string mode = null)
    {
        var sql = "SELECT DISTINCT AssetId FROM BimV3Operation WHERE Workspace=? AND Kind=?";
        var args = new List<object> { workspace, kind.ToString() };
        AddDueFilter(ref sql, args, mode);
        return db.QueryScalars<string>(sql, args.ToArray());
    }

    [UnityEngine.Scripting.Preserve]
    sealed class ConditionRow
    {
        [UnityEngine.Scripting.Preserve] public ConditionRow() { }
        [UnityEngine.Scripting.Preserve] public string AssetId { get; set; }
        [UnityEngine.Scripting.Preserve] public string Payload { get; set; }
    }

    public Dictionary<string, string> Conditions(string workspace) =>
        db.Query<ConditionRow>(@"SELECT o.AssetId,o.Payload FROM BimV3Operation o
            WHERE o.Workspace=? AND o.Kind='Inspection' AND o.State='Confirmed'
            AND NOT EXISTS (SELECT 1 FROM BimV3Operation n WHERE n.Workspace=o.Workspace AND n.Namespace=o.Namespace
                AND n.AssetId=o.AssetId AND n.Kind=o.Kind AND n.State=o.State AND
                  (n.Updated>o.Updated OR (n.Updated=o.Updated AND n.Id>o.Id)))", workspace)
            .GroupBy(row => row.AssetId).ToDictionary(group => group.Key, group =>
                JsonUtility.FromJson<BimV3OperationData>(group.First().Payload)?.Condition ?? "", StringComparer.Ordinal);

    static void AddDueFilter(ref string sql, List<object> args, string dueMode)
    {
        if (dueMode is not ("open" or "due" or "overdue")) return;
        sql += " AND State NOT IN ('Closed','Done')";
        if (dueMode == "open") return;
        sql += dueMode == "overdue" ? " AND Due<>'' AND Due<?" : " AND Due>=? AND Due<=?";
        args.Add(DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (dueMode == "due") args.Add(DateTime.Today.AddDays(30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    public BimV3Coverage Coverage(string workspace, BimV3AssetKey key, string type)
    {
        if (db.ExecuteScalar<int>(@"SELECT EXISTS(SELECT 1 FROM BimV3Operation WHERE Workspace=? AND Namespace=? AND AssetId=?)",
            workspace, key.Namespace, key.AssetID) == 0) return BimV3Coverage.None;
        var flags = BimV3Coverage.Events;
        if (workspace != Official) return flags;
        flags |= BimV3Coverage.UserData;
        if (db.ExecuteScalar<int>(@"SELECT EXISTS(SELECT 1 FROM BimV3Operation
          WHERE Workspace=? AND Namespace=? AND AssetId=? AND Kind='Document' AND State='Confirmed')",
          workspace, key.Namespace, key.AssetID) != 0) flags |= BimV3Coverage.VerifiedEvidence;
        var technical = db.Query<BimV3Operation>(@"SELECT * FROM BimV3Operation
            WHERE Workspace=? AND Namespace=? AND AssetId=? AND Kind='TechnicalProfile' AND State='Confirmed'
            ORDER BY Updated DESC,Id DESC LIMIT 1", workspace, key.Namespace, key.AssetID).SingleOrDefault()?.Read();
        if (technical != null)
        {
            flags |= BimV3Coverage.Basic;
            if (BimV3ProfileRepository.HasTechnical(type, (technical.Fields ?? Array.Empty<BimV3ProfileField>())
                .Select(field => (field.Key, field.Value)))) flags |= BimV3Coverage.Technical;
        }
        if (db.ExecuteScalar<int>(@"SELECT count(DISTINCT Stage) FROM BimV3Operation
            WHERE Workspace=? AND Namespace=? AND AssetId=? AND Kind='StageRecord' AND State='Confirmed'",
            workspace, key.Namespace, key.AssetID) == RailwayBimStages.All.Length) flags |= BimV3Coverage.Lifecycle;
        return flags;
    }

    internal IEnumerable<string> CompleteAssetIds(Func<BimV3AssetKey, string> resolveType)
    {
        foreach (var profile in db.Query<BimV3Operation>(@"SELECT p.* FROM BimV3Operation p
            WHERE p.Workspace='Official' AND p.Kind='TechnicalProfile' AND p.State='Confirmed'
              AND NOT EXISTS(SELECT 1 FROM BimV3Operation n WHERE n.Workspace=p.Workspace AND n.Namespace=p.Namespace
                  AND n.AssetId=p.AssetId AND n.Kind=p.Kind AND n.State=p.State
                  AND (n.Updated>p.Updated OR n.Updated=p.Updated AND n.Id>p.Id))
              AND (SELECT count(DISTINCT Stage) FROM BimV3Operation r WHERE r.Workspace=p.Workspace
                  AND r.Namespace=p.Namespace AND r.AssetId=p.AssetId AND r.Kind='StageRecord' AND r.State='Confirmed')=6"))
        {
            if (BimV3ProfileRepository.HasTechnical(resolveType(profile.Asset),
                (profile.Read().Fields ?? Array.Empty<BimV3ProfileField>()).Select(field => (field.Key, field.Value))))
                yield return profile.AssetId;
        }
    }

    public BimV3Operation Save(string workspace, BimV3AssetKey asset, string stage, BimV3OperationKind kind,
        BimV3OperationData data, string id = null, int expectedRevision = 0, string state = null)
    {
        ValidateWorkspace(workspace);
        if (!assetExists(asset)) throw new ArgumentException("Mã cấu kiện không tồn tại trong catalog.");
        RailwayBimStages.Get(stage);
        BimV3Operation saved = null;
        db.RunInTransaction(() =>
        {
            var old = Read(workspace, id);
            if (id != null && (old == null || old.Revision != expectedRevision || old.Namespace != asset.Namespace ||
                old.AssetId != asset.AssetID || old.Stage != stage || old.Kind != kind.ToString()))
                throw new InvalidOperationException("Hồ sơ đã đổi phiên bản. Hãy mở lại trước khi lưu.");
            state ??= old?.State ?? States(kind)[0];
            string action = ValidateTransition(kind, old?.State, state);
            Validate(kind, state, data);
            ValidateRelated(workspace, asset, kind, state, data, old);
            if (old != null && action == "Chuyển trạng thái" && state == "Confirmed")
                action = "Xác nhận";
            var now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            var payload = JsonUtility.ToJson(data);
            saved = new BimV3Operation
            {
                Id = old?.Id ?? Guid.NewGuid().ToString("N"), Workspace = workspace, Namespace = asset.Namespace,
                AssetId = asset.AssetID, Stage = stage, Kind = kind.ToString(), State = state, Revision = (old?.Revision ?? 0) + 1,
                Payload = payload, Due = data.Due ?? "", Updated = now, Title = data.Title.Trim()
            };
            db.Execute(@"INSERT INTO BimV3Operation VALUES(?,?,?,?,?,?,?,?,?,?,?,?)
                ON CONFLICT(Id) DO UPDATE SET State=excluded.State,Revision=excluded.Revision,Payload=excluded.Payload,
                Updated=excluded.Updated,Due=excluded.Due,Title=excluded.Title", saved.Id, workspace,
                asset.Namespace, asset.AssetID, stage, saved.Kind, state, saved.Revision, payload, now, saved.Due, saved.Title);
            string mutation = Guid.NewGuid().ToString("N");
            db.Execute("INSERT INTO BimV3OperationEvent VALUES(?,?,?,?,?,?,?)",
                mutation, saved.Id, saved.Revision, state, action, payload, now);
            if (workspace == Official && state != "Draft")
            {
                var snapshot = new SyncSnapshot { Namespace = asset.Namespace, AssetId = asset.AssetID, Stage = stage,
                    Kind = saved.Kind, State = state, Revision = saved.Revision, Data = data };
                Enqueue(mutation, saved.Id, snapshot, now);
            }
        });
        return saved;
    }

    [Serializable]
    internal sealed class SyncSnapshot
    {
        public string Namespace, AssetId, Stage, Kind, State;
        public int Revision;
        public BimV3OperationData Data;
    }

    void ValidateRelated(string workspace, BimV3AssetKey asset, BimV3OperationKind kind, string state,
        BimV3OperationData data, BimV3Operation old)
    {
        BimV3Operation Link(string id)
        {
            var item = Read(workspace, id);
            if (item == null || item.Id == old?.Id || item.Namespace != asset.Namespace || item.AssetId != asset.AssetID)
                throw new ArgumentException("Liên kết phải là mã hồ sơ khác của cùng cấu kiện và cùng chế độ quản lý.");
            return item;
        }
        if (!string.IsNullOrWhiteSpace(data.RelatedId))
        {
            var parent = Link(data.RelatedId);
            string required = kind switch
            {
                BimV3OperationKind.Defect => nameof(BimV3OperationKind.Inspection),
                BimV3OperationKind.WorkOrder => nameof(BimV3OperationKind.Defect),
                BimV3OperationKind.Maintenance or BimV3OperationKind.Replacement => nameof(BimV3OperationKind.WorkOrder),
                _ => null
            };
            if (required != null && parent.Kind != required)
                throw new ArgumentException("Loại hồ sơ liên kết không phù hợp.");
            if (kind == BimV3OperationKind.Defect && parent.State != "Confirmed")
                throw new ArgumentException("Phiếu kiểm tra liên kết phải được xác nhận.");
        }
        if (kind != BimV3OperationKind.Defect || state != "Closed") return;
        var confirmation = Link(data.VerificationId);
        if (confirmation.Kind != nameof(BimV3OperationKind.Inspection) || confirmation.State != "Confirmed" ||
            confirmation.Id == data.RelatedId || string.CompareOrdinal(confirmation.Read().Date, data.Date) < 0)
            throw new ArgumentException("Cần một phiếu kiểm tra lại đã xác nhận, sau hoặc cùng ngày phát hiện.");
    }

    public static IReadOnlyList<string> Next(BimV3OperationKind kind, string state)
    {
        if (kind == BimV3OperationKind.Defect) return state switch
        {
            "Open" => new[] { "Monitoring", "Handling" }, "Monitoring" => new[] { "Handling", "Closed" },
            "Handling" => new[] { "Monitoring", "Closed" }, "Closed" => new[] { "Open" }, _ => Array.Empty<string>()
        };
        var order = States(kind);
        int index = Array.IndexOf(order, state);
        if (index >= 0 && index < order.Length - 1) return new[] { order[index + 1] };
        if (state == "Done" && kind == BimV3OperationKind.WorkOrder) return new[] { "Assigned" };
        return Array.Empty<string>();
    }

    static string[] States(BimV3OperationKind kind) => kind switch
    {
        BimV3OperationKind.Defect => new[] { "Open", "Monitoring", "Handling", "Closed" },
        BimV3OperationKind.WorkOrder => new[] { "Planned", "Assigned", "InProgress", "Review", "Done" },
        _ => new[] { "Draft", "Confirmed" }
    };

    static string ValidateTransition(BimV3OperationKind kind, string previous, string state)
    {
        if (previous == null && state == States(kind)[0]) return "Tạo hồ sơ";
        if (previous == state) return state == "Confirmed" ? "Đính chính" : "Cập nhật";
        if (previous != null && Next(kind, previous).Contains(state))
            return previous is "Done" or "Closed" ? "Mở lại" : "Chuyển trạng thái";
        throw new InvalidOperationException("Không thể chuyển đến trạng thái này.");
    }

    static void ValidateWorkspace(string workspace)
    {
        if (workspace == Official || (workspace?.StartsWith("Training:", StringComparison.Ordinal) == true &&
            Guid.TryParseExact(workspace.Substring(9), "N", out _)) || workspace == "Test") return;
        throw new ArgumentException("Phạm vi dữ liệu không hợp lệ.");
    }

    static void Validate(BimV3OperationKind kind, string state, BimV3OperationData data)
    {
        if (data == null || string.IsNullOrWhiteSpace(data.Title) || data.Title.Length > 160)
            throw new ArgumentException("Nhập tiêu đề từ 1 đến 160 ký tự.");
        if (!string.IsNullOrWhiteSpace(data.Date)) RailwayBimStore.DateValid(data.Date);
        if (!string.IsNullOrWhiteSpace(data.Due)) RailwayBimStore.DateValid(data.Due);
        if (!string.IsNullOrEmpty(data.Date) && !string.IsNullOrEmpty(data.Due) &&
            string.CompareOrdinal(data.Due, data.Date) < 0) throw new ArgumentException("Hạn phải từ ngày ghi nhận trở đi.");
        if (JsonUtility.ToJson(data).Length > 24000) throw new ArgumentException("Nội dung hồ sơ quá dài.");
        var measurements = data.Measurements ?? Array.Empty<BimV3Measurement>();
        if (measurements.Length > 25 || measurements.Any(m => m == null || string.IsNullOrWhiteSpace(m.Name) ||
            string.IsNullOrWhiteSpace(m.Unit) || double.IsNaN(m.Value) || double.IsInfinity(m.Value)))
            throw new ArgumentException("Mỗi phép đo cần tên, số hữu hạn và đơn vị. Tối đa 25 phép đo.");
        var fields = data.Fields ?? Array.Empty<BimV3ProfileField>();
        if (fields.Length > 50 || fields.Any(field => field == null || string.IsNullOrWhiteSpace(field.Key) || field.Key.Length > 80) ||
            fields.Select(field => field.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() != fields.Length)
            throw new ArgumentException("Tối đa 50 khóa kỹ thuật khác nhau, mỗi khóa từ 1 đến 80 ký tự.");
        if ((kind == BimV3OperationKind.TechnicalProfile || kind == BimV3OperationKind.StageRecord) &&
            state == "Confirmed" && fields.Length == 0 && string.IsNullOrWhiteSpace(data.Notes))
            throw new ArgumentException("Hãy lưu ít nhất một thông số hoặc diễn giải có nguồn.");
        if (new[] { data.EstimatedCost, data.ActualCost }.Any(cost => cost < 0 || double.IsNaN(cost) || double.IsInfinity(cost)))
            throw new ArgumentException("Chi phí phải là số không âm.");
        if (kind == BimV3OperationKind.Inspection && state == "Confirmed" &&
            (string.IsNullOrWhiteSpace(data.Date) || string.IsNullOrWhiteSpace(data.Person) ||
            string.IsNullOrWhiteSpace(data.Condition) || string.IsNullOrWhiteSpace(data.Notes)))
            throw new ArgumentException("Xác nhận kiểm tra cần ngày, người thực hiện, tình trạng và ghi nhận.");
        if (kind == BimV3OperationKind.Defect && new[] { data.Date, data.Notes, data.Priority }.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Khiếm khuyết cần ngày phát hiện, diễn giải và mức ưu tiên.");
        if (kind == BimV3OperationKind.WorkOrder && state != "Planned" && string.IsNullOrWhiteSpace(data.Person))
            throw new ArgumentException("Công việc cần người phụ trách trước khi giao.");
        if ((kind == BimV3OperationKind.WorkOrder && state is "Review" or "Done" ||
            (kind == BimV3OperationKind.Maintenance || kind == BimV3OperationKind.Replacement) && state == "Confirmed") &&
            string.IsNullOrWhiteSpace(data.Result)) throw new ArgumentException("Hãy ghi kết quả thực hiện.");
        if (kind == BimV3OperationKind.Document && (state == "Confirmed" || !string.IsNullOrWhiteSpace(data.DocumentUri)))
            ValidateDocument(data);
    }

    static void ValidateDocument(BimV3OperationData data)
    {
        if (!Uri.TryCreate(data.DocumentUri, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.UserInfo) || string.IsNullOrWhiteSpace(uri.Host))
            throw new ArgumentException("Dùng địa chỉ HTTPS của tài liệu.");
        var extension = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
        var type = extension switch
        {
            ".pdf" => "application/pdf", ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp", ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", _ => ""
        };
        if (type == "" || !string.Equals(data.MediaType, type, StringComparison.OrdinalIgnoreCase) ||
            data.DocumentBytes <= 0 || data.DocumentBytes > 25L * 1024 * 1024)
            throw new ArgumentException("Định dạng hoặc kích thước khai báo không hợp lệ. Giới hạn 25 MiB.");
    }
}
