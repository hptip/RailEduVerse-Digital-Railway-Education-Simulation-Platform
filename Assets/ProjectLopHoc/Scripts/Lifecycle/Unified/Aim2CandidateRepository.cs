using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SQLite;
using UnityEngine;

// Offline training repository. Identity is resolved in SQLite, independently of loaded scene zones.
internal sealed partial class Aim2CandidateRepository : IDisposable
{
    readonly SQLiteConnection db;
    internal string DatabasePath { get; }
    internal int Version { get; }
    internal const string RegistryFingerprint="3c86e8690a59eabb2ad5512f4d15007e2c7e304ea976b5885f19c64f840f489e";

    internal static bool DatabaseExists(string path)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return Directory.Exists(path);
#else
        return File.Exists(path);
#endif
    }

    internal Aim2CandidateRepository(string path)
    {
        if (!DatabaseExists(path)) throw new FileNotFoundException("Không tìm thấy bản dữ liệu thử AIM 2.0.", path);
        DatabasePath=path;
        db = new SQLiteConnection(path, SQLiteOpenFlags.ReadWrite);
        try
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            db.ExecuteScalar<string>("PRAGMA journal_mode=MEMORY");
            db.Execute("PRAGMA synchronous=FULL");
#endif
            db.Execute("PRAGMA foreign_keys=ON");
            Version=db.ExecuteScalar<int>("PRAGMA user_version");
            IsTraining=db.ExecuteScalar<int>("SELECT count(*) FROM sqlite_schema WHERE name='TrainingSchema' AND type='table'")!=0;
            TrainingSchemaVersion=IsTraining?db.ExecuteScalar<int>("SELECT Version FROM TrainingSchema"):0;
            if ((Version!=3&&Version!=4) ||
                db.ExecuteScalar<string>("SELECT RegistryHash FROM RegistrySnapshot")!=RegistryFingerprint ||
                db.ExecuteScalar<int>("SELECT count(*) FROM TypeFactProvenance") == 0)
                throw new InvalidDataException("Schema hoặc registry của database AIM 2.0 không phù hợp.");
            if(HasTrainingMedia)InitializeTrainingMedia();
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    internal static Aim2CandidateRepository Configured()
    {
#if UNITY_EDITOR
        string name = UnityEditor.SessionState.GetString("UTTVR.AIM2.V3Candidate", "");
        if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name) return null;
        return new Aim2CandidateRepository(Path.Combine(Application.dataPath, "..", "Temp", name));
#else
        return null;
#endif
    }

    internal Asset Resolve(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var rows = db.Query<Asset>(
            "SELECT a.AssetKey,a.AssetId,a.DisplayName,a.Level,a.Section,a.System,a.StartM,a.EndM," +
            "p.AssetId AS ParentId,x.Scope,t.Name AS TypeName FROM Assets a " +
            "JOIN AssetTypeAssignments aa ON aa.AssetKey=a.AssetKey JOIN AssetTypes t USING(AssetTypeKey) " +
            "JOIN ScopeAssets x ON x.Asset=a.AssetKey LEFT JOIN Assets p ON p.AssetKey=a.ParentKey " +
            "WHERE a.AssetId=? OR a.AssetKey=? OR a.LegacyId=? OR a.InternalKey=? OR a.AssetKey IN " +
            "(SELECT AssetKey FROM AssetAlias WHERE Alias=?) LIMIT 2", id, id, id, id, id);
        return rows.Count == 1 ? rows[0] : null;
    }

    internal List<Row> Technical(Asset a)
    {
        var result = db.Query<Row>("SELECT 'Bao mô hình '||Axis AS Label,printf('%.3f mm',ExtentMm) AS Value," +
            "'Đo từ catalog' AS Source FROM GeometryMeasurements WHERE AssetKey=? ORDER BY Axis", a.AssetKey);
        result.AddRange(db.Query<Row>("SELECT Label, CASE WHEN State='Known' THEN coalesce(TextValue," +
            "cast(NumberValue AS TEXT),CASE BoolValue WHEN 1 THEN 'Có' WHEN 0 THEN 'Không' END)||coalesce(' '||Unit,'') " +
            "ELSE 'Chưa có dữ liệu' END AS Value,Category||' · '||Source||' · '||Basis AS Source " +
            "FROM EffectiveTypeProperties WHERE AssetKey=? ORDER BY Label", a.AssetKey));
        result.AddRange(db.Query<Row>("SELECT d.Label,CASE WHEN v.State='Known' THEN coalesce(v.TextValue,"+
            "cast(v.NumberValue AS TEXT),CASE v.BoolValue WHEN 1 THEN 'Có' WHEN 0 THEN 'Không' END)||coalesce(' '||d.Unit,'') "+
            "ELSE 'Chưa có dữ liệu' END AS Value,'Giá trị riêng · '||v.Provenance AS Source "+
            "FROM PropertyValues v JOIN PropertyDefinitions d USING(PropertyKey) WHERE v.OwnerKey=? "+
            "AND d.Stage='Technical' AND d.Retired=0 AND v.State<>'NotApplicable' ORDER BY d.Label",a.AssetKey));
        return result;
    }

    internal List<Row> Stage(Asset a, string stage)
    {
        switch (stage)
        {
            case "Planning":
                return ScopeRows(a,"SELECT 'Mục tiêu' AS Label,Objective AS Value,'Hồ sơ quy hoạch theo phạm vi' AS Source FROM PlanningRecords WHERE Scope=?");
            case "Design":
                return ScopeRows(a,"SELECT 'Gói thiết kế' AS Label,Description||' · '||Approved AS Value,'Theo phạm vi' AS Source FROM DesignPackages WHERE Scope=?");
            case "Construction":
                var rows=ScopeRows(a,"SELECT 'Nghiệm thu / bàn giao' AS Label,a.Accepted||' / '||h.HandedOver AS Value,"+
                    "'Theo gói thi công' AS Source FROM AcceptanceRecords a JOIN HandoverPackages h USING(Work) WHERE a.Work=?");
                rows.AddRange(db.Query<Row>("SELECT 'Lô vật tư / lắp đặt' AS Label,b.Id||' · '||i.Installed AS Value,"+
                    "'Lô của cấu kiện' AS Source FROM InstallationAssets x JOIN InstallationRecords i ON i.Id=x.Installation "+
                    "JOIN MaterialBatches b ON b.Id=i.Batch WHERE x.Asset=?",a.AssetKey));
                return rows;
            case "Operation":
                var visits=db.Query<Row>("SELECT m.Subject AS Label,i.Performed||' · '||coalesce(cast(v.NumericValue AS TEXT)," +
                    "CASE v.BoolValue WHEN 0 THEN 'Không' WHEN 1 THEN 'Có' END,v.TextValue)||coalesce(' '||m.Unit,'') AS Value," +
                    "'Cá thể · '||r.State AS Source FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id " +
                    "JOIN Measurements v ON v.Inspection=i.Id JOIN InspectionReviews r ON r.Inspection=i.Id " +
                    "JOIN InspectionMethods m ON m.Id=p.Method WHERE p.Asset=? ORDER BY i.Performed DESC LIMIT 24",a.AssetKey);
                visits.AddRange(ScopeRows(a,"SELECT m.Subject AS Label,x.Inspected||' / '||x.Population AS Value," +
                    "'Tổng hợp phạm vi · không phải kết quả cá thể' AS Source FROM ScopeInspections x " +
                    "JOIN InspectionMethods m ON m.Id=x.Method WHERE x.Scope=? ORDER BY m.Subject LIMIT 20"));
                return visits;
            case "Maintenance":
                return db.Query<Row>("SELECT t.Label AS Label,w.Status||coalesce(' · '||r.Result,'') AS Value," +
                    "'Phiếu theo kết quả kiểm tra cá thể' AS Source FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id " +
                    "JOIN Defects d ON d.Inspection=i.Id JOIN DefectTypes t ON t.Method=d.Method " +
                    "JOIN MaintenancePlans mp ON mp.Defect=d.Id JOIN WorkOrders w ON w.Plan=mp.Id " +
                    "LEFT JOIN MaintenanceResults r ON r.WorkOrder=w.Id WHERE p.Asset=? ORDER BY w.Opened DESC LIMIT 24",a.AssetKey);
            case "Upgrade":
                return ScopeRows(a,"SELECT 'Nâng cấp' AS Label,Objective||' · '||Planned AS Value,'Kế hoạch phạm vi' AS Source FROM UpgradeProjects WHERE Scope=?");
            default:
                return new List<Row>();
        }
    }

    internal List<Row> ScopeRows(Asset a,string sql)=>db.Query<Row>(sql,a.Scope);

    internal List<Document> Documents(Asset asset)=>Version==4?db.Query<Document>(
        "SELECT d.Id,d.Name,x.Body,r.State,r.Revision,r.Updated," +
        "(SELECT count(*) FROM Approvals a WHERE a.Container=c.Id AND a.Revision=r.Revision) AS ChangeCount " +
        "FROM Documents d JOIN InformationContainers c ON c.Document=d.Id JOIN ContainerRevisions r ON r.Container=c.Id " +
        "JOIN DocumentRevisionBodies x ON x.Container=c.Id AND x.Revision=r.Revision " +
        "WHERE d.Scope=? ORDER BY d.Stage,d.Id,r.Revision DESC",asset.Scope):db.Query<Document>(
        "SELECT d.Id,d.Name,x.Body,r.State,r.Revision,r.Updated," +
        "(SELECT count(*) FROM Approvals a WHERE a.Container=c.Id AND a.Revision=r.Revision) AS ChangeCount " +
        "FROM Documents d JOIN DocumentContents x ON x.Document=d.Id JOIN InformationContainers c ON c.Document=d.Id " +
        "JOIN ContainerRevisions r ON r.Container=c.Id WHERE d.Scope=? ORDER BY d.Stage,d.Id",asset.Scope);

    internal void Transition(Document doc, string action,string actor,string date,string reason="")
    {
        if (!DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,
                                    DateTimeStyles.None,out _))
            throw new ArgumentException("Ngày phải theo dạng năm-tháng-ngày.");
        (string old,string next,string role)=action switch
        {
            "Share"=>("WIP","Shared","Reviewer"),"Return"=>("Shared","WIP","Reviewer"),
            "Publish"=>("Shared","Published","Publisher"),"Archive"=>("Published","Archive","Publisher"),
            _=>throw new ArgumentException("Thao tác không hợp lệ.")
        };
        db.RunInTransaction(()=>{
            var ctx=db.FindWithQuery<ReviewContext>("SELECT r.Author,r.State,r.Updated,s.Section,ss.AsOf " +
                "FROM ContainerRevisions r JOIN InformationContainers c ON c.Id=r.Container " +
                "JOIN Documents d ON d.Id=c.Document JOIN WorkScopes s ON s.Id=d.Scope " +
                "JOIN Sections z ON z.Id=s.Section JOIN Projects p ON p.Id=z.Project " +
                "JOIN SimulationScenarios ss ON ss.Id=p.Scenario WHERE r.Container=? AND r.Revision=?",doc.Id,doc.Revision);
            if(ctx==null || ctx.Author==actor || string.CompareOrdinal(date,ctx.AsOf)>0 ||
                string.CompareOrdinal(date,ctx.Updated)<0 || action=="Return"&&string.IsNullOrWhiteSpace(reason) ||
                db.ExecuteScalar<int>("SELECT count(*) FROM Responsibilities WHERE UserId=? AND Section=? AND Role=?",actor,ctx.Section,role)!=1)
                throw new InvalidOperationException("Vai trò, ngày hoặc lý do không hợp lệ.");
            if(Version==4 && (action!="Archive" &&
               db.ExecuteScalar<int>("SELECT max(Revision) FROM ContainerRevisions WHERE Container=?",doc.Id)!=doc.Revision ||
               action=="Publish" && db.ExecuteScalar<string>("SELECT Actor FROM Approvals WHERE Container=? AND Revision=? "+
               "AND Action='Share' ORDER BY Id DESC LIMIT 1",doc.Id,doc.Revision)==actor))
                throw new InvalidOperationException("Chỉ duyệt phiên bản mới nhất và phải tách vai trò kiểm tra/phát hành.");
            if(ctx.State!=old || ctx.State!=doc.State || ctx.Updated!=doc.Updated ||
                db.Execute("UPDATE ContainerRevisions SET State=?,Updated=? WHERE Container=? AND Revision=? " +
                "AND State=? AND Updated=? AND ?=(SELECT count(*) FROM Approvals WHERE Container=? AND Revision=?)",
                next,date,doc.Id,doc.Revision,doc.State,doc.Updated,doc.ChangeCount,doc.Id,doc.Revision)!=1)
                throw new InvalidOperationException("Phiên bản hồ sơ đã thay đổi. Hãy tải lại.");
            db.Execute("INSERT INTO Approvals(Container,Revision,Action,Actor,Date,Reason) VALUES(?,?,?,?,?,?)",doc.Id,doc.Revision,action,actor,date,reason);
            db.Execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,?,?,?,?)",actor,doc.Id,action,old,next,date);
        });
    }

    internal void DraftDocument(Asset asset,Document predecessor,string title,string body,string actor)
    {
        if(Version!=4||string.IsNullOrWhiteSpace(title)||string.IsNullOrWhiteSpace(body)||title.Length>180||body.Length>12000)
            throw new ArgumentException("Tên hoặc nội dung tài liệu không hợp lệ.");
        db.RunInTransaction(()=>{
            string date=AsOf,section=db.ExecuteScalar<string>("SELECT Section FROM WorkScopes WHERE Id=?",asset.Scope);
            RequireRole(actor,section,"Author");
            string name=predecessor?.Id??"DOC-"+Guid.NewGuid().ToString("N");
            int next=1;
            if(predecessor==null)
            {
                db.Execute("INSERT INTO Documents VALUES(?,?,?,'Design',?,'DOC3')",name,asset.Scope,title,date);
                db.Execute("INSERT INTO DocumentLinks VALUES(?,?)",name,asset.AssetKey);
                db.Execute("INSERT INTO InformationContainers VALUES(?,?)",name,name);
            }
            else
            {
                var current=Documents(asset).Find(doc=>doc.Id==name);
                if(current==null || current.Revision!=predecessor.Revision || current.State=="Shared" ||
                   string.CompareOrdinal(date,current.Updated)<0)
                    throw new InvalidOperationException("Phiên bản đã đổi hoặc đang chờ xử lý.");
                next=current.Revision+1;
            }
            string hash=Digest(body).Replace("-","").ToLowerInvariant();
            db.Execute("INSERT INTO ContainerRevisions VALUES(?,?,?,?,'WIP',?)",name,next,actor,hash,date);
            db.Execute("INSERT INTO DocumentRevisionBodies VALUES(?,?,?,?)",name,next,body,hash);
            Audit(actor,name,"revision","","WIP",date);
        });
    }

    internal List<Row> ApprovalHistory(Document doc)=>db.Query<Row>(
        "SELECT Action AS Label,Date||' · '||Actor||coalesce(' · '||nullif(Reason,''),'') AS Value,"+
        "'Quyết định đào tạo' AS Source FROM Approvals WHERE Container=? AND Revision=? ORDER BY Id",doc.Id,doc.Revision);

    internal string AsOf=>db.ExecuteScalar<string>("SELECT AsOf FROM SimulationScenarios");
    public void Dispose()=>db.Dispose();

    [UnityEngine.Scripting.PreserveAttribute] internal sealed class Asset
    {
        public Asset() {}
        public string AssetKey {get;set;}
        public string AssetId {get;set;}
        public string DisplayName {get;set;}
        public string Level {get;set;}
        public string Section {get;set;}
        public string System {get;set;}
        public double? StartM {get;set;}
        public double? EndM {get;set;}
        public string ParentId {get;set;}
        public string Scope {get;set;}
        public string TypeName {get;set;}
    }
    [UnityEngine.Scripting.PreserveAttribute] internal sealed class Row
    {
        public Row() {}
        public string Category {get;set;}
        public string Label {get;set;}
        public string Value {get;set;}
        public string Source {get;set;}
    }
    [UnityEngine.Scripting.PreserveAttribute] internal sealed class Document
    {
        public Document() {}
        public string Id {get;set;}
        public string Name {get;set;}
        public string Body {get;set;}
        public string State {get;set;}
        public string Updated {get;set;}
        public int Revision {get;set;}
        public int ChangeCount {get;set;}
    }
    [UnityEngine.Scripting.PreserveAttribute] internal sealed class ReviewContext
    {
        public ReviewContext() {}
        public string Author {get;set;}
        public string State {get;set;}
        public string Updated {get;set;}
        public string Section {get;set;}
        public string AsOf {get;set;}
    }
}

