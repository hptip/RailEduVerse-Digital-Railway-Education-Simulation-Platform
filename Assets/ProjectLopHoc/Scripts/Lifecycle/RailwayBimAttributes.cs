using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SQLite;
using UnityEngine;
using PreserveForUnity = UnityEngine.Scripting.PreserveAttribute;
using UttVr.BridgePilot;

internal sealed class RailwayAttributeAsset
{
    internal string Id, Domain, Type, Section, Parent;
}

[PreserveForUnity]
internal sealed class RailwayAttribute
{
    [PreserveForUnity] public RailwayAttribute() {}
    [PreserveForUnity] public string AssetID { get; set; }
    [PreserveForUnity] public string Stage { get; set; }
    [PreserveForUnity] public string FieldKey { get; set; }
    [PreserveForUnity] public string Label { get; set; }
    [PreserveForUnity] public string Value { get; set; }
    [PreserveForUnity] public string DataType { get; set; }
    [PreserveForUnity] public string Unit { get; set; }
    [PreserveForUnity] public int Deleted { get; set; }
    [PreserveForUnity] public int Seed { get; set; }
}

internal sealed class RailwayBimAttributes
{
    internal const string Technical = "Technical", DeleteToken = "#DELETE";
    internal static readonly string[] ScopeNames = { "Cấu kiện hiện tại", "Cụm cấu kiện", "Cùng loại", "Đoạn tuyến", "Toàn danh mục" };
    static readonly HashSet<string> protectedKeys = new(new[]
    {
        "AssetID", "AssetKey", "GlobalId", "SourceGlobalId", "ParentAssetID", "ParentGlobalId", "ModelReference",
        "ModelSource", "AssetType", "ComponentType", "SchemaVersion", "StageKey", "Namespace", "ZoneID", "TrackID",
        "SegmentID", "BlockID", "ChainageStart", "ChainageEnd", "ModeledStation", "DisplayName", "Geometry",
        "Transform", "Position", "Rotation", "Scale", "ModelLength", "ModelWidth", "ModelHeight", "ModelBoundsX",
        "ModelBoundsY", "ModelBoundsZ", "RailAxialLength", "BeamAxialLength", "SurfaceArea", "Volume", "Status",
        "ReplacementAssetID", "MeshReference", "PrefabReference", "RendererReference", "TrainSpline",
        "Mã tài sản", "Mã định danh", "Liên kết mô hình", "Kích thước mô hình", "Cụm lắp ráp"
    }.Select(Normalize), StringComparer.Ordinal);

    sealed class Definition
    {
        internal readonly string Domain, Type, Key, Label, Stage, DataType, Unit, Method, Legacy;

        internal Definition(string domain, string type, string key, string label, string stage,
            string dataType, string unit, string method, string legacy)
        {
            (Domain, Type, Key, Label, Stage, DataType, Unit, Method, Legacy) =
                (domain, type, key, label, stage, dataType, unit, method, legacy);
        }
    }

    readonly SQLiteConnection db;
    readonly Dictionary<string, RailwayAttributeAsset> assets;
    readonly ILookup<string, Definition> byStage;
    readonly HashSet<string> profileIds;
    internal IReadOnlyCollection<string> ProfileIds => profileIds;
    internal int Revision => db.ExecuteScalar<int>("SELECT Revision FROM RailwayBimAttributeVersion WHERE Id=1");

    internal RailwayBimAttributes(SQLiteConnection db, IEnumerable<RailwayAttributeAsset> catalog, string dictionary)
    {
        this.db = db;
        assets = catalog.ToDictionary(item => item.Id, StringComparer.Ordinal);
        byStage = ParseDictionary(dictionary).ToLookup(item => item.Stage, StringComparer.Ordinal);
        db.RunInTransaction(() =>
        {
            db.Execute(@"CREATE TABLE IF NOT EXISTS RailwayBimAttributeValues (
                AssetID TEXT NOT NULL, Stage TEXT NOT NULL, FieldKey TEXT NOT NULL COLLATE NOCASE,
                Label TEXT NOT NULL, Value TEXT NOT NULL, DataType TEXT NOT NULL, Unit TEXT NOT NULL,
                Deleted INTEGER NOT NULL CHECK(Deleted IN (0,1)), Seed INTEGER NOT NULL CHECK(Seed IN (0,1)),
                PRIMARY KEY(AssetID,Stage,FieldKey))");
            db.Execute(@"CREATE TABLE IF NOT EXISTS RailwayBimAttributeProfiles (
                AssetID TEXT PRIMARY KEY NOT NULL, Section TEXT NOT NULL)");
            db.Execute("CREATE TABLE IF NOT EXISTS RailwayBimAttributeVersion (Id INTEGER PRIMARY KEY, Revision INTEGER NOT NULL)");
            db.Execute("INSERT OR IGNORE INTO RailwayBimAttributeVersion VALUES(1,0)");
        });
        profileIds = db.QueryScalars<string>("SELECT AssetID FROM RailwayBimAttributeProfiles").ToHashSet(StringComparer.Ordinal);
    }

