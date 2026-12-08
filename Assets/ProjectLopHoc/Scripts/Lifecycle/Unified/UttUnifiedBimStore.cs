using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using SQLite;
using UnityEngine;

internal enum BimValueState { NotApplicable, Unknown, Known }

[UnityEngine.Scripting.Preserve]
internal sealed class UttBimAsset
{
    public string AssetKey { get; set; }
    public string AssetId { get; set; }
    public string ParentKey { get; set; }
    public string InternalKey { get; set; }
    public string LegacyId { get; set; }
    public string DisplayName { get; set; }
    public string Level { get; set; }
    public string TypeKey { get; set; }
    public string TypeCode { get; set; }
    public string Section { get; set; }
    public string System { get; set; }
    public string Location { get; set; }
    public double? StartM { get; set; }
    public double? EndM { get; set; }
    public string ViewerKey => LegacyId ?? InternalKey;
}

[UnityEngine.Scripting.Preserve]
internal sealed class UttBimDefinition
{
    public string FieldKey { get; set; }
    public string Stage { get; set; }
    public string Label { get; set; }
    public string ValueType { get; set; }
    public string Unit { get; set; }
    public string Meaning { get; set; }
    public int ReadOnly { get; set; }
    public string Choices { get; set; }
}

[UnityEngine.Scripting.Preserve]
internal sealed class UttBimStoredValue
{
    public string FieldKey { get; set; }
    public string AssetKey { get; set; }
    public int State { get; set; }
    public string EntryLabel { get; set; }
    public string TextValue { get; set; }
    public double? NumberValue { get; set; }
    public int? BoolValue { get; set; }
    public UttBimValue AsValue() => new((BimValueState)State, NumberValue?.ToString("R", CultureInfo.InvariantCulture)
        ?? (BoolValue.HasValue ? (BoolValue == 1 ? "TRUE" : "FALSE") : TextValue ?? ""), EntryLabel);
}

internal readonly struct UttBimValue : IEquatable<UttBimValue>
{
    internal readonly BimValueState State;
    internal readonly string Text;
    internal readonly string Label;
    internal UttBimValue(BimValueState state, string text = "", string label = null)
    {
        State = state;
        Text = state == BimValueState.Known ? text : "";
        Label = label;
    }
    internal string Excel => State == BimValueState.Unknown ? "?" : State == BimValueState.Known ? Text : "";
    internal string View => State == BimValueState.Unknown ? "Chưa có dữ liệu" : Text;
    public bool Equals(UttBimValue other) => State == other.State && string.Equals(Text ?? "", other.Text ?? "", StringComparison.Ordinal);
}

internal sealed class UttBimEdit
{
    internal string AssetKey, FieldKey, Address;
    internal UttBimValue Value;
}

[UnityEngine.Scripting.Preserve]
internal sealed class UttBimHistory
{
    public string EventID { get; set; }
    public string AssetKey { get; set; }
    public string Stage { get; set; }
    public string EventType { get; set; }
    public string DateISO { get; set; }
    public string Description { get; set; }
    public string Result { get; set; }
    public string Document { get; set; }
    public string Notes { get; set; }
}

[UnityEngine.Scripting.Preserve]
internal sealed class UttBimBinding
{
    public string AssetKey { get; set; }
    public string Zone { get; set; }
    public string OwnerZone { get; set; }
    public string VisualZone { get; set; }
}

internal sealed class UttUnifiedBimStore : IDisposable
{
    internal const string TitleField = "Identity.DisplayName";
    internal static readonly Regex AssetIdPattern = new(@"\AYTHL-D[0-9]{2}-[A-Z]{3}-[A-Z0-9]{2}-[A-Z]{3}-[0-9]{6}\z", RegexOptions.CultureInvariant);
    static readonly Regex FieldKeyPattern = new(@"\A[A-Za-z][A-Za-z0-9_.-]{0,79}\z", RegexOptions.CultureInvariant);
    internal static readonly string[] Stages = new[] { "Technical" }.Concat(RailwayBimStages.All.Select(x => x.key)).ToArray();
    internal readonly SQLiteConnection Db;
    internal readonly IReadOnlyList<UttBimAsset> Assets;
    internal readonly Dictionary<string, UttBimAsset> ByKey, ById, ByViewerKey;
    internal readonly Dictionary<string, UttBimDefinition> Definitions;
    internal readonly ILookup<string, string> Coverage;
    internal readonly HashSet<string> BoundKeys;
    readonly ILookup<string, string> applicability;
    internal int Revision => Db.ExecuteScalar<int>("SELECT Revision FROM Dataset WHERE Id=1");
    internal string RegistryHash => Db.ExecuteScalar<string>("SELECT RegistryHash FROM Dataset WHERE Id=1");