internal sealed partial class Aim2CandidateRepository
{
    static readonly string[] TrainingStages={"Planning","Design","Construction","Operation","Maintenance","Upgrade"};
    static readonly string[] TrainingSheets={"03_QuyHoach","04_ThietKe","05_ThiCong","06_VanHanh","07_BaoTri","08_NangCap"};
    static readonly string[] TrainingRecordColumns={"Mã hồ sơ","Mã tài sản","Tên tài sản","Ngày","Trạng thái",
        "Nguồn","Mã nội dung","Tên nội dung","Giá trị","Đơn vị"};

    internal bool IsTraining {get;private set;}
    int TrainingSchemaVersion { get; }
    internal bool IsFinal106 => TrainingSchemaVersion >= 3;
    internal bool HasTrainingProfile(Asset asset) => asset != null && db.ExecuteScalar<int>(
        "SELECT count(*) FROM TrainingRepresentatives WHERE AssetKey=?", asset.AssetKey) == 1;
    int TrainingRevision=>db.ExecuteScalar<int>("SELECT Revision FROM TrainingSchema");
    internal string RepresentativeId(Asset asset)=>db.ExecuteScalar<string>(
        "SELECT a.AssetId FROM AssetTypeAssignments x JOIN TrainingRepresentatives t USING(AssetTypeKey) "+
        "JOIN Assets a ON a.AssetKey=t.AssetKey WHERE x.AssetKey=?",asset.AssetKey);