    internal bool Contains(string id) => id != null && assets.ContainsKey(id);

    internal string[] Scope(string id, int scope)
    {
        var start = assets[id];
        return scope switch
        {
            0 => new[] { id },
            1 => string.IsNullOrEmpty(start.Parent) ? new[] { id } :
                assets.Values.Where(a => a.Domain == start.Domain && a.Parent == start.Parent).Select(a => a.Id).ToArray(),
            2 => assets.Values.Where(a => a.Domain == start.Domain && a.Type == start.Type).Select(a => a.Id).ToArray(),
            3 => assets.Values.Where(a => a.Section == start.Section).Select(a => a.Id).ToArray(),
            4 => assets.Keys.ToArray(),
            _ => throw new ArgumentException("Phạm vi không hợp lệ.")
        };
    }

    static string Normalize(string word) => string.Concat((word ?? "").Trim().Normalize(NormalizationForm.FormD)
        .ToLowerInvariant().Replace('đ','d').Where(char.IsLetterOrDigit));
    internal static bool Protected(string key) => protectedKeys.Contains(Normalize(key));
    internal static string[] Types = { "Text", "Number", "Date", "Boolean" };

    IEnumerable<Definition> Definitions(string id, string stage)
    {
        var asset = assets[id];
        return byStage[stage].Where(d => d.Domain == "Common" || d.Domain == asset.Domain && d.Type == asset.Type);
    }

    internal string Resolve(string id, string stage, string name)
    {
        name = (name ?? "").Trim();
        if (Protected(name)) return name;
        var normalized = Normalize(name);
        if (Definitions(id, stage).Any(d => string.Equals(d.Key, name, StringComparison.OrdinalIgnoreCase)))
            return Definitions(id, stage).First(d => string.Equals(d.Key, name, StringComparison.OrdinalIgnoreCase)).Key;
        var matches = Definitions(id, stage).Where(d => normalized == Normalize(d.Label) || normalized == Normalize(d.Key) ||
            !string.IsNullOrEmpty(d.Legacy) && normalized == Normalize(d.Legacy)).Select(d => d.Key).Distinct().Take(2).ToArray();
        if (matches.Length > 1) throw new ArgumentException("Tên thuộc tính không xác định duy nhất: " + name);
        return matches.FirstOrDefault() ?? name;
    }

    internal string Label(string id, string stage, string key)
    {
        var definition = Definitions(id, stage).FirstOrDefault(d => string.Equals(d.Key,key,StringComparison.OrdinalIgnoreCase));
        return definition?.Label ?? RailwayBimVietnamese.Text(key);
    }

    internal List<RailwayAttribute> Overrides(string id, string stage) => db.Query<RailwayAttribute>(
        "SELECT * FROM RailwayBimAttributeValues WHERE AssetID=? AND Stage=? ORDER BY FieldKey", id, stage);

    internal List<RailwayAttribute> Merge(string id, string stage, IEnumerable<RailwayAttribute> inherited)
    {
        var fields = inherited.GroupBy(f => f.FieldKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var patch in Overrides(id, stage))
        {
            if (patch.Deleted == 1) fields.Remove(patch.FieldKey);
            else if (patch.Seed == 0 || !fields.TryGetValue(patch.FieldKey, out var old) || string.IsNullOrWhiteSpace(old.Value))
                fields[patch.FieldKey] = patch;
        }
        return fields.Values.ToList();
    }