    internal UttUnifiedBimStore(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) InstallSeed(path);
        Db = new SQLiteConnection(path);
        try
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // The SQLite Web VFS flushes the database size record and committed pages on xSync.
            Db.ExecuteScalar<string>("PRAGMA journal_mode=MEMORY");
            Db.Execute("PRAGMA synchronous=FULL");
#endif
            Db.Execute("PRAGMA foreign_keys=ON");
            var schema=Db.ExecuteScalar<int>("SELECT SchemaVersion FROM Dataset WHERE Id=1");
            if (schema is < 1 or > 3)
                throw new InvalidDataException("Phiên bản dữ liệu BIM không tương thích.");
            if (schema == 1) UpgradeProfiles();
            if (schema < 3) UpgradeVietnameseNames();
            Assets = Db.Query<UttBimAsset>("SELECT * FROM Assets WHERE Retired=0 ORDER BY AssetId");
            ByKey = Assets.ToDictionary(a => a.AssetKey, StringComparer.Ordinal);
            ById = Assets.ToDictionary(a => a.AssetId, StringComparer.Ordinal);
            ByViewerKey = Assets.ToDictionary(a => a.ViewerKey, StringComparer.Ordinal);
            Definitions = Db.Query<UttBimDefinition>("SELECT * FROM Definitions").ToDictionary(x => x.FieldKey, StringComparer.Ordinal);
            Coverage = Db.Query<UttBimBinding>("SELECT AssetKey, Zone FROM AssetCoverage").ToLookup(x => x.AssetKey, x => x.Zone);
            BoundKeys = Db.QueryScalars<string>("SELECT DISTINCT AssetKey FROM ModelBinding").ToHashSet(StringComparer.Ordinal);
            applicability = Db.Query<ApplicabilityRow>("SELECT TypeKey,FieldKey FROM Applicability").ToLookup(row => row.TypeKey, row => row.FieldKey);
        }
        catch { Db.Dispose(); throw; }
    }

    void UpgradeVietnameseNames()
    {
        var source=Resources.Load<TextAsset>("UttUnifiedBimNameUpgrade");
        if(source==null)throw new FileNotFoundException("Thiếu bảng tên cấu kiện tiếng Việt.");
        try
        {
            Db.RunInTransaction(() =>
            {
                foreach(var line in source.text.Split('\n',StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts=line.TrimEnd('\r').Split('\t');
                    if(parts.Length!=3)throw new InvalidDataException("Dòng tên cấu kiện không hợp lệ.");
                    Db.Execute("UPDATE Assets SET DisplayName=? WHERE AssetKey=? AND DisplayName=?",
                        parts[2],parts[0],parts[1]);
                }
                Db.Execute("UPDATE Dataset SET SchemaVersion=3,Revision=Revision+1 WHERE Id=1 AND SchemaVersion=2");
                Db.Execute("INSERT INTO ImportRevisions VALUES(?,NULL,'VietnameseNameUpgrade',?)",
                    Revision,DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture));
            });
        }
        finally{Resources.UnloadAsset(source);}
    }

    void UpgradeProfiles()
    {
        var source=Resources.Load<TextAsset>("UttUnifiedBimProfileUpgrade");
        if(source==null)throw new FileNotFoundException("Thiếu từ điển nâng cấp BIM.");
        try
        {
            Db.RunInTransaction(() =>
            {
                foreach(var line in source.text.Split('\n',StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts=line.TrimEnd('\r').Split('\t');
                    if(parts[0]=="D"&&parts.Length==9)
                        Db.Execute("INSERT INTO Definitions VALUES(?,?,?,?,?,?,?,?)",
                            parts[1],parts[2],parts[3],parts[4],parts[5],parts[6],
                            int.Parse(parts[7],CultureInfo.InvariantCulture),parts[8]);
                    else if(parts[0]=="A"&&parts.Length==3)
                        Db.Execute("INSERT INTO Applicability VALUES(?,?)",parts[1],parts[2]);
                    else if(parts[0]=="G"&&parts.Length==6)
                        Db.Execute(@"INSERT INTO AssetValues VALUES
                              (?,?,2,NULL,NULL,?,NULL,0),(?,?,2,NULL,NULL,?,NULL,0),(?,?,2,NULL,NULL,?,NULL,0)",
                            parts[1],parts[2]+"X",double.Parse(parts[3],CultureInfo.InvariantCulture),
                            parts[1],parts[2]+"Y",double.Parse(parts[4],CultureInfo.InvariantCulture),
                            parts[1],parts[2]+"Z",double.Parse(parts[5],CultureInfo.InvariantCulture));
                    else throw new InvalidDataException("Dòng nâng cấp từ điển BIM không hợp lệ.");
                }
                Db.Execute("UPDATE Dataset SET SchemaVersion=2,Revision=Revision+1 WHERE Id=1 AND SchemaVersion=1");
                Db.Execute("INSERT INTO ImportRevisions VALUES(?,NULL,'ProfileUpgrade',?)",
                    Revision,DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture));
            });
        }
        finally{Resources.UnloadAsset(source);}
    }

    [UnityEngine.Scripting.Preserve]
    sealed class ApplicabilityRow
    {
        public string TypeKey { get; set; }
        public string FieldKey { get; set; }
    }

    static void InstallSeed(string path)
    {
        var resource = Resources.Load<TextAsset>("UttUnifiedBimSeed");
        if (resource == null) throw new FileNotFoundException("Thiếu seed BIM.");
        byte[] bytes;
        try
        {
            using var compressed = new MemoryStream(resource.bytes, false);
            using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            bytes = output.ToArray();
        }
        finally { Resources.UnloadAsset(resource); }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
#if UNITY_WEBGL && !UNITY_EDITOR
        var pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            using var source = new SQLiteConnection(":memory:");
            source.Deserialize(bytes, "main", SQLite3.DeserializeFlags.ReadOnly);
            source.Backup(path);
        }
        finally { pin.Free(); }
