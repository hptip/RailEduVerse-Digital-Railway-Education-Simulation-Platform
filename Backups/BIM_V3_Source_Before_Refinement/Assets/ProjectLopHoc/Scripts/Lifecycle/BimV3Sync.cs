using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Scripting;

[Preserve]
internal sealed class BimV3Mutation
{
    [Preserve] public BimV3Mutation() { }
    [Preserve] public string Id { get; set; }
    [Preserve] public string OperationId { get; set; }
    [Preserve] public int BaseRevision { get; set; }
    [Preserve] public string Snapshot { get; set; }
    [Preserve] public string BaseSnapshot { get; set; }
}

[Preserve]
internal sealed class BimV3Conflict
{
    [Preserve] public BimV3Conflict() { }
    [Preserve] public string OperationId { get; set; }
    [Preserve] public string Local { get; set; }
    [Preserve] public string Remote { get; set; }
    [Preserve] public string Baseline { get; set; }
}

internal static class BimV3ConflictFields
{
    static readonly FieldInfo[] fields = typeof(BimV3OperationData).GetFields(BindingFlags.Public | BindingFlags.Instance);
    internal static string Display(object value) => value switch
    {
        null => "",
        BimV3Measurement[] measurements => string.Join("\n", measurements.Select(
            item => FormattableString.Invariant($"{item.Name} | {item.Value:G} | {item.Unit}"))),
        BimV3ProfileField[] parameters => string.Join("\n", parameters.Select(item => $"{item.Key} | {item.Value} | {item.Unit}")),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };

    internal static IEnumerable<(FieldInfo Field, string Baseline, string Local, string Remote)> Compare(
        BimV3OperationData baseline, BimV3OperationData local, BimV3OperationData remote)
    {
        foreach (var field in fields)
        {
            string original = baseline == null ? "" : Display(field.GetValue(baseline));
            string left = Display(field.GetValue(local));
            string right = Display(field.GetValue(remote));
            if (left != right) yield return (field, original, left, right);
        }
    }

    internal static BimV3OperationData Merge(string baseline, string local, string remote, ISet<string> preferLocal)
    {
        var original = string.IsNullOrEmpty(baseline) ? null :
            JsonUtility.FromJson<BimV3Operations.SyncSnapshot>(baseline).Data;
        var working = JsonUtility.FromJson<BimV3Operations.SyncSnapshot>(local).Data;
        var server = JsonUtility.FromJson<BimV3Operations.SyncSnapshot>(remote).Data;
        foreach (var field in Compare(original, working, server).ToArray())
            if (field.Remote == field.Baseline || preferLocal.Contains(field.Field.Name))
                field.Field.SetValue(server, field.Field.GetValue(working));
        return server;
    }
}

[Serializable]
internal sealed class BimV3DeltaItem
{
    public long Cursor;
    public string MutationId, OperationId, Snapshot, Recorded;
    public int Revision;
}

internal sealed partial class BimV3Operations
{
    internal int SyncOwner { get; set; }

    void PrepareSyncTables()
    {
        db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3OutboxOwner (Id TEXT PRIMARY KEY,Owner INTEGER NOT NULL)");
        db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3ServerHead
            (OperationId TEXT PRIMARY KEY,Revision INTEGER NOT NULL,Snapshot TEXT NOT NULL)");
        db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3SyncCursor (Owner INTEGER PRIMARY KEY,Cursor INTEGER NOT NULL)");
        db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3Conflict
            (OperationId TEXT NOT NULL,Owner INTEGER NOT NULL,Local TEXT NOT NULL,Remote TEXT NOT NULL,Baseline TEXT NOT NULL,
            PRIMARY KEY(OperationId,Owner))");
        db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3RemoteEvent
            (Id TEXT PRIMARY KEY,OperationId TEXT NOT NULL,Revision INTEGER NOT NULL,State TEXT NOT NULL,
            Action TEXT NOT NULL,Payload TEXT NOT NULL,Recorded TEXT NOT NULL)");
        db.Execute("CREATE INDEX IF NOT EXISTS IX_BimV3RemoteEvent ON BimV3RemoteEvent(OperationId,Revision)");
        db.Execute("CREATE INDEX IF NOT EXISTS IX_BimV3Pending ON BimV3Outbox(Status,OperationId,Queued)");
    }

    int CurrentOwner() => !UttSession.Offline && UttSession.HasToken ? UttSession.UserId : SyncOwner;