    internal RailwayAttribute Make(string id, string stage, string key, string label, string value, string type, string unit, bool delete)
    {
        if (!Contains(id) || stage != Technical && !RailwayBimStages.All.Any(item => item.key == stage))
            throw new ArgumentException("Cấu kiện hoặc giai đoạn không hợp lệ.");
        key = Resolve(id, stage, key);
        label = (label ?? key).Trim();
        type = (type ?? "Text").Trim();
        unit = (unit ?? "").Trim();
        value = (value ?? "").Trim();
        if (key.Length == 0 || key.Length > 90 || label.Length == 0 || label.Length > 120 ||
            key.Any(c => char.IsControl(c) || "|:#".Contains(c)) || label.Any(c => char.IsControl(c) || c == '|') ||
            "=+-@".Contains(key[0]))
            throw new ArgumentException("Tên trường không hợp lệ.");
        if (Protected(key) || Protected(label) || LegacyReadOnly(stage, key))
            throw new ArgumentException("Trường được bảo vệ: " + key);
        if (!Types.Contains(type) || unit.Length > 32 || unit.Any(c => char.IsControl(c) || c == '|') || value.Length > 8000)
            throw new ArgumentException("Kiểu, đơn vị hoặc độ dài giá trị không hợp lệ.");
        if ((type == "Date" || type == "Boolean") && unit != "")
            throw new ArgumentException("Ngày và Có/Không không có đơn vị.");
        if (!delete && value == DeleteToken) throw new ArgumentException("#DELETE dành riêng cho thao tác xóa.");
        if (!delete)
        {
            var legacy = stage == Technical ? null : RailwayBimStages.Get(stage).fields.FirstOrDefault(f => f.key == key);
            var d = Definitions(id, stage).FirstOrDefault(def => def.Key == key);
            if (legacy == null && d != null && (type != d.DataType || unit != d.Unit))
                throw new ArgumentException("Cần " + d.DataType + (d.Unit.Length == 0 ? "" : " · " + d.Unit) + " cho " + d.Label + ".");
            if (legacy != null && (type != legacy.type || unit != (legacy.unit ?? "")))
                throw new ArgumentException("Kiểu hoặc đơn vị không khớp trường hiện có: " + key);
            if (value.Length > 0)
            {
                RailwayBimStore.ValueValid(value, type);
                if (legacy != null && type == "Number" && double.Parse(value, System.Globalization.CultureInfo.InvariantCulture) < 0)
                    throw new ArgumentException("Trường không được âm: " + key);
                if (type == "Boolean" && value is not ("Có" or "Không"))
                    throw new ArgumentException("Giá trị Boolean dùng Có hoặc Không.");
            }
        }
        return new RailwayAttribute { AssetID=id,Stage=stage,FieldKey=key,Label=label,Value=delete?"":value,
            DataType=type,Unit=unit,Deleted=delete?1:0 };
    }

    static bool LegacyReadOnly(string stage, string key) => stage != Technical &&
        RailwayBimStages.Get(stage).fields.Any(f => f.readOnly && Normalize(f.key) == Normalize(key));

    internal static bool CanEdit(string stage, string key, string label) =>
        !Protected(key) && !Protected(label) && !LegacyReadOnly(stage, key);

    internal HashSet<string> Existing(string stage, string key)
    {
        var ids = db.QueryScalars<string>(
            "SELECT AssetID FROM RailwayBimAttributeValues WHERE Stage=? AND FieldKey=? AND Deleted=0", stage, key)
            .ToHashSet(StringComparer.Ordinal);
        var baseline = stage == Technical
            ? db.QueryScalars<string>("SELECT AssetID FROM AssetProperties WHERE Name=? COLLATE NOCASE", key)
            : db.QueryScalars<string>("SELECT AssetID FROM AssetStageFields WHERE StageKey=? AND FieldKey=? COLLATE NOCASE", stage, key);
        ids.UnionWith(baseline);
        ids.ExceptWith(db.QueryScalars<string>(
            "SELECT AssetID FROM RailwayBimAttributeValues WHERE Stage=? AND FieldKey=? AND Deleted=1", stage, key));
        return ids;
    }

