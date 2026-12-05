using System;
using System.Collections.Generic;
using System.Linq;
using SQLite;
using UnityEngine;
using UttVr.BridgePilot;

// Occurrence keys never substitute the IFC source GlobalId.
internal readonly struct BimV3AssetKey
{
    public readonly string Namespace, AssetID;
    public BimV3AssetKey(string nameSpace, string assetId)
    { Namespace = nameSpace; AssetID = assetId; }
}

[Flags]
internal enum BimV3Coverage
{
    None = 0, Identified = 1, Training = 2, Basic = 4, Technical = 8, Lifecycle = 16,
    Events = 32, UserData = 64, VerifiedEvidence = 128
}

// Read model for P1. Later workflow or sync code can use the same namespace boundaries.
internal interface IBimV3ProfileRepository
{
    BimV3Profile ReadProfile(BimV3AssetKey key);
    BimV3StageProfile ReadStage(BimV3AssetKey key, string stageKey);
    IReadOnlyCollection<string> TrainingIds { get; }
}

internal sealed class BimV3Profile
{
    public BimV3Profile() { }
    public string Namespace { get; set; }
    public string AssetID { get; set; }
    public string SectionKey { get; set; }
    public string TypeKey { get; set; }
    public string TypeLabel { get; set; }
    public string ParentKey { get; set; }
    public string ModelRef { get; set; }
    public string SourceKind { get; set; }
    public int Revision { get; set; }
    public double ChainageStart { get; set; }
    public double ChainageEnd { get; set; }
    public double BoundsX { get; set; }
    public double BoundsY { get; set; }
    public double BoundsZ { get; set; }
    public string Technical { get; set; }
    public string MaterialReference { get; set; }
}

internal sealed class BimV3StageProfile
{
    public BimV3StageProfile() { }
    public string StageKey { get; set; }
    public string Work { get; set; }
    public string EvidenceToCollect { get; set; }
    public string Status { get; set; }
    public string FieldKey { get; set; }
    public string FieldValue { get; set; }
}

internal sealed class BimV3ProfileRepository : IBimV3ProfileRepository
{
    internal const int Revision = 1;
    internal const int ProfilesPerSection = 150;
    const string Training = "Training";
    readonly SQLiteConnection db;
    readonly HashSet<string> trainingIds = new(StringComparer.Ordinal);
    public IReadOnlyCollection<string> TrainingIds => trainingIds;

    public BimV3ProfileRepository(SQLiteConnection connection) { db = connection; }