    [UnityEngine.Scripting.Preserve] internal sealed class TrainingAsset
    {
        public string AssetKey {get;set;}
        public string AssetId {get;set;}
        public string DisplayName {get;set;}
        public string TypeKey {get;set;}
        public string TypeId {get;set;}
        public string TypeName {get;set;}
        public string System {get;set;}
        public string Section {get;set;}
        public string Location {get;set;}
        public string Zone {get;set;}
        public string ViewerKey {get;set;}
        public int Population {get;set;}
        public double? StartM {get;set;}
        public double? EndM {get;set;}
    }

    internal System.Collections.Generic.List<TrainingAsset> TrainingRepresentatives()=>db.Query<TrainingAsset>(@"
SELECT a.AssetKey,a.AssetId,a.DisplayName,a.TypeKey,r.AssetTypeKey TypeId,a.System,a.Section,a.Location,
       CASE WHEN instr(t.Name,'|')>0 THEN a.DisplayName ELSE t.Name END TypeName,
       b.OwnerZone Zone,a.StartM,a.EndM,coalesce(nullif(a.LegacyId,''),a.InternalKey) ViewerKey,
       (SELECT count(*) FROM AssetTypeAssignments x JOIN Assets z USING(AssetKey)
        WHERE x.AssetTypeKey=r.AssetTypeKey AND z.Retired=0) Population
FROM TrainingRepresentatives r JOIN AssetTypes t USING(AssetTypeKey) JOIN Assets a USING(AssetKey) JOIN ModelBinding b USING(AssetKey)
ORDER BY a.System,a.TypeKey,r.AssetTypeKey");

    internal List<TrainingAsset> TrainingCatalog(bool missingOnly) => db.Query<TrainingAsset>(@"
SELECT a.AssetKey,a.AssetId,a.DisplayName,a.TypeKey,x.AssetTypeKey TypeId,a.System,a.Section,a.Location,
       b.OwnerZone Zone,a.StartM,a.EndM,coalesce(nullif(a.LegacyId,''),a.InternalKey) ViewerKey
FROM Assets a JOIN AssetTypeAssignments x USING(AssetKey) JOIN ModelBinding b USING(AssetKey)
LEFT JOIN TrainingRepresentatives r USING(AssetKey)
WHERE a.Retired=0 AND (a.Level='Physical' OR r.AssetKey IS NOT NULL)
  AND (?=0 OR r.AssetKey IS NULL)
ORDER BY a.System,a.TypeKey,a.AssetId",missingOnly ? 1 : 0);

    [UnityEngine.Scripting.Preserve] internal sealed class TrainingFact
    {
        public string Owner {get;set;}
        public string OwnerName {get;set;}
        public string GroupName {get;set;}
        public string FieldKey {get;set;}
        public string Label {get;set;}
        public string Value {get;set;}
        public string Unit {get;set;}
        public string ValueType {get;set;}
        public string Source {get;set;}
    }

    internal System.Collections.Generic.List<TrainingFact> TrainingFacts(Asset asset)
    {
        if (IsFinal106 && !HasTrainingProfile(asset)) return new List<TrainingFact>();
        var result=db.Query<TrainingFact>(@"
SELECT x.AssetTypeKey Owner, t.Name OwnerName,'Chung' GroupName,p.PropertyKey FieldKey,
       d.Label,coalesce(p.TextValue,cast(p.NumberValue AS TEXT),case p.BoolValue when 1 then 'TRUE' when 0 then 'FALSE' end) Value,
       d.Unit,d.ValueType,CASE f.Category WHEN 'DERIVED' THEN 'CALCULATED' ELSE coalesce(f.Category,'SIMULATED') END Source
FROM AssetTypeAssignments x JOIN AssetTypes t USING(AssetTypeKey) JOIN TypeProperties p USING(AssetTypeKey)
JOIN PropertyDefinitions d USING(PropertyKey) LEFT JOIN TypeFactProvenance f USING(AssetTypeKey,PropertyKey)
WHERE x.AssetKey=? AND d.Stage='Technical' AND d.Retired=0 AND p.State='Known'
  AND p.PropertyKey NOT LIKE 'AIM.TECH.Proxy.%' AND d.Label<>?
ORDER BY d.Label",asset.AssetKey,"Phân nhóm mẫu theo catalog");
        result.AddRange(db.Query<TrainingFact>(@"
SELECT a.AssetId Owner,a.DisplayName OwnerName,? GroupName,'MODEL.'||g.Axis FieldKey,?||g.Axis Label,
       cast(g.ExtentMm AS TEXT) Value,'mm' Unit,'Number' ValueType,'MODEL' Source
FROM GeometryMeasurements g JOIN Assets a USING(AssetKey) WHERE a.AssetKey=? ORDER BY g.Axis","Riêng","Kích thước bao theo ",asset.AssetKey));
        result.AddRange(db.Query<TrainingFact>(@"
SELECT a.AssetId Owner,a.DisplayName OwnerName,? GroupName,p.PropertyKey FieldKey,
       d.Label,coalesce(p.TextValue,cast(p.NumberValue AS TEXT),case p.BoolValue when 1 then 'TRUE' when 0 then 'FALSE' end) Value,
       d.Unit,d.ValueType,p.Provenance Source
FROM PropertyValues p JOIN Assets a ON a.AssetKey=p.OwnerKey JOIN PropertyDefinitions d USING(PropertyKey)
WHERE a.AssetKey=? AND d.Stage='Technical' AND d.Retired=0 AND p.State='Known'
ORDER BY d.Label","Riêng",asset.AssetKey));
        return result;
    }

    [UnityEngine.Scripting.Preserve] internal sealed class TrainingRecord
    {
        public string RecordId {get;set;}
        public string AssetId {get;set;}
        public string DisplayName {get;set;}
        public string Date {get;set;}
        public string Status {get;set;}
        public string Provenance {get;set;}
        public string FieldKey {get;set;}
        public string Label {get;set;}
        public string Value {get;set;}
        public string Unit {get;set;}
    }

    internal System.Collections.Generic.List<TrainingRecord> TrainingLifecycle(string stage,string assetKey=null)=>db.Query<TrainingRecord>(@"
SELECT r.RecordId,a.AssetId,a.DisplayName,r.Date,r.Status,r.Provenance,v.FieldKey,v.Label,cast(v.Value AS TEXT) Value,v.Unit
FROM TrainingRecords r JOIN Assets a USING(AssetKey) JOIN TrainingRecordValues v USING(RecordId)
WHERE r.Stage=? AND (? IS NULL OR a.AssetKey=?)
  AND (?=0 OR EXISTS(SELECT 1 FROM TrainingRepresentatives p WHERE p.AssetKey=a.AssetKey))
ORDER BY a.AssetId,r.Date,r.RecordId,v.FieldKey",
        stage,assetKey,assetKey,IsFinal106 ? 1 : 0);

    internal static string TrainingRecordValueType(string key)
    {
        if (key.StartsWith("FINAL.", StringComparison.Ordinal)) return key.Split('.')[1];
        return "Text";
    }

    List<RegistryCode> TrainingExportCodes(List<TrainingAsset> assets)
    {
        var codes = RegistryCodes().ToList();
        if (!IsFinal106) return codes;
        var used = assets.SelectMany(row => row.AssetId.Split('-').Take(5)).ToHashSet(StringComparer.Ordinal);
        return codes.Where(code => used.Contains(code.Code)).ToList();
    }

    internal void ExportTraining(string path)
    {
        var list=new System.Collections.Generic.List<(string,string[],string[][])>();
        var assets=TrainingRepresentatives();
        list.Add(("01_CauKien",new[]{"Mã tài sản","Tên","Hệ thống","Loại","Mẫu","Đoạn tuyến","Vị trí","Zone","Số lượng cùng mẫu","Mã mẫu"},
            assets.ConvertAll(a=>new[]{a.AssetId,a.DisplayName,a.System,a.TypeKey,a.TypeName,a.Section,a.Location,a.Zone,a.Population.ToString(),a.TypeId}).ToArray()));
        var facts=new System.Collections.Generic.List<string[]>();
        foreach(var a in assets)
            foreach(var f in TrainingFacts(Resolve(a.AssetKey)))
                facts.Add(new[]{f.Owner,f.OwnerName,f.GroupName,f.FieldKey,f.Label,f.Value,f.Unit,f.ValueType,f.Source});
        list.Add(("02_ThongSo",new[]{"Mã đối tượng","Tên đối tượng","Nhóm","Mã thuộc tính","Tên thuộc tính","Giá trị","Đơn vị","Kiểu","Nguồn"},facts.ToArray()));
        for(int i=0;i<TrainingStages.Length;i++)
            list.Add((TrainingSheets[i],TrainingRecordColumns,TrainingLifecycle(TrainingStages[i]).ConvertAll(r=>
                new[]{r.RecordId,r.AssetId,r.DisplayName,r.Date,r.Status,r.Provenance,r.FieldKey,r.Label,r.Value,r.Unit}).ToArray()));
        var codes=new System.Collections.Generic.List<string[]>();
        foreach(var c in TrainingExportCodes(assets))
            codes.Add(new[]{c.GroupName,c.Namespace,c.Code,c.Label,c.Source});
        list.Add(("09_DanhMucMa",new[]{"Nhóm mã","Phạm vi","Mã","Tên tiếng Việt","Nguồn"},codes.ToArray()));
        if(HasTrainingMedia)
            list.Add(("10_HinhAnh",new[]{"MediaID","Loại đối tượng","Mã đối tượng","Mã hồ sơ vòng đời","Loại ảnh","Tên ảnh",
                "Đường dẫn tương đối","Ngày chụp","Nguồn","Mô tả","Vai trò"},
                TrainingMedia().ConvertAll(a=>new[]{a.MediaId,a.TargetKind,a.TargetKey,a.TargetKind=="LifecycleRecord"?a.TargetKey:"",
                    a.Kind,a.Name,a.RelativePath,a.Captured,a.Source,a.Description,a.Role}).ToArray()));
        UttUnifiedBimWorkbook.WriteTraining(path,list,TrainingRevision,RegistryFingerprint,HasTrainingMedia,IsFinal106);
    }
}


internal sealed partial class Aim2CandidateRepository
{
    readonly string[] mediaSources={"FIELD_PHOTO","TECHNICAL_REFERENCE","MODEL_RENDER","VR_EVIDENCE","SIMULATED"};
    internal bool HasTrainingMedia=>TrainingSchemaVersion>=2;

    internal string TrainingMediaRoot=>Path.Combine(Path.GetDirectoryName(DatabasePath),"BIM_Media");

    void InitializeTrainingMedia()
    {
        db.RunInTransaction(()=>{
            db.Execute(@"CREATE TABLE IF NOT EXISTS Media (
 MediaId TEXT PRIMARY KEY, Name TEXT NOT NULL, RelativePath TEXT NOT NULL UNIQUE,
 Kind TEXT NOT NULL, Source TEXT NOT NULL, Description TEXT NOT NULL, Captured TEXT,
 Imported TEXT NOT NULL, Mime TEXT NOT NULL, SizeBytes INTEGER NOT NULL, Width INTEGER NOT NULL,
 Height INTEGER NOT NULL, Hash TEXT NOT NULL UNIQUE, Status TEXT NOT NULL
)");
            db.Execute(@"CREATE TABLE IF NOT EXISTS MediaLinks (
 LinkId TEXT PRIMARY KEY, MediaId TEXT NOT NULL REFERENCES Media(MediaId),
 TargetKind TEXT NOT NULL, TargetKey TEXT NOT NULL, Role TEXT NOT NULL, SortOrder INTEGER NOT NULL DEFAULT 0,
 UNIQUE(MediaId,TargetKind,TargetKey,Role)
)");
            db.Execute("CREATE INDEX IF NOT EXISTS MediaLinks_Target ON MediaLinks(TargetKind,TargetKey,SortOrder)");
            db.Execute(@"CREATE TABLE IF NOT EXISTS TrainingPracticeResults (
 SessionId TEXT PRIMARY KEY, AssetKey TEXT NOT NULL REFERENCES Assets(AssetKey), Scenario TEXT NOT NULL,
 Learner TEXT NOT NULL, Recorded TEXT NOT NULL, PayloadHash TEXT NOT NULL,
 InspectionRecord TEXT NOT NULL REFERENCES TrainingRecords(RecordId),
 MaintenanceRecord TEXT NOT NULL REFERENCES TrainingRecords(RecordId)
)");
        });
    }

    [UnityEngine.Scripting.Preserve] internal sealed class MediaEntry
    {
        public string MediaId {get;set;}
        public string Name {get;set;}
        public string RelativePath {get;set;}
        public string Kind {get;set;}
        public string Source {get;set;}
        public string Description {get;set;}
        public string Captured {get;set;}
        public string Imported {get;set;}
        public string Mime {get;set;}
        public int Width {get;set;}
        public int Height {get;set;}
        public string Hash {get;set;}
        public int SizeBytes {get;set;}
        public string LinkId {get;set;}
        public string TargetKind {get;set;}
        public string TargetKey {get;set;}
        public string Role {get;set;}
    }

    internal System.Collections.Generic.List<MediaEntry> TrainingMedia(string targetKind=null,string targetKey=null)=>
        db.Query<MediaEntry>(@"SELECT m.*,l.LinkId,l.TargetKind,l.TargetKey,l.Role
FROM MediaLinks l JOIN Media m USING(MediaId)
WHERE (? IS NULL OR l.TargetKind=? AND l.TargetKey=?)
ORDER BY l.SortOrder,coalesce(m.Captured,m.Imported) DESC,m.MediaId",targetKind,targetKind,targetKey);

    internal bool TrainingTargetExists(string kind,string key)
    {
        if(string.IsNullOrWhiteSpace(key))return false;
        string sql=kind switch {
            "Project"=>"SELECT count(*) FROM Projects WHERE Id=?",
            "Section"=>"SELECT count(*) FROM Sections WHERE Id=?",
            "Type"=>"SELECT count(*) FROM AssetTypes WHERE AssetTypeKey=?",
            "Facility"=>"SELECT count(*) FROM Assets WHERE AssetId=? AND Level='Facility' AND Retired=0",
            "Asset"=>"SELECT count(*) FROM Assets WHERE AssetId=? AND Retired=0",
            "LifecycleRecord"=>"SELECT count(*) FROM TrainingRecords WHERE RecordId=?",
            "SimulationSession"=>"SELECT count(*) FROM TrainingPracticeResults WHERE SessionId=?",
            _=>null
        };
        return sql!=null&&db.ExecuteScalar<int>(sql,key)==1;
    }

    internal string AddTrainingMedia(byte[] bytes,int width,int height,string name,string kind,string source,
        string description,string captured,string targetKind,string targetKey,string role)
    {
        if(!HasTrainingMedia||!TrainingTargetExists(targetKind,targetKey))
            throw new InvalidOperationException("Liên kết ảnh chưa có đối tượng hợp lệ.");
        if(bytes==null||bytes.Length<24||bytes.Length>16*1024*1024||width<1||height<1||
            width>8192||height>8192||(long)width*height>24000000L)
            throw new InvalidDataException("Ảnh vượt giới hạn dung lượng hoặc kích thước.");
        if(Array.IndexOf(mediaSources,source)<0||string.IsNullOrWhiteSpace(kind)||kind.Length>80||
           string.IsNullOrWhiteSpace(role)||role.Length>80||description==null||description.Length>2000||
           (!string.IsNullOrEmpty(captured)&&!DateTime.TryParseExact(captured,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)))
            throw new ArgumentException("Metadata ảnh không hợp lệ.");
        var header=TrainingImageHeader(bytes);
        if(header.width!=width||header.height!=height)throw new InvalidDataException("Kích thước ảnh không khớp.");
        bool png=header.png;
        string hash=MediaDigest(bytes);
        string relative="Originals/"+hash+(png?".png":".jpg");
        string path=MediaPath(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        path=MediaPath(relative);
        name=Path.GetFileName(name??"").Trim();
        if(name.Length==0||name.Length>180)throw new ArgumentException("Tên ảnh không hợp lệ.");
        string id="MED-"+hash;
        bool created=false;
        string pending=null;
        try
        {
            if(!File.Exists(path))
            {
                pending=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                File.WriteAllBytes(pending,bytes);
                try{File.Move(pending,path);created=true;}
                catch(IOException) when(File.Exists(path)) {}
            }
            ReadMediaFile(path,bytes.Length,hash);
            db.RunInTransaction(()=>{
                var existing=db.Query<MediaEntry>("SELECT * FROM Media WHERE MediaId=?",id).Find(_=>true);
                if(existing!=null&&existing.Source!=source)
                    throw new InvalidOperationException("Ảnh này đã có nguồn khác. Hãy liên kết ảnh đã lưu.");
                db.Execute("INSERT OR IGNORE INTO Media VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,'Active')",
                    id,name,relative,kind,source,description,string.IsNullOrEmpty(captured)?null:captured,
                    DateTime.UtcNow.ToString("O"),png?"image/png":"image/jpeg",bytes.Length,width,height,hash);
                PutMediaLink(id,targetKind,targetKey,role);
                db.Execute("UPDATE TrainingSchema SET Revision=Revision+1");
            });
            return id;
        }
        catch
        {
            if(created&&db.ExecuteScalar<int>("SELECT count(*) FROM Media WHERE MediaId=?",id)==0&&File.Exists(path))File.Delete(path);
            throw;
        }
        finally
        {
            if(pending!=null&&File.Exists(pending))File.Delete(pending);
        }
    }

    void PutMediaLink(string id,string kind,string key,string role)
    {
        if(!TrainingTargetExists(kind,key)||string.IsNullOrWhiteSpace(role)||role.Length>80||
            db.ExecuteScalar<int>("SELECT count(*) FROM Media WHERE MediaId=? AND Status='Active'",id)!=1)
            throw new InvalidOperationException("Đối tượng hoặc ảnh đã thay đổi.");
        db.Execute("INSERT OR IGNORE INTO MediaLinks(LinkId,MediaId,TargetKind,TargetKey,Role) VALUES(?,?,?,?,?)",
            "LNK-"+Guid.NewGuid().ToString("N"),id,kind,key,role);
    }

    internal void LinkTrainingMedia(string id,string kind,string key,string role)
    {
        db.RunInTransaction(()=>{
            PutMediaLink(id,kind,key,role);
            db.Execute("UPDATE TrainingSchema SET Revision=Revision+1");
        });
    }

    internal void UnlinkTrainingMedia(MediaEntry item)
    {
        db.RunInTransaction(()=>{
            if(db.Execute("DELETE FROM MediaLinks WHERE LinkId=? AND MediaId=?",item.LinkId,item.MediaId)!=1)
                throw new InvalidOperationException("Liên kết đã thay đổi.");
            db.Execute("UPDATE TrainingSchema SET Revision=Revision+1");
        });
    }

    internal void MoveTrainingMediaLink(MediaEntry item,string targetKind,string targetKey,string role)
    {
        db.RunInTransaction(()=>{
            PutMediaLink(item.MediaId,targetKind,targetKey,role);
            if(item.TargetKind!=targetKind||item.TargetKey!=targetKey||item.Role!=role)
            {
                if(db.Execute("DELETE FROM MediaLinks WHERE LinkId=? AND MediaId=?",item.LinkId,item.MediaId)!=1)
                    throw new InvalidOperationException("Liên kết đã thay đổi.");
                db.Execute("UPDATE TrainingSchema SET Revision=Revision+1");
            }
        });
    }

    internal void CaptionTrainingMedia(MediaEntry item,string text)
    {
        if(text==null||text.Length>2000)throw new ArgumentException("Chú thích không hợp lệ.");
        db.RunInTransaction(()=>{
            WriteMediaCaption(item,text);
            db.Execute("UPDATE TrainingSchema SET Revision=Revision+1");
        });
    }

    void WriteMediaCaption(MediaEntry item,string text)
    {
        if(db.Execute("UPDATE Media SET Description=? WHERE MediaId=? AND Description=?",text,item.MediaId,item.Description)!=1)
            throw new InvalidOperationException("Chú thích đã thay đổi.");
        db.Execute("INSERT INTO TrainingHistory(RecordId,FieldKey,BeforeValue,AfterValue,ChangedAt) VALUES(?,?,?,?,?)",
            item.MediaId,"Caption",item.Description,text,DateTime.UtcNow.ToString("O"));
    }

    internal byte[] ReadTrainingMedia(MediaEntry item)=>ReadMediaFile(MediaPath(item.RelativePath),item.SizeBytes,item.Hash);
    internal bool HasTrainingMediaFile(MediaEntry item) => File.Exists(MediaPath(item.RelativePath));

    internal void InstallTrainingMedia(MediaEntry item,byte[] bytes)
    {
        if (bytes.Length != item.SizeBytes || MediaDigest(bytes) != item.Hash)
            throw new InvalidDataException("Ảnh đi kèm không khớp dữ liệu BIM.");
        string path=MediaPath(item.RelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string pending=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllBytes(pending,bytes);
            if (!File.Exists(path)) File.Move(pending,path);
        }
        finally { if(File.Exists(pending))File.Delete(pending); }
    }
    internal byte[] ReadTrainingThumbnail(MediaEntry item)
    {
        string path=ThumbnailPath(item.Hash);
        if(!File.Exists(path)||new FileInfo(path).Length>256*1024)return null;
        return File.ReadAllBytes(path);
    }

    internal void SaveTrainingThumbnail(string mediaId,byte[] bytes)
    {
        var item=db.Query<MediaEntry>("SELECT * FROM Media WHERE MediaId=?",mediaId).FirstOrDefault();
        if(item==null||bytes.Length>256*1024)return;
        var header=TrainingImageHeader(bytes);
        if(!header.png||header.width>256||header.height>256)return;
        string path=ThumbnailPath(item.Hash);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        path=ThumbnailPath(item.Hash);
        if(File.Exists(path))return;
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllBytes(temporary,bytes);
            try { File.Move(temporary,path); } catch(IOException) when(File.Exists(path)) {}
        }
        finally { if(File.Exists(temporary))File.Delete(temporary); }
    }

    string ThumbnailPath(string hash)
    {
        if(hash==null||!System.Text.RegularExpressions.Regex.IsMatch(hash,@"\A[0-9a-f]{64}\z"))
            throw new InvalidDataException("Khóa ảnh thu nhỏ không hợp lệ.");
        return MediaPath("Thumbnails/"+hash+".png");
    }
    internal static string MediaDigest(byte[] bytes)
    {
        using var hash=System.Security.Cryptography.SHA256.Create();
        return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    }

    internal static (bool png,int width,int height) TrainingImageHeader(byte[] bytes)
    {
        if(bytes==null||bytes.Length<24||bytes.Length>16*1024*1024)throw new InvalidDataException("Dung lượng ảnh không hợp lệ.");
        int Int32At(int i)=>(bytes[i]<<24)|(bytes[i+1]<<16)|(bytes[i+2]<<8)|bytes[i+3];
        int Int16At(int i)=>(bytes[i]<<8)|bytes[i+1];
        if(Int32At(0)==unchecked((int)0x89504E47)&&Int32At(4)==0x0D0A1A0A&&Int32At(8)==13&&Int32At(12)==0x49484452)
            return Check(true,Int32At(16),Int32At(20));
        if(Int16At(0)==0xFFD8&&Int16At(bytes.Length-2)==0xFFD9)
        {
            int i=2;
            while(i+3<bytes.Length&&bytes[i++]==255)
            {
                while(i<bytes.Length&&bytes[i]==255)i++;
                if(i+2>=bytes.Length)break;
                int marker=bytes[i++];
                if(marker==0xDA||marker==0xD9)break;
                int length=Int16At(i);
                if(length<2||length>bytes.Length-i)break;
                if(length>=8&&(marker==0xC0||marker==0xC1||marker==0xC2))
                    return Check(false,Int16At(i+5),Int16At(i+3));
                i+=length;
            }
        }
        throw new InvalidDataException("Không đọc được đầu ảnh PNG hoặc JPEG.");

        (bool,int,int) Check(bool png,int width,int height)
        {
            if(width<1||height<1||width>8192||height>8192||(long)width*height>24000000)
                throw new InvalidDataException("Kích thước ảnh vượt giới hạn.");
            return (png,width,height);
        }
    }

    string MediaPath(string relative)
    {
        if(relative==null||!System.Text.RegularExpressions.Regex.IsMatch(relative,@"\A(Originals|Thumbnails)/[0-9a-f]{64}\.(png|jpg)\z"))
            throw new InvalidDataException("Đường dẫn lưu trữ ảnh không hợp lệ.");
        var root=TrainingMediaRoot;
        RejectLink(root);
        var path=Path.Combine(root,relative);
        RejectLink(Path.GetDirectoryName(path));
        RejectLink(path);
        return path;

        void RejectLink(string target)
        {
            if((Directory.Exists(target)||File.Exists(target))&&(File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Thư mục ảnh chứa liên kết hệ thống không được hỗ trợ.");
        }
    }

    static byte[] ReadMediaFile(string path,int size,string hash)
    {
        var file=new FileInfo(path);
        if(!file.Exists)throw new FileNotFoundException("Không tìm thấy file ảnh trong kho BIM.");
        if(size<1||size>16*1024*1024||file.Length!=size)throw new InvalidDataException("Dung lượng ảnh không khớp.");
        var bytes=File.ReadAllBytes(path);
        if(MediaDigest(bytes)!=hash)throw new InvalidDataException("Mã kiểm tra ảnh không khớp.");
        return bytes;
    }
}


internal sealed partial class Aim2CandidateRepository
{
    [UnityEngine.Scripting.Preserve] internal sealed class PracticeResult
    {
        public string SessionId {get;set;}
        public string AssetKey {get;set;}
        public string PayloadHash {get;set;}
        public string InspectionRecord {get;set;}
        public string MaintenanceRecord {get;set;}
    }

    internal PracticeResult SaveTrainingPractice(string sessionId,string assetId,string scenario,string learner,
        string date,string location,string defect,string assessment,string action,string outcome,
        string beforeMedia,string afterMedia)
    {
        var asset=Resolve(assetId);
        string[] values={sessionId,assetId,scenario,learner,date,location,defect,assessment,action,outcome,beforeMedia,afterMedia};
        if(!HasTrainingMedia||asset==null||asset.AssetId!=assetId||values.Any(string.IsNullOrWhiteSpace)||
            values.Any(value=>value.Length>2000)||sessionId.Length>100||beforeMedia==afterMedia||
            !DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
            throw new ArgumentException("Thiếu dữ liệu phiên, tài sản, ngày hoặc ảnh trước/sau.");
        if(db.ExecuteScalar<int>("SELECT count(*) FROM ModelBinding WHERE AssetKey=? AND Representation='Occurrence' AND trim(Binding)<>''",asset.AssetKey)!=1)
            throw new InvalidOperationException("Phiên thực hành cần một cấu kiện có binding cá thể.");
        string payload=MediaDigest(System.Text.Encoding.UTF8.GetBytes(string.Concat(values.Select(v=>v.Length+":"+v))));
        PracticeResult result=null;
        db.RunInTransaction(()=>{
            var previous=db.Query<PracticeResult>("SELECT * FROM TrainingPracticeResults WHERE SessionId=?",sessionId).FirstOrDefault();
            if(previous!=null)
            {
                if(previous.PayloadHash!=payload)throw new InvalidOperationException("Mã phiên đã lưu với dữ liệu khác.");
                result=previous;
                return;
            }
            foreach(var id in new[]{beforeMedia,afterMedia})
            {
                var media=db.Query<MediaEntry>("SELECT * FROM Media WHERE MediaId=? AND Source='VR_EVIDENCE' AND Status='Active'",id).FirstOrDefault();
                if(media==null)throw new InvalidOperationException("Ảnh phải được lưu với nguồn minh chứng VR.");
                ReadTrainingMedia(media);
            }
            string inspection="PRACTICE:"+sessionId+":Inspection", maintenance="PRACTICE:"+sessionId+":Maintenance";
            db.Execute("INSERT INTO TrainingRecords VALUES(?,?,'Operation',?,?,'SIMULATED')",inspection,asset.AssetKey,date,"Thực hành · Kiểm tra");
            db.Execute("INSERT INTO TrainingRecords VALUES(?,?,'Maintenance',?,?,'SIMULATED')",maintenance,asset.AssetKey,date,"Thực hành · Bảo trì");
            Value(inspection,"Position","Vị trí bất thường",location);
            Value(inspection,"Defect","Dấu hiệu bất thường",defect);
            Value(inspection,"Assessment","Hiện trạng và phép đo",assessment);
            Value(maintenance,"Action","Công việc đã thực hiện",action);
            Value(maintenance,"Result","Kết quả thực hành",outcome);
            Value(maintenance,"Inspection","Hồ sơ kiểm tra liên quan",inspection);
            foreach(var key in new[]{inspection,maintenance})Value(key,"Session","Phiên thực hành",sessionId);
            db.Execute("INSERT INTO TrainingPracticeResults VALUES(?,?,?,?,?,?,?,?)",
                sessionId,asset.AssetKey,scenario,learner,date,payload,inspection,maintenance);
            PutMediaLink(beforeMedia,"LifecycleRecord",inspection,"Hiện trạng");
            PutMediaLink(beforeMedia,"LifecycleRecord",maintenance,"Trước bảo trì");
            PutMediaLink(afterMedia,"LifecycleRecord",maintenance,"Sau bảo trì");
            db.Execute("INSERT INTO TrainingHistory(RecordId,FieldKey,AfterValue,ChangedAt) VALUES(?,?,?,?)",
                maintenance,"Session",sessionId,DateTime.UtcNow.ToString("O"));
            db.Execute("UPDATE TrainingSchema SET Revision=Revision+1");
            result=new PracticeResult {SessionId=sessionId,AssetKey=asset.AssetKey,PayloadHash=payload,InspectionRecord=inspection,MaintenanceRecord=maintenance};
        });
        return result;

        void Value(string record,string key,string label,string value)=>
            db.Execute("INSERT INTO TrainingRecordValues VALUES(?,?,?,?,'')",record,key,label,value);
    }
}