    internal int Commit(IReadOnlyList<RailwayAttribute> changes, int expectedRevision, Action sameDatabaseWrites = null,
        bool addOnly = false)
    {
        var keys = new HashSet<(string, string, string)>();
        var checkedRows = changes.Select(item =>
        {
            var row = Make(item.AssetID,item.Stage,item.FieldKey,item.Label,item.Value,item.DataType,item.Unit,item.Deleted == 1);
            if (!keys.Add((row.AssetID,row.Stage,row.FieldKey.ToUpperInvariant())))
                throw new ArgumentException("Trùng AssetID/giai đoạn/trường: " + row.FieldKey);
            return row;
        }).ToArray();
        db.RunInTransaction(() =>
        {
            if (Revision != expectedRevision) throw new InvalidOperationException("Dữ liệu đã đổi. Hãy xem trước lại.");
            if (addOnly)
                foreach (var group in checkedRows.GroupBy(row => (row.Stage, row.FieldKey)))
                {
                    var existing = Existing(group.Key.Stage, group.Key.FieldKey);
                    if (group.Any(row => existing.Contains(row.AssetID)))
                        throw new InvalidOperationException("Thuộc tính đã tồn tại. Hãy kiểm tra lại phạm vi.");
                }
            foreach(var row in checkedRows) Write(row,false);
            sameDatabaseWrites?.Invoke();
            if(checkedRows.Length > 0 || sameDatabaseWrites != null)
                db.Execute("UPDATE RailwayBimAttributeVersion SET Revision=Revision+1 WHERE Id=1");
        });
        return checkedRows.Length;
    }

    void Write(RailwayAttribute row, bool newOnly)
    {
        var clause = newOnly ? "DO NOTHING" :
            "DO UPDATE SET Label=excluded.Label,Value=excluded.Value,DataType=excluded.DataType,Unit=excluded.Unit,Deleted=excluded.Deleted,Seed=0";
        db.Execute(@"INSERT INTO RailwayBimAttributeValues VALUES(?,?,?,?,?,?,?,?,?)
             ON CONFLICT(AssetID,Stage,FieldKey) " + clause, row.AssetID,row.Stage,row.FieldKey,row.Label,
             row.Value,row.DataType,row.Unit,row.Deleted,row.Seed);
    }

    internal void SeedProfiles(IReadOnlyCollection<string> preferred = null)
    {
        if (profileIds.Count > 0) return;
        var intended = new[] { "Z021-TR-S001-B001-C001", "Z021-TR-S001-B001-C004", "Z021-TR-S001-B001-C019",
            "BRIDGE-SO201-1HfwXIbME2yQxwO10KnFqY", "G2-Tunnel-Forest_02-R000-R07-A00", "G2-OCL-Open-P000-P0L-Mast" };
        if (intended.Any(id => !Contains(id))) throw new InvalidOperationException("Mẫu thiếu liên kết catalog.");
        var preferredSet=(preferred??Array.Empty<string>()).ToHashSet(StringComparer.Ordinal);
        var pilot = intended.Select(id => assets[id]).ToArray();
        foreach(var example in pilot)
            if (RailwayBimStages.All.Any(stage => !Definitions(example.Id,stage.key).Any()))
                throw new InvalidOperationException("Mẫu không đủ sáu giai đoạn: " + example.Id);
        var chosen = assets.Values.GroupBy(item => item.Section).SelectMany(section =>
        {
            var pinned = pilot.Where(item => item.Section == section.Key).ToArray();
            var already = pinned.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
            var buckets = section.Where(x => !already.Contains(x.Id)).GroupBy(x=>x.Type)
                .OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>new Queue<RailwayAttributeAsset>(x
                    .OrderByDescending(a=>preferredSet.Contains(a.Id)).ThenBy(a=>a.Parent,StringComparer.Ordinal).ThenBy(a=>a.Id,StringComparer.Ordinal))).ToArray();
            var selection = pinned.ToList();
            while (selection.Count < 150 && buckets.Any(q=>q.Count > 0))
                foreach(var bucket in buckets)
                    if(bucket.Count>0 && selection.Count<150) selection.Add(bucket.Dequeue());
            if(selection.Count != 150) throw new InvalidOperationException("Thiếu tài sản tại " + section.Key);
            return selection;
        }).ToArray();
        if(chosen.Length != 900) throw new InvalidOperationException("Cần 900 hồ sơ qua sáu đoạn.");
        db.RunInTransaction(() =>
        {
            foreach (var asset in chosen)
            {
                db.Execute("INSERT INTO RailwayBimAttributeProfiles VALUES(?,?)",asset.Id,asset.Section);
                var definitions = RailwayBimStages.All.SelectMany(stage=>Definitions(asset.Id,stage.key))
                    .Concat(Definitions(asset.Id,Technical));
                foreach(var d in definitions)
                {
                    if (Protected(d.Key) || LegacyReadOnly(d.Stage,d.Key)) continue;
                    const string suggested = "Hạng mục tham chiếu. ";
                    var value=d.Method.StartsWith(suggested,StringComparison.Ordinal)?d.Method:"";
                    var field = d.Stage == Technical ? null : RailwayBimStages.Get(d.Stage).fields.FirstOrDefault(f => f.key == d.Key);
                    var row = Make(asset.Id,d.Stage,d.Key,d.Label,value,field?.type ?? d.DataType,field?.unit ?? d.Unit,false);
                    row.Seed = 1;
                    Write(row,true);
                }
            }
        });
        profileIds.UnionWith(chosen.Select(x=>x.Id));
    }

    static IEnumerable<Definition> ParseDictionary(string text)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        bool quoted=false;
        foreach(char c in text.TrimStart('\ufeff'))
        {
            if(c=='"'){quoted=!quoted;continue;}
            if(c=='\r')continue;
            if(!quoted && (c==',' || c=='\n'))
            {
                fields.Add(field.ToString());field.Clear();
                if(c==',')continue;
                if(fields.Count==15 && fields[0]!="Domain" && fields[7]!="Identity" && fields[0]!="Track system")
                {
                    var stage=fields[7];
                    var type=fields[8]=="Enum"?"Text":fields[8];
                    yield return new Definition(fields[0],fields[1],fields[3],fields[4],stage,type,fields[9],fields[10],fields[14]);
                    if(stage=="Design") yield return new Definition(fields[0],fields[1],fields[3],fields[4],
                        Technical,type,fields[9],fields[10],fields[14]);
                }
                fields.Clear();
            } else field.Append(c);
        }
    }
}