    void Enqueue(string mutation, string id, SyncSnapshot snapshot, string now)
    {
        int owner = CurrentOwner();
        if (db.ExecuteScalar<int>("SELECT EXISTS(SELECT 1 FROM BimV3Conflict WHERE OperationId=?)", id) != 0)
            throw new InvalidOperationException("Hãy giải quyết xung đột trước khi tạo phiên bản mới.");
        var previous = db.QueryScalars<string>(@"SELECT Snapshot FROM BimV3Outbox
            WHERE OperationId=? AND Status='Pending' ORDER BY rowid DESC LIMIT 1", id).SingleOrDefault() ??
            db.ExecuteScalar<string>("SELECT Snapshot FROM BimV3ServerHead WHERE OperationId=?", id) ?? "";
        var revision = string.IsNullOrEmpty(previous) ? 0 : JsonUtility.FromJson<SyncSnapshot>(previous).Revision;
        db.Execute(@"INSERT INTO BimV3Outbox (Id,OperationId,BaseRevision,Snapshot,Queued,BaseSnapshot)
            VALUES(?,?,?,?,?,?)", mutation, id, revision, JsonUtility.ToJson(snapshot), now, previous);
        db.Execute("INSERT INTO BimV3OutboxOwner VALUES(?,?)", mutation, owner);
    }

    internal int LocalPending => db.ExecuteScalar<int>(@"SELECT count(*) FROM BimV3Outbox o
        LEFT JOIN BimV3OutboxOwner u USING(Id) WHERE o.Status='Pending' AND coalesce(u.Owner,0)=0");
    internal int Pending(int owner) => db.ExecuteScalar<int>(@"SELECT count(*) FROM BimV3Outbox o
        JOIN BimV3OutboxOwner u USING(Id) WHERE o.Status='Pending' AND u.Owner=?", owner);

    internal void AssignLocalQueue(int owner)
    {
        if (owner <= 0 || owner != CurrentOwner()) throw new InvalidOperationException("Cần phiên đăng nhập hợp lệ.");
        db.Execute(@"INSERT INTO BimV3OutboxOwner SELECT Id,? FROM BimV3Outbox
            WHERE Status='Pending' AND Id NOT IN(SELECT Id FROM BimV3OutboxOwner WHERE Owner<>0)
            ON CONFLICT(Id) DO UPDATE SET Owner=excluded.Owner WHERE Owner=0", owner);
    }

    internal List<BimV3Mutation> Queue(int owner) => db.Query<BimV3Mutation>(@"SELECT o.* FROM BimV3Outbox o
        JOIN BimV3OutboxOwner u USING(Id) WHERE o.Status='Pending' AND u.Owner=? ORDER BY o.rowid LIMIT 40", owner);
    internal long Cursor(int owner) => db.ExecuteScalar<long>("SELECT Cursor FROM BimV3SyncCursor WHERE Owner=?", owner);
    internal List<BimV3Conflict> Conflicts(int owner) => db.Query<BimV3Conflict>(
        "SELECT OperationId,Local,Remote,Baseline FROM BimV3Conflict WHERE Owner=? ORDER BY OperationId LIMIT 40", owner);

    void RecordHead(string id, int revision, string payload) => db.Execute(@"INSERT INTO BimV3ServerHead VALUES(?,?,?)
        ON CONFLICT(OperationId) DO UPDATE SET Revision=excluded.Revision,Snapshot=excluded.Snapshot
            WHERE excluded.Revision>BimV3ServerHead.Revision", id, revision, payload);

    internal void Acknowledge(BimV3Mutation item)
    {
        db.RunInTransaction(() =>
        {
            var snapshot = JsonUtility.FromJson<SyncSnapshot>(item.Snapshot);
            RecordHead(item.OperationId, snapshot.Revision, item.Snapshot);
            db.Execute("UPDATE BimV3Outbox SET Status='Sent' WHERE Id=?", item.Id);
        });
    }

    internal void MarkConflict(int owner, BimV3Mutation item, string remote)
    {
        db.RunInTransaction(() =>
        {
            var latest = db.ExecuteScalar<string>(@"SELECT Snapshot FROM BimV3Outbox WHERE OperationId=?
                AND Status IN ('Pending','Conflict') ORDER BY rowid DESC LIMIT 1", item.OperationId) ?? item.Snapshot;
            db.Execute(@"INSERT INTO BimV3Conflict VALUES(?,?,?,?,?)
                ON CONFLICT(OperationId,Owner) DO UPDATE SET Remote=excluded.Remote", item.OperationId, owner,
                latest, remote ?? "", item.BaseSnapshot ?? "");
            db.Execute("UPDATE BimV3Outbox SET Status='Conflict' WHERE OperationId=? AND Status='Pending'", item.OperationId);
        });
    }

    void StoreRemote(string id, SyncSnapshot snapshot, string when, int minRevision)
    {
        var old = Read(Official, id);
        db.Execute(@"INSERT INTO BimV3Operation VALUES(?,?,?,?,?,?,?,?,?,?,?,?)
            ON CONFLICT(Id) DO UPDATE SET State=excluded.State,Revision=excluded.Revision,Payload=excluded.Payload,
            Updated=excluded.Updated,Due=excluded.Due,Title=excluded.Title", id, Official,
            snapshot.Namespace, snapshot.AssetId, snapshot.Stage, snapshot.Kind, snapshot.State,
            Math.Max(minRevision, Math.Max(old?.Revision ?? 0, snapshot.Revision)),
            JsonUtility.ToJson(snapshot.Data), when, snapshot.Data.Due ?? "", snapshot.Data.Title);
    }

    internal void MergePage(int owner, long cursor, BimV3DeltaItem[] items)
    {
        db.RunInTransaction(() =>
        {
            foreach (var item in items ?? Array.Empty<BimV3DeltaItem>())
            {
                var snapshot = JsonUtility.FromJson<SyncSnapshot>(item.Snapshot);
                if (!assetExists(new BimV3AssetKey(snapshot.Namespace, snapshot.AssetId)))
                    throw new InvalidOperationException("Tài sản từ máy chủ chưa khớp catalog hiện tại.");
                bool local = db.ExecuteScalar<int>("SELECT EXISTS(SELECT 1 FROM BimV3OperationEvent WHERE Id=?)",
                    item.MutationId) != 0;
                var pending = db.Query<BimV3Mutation>(@"SELECT * FROM BimV3Outbox WHERE OperationId=?
                    AND Status IN ('Pending','Conflict') ORDER BY rowid LIMIT 1", item.OperationId).SingleOrDefault();
                var head = db.ExecuteScalar<int>("SELECT Revision FROM BimV3ServerHead WHERE OperationId=?", item.OperationId);
                if (!local)
                {
                    db.Execute(@"INSERT OR IGNORE INTO BimV3RemoteEvent VALUES(?,?,?,?,?,?,?)", item.MutationId,
                        item.OperationId, snapshot.Revision, snapshot.State, "Đồng bộ từ máy chủ",
                        JsonUtility.ToJson(snapshot.Data), item.Recorded);
                    if (snapshot.Revision > head)
                    {
                        if (pending != null) MarkConflict(owner, pending, item.Snapshot);
                        else StoreRemote(item.OperationId, snapshot, item.Recorded, 0);
                    }
                }
                RecordHead(item.OperationId, item.Revision, item.Snapshot);
            }
            db.Execute(@"INSERT INTO BimV3SyncCursor VALUES(?,?) ON CONFLICT(Owner) DO UPDATE SET Cursor=max(Cursor,excluded.Cursor)",
                owner, cursor);
        });
    }

    internal void Resolve(int owner, BimV3Conflict conflict, ISet<string> preferLocal = null)
    {
        if (owner <= 0 || owner != CurrentOwner() || string.IsNullOrEmpty(conflict.Remote))
            throw new InvalidOperationException("Cần tải phiên bản máy chủ và đăng nhập để xử lý.");
        var remote = JsonUtility.FromJson<SyncSnapshot>(conflict.Remote);
        if (!assetExists(new BimV3AssetKey(remote.Namespace, remote.AssetId)))
            throw new InvalidOperationException("Mã cấu kiện từ máy chủ không khớp catalog.");
        db.RunInTransaction(() =>
        {
            string id = conflict.OperationId;
            var actual = Conflicts(owner).FirstOrDefault(item => item.OperationId == id);
            if (actual == null || actual.Remote != conflict.Remote)
                throw new InvalidOperationException("Xung đột đã thay đổi, hãy mở lại.");
            string now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            RecordHead(id, remote.Revision, conflict.Remote);
            StoreRemote(id, remote, now, remote.Revision);
            db.Execute("UPDATE BimV3Outbox SET Status='Abandoned' WHERE OperationId=? AND Status='Conflict'", id);
            db.Execute("DELETE FROM BimV3Conflict WHERE OperationId=? AND Owner=?", id, owner);
            if (preferLocal == null) return;
            var stored = Read(Official, id);
            var merged = BimV3ConflictFields.Merge(conflict.Baseline, conflict.Local, conflict.Remote, preferLocal);
            Save(Official, stored.Asset, stored.Stage, Enum.Parse<BimV3OperationKind>(stored.Kind),
                merged, id, stored.Revision, remote.State);
        });
    }
}

internal sealed class BimV3SyncService
{
    [Serializable] sealed class Push
    {
        public string MutationId, OperationId;
        public int BaseRevision;
        public BimV3Operations.SyncSnapshot Snapshot;
    }
    [Serializable] sealed class Reply
    {
        public string message, Remote;
        public int Revision;
    }
    [Serializable] sealed class Delta
    {
        public long Cursor;
        public bool More;
        public BimV3DeltaItem[] Items;
    }

    readonly BimV3Operations store;
    internal bool Running { get; private set; }
    internal string Status { get; private set; } = "Chưa đồng bộ";
    internal BimV3SyncService(BimV3Operations store) { this.store = store; }

    internal IEnumerator Run(Action finished)
    {
        if (Running) yield break;
        int owner = UttSession.UserId;
        string token = UttSession.Token;
        var bridge = DataBridge.Instance;
        if (bridge == null || bridge.Offline || owner <= 0 || !UttSession.HasToken)
        {
            Status = "Ngoại tuyến · phiên online chưa xác thực";
            finished();
            yield break;
        }
        Running = true;
        Status = "Đang đồng bộ";
        try
        {
            var root = bridge.BimV3Endpoint;
            var queue = store.Queue(owner);
            foreach (var mutation in queue)
            {
                if (UttSession.Token != token) { Status = "Phiên đăng nhập đã đổi"; yield break; }
                var snapshot = JsonUtility.FromJson<BimV3Operations.SyncSnapshot>(mutation.Snapshot);
                using var req = new UnityWebRequest(root + "/mutations", "POST");
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Push
                {
                    MutationId = mutation.Id, OperationId = mutation.OperationId, BaseRevision = mutation.BaseRevision,
                    Snapshot = snapshot
                })));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Authorization", "Bearer " + token);
                req.timeout = 12;
                yield return req.SendWebRequest();
                var reply = Decode<Reply>(req);
                if (req.responseCode == 409)
                {
                    store.MarkConflict(owner, mutation, reply?.Remote);
                    Status = "Có xung đột cần xử lý";
                    break;
                }
                if (req.result != UnityWebRequest.Result.Success || reply?.Revision != snapshot.Revision)
                { Status = Error(req, reply); yield break; }
                store.Acknowledge(mutation);
            }
            long cursor = store.Cursor(owner);
            for (int page = 0; page < 10; page++)
            {
                if (UttSession.Token != token) { Status = "Phiên đăng nhập đã đổi"; yield break; }
                using var req = UnityWebRequest.Get(root + "/delta?after=" + cursor.ToString(CultureInfo.InvariantCulture));
                req.timeout = 12;
                req.SetRequestHeader("Authorization", "Bearer " + token);
                yield return req.SendWebRequest();
                var delta = Decode<Delta>(req);
                if (req.result != UnityWebRequest.Result.Success || delta?.Items == null)
                { Status = Error(req, Decode<Reply>(req)); yield break; }
                store.MergePage(owner, delta.Cursor, delta.Items);
                if (!delta.More) break;
                cursor = delta.Cursor;
            }
            Status = store.Conflicts(owner).Count > 0 ? "Có xung đột cần xử lý" :
                store.Pending(owner) > 0 ? "Đã lưu · còn trong hàng đợi" : "Đã đồng bộ";
        }
        finally { Running = false; finished(); }
    }

    static T Decode<T>(UnityWebRequest req) where T : class
    {
        var value = req.downloadHandler?.text;
        if (string.IsNullOrWhiteSpace(value) || value[0] != '{') return null;
        try { return JsonUtility.FromJson<T>(value); } catch (ArgumentException) { return null; }
    }

    static string Error(UnityWebRequest req, Reply reply) => req.responseCode switch
    {
        401 => "Phiên đã hết hạn · đăng nhập lại",
        403 => "Tài khoản chưa có quyền BIM cho dự án hoặc cấu kiện",
        0 => "Mất kết nối · dữ liệu vẫn ở hàng đợi",
        _ => reply?.message ?? "Đồng bộ chưa hoàn tất"
    };
}