#else
        var pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(pending, bytes);
            File.Move(pending, path);
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
#endif
    }

    internal IEnumerable<string> DefaultFields(string type) => applicability[type];

    internal Dictionary<string, UttBimValue> Values(UttBimAsset asset)
    {
        var fields = applicability[asset.TypeKey].ToDictionary(key => key, _ => new UttBimValue(BimValueState.Unknown), StringComparer.Ordinal);
        foreach (var stored in Db.Query<UttBimStoredValue>("SELECT * FROM AssetValues WHERE AssetKey=?", asset.AssetKey))
            fields[stored.FieldKey] = stored.AsValue();
        fields[TitleField] = new UttBimValue(BimValueState.Known, asset.DisplayName);
        return fields;
    }

    internal List<UttBimHistory> History(string assetKey, string stage, int limit) => Db.Query<UttBimHistory>(
        "SELECT * FROM AssetHistory WHERE AssetKey=? AND Stage=? ORDER BY DateISO DESC,EventID DESC LIMIT ?", assetKey, stage, limit);

    internal UttBimValue Parse(UttBimDefinition field, string input, string unit = null, string label = null)
    {
        ValidateDefinition(field);
        if (field.ValueType == "Number") UnitFactor(unit ?? field.Unit,field.Unit);
        else if (!string.IsNullOrEmpty(unit) && unit != field.Unit) throw new ArgumentException("Đơn vị không phù hợp.");
        string value = (input ?? "").Trim();
        if (value.Length == 0) return new UttBimValue(BimValueState.NotApplicable);
        if (value == "?") return new UttBimValue(BimValueState.Unknown, label:label);
        if (value.Length > 16000 || label?.Length > 192) throw new ArgumentException("Thuộc tính vượt giới hạn độ dài.");
        if (field.ValueType == "Number")
        {
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number))
                throw new ArgumentException("Giá trị số không hợp lệ.");
            number *= UnitFactor(unit ?? field.Unit, field.Unit);
            if (!double.IsFinite(number)) throw new ArgumentException("Giá trị vượt miền số.");
            value = number.ToString("R", CultureInfo.InvariantCulture);
        }
        else
        {
            if (!string.IsNullOrEmpty(unit) && unit != field.Unit) throw new ArgumentException("Đơn vị không phù hợp.");
            if (field.ValueType == "Boolean")
                value = value.ToUpperInvariant() switch
                {
                    "TRUE" or "1" or "CÓ" => "TRUE",
                    "FALSE" or "0" or "KHÔNG" => "FALSE",
                    _ => throw new ArgumentException("Dùng TRUE hoặc FALSE.")
                };
            if (field.ValueType == "Date" && !DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new ArgumentException("Nhập ngày theo YYYY-MM-DD.");
            if (field.ValueType == "Enum" && !field.Choices.Split('|').Contains(value, StringComparer.Ordinal))
                throw new ArgumentException("Giá trị danh sách không hợp lệ.");
            if (field.ValueType == "Reference" && !ById.ContainsKey(value))
                throw new ArgumentException("Mã tài sản tham chiếu không tồn tại.");
        }
        return new UttBimValue(BimValueState.Known, value, label);
    }

    internal static void ValidateDefinition(UttBimDefinition field)
    {
        if (field == null || !FieldKeyPattern.IsMatch(field.FieldKey ?? "") || !Stages.Contains(field.Stage) ||
            string.IsNullOrWhiteSpace(field.Label) || field.Label.Length > 192 || field.Unit == null || field.Unit.Length > 32 ||
            !new[] { "Text", "Number", "Boolean", "Date", "Enum", "Reference" }.Contains(field.ValueType))
            throw new ArgumentException("Định nghĩa thuộc tính không hợp lệ.");
        if (field.ValueType != "Number" && field.Unit.Length != 0)
            throw new ArgumentException("Giá trị có đơn vị phải dùng kiểu Số.");
    }

    internal void ValidatePrivateDefinitionChange(string assetKey,string fieldKey)
    {
        if(!fieldKey.StartsWith("Custom.",StringComparison.Ordinal)
           ||Db.ExecuteScalar<int>("SELECT count(*) FROM AssetValues WHERE FieldKey=? AND AssetKey<>?",fieldKey,assetKey)>0
           ||Db.ExecuteScalar<int>("SELECT count(*) FROM ExportSnapshotColumns WHERE FieldKey=?",fieldKey)>0)
            throw new ArgumentException("Kiểu và đơn vị đã dùng chung hoặc đã xuất. Tạo thuộc tính riêng để bảo toàn dữ liệu và snapshot.");
    }

    static double UnitFactor(string from, string to)
    {
        if (from == to || from == "year" && to == "năm" || from == "month" && to == "tháng") return 1;
        if (from == "m" && to == "mm") return 1000;
        if (from == "mm" && to == "m") return .001;
        if (from == "m²" && to == "mm²") return 1_000_000;
        if (from == "mm²" && to == "m²") return .000001;
        if (from == "cm" && to == "mm") return 10;
        if (from == "mm" && to == "cm") return .1;
        throw new ArgumentException($"Đơn vị {from} không khớp {to}.");
    }

    internal static void ValidateRanges(IReadOnlyDictionary<string,UttBimValue> values)
    {
        double? Number(string key) =>
            values.TryGetValue(key,out var value)&&value.State==BimValueState.Known&&
            double.TryParse(value.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var number)?number:null;
        var minimum=Number("TK.StiffnessMin");
        var maximum=Number("TK.StiffnessMax");
        var nominal=Number("BIM.TRK.Pad.NominalStiffness");
        if(minimum>maximum||nominal<minimum||nominal>maximum)
            throw new ArgumentException("Độ cứng tối thiểu, danh định và tối đa phải theo thứ tự tăng.");
        if(Number("BIM.OCL.System.MinimumHeight")>Number("BIM.OCL.System.MaximumHeight"))
            throw new ArgumentException("Cao độ dây tối thiểu không thể cao hơn cao độ tối đa.");
    }

    internal void Apply(int revision, string source, string exportId, IReadOnlyList<UttBimEdit> edits,
        IReadOnlyList<UttBimDefinition> additions = null, IReadOnlyList<UttBimHistory> history = null)
    {
        additions ??= Array.Empty<UttBimDefinition>();
        history ??= Array.Empty<UttBimHistory>();
        if (revision != Revision) throw new InvalidOperationException("Hồ sơ đã thay đổi. Hãy xem trước lại.");
        if (edits.Count + history.Count == 0) return;
        var next = revision + 1;
        var names = new List<(UttBimAsset Asset, string Name)>();
        var used = edits.Select(e => e.FieldKey).ToHashSet(StringComparer.Ordinal);
        var install = additions.Where(d => used.Contains(d.FieldKey)).ToDictionary(d => d.FieldKey, StringComparer.Ordinal);
        Db.RunInTransaction(() =>
        {
            if (Db.Execute("UPDATE Dataset SET Revision=? WHERE Id=1 AND Revision=?", next, revision) != 1)
                throw new InvalidOperationException("Revision đã đổi.");
            Db.Execute("INSERT INTO ImportRevisions VALUES(?,?,?,?)", next, exportId, source, DateTime.UtcNow.ToString("O"));
            foreach (var field in install.Values)
            {
                ValidateDefinition(field);
                if (field.ReadOnly != 0 || field.FieldKey == TitleField) throw new ArgumentException("Trường được bảo vệ.");
                if(Definitions.ContainsKey(field.FieldKey))
                {
                    var anchor=edits.Where(e=>e.FieldKey==field.FieldKey).Select(e=>e.AssetKey).Distinct().Single();
                    ValidatePrivateDefinitionChange(anchor,field.FieldKey);
                    Db.Execute("UPDATE Definitions SET ValueType=?, Unit=?, Choices=? WHERE FieldKey=?",
                        field.ValueType,field.Unit,field.Choices??"",field.FieldKey);
                }
                else
                    Db.Execute("INSERT INTO Definitions VALUES(?,?,?,?,?,?,?,?)", field.FieldKey, field.Stage, field.Label,
                        field.ValueType, field.Unit, field.Meaning ?? "", field.ReadOnly, field.Choices ?? "");
            }
            foreach (var group in edits.GroupBy(e => e.AssetKey))
            {
                var asset = ByKey[group.Key];
                var before = Values(asset);
                var proposed = new Dictionary<string,UttBimValue>(before,StringComparer.Ordinal);
                foreach (var edit in group)
                {
                    before.TryGetValue(edit.FieldKey, out var old);
                    var value = edit.Value;
                    if (edit.FieldKey == TitleField)
                    {
                        if (value.State != BimValueState.Known || string.IsNullOrWhiteSpace(value.Text) || value.Text.Length > 192)
                            throw new ArgumentException("Tên tài sản không hợp lệ.");
                        Db.Execute("UPDATE Assets SET DisplayName=? WHERE AssetKey=?", value.Text, asset.AssetKey);
                        names.Add((asset, value.Text));
                    }
                    else
                    {
                        var definition = install.TryGetValue(edit.FieldKey, out var created) ? created : Definitions[edit.FieldKey];
                        if (definition.ReadOnly != 0) throw new ArgumentException("Không thể sửa dữ liệu đo trực tiếp từ model.");
                        value = Parse(definition,value.Excel,label:value.Label);
                        PersistValue(next, asset.AssetKey, definition, value);
                    }
                    Db.Execute("INSERT INTO ImportChanges VALUES(?,?,?,?,?,?,?)",next,asset.AssetKey,edit.FieldKey,(int)old.State,
                        old.Excel,(int)value.State,value.Excel);
                    proposed[edit.FieldKey]=value;
                }
                ValidateRanges(proposed);
            }
            foreach (var item in history)
            {
                ValidateHistory(item);
                Db.Execute("INSERT INTO AssetHistory VALUES(?,?,?,?,?,?,?,?,?,NULL,NULL,?)",item.EventID,item.AssetKey,
                    item.Stage,item.EventType,item.DateISO,item.Description,item.Result ?? "",item.Document ?? "",item.Notes ?? "",next);
            }
        });
        foreach (var field in install.Values) Definitions[field.FieldKey]=field;
        foreach (var rename in names) rename.Asset.DisplayName = rename.Name;
    }

    internal void ValidateHistory(UttBimHistory item)
    {
        if (!ByKey.ContainsKey(item.AssetKey) || !Stages.Skip(1).Contains(item.Stage) ||
            string.IsNullOrWhiteSpace(item.EventID) || item.EventID.Length > 128 ||
            string.IsNullOrWhiteSpace(item.EventType) || string.IsNullOrWhiteSpace(item.Description) ||
            !DateTime.TryParseExact(item.DateISO,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
            throw new ArgumentException("Sự kiện vòng đời không hợp lệ.");
    }

    void PersistValue(int revision, string assetKey, UttBimDefinition field, UttBimValue value)
    {
        object text=null, number=null, boolean=null;
        if (value.State == BimValueState.Known)
        {
            if (field.ValueType == "Number") number=double.Parse(value.Text,CultureInfo.InvariantCulture);
            else if (field.ValueType == "Boolean") boolean=value.Text=="TRUE" ? 1 : 0;
            else text=value.Text;
        }
        Db.Execute(@"INSERT INTO AssetValues VALUES(?,?,?,?,?,?,?,?)
 ON CONFLICT(AssetKey,FieldKey) DO UPDATE SET State=excluded.State,EntryLabel=excluded.EntryLabel,
 TextValue=excluded.TextValue,NumberValue=excluded.NumberValue,BoolValue=excluded.BoolValue,UpdatedRevision=excluded.UpdatedRevision",
            assetKey,field.FieldKey,(int)value.State,value.Label,text,number,boolean,revision);
    }

    public void Dispose() => Db.Dispose();
}