public sealed partial class RailwayBimController
{
    RailwayBimAttributes attributes;
    internal RailwayBimAttributes Attributes
    {
        get
        {
            if (attributes != null) return attributes;
            var source = Resources.Load<TextAsset>("RailwayBimAttributeDictionary") ??
                throw new InvalidOperationException("Thiếu từ điển thuộc tính.");
            var repository = new RailwayBimAttributes(Store.Db, AttributeCatalog(), source.text);
            var preferred = Store.Db.ExecuteScalar<int>("SELECT count(*) FROM sqlite_master WHERE name='BimV3TrainingProfile'")==0
                ? Array.Empty<string>() : Store.Db.QueryScalars<string>("SELECT DISTINCT AssetID FROM BimV3TrainingProfile").ToArray();
            repository.SeedProfiles(preferred);
            return attributes = repository;
        }
    }

    IEnumerable<RailwayAttributeAsset> AttributeCatalog()
    {
        foreach(var item in Store.Assets.Values.Where(a=>a.AssetType=="Component" && a.ZoneID=="Z021"))
            yield return new RailwayAttributeAsset { Id=item.AssetID,Domain="Z021",Type=item.ComponentType,Section="rail",Parent=item.ParentAssetID };
        foreach(var item in zoneViewer.modularBridgeCatalog.entries.Where(i=>i.IsElement))
            yield return new RailwayAttributeAsset { Id=item.assetId,Domain="SO201",Type=item.ifcClass,Section="bridge",Parent=item.parentGlobalId };
        var catalog = zoneViewer.productionLoader.catalog.entries.ToDictionary(i=>i.globalId);
        foreach(var item in catalog.Values.Where(i=>i.IsElement))
        {
            var assembly=catalog[item.parentGlobalId];
            var zone=catalog[assembly.parentGlobalId].parentGlobalId;
            yield return new RailwayAttributeAsset { Id=item.assetId,Domain=item.ifcClass,
                Type=RailwayBimLogicalLayout.InfrastructureType(item,assembly.Label), Parent=assembly.globalId,
                Section=RailwayBimLogicalLayout.ForInfrastructure(item.assetId,zone).Key };
        }
    }
}