    internal static BimV3Profile[] SelectProfiles(IEnumerable<BimAsset> rail, RailwayBimCatalog railCatalog,
        BridgeBimCatalog infrastructure, BridgeBimCatalog bridge, int perSection)
    {
        var candidates = new List<BimV3Profile>();
        var parts = railCatalog.parts.ToDictionary(part => part.key, StringComparer.Ordinal);
        var blocks = railCatalog.BlockIndex();
        foreach (var asset in rail.Where(a => a.AssetType == "Component" && a.ZoneID == "Z021"))
        {
            var slot = asset.AssetID.Substring(asset.AssetID.LastIndexOf('-') + 1);
            if (!blocks.ContainsKey(asset.BlockID) || !parts.TryGetValue(slot, out var part) || part.mesh == null)
                throw new InvalidOperationException("Thiếu liên kết canonical của " + asset.AssetID);
            candidates.Add(Make("rail", "rail", asset.AssetID, part.type, RailwayBimVietnamese.Text(part.type),
                asset.ParentAssetID, asset.ModelReference, asset.ChainageStart, asset.ChainageEnd, part.bounds.size));
        }
        var index = infrastructure.entries.ToDictionary(entry => entry.globalId, StringComparer.Ordinal);
        foreach (var entry in infrastructure.entries.Where(item => item.IsElement))
        {
            var assembly = index[entry.parentGlobalId];
            var zone = index[assembly.parentGlobalId].parentGlobalId;
            var section = RailwayBimLogicalLayout.ForInfrastructure(entry.assetId, zone);
            if (section == null) throw new InvalidOperationException("Thiếu đoạn quản lý " + entry.assetId);
            var label = RailwayBimLogicalLayout.InfrastructureType(entry, assembly.Label);
            candidates.Add(Make("infrastructure", section.Key, entry.assetId, TypeKey(label), label,
                entry.parentGlobalId, entry.sourceName ?? entry.assetId, entry.modeledStation, entry.modeledStation, entry.modeledBounds));
        }
        foreach (var entry in bridge.entries.Where(item => item.IsElement))
        {
            var label = RailwayBimLogicalLayout.BridgeType(entry);
            candidates.Add(Make("bridge", "bridge", entry.assetId, TypeKey(label), label, entry.parentGlobalId,
                entry.sourceGlobalId ?? entry.assetId, entry.modeledStation, entry.modeledStation, entry.modeledBounds));
        }
        if (candidates.Select(profile => profile.AssetID).Distinct(StringComparer.Ordinal).Count() != candidates.Count)
            throw new InvalidOperationException("Trùng AssetID trong catalog BIM.");

        var selected = new List<BimV3Profile>();
        foreach (var definition in RailwayBimLogicalLayout.Sections)
        {
            var members = candidates.Where(profile => profile.SectionKey == definition.Key).ToArray();
            var chosen = members.Where(profile => RailwayBimSampleProfiles.Contains(profile.AssetID))
                .OrderBy(profile => profile.AssetID, StringComparer.Ordinal).Take(perSection).ToList();
            var pending = members.Except(chosen).GroupBy(profile => profile.Namespace + "/" + profile.TypeKey)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new Queue<BimV3Profile>(group.OrderBy(profile => profile.AssetID, StringComparer.Ordinal))).ToArray();
            while (chosen.Count < perSection && pending.Any(queue => queue.Count > 0))
            {
                foreach (var queue in pending)
                {
                    if (chosen.Count == perSection) break;
                    if (queue.Count > 0) chosen.Add(queue.Dequeue());
                }
            }
            if (chosen.Count != perSection) throw new InvalidOperationException("Thiếu hồ sơ cho " + definition.Key);
            selected.AddRange(chosen);
        }
        foreach (var profile in selected)
        {
            var template = Template(profile.TypeKey, profile.TypeLabel);
            profile.Technical = template.Technical;
            profile.MaterialReference = template.Material;
        }
        return selected.ToArray();
    }

    static BimV3Profile Make(string ns, string section, string id, string type, string label, string parent,
        string reference, double start, double end, Vector3 bounds)
    {
        return new BimV3Profile {
            Namespace = ns, SectionKey = section, AssetID = id, TypeKey = type, TypeLabel = label,
            ParentKey = parent ?? "", ModelRef = string.IsNullOrWhiteSpace(reference) ? id : reference,
            SourceKind = Training, Revision = Revision, ChainageStart = start, ChainageEnd = end,
            BoundsX = bounds.x, BoundsY = bounds.y, BoundsZ = bounds.z
        };
    }

    internal static string TypeKey(string label) => label switch
    {
        "Vỏ hầm" => "TunnelLining", "Cửa hầm" => "TunnelPortal", "Bản đáy" => "TunnelInvert",
        "Liên kết vỏ hầm" => "TunnelConnection", "Thiết bị và cấu kiện trong hầm" => "TunnelEquipment",
        "Các lớp nền" => "FormationLayer", "Mái dốc gia cố" => "SlopeProtection", "Tường chắn" => "RetainingWall",
        "Thoát nước" => "Drainage", "Ống và rãnh cáp" => "CableDuct", "Cấu kiện nền khác" => "FormationOther",
        "Dây tiếp xúc" => "ContactWire", "Dây chịu lực" => "MessengerWire", "Dây treo" => "Dropper",
        "Kẹp dây" => "WireClamp", "Dây và cáp" => "OtherCable", "Cột" => "OclMast",
        "Cách điện" => "Insulator", "Móng, đế và neo" => "OclFoundation", "Xà và phụ kiện" => "OclBracket",
        "Kết cấu nhịp" => "BridgeSpan", "Trụ và mố" => "BridgePier", "Cọc" => "BridgePile",
        "Gối và bệ gối" => "BridgeBearing", "Đài móng" => "BridgePileCap", "Cấu kiện cầu khác" => "BridgeOther",
        _ => throw new InvalidOperationException("Nhóm cấu kiện chưa có TypeKey: " + label)
    };

    static RailwayBimStandardProfiles.Template Template(string type, string label)
    {
        string aspect = type switch {
            "ContactWire" => "mòn dây tiếp xúc, độ cao dây và vị trí điểm treo",
            "MessengerWire" => "độ võng dây chịu lực, điểm néo và liên kết dây treo",
            "Dropper" => "chiều dài dây treo, kẹp và liên kết giữa hai dây",
            "WireClamp" => "kiểu kẹp, vị trí và dấu hiệu lỏng liên kết",
            "Sleeper" => "khoảng cách tà vẹt, vết nứt và tiếp giáp liên kết",
            "Rail" => "biên dạng mặt lăn và mòn đứng/ngang tại mốc đo",
            "Slab" => "cao độ mặt đỡ, mối nối bản và nứt bề mặt",
            "Bolt" or "Anchor" => "mã lô bu lông/neo, ren và lực siết nếu có hồ sơ",
            "Pad" => "chiều dày, biến dạng và tiếp xúc của đệm ray",
            "Fastener" => "kiểu kẹp đàn hồi, vị trí kẹp và dấu hiệu lỏng",
            "BasePlate" or "GuidePlate" or "Support" or "Washer" or "SteelDetail" => "hướng lắp, bề mặt tiếp giáp và chi tiết bị thiếu",
            "BridgeBearing" => "vị trí, hướng và chuyển vị gối tại nhịp",
            "BridgePier" => "vết nứt, mốc theo dõi trụ và dấu hiệu xói",
            "BridgePile" or "BridgePileCap" => "mã móng, vị trí khảo sát và quan sát ở vùng tiếp cận được",
            "BridgeSpan" => "mối nối nhịp, vị trí dầm và dấu vết nứt/thấm",
            "TunnelLining" or "TunnelConnection" => "số vòng, vị trí mối nối và vết thấm/nứt",
            "TunnelPortal" => "tường cánh, chân cửa hầm và dấu xói",
            "TunnelEquipment" => "vị trí thiết bị, nhãn và tình trạng quan sát",
            "TunnelInvert" => "mối nối bản đáy và vị trí thoát nước",
            "OclMast" => "độ nghiêng, liên kết chân và bảo vệ bề mặt",
            "Insulator" => "nứt, nhiễm bẩn và đầu nối cách điện",
            "OclFoundation" or "OclBracket" or "OtherCable" => "điểm đỡ, liên kết và dấu hiệu ăn mòn",
            "FormationLayer" => "bề dày lớp, mốc lún và cao độ tại mặt cắt",
            "SlopeProtection" => "ô mái gia cố, rãnh và xói bề mặt",
            "RetainingWall" => "mối nối, khe nứt và lỗ thoát của tường",
            "Drainage" => "tiết diện, bùn tắc và tình trạng điểm xả",
            "CableDuct" => "vị trí rãnh, liên kết nắp và lối tiếp cận",
            _ => "vị trí, kích thước bao và bề mặt tiếp giáp"
        };
        return new RailwayBimStandardProfiles.Template("Đối chiếu bản vẽ hoặc hồ sơ vật liệu theo loại.",
            $"Đối chiếu {label.ToLowerInvariant()} theo {aspect}.", $"Ghi vị trí lắp và đối chiếu {aspect}.",
            $"Quan sát và ghi {aspect} kèm thời điểm, đơn vị và nguồn.", $"Theo dõi {aspect} trước và sau xử lý.");
    }

    internal bool LoadInstalled(int count)
    {
        if (db.ExecuteScalar<int>("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='BimV3ProfileMigration'") == 0 ||
            db.ExecuteScalar<int>("SELECT ProfileCount FROM BimV3ProfileMigration WHERE Revision=?", Revision) != count) return false;
        trainingIds.Clear();
        trainingIds.UnionWith(db.QueryScalars<string>("SELECT AssetID FROM BimV3TrainingProfile WHERE Revision=?", Revision));
        return trainingIds.Count == count &&
            db.ExecuteScalar<int>("SELECT count(*) FROM BimV3TrainingStage") == count * RailwayBimStages.All.Length;
    }

    internal void Install(BimV3Profile[] profiles)
    {
        if (profiles.Length == 0 || profiles.Any(p => p.SourceKind != Training || p.Revision != Revision ||
            !double.IsFinite(p.ChainageStart) || !double.IsFinite(p.ChainageEnd) || p.ChainageStart > p.ChainageEnd ||
            !double.IsFinite(p.BoundsX) || !double.IsFinite(p.BoundsY) || !double.IsFinite(p.BoundsZ) ||
            p.BoundsX < 0 || p.BoundsY < 0 || p.BoundsZ < 0 || string.IsNullOrWhiteSpace(p.Technical)))
            throw new InvalidOperationException("Ứng viên hồ sơ đào tạo không hợp lệ.");
        db.RunInTransaction(() =>
        {
            db.Execute("CREATE TABLE IF NOT EXISTS BimV3ProfileMigration(Revision INTEGER PRIMARY KEY,ProfileCount INTEGER NOT NULL)");
            db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3TrainingProfile(Namespace TEXT NOT NULL,AssetID TEXT NOT NULL,
              SectionKey TEXT NOT NULL,TypeKey TEXT NOT NULL,TypeLabel TEXT NOT NULL,ParentKey TEXT NOT NULL,ModelRef TEXT NOT NULL,
              SourceKind TEXT NOT NULL,Revision INTEGER NOT NULL,ChainageStart REAL NOT NULL,ChainageEnd REAL NOT NULL,
              BoundsX REAL NOT NULL,BoundsY REAL NOT NULL,BoundsZ REAL NOT NULL,Technical TEXT NOT NULL,MaterialReference TEXT NOT NULL,
              PRIMARY KEY(Namespace,AssetID))");
            db.Execute(@"CREATE TABLE IF NOT EXISTS BimV3TrainingStage(Namespace TEXT NOT NULL,AssetID TEXT NOT NULL,
              StageKey TEXT NOT NULL,Work TEXT NOT NULL,EvidenceToCollect TEXT NOT NULL,Status TEXT NOT NULL,
              FieldKey TEXT NOT NULL,FieldValue TEXT NOT NULL,
              PRIMARY KEY(Namespace,AssetID,StageKey),FOREIGN KEY(Namespace,AssetID) REFERENCES BimV3TrainingProfile(Namespace,AssetID))");
            db.Execute("CREATE INDEX IF NOT EXISTS IX_BimV3TrainingSection ON BimV3TrainingProfile(SectionKey,TypeKey)");
            foreach (var item in profiles)
            {
                db.Execute("INSERT OR IGNORE INTO BimV3TrainingProfile VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)",
                    item.Namespace,item.AssetID,item.SectionKey,item.TypeKey,item.TypeLabel,item.ParentKey,item.ModelRef,item.SourceKind,
                    item.Revision,item.ChainageStart,item.ChainageEnd,item.BoundsX,item.BoundsY,item.BoundsZ,item.Technical,item.MaterialReference);
                var template = Template(item.TypeKey, item.TypeLabel);
                foreach (var stage in RailwayBimStages.All)
                {
                    var guidance = RailwayBimStandardProfiles.Stage(template, stage.key);
                    if (RailwayBimSampleProfiles.TryGet(item.AssetID, out var sample))
                    {
                        var custom = RailwayBimSampleProfiles.Stage(sample.Type, stage.key);
                        guidance = (custom.Action, custom.Record);
                    }
                    if (string.IsNullOrWhiteSpace(guidance.Work) || string.IsNullOrWhiteSpace(guidance.Document))
                        throw new InvalidOperationException("Thiếu nội dung theo giai đoạn của " + item.AssetID);
                    var context = StageContext(item, stage.key);
                    db.Execute("INSERT OR IGNORE INTO BimV3TrainingStage VALUES(?,?,?,?,?,?,?,?)", item.Namespace,item.AssetID,
                        stage.key,guidance.Work,guidance.Document,"Tham khảo",context.Key,context.Value);
                }
            }
            if (db.ExecuteScalar<int>("SELECT count(*) FROM BimV3TrainingProfile WHERE Revision=?", Revision) != profiles.Length ||
                db.ExecuteScalar<int>("SELECT count(*) FROM BimV3TrainingStage") != profiles.Length * RailwayBimStages.All.Length)
                throw new InvalidOperationException("Số hồ sơ hoặc giai đoạn không khớp phiên bản.");
            db.Execute("INSERT OR IGNORE INTO BimV3ProfileMigration VALUES(?,?)", Revision, profiles.Length);
        });
        LoadInstalled(profiles.Length);
    }

    public BimV3Profile ReadProfile(BimV3AssetKey key) => trainingIds.Contains(key.AssetID) ? db.Query<BimV3Profile>(
        "SELECT * FROM BimV3TrainingProfile WHERE Namespace=? AND AssetID=?",key.Namespace,key.AssetID).SingleOrDefault() : null;

    public BimV3StageProfile ReadStage(BimV3AssetKey key, string stageKey) => trainingIds.Contains(key.AssetID) ? db.Query<BimV3StageProfile>(
        "SELECT StageKey,Work,EvidenceToCollect,Status,FieldKey,FieldValue FROM BimV3TrainingStage WHERE Namespace=? AND AssetID=? AND StageKey=?",
        key.Namespace,key.AssetID,stageKey).SingleOrDefault() : null;

    static (string Key, string Value) StageContext(BimV3Profile item, string stage) => stage switch
    {
        "Planning" => ("ModeledScope", $"{Chainage(item.ChainageStart)} – {Chainage(item.ChainageEnd)}"),
        "Design" => ("ModelReference", item.ModelRef),
        "Construction" => ("AssemblyReference", string.IsNullOrWhiteSpace(item.ParentKey) ? "Chưa xác định" : item.ParentKey),
        "Operation" => ("InspectionReference", item.AssetID),
        "Maintenance" => ("MaintenanceScope", item.TypeLabel),
        "Upgrade" => ("ReplacementConstraint", "Xác nhận quan hệ lắp ráp và mã kế nhiệm trước khi cập nhật."),
        _ => throw new ArgumentException("Giai đoạn chưa có hợp đồng trường mẫu", nameof(stage))
    };

    internal static string StageFieldLabel(string key) => key switch
    {
        "ModeledScope" => "Phạm vi trong mô hình",
        "ModelReference" => "Hình học tham chiếu",
        "AssemblyReference" => "Cụm lắp ráp tham chiếu",
        "InspectionReference" => "Cấu kiện cần quan sát",
        "MaintenanceScope" => "Nhóm bảo trì",
        "ReplacementConstraint" => "Điều kiện khi thay thế",
        _ => key
    };

    internal static string[] RequiredTechnicalFields(string type) => type switch
    {
        "Rail" => new[] { "MaterialGrade", "RailSection", "ModelLength" },
        "Sleeper" => new[] { "MaterialGrade", "ModelLength", "SleeperSpacing" },
        "Bolt" or "Anchor" or "Washer" => new[] { "MaterialGrade", "NominalSize", "FastenerStandard" },
        "Pad" => new[] { "MaterialGrade", "Thickness", "PadSpecification" },
        "Fastener" or "BasePlate" or "GuidePlate" or "Support" or "SteelDetail" =>
            new[] { "MaterialGrade", "FastenerStandard", "AssemblyReference" },
        "Slab" or "BridgeSpan" => new[] { "MaterialGrade", "ModelLength", "DesignReference" },
        "BridgePier" or "BridgePile" or "BridgePileCap" => new[] { "MaterialGrade", "ModelHeight", "DesignReference" },
        "BridgeBearing" => new[] { "BearingType", "MovementCapacity", "DesignReference" },
        "TunnelLining" or "TunnelPortal" or "TunnelConnection" or "TunnelInvert" =>
            new[] { "MaterialGrade", "SectionReference", "DesignReference" },
        "ContactWire" or "MessengerWire" or "Dropper" or "OtherCable" =>
            new[] { "MaterialGrade", "CrossSectionArea", "WireSpecification" },
        "Insulator" => new[] { "InsulatorType", "RatedVoltage", "DesignReference" },
        "OclMast" or "OclBracket" or "OclFoundation" or "WireClamp" =>
            new[] { "MaterialGrade", "AssemblyReference", "DesignReference" },
        "FormationLayer" => new[] { "MaterialGrade", "Thickness", "SectionReference" },
        "SlopeProtection" => new[] { "SlopeGradient", "ProtectionType", "SectionReference" },
        "Drainage" or "CableDuct" => new[] { "MaterialGrade", "SectionReference", "DesignReference" },
        _ => new[] { "MaterialGrade", "ModelReference", "DesignReference" }
    };

    internal static bool HasTechnical(string type, IEnumerable<(string Name, string Value)> entries)
    {
        var fields = entries.Where(entry => !string.IsNullOrWhiteSpace(entry.Value) &&
            entry.Value.Trim() != "—" && !new[] { "Chưa có dữ liệu", "Chưa xác định", "N/A" }
                .Contains(entry.Value.Trim(), StringComparer.OrdinalIgnoreCase))
            .Select(entry => entry.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return RequiredTechnicalFields(type).All(fields.Contains);
    }

    internal static BimV3Coverage DescribeRail(SQLiteConnection connection, string id, string type)
    {
        var flags = BimV3Coverage.Identified;
        int properties = connection.ExecuteScalar<int>(@"SELECT count(*) FROM AssetProperties WHERE AssetID=?
          AND length(trim(coalesce(Value,'')))>0 AND Name NOT IN ('DataProvenance','ModelSource','VerificationParameter')", id);
        if (properties > 0) flags |= BimV3Coverage.Basic;
        if (properties > 0 && HasTechnical(type, connection.Query<BimProperty>(
            "SELECT Name,Value FROM AssetProperties WHERE AssetID=?", id).Select(field => (field.Name, field.Value))))
            flags |= BimV3Coverage.Technical;
        if (connection.ExecuteScalar<int>(@"SELECT count(DISTINCT StageKey) FROM AssetStageFields WHERE AssetID=?
          AND length(trim(coalesce(Value,'')))>0", id) == RailwayBimStages.All.Length) flags |= BimV3Coverage.Lifecycle;
        if (connection.ExecuteScalar<int>("SELECT EXISTS(SELECT 1 FROM AssetLifecycleEvents WHERE AssetID=?)", id) != 0)
            flags |= BimV3Coverage.Events;
        if (connection.ExecuteScalar<int>(@"SELECT EXISTS(SELECT 1 FROM AssetLifecycleEvents WHERE AssetID=?
          AND EventType IN ('Name','Technical','Lifecycle','Inspection','Maintenance'))", id) != 0)
            flags |= BimV3Coverage.UserData;
        return flags;
    }

    internal static string Chainage(double distance)
    {
        if (!double.IsFinite(distance)) return "Chưa xác định";
        double rounded = Math.Round(Math.Abs(distance), 3, MidpointRounding.AwayFromZero);
        string sign = distance < 0 ? "−" : "";
        return FormattableString.Invariant($"Km {sign}{Math.Floor(rounded / 1000)}+{rounded % 1000:000.000}");
    }

    internal static string WorkbookField(string key) => key switch {
        "ModelLength" or "Chiều dài mô hình" => "ModelLength",
        "ModelWidth" or "Chiều rộng mô hình" => "ModelWidth",
        "ModelHeight" or "Chiều cao mô hình" => "ModelHeight",
        _ => throw new ArgumentException("FieldKey V3 chưa được hỗ trợ: " + key)
    };
}
