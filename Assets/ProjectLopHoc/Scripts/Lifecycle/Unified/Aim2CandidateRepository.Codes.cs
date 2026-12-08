using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ExcelDataReader;
using UnityEngine.Scripting;

internal sealed partial class Aim2CandidateRepository
{
    [Preserve] internal sealed class RegistryCode
    {
        public string GroupName {get;set;}
        public string Namespace {get;set;}
        public string Code {get;set;}
        public string Label {get;set;}
        public string Source {get;set;}
        public int Used {get;set;}
        public int Retired {get;set;}
        public int Revision {get;set;}
    }

    List<RegistryCode> sourceCodes;

    internal IReadOnlyList<RegistryCode> RegistryCodes()
    {
        if(sourceCodes==null)
        {
            sourceCodes=db.Query<RegistryCode>(@"
SELECT ? GroupName,'' Namespace,p.Id Code,p.Name Label,'Projects' Source,
       (SELECT count(*) FROM Assets a WHERE substr(a.AssetId,1,length(p.Id)+1)=p.Id||'-') Used
FROM Projects p
UNION ALL
SELECT ?,s.Project,s.Id,CASE WHEN a.Level='Route' THEN ? ELSE a.DisplayName END,'Sections',
       (SELECT count(*) FROM Assets b WHERE b.Section=s.Id)
FROM Sections s JOIN Assets a ON a.AssetKey=s.Asset
UNION ALL
SELECT ?,'',a.System,
       coalesce((SELECT b.DisplayName FROM Assets b WHERE b.System=a.System AND b.Level IN ('System','Facility')
           ORDER BY CASE WHEN b.Level='System' THEN 0 ELSE 1 END,b.Section,b.AssetId LIMIT 1),''),
       'Assets',count(*)
FROM Assets a GROUP BY a.System
UNION ALL
SELECT ?,'',a.Location,
       coalesce((SELECT b.DisplayName FROM Assets b WHERE b.Location=a.Location AND b.Level IN ('System','Facility')
           ORDER BY b.Section,b.AssetId LIMIT 1),''),
       'Assets',count(*)
FROM Assets a GROUP BY a.Location
UNION ALL
SELECT ?,c.System,c.TypeCode,c.TypeKey,'AssetClasses / Assets',count(a.AssetKey)
FROM AssetClasses c LEFT JOIN Assets a ON a.TypeKey=c.TypeKey GROUP BY c.System,c.TypeCode
UNION ALL
SELECT ?,'',Level,Level,'Assets',count(*) FROM Assets GROUP BY Level
UNION ALL
SELECT ?,t.TypeKey,t.AssetTypeKey,t.Name,'AssetTypes / AssetTypeAssignments',count(a.AssetKey)
FROM AssetTypes t LEFT JOIN AssetTypeAssignments x ON x.AssetTypeKey=t.AssetTypeKey
LEFT JOIN Assets a ON a.AssetKey=x.AssetKey GROUP BY t.TypeKey,t.AssetTypeKey
UNION ALL
SELECT ?,'InspectionMethods',m.Id,m.Subject,'InspectionMethods',count(DISTINCT p.Asset)
FROM InspectionMethods m LEFT JOIN InspectionPlans p ON p.Method=m.Id GROUP BY m.Id
UNION ALL
SELECT ?,'WorkOrders',w.Status,w.Status,'WorkOrders',count(DISTINCT p.Asset)
FROM WorkOrders w LEFT JOIN Defects d ON d.Id=(SELECT Defect FROM MaintenancePlans WHERE Id=w.Plan)
LEFT JOIN Inspections i ON i.Id=d.Inspection LEFT JOIN InspectionPlans p ON p.Id=i.Plan GROUP BY w.Status
UNION ALL
SELECT ?,b.Representation,b.Source,'','ModelBinding',count(DISTINCT b.AssetKey)
FROM ModelBinding b WHERE b.Source IS NOT NULL AND b.Source<>'' GROUP BY b.Representation,b.Source",
                    "Dự án","Đoạn","Toàn tuyến / phạm vi liên đoạn","Hệ thống","Vị trí","Loại cấu kiện",
                    "Cấp tài sản","Mẫu cấu kiện","Nghiệp vụ","Trạng thái","Kỹ thuật nguồn");
            foreach(var item in sourceCodes)
            {
                if(item.GroupName=="Vị trí"&&item.Code=="00")item.Label="Không chia bên";
                if(item.GroupName=="Vị trí"&&(item.Code=="TR"||item.Code=="TL"))item.Label=RailwayBimVietnamese.Text(item.Code);
                if(item.GroupName=="Hệ thống"&&item.Code=="GEN")item.Label="Phạm vi chung";
                if(item.GroupName=="Loại cấu kiện"||item.GroupName=="Cấp tài sản")
                {
                    string type=item.Label.Split('/').Last();
                    string translated=RailwayBimVietnamese.Text(type);
                    item.Label=translated==type?"":translated;
                }
            }
        }
        var entries=sourceCodes.ToDictionary(CodeIdentity,code=>code);
        if(db.ExecuteScalar<int>("SELECT count(*) FROM sqlite_schema WHERE type='table' AND name='CodeCatalogEdits'")!=0)
            foreach(var edit in db.Query<RegistryCode>("SELECT GroupName,Namespace,Code,Label,Source,Retired,Revision FROM CodeCatalogEdits"))
            {
                if(entries.TryGetValue(CodeIdentity(edit),out var original))edit.Used=original.Used;
                entries[CodeIdentity(edit)]=edit;
            }
        return entries.Values.OrderBy(code=>code.GroupName,StringComparer.CurrentCulture)
            .ThenBy(code=>code.Code,StringComparer.Ordinal).ThenBy(code=>code.Namespace,StringComparer.Ordinal).ToArray();
    }

    static (string,string,string) CodeIdentity(RegistryCode code)=>(code.GroupName,code.Namespace,code.Code);

    internal IEnumerable<RegistryCode> LegacyRegistryCodes() => db.Query<RegistryCode>(
        "SELECT 'Legacy' GroupName,x.Namespace,x.Alias Code," +
        "CASE WHEN count(DISTINCT x.AssetKey)=1 THEN max(a.AssetId) ELSE '' END Label," +
        "'AssetAlias' Source,count(DISTINCT x.AssetKey) Used "+
        "FROM AssetAlias x JOIN Assets a on a.AssetKey=x.AssetKey GROUP BY x.Namespace,x.Alias");

    internal List<RegistryCode> LegacyRegistryPage(string search,int offset,int limit) => db.Query<RegistryCode>(
        "SELECT 'Legacy' GroupName,x.Namespace,x.Alias Code,"+
        "CASE WHEN count(DISTINCT x.AssetKey)=1 THEN max(a.AssetId) ELSE '' END Label,"+
        "'AssetAlias' Source,count(DISTINCT x.AssetKey) Used "+
        "FROM AssetAlias x JOIN Assets a ON a.AssetKey=x.AssetKey "+
        "WHERE ?='' OR instr(upper(x.Alias),upper(?))>0 OR instr(upper(x.Namespace),upper(?))>0 "+
        "GROUP BY x.Namespace,x.Alias ORDER BY x.Namespace,x.Alias LIMIT ? OFFSET ?",search,search,search,limit,offset);

    [Preserve] internal sealed class InformationMatrixRow
    {
        public string TypeCode {get;set;}
        public string System {get;set;}
        public string Label {get;set;}
        public string Stage {get;set;}
        public string Unit {get;set;}
        public string EditMode {get;set;}
        public int Required {get;set;}
    }

    internal List<InformationMatrixRow> InformationMatrixPage(string type,string stage,int offset,int limit) =>
        db.Query<InformationMatrixRow>(
            "SELECT c.TypeCode,c.System,d.Label,d.Stage,d.Unit,coalesce(p.Mode,'READ_ONLY') EditMode,"+
            "EXISTS(SELECT 1 FROM ClassMinimums m WHERE m.TypeKey=r.TypeKey AND m.PropertyKey=r.PropertyKey) Required "+
            "FROM ClassPropertyRules r JOIN AssetClasses c USING(TypeKey) JOIN PropertyDefinitions d USING(PropertyKey) "+
            "LEFT JOIN PropertyEditPolicy p USING(PropertyKey) WHERE d.Retired=0 "+
            "AND (? IS NULL OR r.TypeKey=?) AND (? IS NULL OR d.Stage=?) "+
            "ORDER BY c.System,c.TypeCode,d.Stage,d.Label,d.PropertyKey LIMIT ? OFFSET ?",type,type,stage,stage,limit,offset);

    internal IEnumerable<string[]> RegistryWorkbookRows()
    {
        foreach(var code in RegistryCodes().Concat(LegacyRegistryCodes()))
            yield return new[]{code.GroupName,code.Namespace,code.Code,
                string.IsNullOrWhiteSpace(code.Label)?"Chưa xác minh":code.Label,code.Source,
                code.Retired==1?"Ngừng sử dụng":"Đang dùng",
                code.Used.ToString(System.Globalization.CultureInfo.InvariantCulture)};
    }

    static readonly string[] RegistryWorkbookColumns =
        {"Nhóm","Phạm vi","Mã","Diễn giải","Nguồn","Trạng thái","Số tài sản"};

    internal void ExportRegistryCodes(string path) =>
        UttUnifiedBimWorkbook.WriteAim2(path,RegistryWorkbookColumns,RegistryWorkbookColumns,RegistryWorkbookRows,
            new Dictionary<string,UttBimDefinition>(),null,null,"06_DanhMucMa");

    const string CatalogSheet="06_DanhMucMa";

    static string[] CatalogEditCells(RegistryCode code) => new[]{code.GroupName,code.Namespace,code.Code,
        code.Label??"",code.Source,code.Retired==1?"Ngừng sử dụng":"Đang dùng",
        code.Used.ToString(System.Globalization.CultureInfo.InvariantCulture)};

    internal void ExportRegistryCodeEdits(string path,string actor)
    {
        RequireRole(actor,"D00","Publisher");
        var codes=RegistryCodes();
        string snapshot=Guid.NewGuid().ToString("N");
        db.RunInTransaction(()=>{
            db.Execute(@"CREATE TABLE IF NOT EXISTS CodeWorkbookExports(
                Id TEXT PRIMARY KEY,RegistryHash TEXT NOT NULL,Actor TEXT NOT NULL REFERENCES Users(Id))");
            db.Execute(@"CREATE TABLE IF NOT EXISTS CodeWorkbookBaseline(
                ExportId TEXT NOT NULL REFERENCES CodeWorkbookExports(Id),GroupName TEXT NOT NULL,
                Namespace TEXT NOT NULL,Code TEXT NOT NULL,Label TEXT NOT NULL,Retired INTEGER NOT NULL,
                Revision INTEGER NOT NULL,PRIMARY KEY(ExportId,GroupName,Namespace,Code))");
            db.Execute("INSERT INTO CodeWorkbookExports VALUES(?,?,?)",snapshot,RegistryFingerprint,actor);
            foreach(var code in codes)
                db.Execute("INSERT INTO CodeWorkbookBaseline VALUES(?,?,?,?,?,?,?)",snapshot,code.GroupName,
                    code.Namespace,code.Code,code.Label??"",code.Retired,code.Revision);
            UttUnifiedBimWorkbook.WriteAim2(path,RegistryWorkbookColumns,RegistryWorkbookColumns,
                ()=>codes.Select(CatalogEditCells),new Dictionary<string,UttBimDefinition>(),snapshot,RegistryFingerprint,CatalogSheet);
        });
    }

    internal sealed class CodeWorkbookChange
    {
        internal RegistryCode Before,Current;
        internal string Label;
        internal int Retired;
        internal bool Conflict,Selected;
    }

    internal List<CodeWorkbookChange> PreviewRegistryCodeEdits(string path,string actor)
    {
        RequireRole(actor,"D00","Publisher");
        CheckWorkbook(path);
        using var stream=File.OpenRead(path);
        using var reader=ExcelReaderFactory.CreateOpenXmlReader(stream);
        if(reader.Name!=CatalogSheet||!reader.Read()||!reader.Read()||reader.FieldCount!=RegistryWorkbookColumns.Length||
            !RegistryWorkbookColumns.SequenceEqual(Enumerable.Range(0,reader.FieldCount).Select(i=>reader.GetString(i)))||!reader.Read())
            throw new InvalidDataException("Cần workbook danh mục mã xuất bằng nút Xuất để cập nhật.");
        using var metadata=ExcelReaderFactory.CreateOpenXmlReader(File.OpenRead(path));
        if(!metadata.NextResult()||metadata.Name!="_AIM4"||!metadata.Read()||!metadata.Read()||!metadata.Read()||
            !metadata.Read()||metadata.GetString(1)!=RegistryFingerprint)
            throw new InvalidDataException("Thiếu snapshot danh mục mã hoặc sai registry.");
        var snapshot=metadata.GetString(0);
        if(metadata.NextResult()||
            db.ExecuteScalar<int>("SELECT count(*) FROM sqlite_schema WHERE type='table' AND name='CodeWorkbookExports'")==0||
            db.ExecuteScalar<int>("SELECT count(*) FROM CodeWorkbookExports WHERE Id=? AND RegistryHash=? AND Actor=?",
                snapshot,RegistryFingerprint,actor)!=1)
            throw new InvalidDataException("Snapshot danh mục mã không hợp lệ.");
        var baseline=db.Query<RegistryCode>("SELECT GroupName,Namespace,Code,Label,Retired,Revision "+
            "FROM CodeWorkbookBaseline WHERE ExportId=?",snapshot).ToDictionary(CodeIdentity);
        var current=RegistryCodes().ToDictionary(CodeIdentity);
        var seen=new HashSet<(string,string,string)>();
        var changes=new List<CodeWorkbookChange>();
        int rowNumber=3;
        while(reader.Read())
        {
            rowNumber++;
            string Cell(int column)=>reader.GetValue(column) switch
            {
                null=>"",
                string text=>text.Trim(),
                _=>throw new InvalidDataException($"Dòng {rowNumber}, cột {column+1} phải là văn bản.")
            };
            var key=(Cell(0),Cell(1),Cell(2));
            if(key.Item1==""&&key.Item2==""&&key.Item3==""&&Cell(3)==""&&Cell(5)=="")continue;
            if(!seen.Add(key)||!baseline.TryGetValue(key,out var before)||!current.TryGetValue(key,out var now))
                throw new InvalidDataException($"Dòng {rowNumber} có mã trùng hoặc khóa ngoài snapshot.");
            string requestedLabel=Cell(3), requestedStatus=Cell(5);
            if(requestedLabel.Length>200)throw new InvalidDataException($"Dòng {rowNumber} có diễn giải vượt 200 ký tự.");
            string currentLabel=now.Label??"";
            string label=requestedLabel==""||requestedLabel==before.Label?currentLabel:requestedLabel;
            int retired=requestedStatus switch
            {
                ""=>before.Retired,
                "Đang dùng"=>0,
                "Ngừng sử dụng"=>1,
                _=>throw new InvalidDataException($"Dòng {rowNumber} có trạng thái không hợp lệ.")
            };
            if(retired==before.Retired)retired=now.Retired;
            if(label==currentLabel&&retired==now.Retired)continue;
            bool conflict=label!=currentLabel&&before.Label!=currentLabel;
            changes.Add(new CodeWorkbookChange{Before=before,Current=now,Label=label,Retired=retired,
                Conflict=conflict,Selected=!conflict});
        }
        return changes;
    }

    internal int ApplyRegistryCodeEdits(IEnumerable<CodeWorkbookChange> changes,string actor)
    {
        RequireRole(actor,"D00","Publisher");
        var chosen=changes.Where(change=>change.Selected).ToArray();
        if(chosen.Length==0)return 0;
        string batch=Guid.NewGuid().ToString("N");
        db.RunInTransaction(()=>{
            db.Execute(@"CREATE TABLE IF NOT EXISTS CodeWorkbookImports(
                Id TEXT PRIMARY KEY,Actor TEXT NOT NULL REFERENCES Users(Id),
                Reverted INTEGER NOT NULL DEFAULT 0)");
            db.Execute(@"CREATE TABLE IF NOT EXISTS CodeWorkbookImportRows(
                Batch TEXT NOT NULL REFERENCES CodeWorkbookImports(Id),GroupName TEXT NOT NULL,
                Namespace TEXT NOT NULL,Code TEXT NOT NULL,Label TEXT NOT NULL,Retired INTEGER NOT NULL,
                Revision INTEGER NOT NULL,PRIMARY KEY(Batch,GroupName,Namespace,Code))");
            db.Execute("INSERT INTO CodeWorkbookImports(Id,Actor) VALUES(?,?)",batch,actor);
            foreach(var change in chosen)
            {
                WriteRegistryCode(change.Current,change.Label,change.Retired==1,actor,false);
                var previous=change.Current;
                db.Execute("INSERT INTO CodeWorkbookImportRows VALUES(?,?,?,?,?,?,?)",batch,previous.GroupName,
                    previous.Namespace,previous.Code,previous.Label??"",previous.Retired,previous.Revision+1);
            }
            Audit(actor,batch,"code-workbook-import","",chosen.Length.ToString(),AsOf);
        });
        return chosen.Length;
    }

    internal string LastCodeWorkbookImport(string actor) =>
        db.ExecuteScalar<int>("SELECT count(*) FROM sqlite_schema WHERE type='table' AND name='CodeWorkbookImports'")==0
            ?null:db.ExecuteScalar<string>("SELECT Id FROM CodeWorkbookImports WHERE Actor=? AND Reverted=0 ORDER BY rowid DESC LIMIT 1",actor);

    internal int RollbackRegistryCodeEdits(string batch,string actor)
    {
        RequireRole(actor,"D00","Publisher");
        int count=0;
        db.RunInTransaction(()=>{
            if(db.ExecuteScalar<int>("SELECT count(*) FROM CodeWorkbookImports WHERE Id=? AND Actor=? AND Reverted=0",batch,actor)!=1)
                throw new InvalidOperationException("Lần nhập không còn khả dụng để hoàn tác.");
            var current=RegistryCodes().ToDictionary(CodeIdentity);
            var rows=db.Query<RegistryCode>("SELECT GroupName,Namespace,Code,Label,Retired,Revision "+
                "FROM CodeWorkbookImportRows WHERE Batch=?",batch);
            foreach(var row in rows)
            {
                if(!current.TryGetValue(CodeIdentity(row),out var now)||now.Revision!=row.Revision)
                    throw new InvalidOperationException("Có mã đã được sửa sau khi nhập. Không thể hoàn tác lô này.");
                WriteRegistryCode(now,row.Label,row.Retired==1,actor,false);
            }
            count=rows.Count;
            db.Execute("UPDATE CodeWorkbookImports SET Reverted=1 WHERE Id=?",batch);
            Audit(actor,batch,"code-workbook-undo",count.ToString(),"",AsOf);
        });
        return count;
    }

    internal void SaveRegistryCode(RegistryCode previous,string label,bool retired,string actor)
        => WriteRegistryCode(previous,label,retired,actor,false);

    internal void AddRegistryCode(string group,string scope,string code,string label,string actor)
    {
        scope=scope.Trim().ToUpperInvariant();
        code=code.Trim().ToUpperInvariant();
        if(code.Length<1||code.Length>64||!code.All(c=>c>='A'&&c<='Z'||c>='0'&&c<='9'||c=='_'))
            throw new ArgumentException("Mã cần từ 1 đến 64 ký tự gồm chữ A–Z, số hoặc dấu gạch dưới.");
        if(scope.Length>80||!RegistryCodes().Any(entry=>entry.GroupName==group))
            throw new ArgumentException("Nhóm hoặc phạm vi mã không hợp lệ.");
        WriteRegistryCode(new RegistryCode{GroupName=group,Namespace=scope,Code=code,Source="Danh mục AIM"},
            label,false,actor,true);
    }

    void WriteRegistryCode(RegistryCode previous,string label,bool retired,string actor,bool adding)
    {
        label=label.Trim();
        if(label.Length>200 || (adding&&label.Length==0))
            throw new ArgumentException("Tên diễn giải cần từ 1 đến 200 ký tự khi thêm mã.");
        if(Version!=4)throw new InvalidOperationException("Danh mục chỉnh sửa cần SQLite v4.");
        RequireRole(actor,"D00","Publisher");
        db.RunInTransaction(()=>{
            db.Execute(@"CREATE TABLE IF NOT EXISTS CodeCatalogEdits (
                GroupName TEXT NOT NULL,Namespace TEXT NOT NULL,Code TEXT NOT NULL,Label TEXT NOT NULL,
                Source TEXT NOT NULL,Retired INTEGER NOT NULL CHECK(Retired IN (0,1)),Revision INTEGER NOT NULL,
                PRIMARY KEY(GroupName,Namespace,Code))");
            var current=RegistryCodes().FirstOrDefault(item=>item.GroupName==previous.GroupName&&
                string.Equals(item.Namespace,previous.Namespace,StringComparison.OrdinalIgnoreCase)&&
                string.Equals(item.Code,previous.Code,StringComparison.OrdinalIgnoreCase));
            if(adding&&current!=null)
                throw new InvalidOperationException("Mã đã tồn tại trong nhóm và phạm vi này.");
            if(!adding&&(current==null||current.Revision!=previous.Revision))
                throw new InvalidOperationException("Danh mục đã thay đổi. Hãy mở lại mã.");
            int revision=(current?.Revision??0)+1;
            db.Execute("INSERT INTO CodeCatalogEdits VALUES(?,?,?,?,?,?,?) "+
                "ON CONFLICT(GroupName,Namespace,Code) DO UPDATE SET Label=excluded.Label,Retired=excluded.Retired,Revision=excluded.Revision",
                previous.GroupName,previous.Namespace,previous.Code,label,previous.Source,retired?1:0,revision);
            Audit(actor,previous.GroupName+"/"+previous.Namespace+"/"+previous.Code,"code-catalog",
                current==null?"":$"{current.Label} · Trạng thái {current.Retired}",
                label+(retired?" · Ngừng sử dụng":" · Đang dùng"),AsOf);
        });
    }

    internal List<Row> DecodeAssetId(string input)
    {
        string value=input?.Trim();
        if(string.IsNullOrEmpty(value))return new List<Row>();
        var asset=Resolve(value);
        var parts=(asset?.AssetId??value).Split('-');
        if(parts.Length!=6)return new List<Row>{new Row {Label=value,Value="Không tìm thấy mã hiện hành hoặc bí danh duy nhất."}};
        var lookup=RegistryCodes().ToDictionary(CodeIdentity,item=>item);
        var result=new List<Row>();
        if(asset!=null && !string.Equals(value,asset.AssetId,StringComparison.Ordinal))
            result.Add(new Row{Label="Mã hiện hành",Value=asset.AssetId});
        if(asset==null)result.Add(new Row{Label="Tra cứu",Value="Chưa có tài sản mang mã này trong registry."});
        Add("Dự án","",parts[0]);
        Add("Đoạn",parts[0],parts[1]);
        Add("Hệ thống","",parts[2]);
        Add("Vị trí","",parts[3]);
        Add("Loại cấu kiện",parts[2],parts[4]);
        var prefix=string.Join("-",parts.Take(5));
        int issued=db.ExecuteScalar<int>("SELECT IssuedSequence FROM AssetCounters WHERE Prefix=?",prefix);
        bool sequence=parts[5].Length==6&&parts[5].All(character=>character>='0'&&character<='9')&&
            int.TryParse(parts[5],out int number)&&number>0;
        result.Add(new Row{Category="Số thứ tự",Label=parts[5],Value=sequence?"Số thứ tự định danh":"Số thứ tự sai định dạng",
            Source=issued>0?"Số đã cấp đến "+issued.ToString("D6"):"Chưa có bộ đếm cho tiền tố này"});
        return result;

        void Add(string group,string codeNamespace,string code)
        {
            lookup.TryGetValue((group,codeNamespace,code),out var entry);
            string label=string.IsNullOrWhiteSpace(entry?.Label)?"Chưa xác minh":entry.Label;
            result.Add(new Row{Category=group,Label=code,Value=label+(entry?.Retired==1?" · Ngừng sử dụng":""),Source=entry?.Source??"Chưa xác minh"});
        }
    }

    internal string InformationViewerKey(Asset asset) =>
        db.ExecuteScalar<string>("SELECT coalesce(nullif(LegacyId,''),InternalKey) FROM Assets WHERE AssetKey=?",asset.AssetKey);

    internal List<ExportOption> InformationTypes() => db.Query<ExportOption>(
        "SELECT TypeKey Key,TypeCode Label FROM AssetClasses ORDER BY System,TypeCode");

    internal List<Row> InformationTypeProperties(string typeKey) =>
        db.Query<Row>("SELECT d.Label,CASE WHEN v.State='Known' THEN "+
            "coalesce(v.TextValue,cast(v.NumberValue AS TEXT),CASE v.BoolValue WHEN 1 THEN ? WHEN 0 THEN ? END,'')"+
            "||coalesce(' '||d.Unit,'') ELSE ? END Value, v.Rule Source "+
            "FROM TypeProperties v JOIN PropertyDefinitions d ON d.PropertyKey=v.PropertyKey "+
            "WHERE v.AssetTypeKey=? AND d.Retired=0 ORDER BY d.Stage,d.Label,d.PropertyKey",
            "Có","Không","Chưa có dữ liệu",typeKey);

    [Preserve] internal sealed class InformationNode
    {
        public string AssetKey {get;set;}
        public string AssetId {get;set;}
        public string ParentKey {get;set;}
        public string DisplayName {get;set;}
        public string Section {get;set;}
        public int HasChildren {get;set;}
    }

    const string InformationNodeColumns="a.AssetKey,a.AssetId,a.ParentKey,a.DisplayName,a.Section,"+
        "EXISTS(SELECT 1 FROM Assets c WHERE c.ParentKey=a.AssetKey AND c.Retired=0) HasChildren";

    internal List<InformationNode> InformationChildren(string parent) =>
        db.Query<InformationNode>("SELECT "+InformationNodeColumns+" FROM Assets a "+
            "WHERE a.ParentKey IS ? AND a.Retired=0 ORDER BY a.AssetId",parent);

    internal List<InformationNode> SearchInformationTree(string search) =>
        db.Query<InformationNode>("WITH RECURSIVE hits(AssetKey,ParentKey) AS ("+
            "SELECT AssetKey,ParentKey FROM (SELECT AssetKey,ParentKey FROM Assets WHERE Retired=0 AND "+
            "(instr(lower(DisplayName),lower(?))>0 OR instr(upper(AssetId),upper(?))>0) ORDER BY AssetId LIMIT 40) "+
            "UNION SELECT a.AssetKey,a.ParentKey FROM Assets a JOIN hits h ON a.AssetKey=h.ParentKey) "+
            "SELECT "+InformationNodeColumns+" FROM Assets a JOIN hits h ON h.AssetKey=a.AssetKey ORDER BY a.AssetId",search,search);

    internal List<InformationNode> InformationAncestors(string assetKey) =>
        db.Query<InformationNode>("WITH RECURSIVE path(AssetKey,ParentKey) AS ("+
            "SELECT AssetKey,ParentKey FROM Assets WHERE AssetKey=? UNION "+
            "SELECT a.AssetKey,a.ParentKey FROM Assets a JOIN path p ON a.AssetKey=p.ParentKey) "+
            "SELECT "+InformationNodeColumns+" FROM Assets a JOIN path p ON p.AssetKey=a.AssetKey",assetKey);

    internal List<Asset> InformationAssets(string search,string section,string type,int offset,int limit) =>
        InformationAssets(search,section,type,offset,limit,null);

    internal List<Asset> InformationAssets(string search,string section,string type,int offset,int limit,string scope)
        => InformationAssets(new DataViewSpec(search,section,type,scope),null,limit,offset);

    internal sealed class DataViewSpec
    {
        internal readonly string Search,Section,Type,Scope,System,Model;
        internal readonly bool Descending;

        internal DataViewSpec(string search,string section,string type,string scope,string system=null,string model=null,bool descending=false)
        {
            Search=(search??"").Trim();
            Section=section;
            Type=type;
            Scope=scope;
            System=system;
            Model=model;
            Descending=descending;
        }
    }

    internal List<Asset> InformationAssets(DataViewSpec spec,string afterAssetId,int limit,int offset=0)
    {
        var (sql,args)=InformationQuery(spec,afterAssetId,limit,offset,false);
        return db.Query<Asset>(sql,args);
    }

    internal int CountInformationAssets(DataViewSpec spec)
    {
        var (sql,args)=InformationQuery(spec,null,0,0,true);
        return db.ExecuteScalar<int>(sql,args);
    }

    static (string,object[]) InformationQuery(DataViewSpec spec,string afterAssetId,int limit,int offset,bool count)
    {
        string term=spec.Search;
        var select=count?"SELECT COUNT(*) FROM Assets a ":
            "SELECT a.AssetKey,a.AssetId,a.DisplayName,a.Section,a.System,a.Level FROM Assets a ";
        string filters="WHERE a.Retired=0 AND (? IS NULL OR a.Section=?) AND (? IS NULL OR a.TypeKey=?) "+
            "AND (? IS NULL OR a.System=?) "+
            "AND (? IS NULL OR EXISTS(SELECT 1 FROM AssetTypeAssignments x WHERE x.AssetKey=a.AssetKey AND x.AssetTypeKey=?)) "+
            "AND (?='' OR instr(upper(a.AssetId),upper(?))>0 OR instr(lower(a.DisplayName),lower(?))>0 "+
            "OR instr(upper(coalesce(a.LegacyId,'')),upper(?))>0)";
        var parameters=new List<object>{spec.Section,spec.Section,spec.Type,spec.Type,spec.System,spec.System,
            spec.Model,spec.Model,term,term,term,term};
        if(afterAssetId!=null)
        {
            filters+=spec.Descending?" AND a.AssetId<?":" AND a.AssetId>?";
            parameters.Add(afterAssetId);
        }
        if(!count)
        {
            filters+=spec.Descending?" ORDER BY a.AssetId DESC LIMIT ? OFFSET ?":" ORDER BY a.AssetId LIMIT ? OFFSET ?";
            parameters.Add(limit);
            parameters.Add(offset);
        }
        if(spec.Scope==null)return (select+filters,parameters.ToArray());
        parameters.Insert(0,spec.Scope);
        return ("WITH RECURSIVE descendants(AssetKey) AS (SELECT ? UNION "+
            "SELECT a.AssetKey FROM Assets a JOIN descendants d ON a.ParentKey=d.AssetKey WHERE a.Retired=0) "+
            select+"JOIN descendants d ON d.AssetKey=a.AssetKey "+filters,parameters.ToArray());
    }

    internal void ExportInformationAssets(string path,string search,string section,string type) =>
        ExportInformationAssets(path,search,section,type,null);

    internal void ExportInformationAssets(string path,string search,string section,string type,string scope)
        => ExportInformationAssets(path,new DataViewSpec(search,section,type,scope));

    internal IEnumerable<Asset> EnumerateInformationAssets(DataViewSpec spec)
    {
        const int size=1024;
        string cursor=null;
        while(true)
        {
            var page=InformationAssets(spec,cursor,size);
            foreach(var asset in page)yield return asset;
            if(page.Count<size)yield break;
            cursor=page[page.Count-1].AssetId;
        }
    }

    internal enum AssetColumn { Id,Name,Section,System,Level }

    internal static string AssetColumnCaption(AssetColumn column)=>column switch
    {
        AssetColumn.Id=>"Mã tài sản",
        AssetColumn.Name=>"Tên tài sản",
        AssetColumn.Section=>"Đoạn",
        AssetColumn.System=>"Hệ thống",
        AssetColumn.Level=>"Cấp",
        _=>throw new ArgumentOutOfRangeException(nameof(column))
    };

    internal static string AssetColumnValue(Asset asset,AssetColumn column)=>column switch
    {
        AssetColumn.Id=>asset.AssetId,
        AssetColumn.Name=>asset.DisplayName,
        AssetColumn.Section=>asset.Section,
        AssetColumn.System=>asset.System,
        AssetColumn.Level=>asset.Level,
        _=>throw new ArgumentOutOfRangeException(nameof(column))
    };

    internal void ExportInformationAssets(string path,DataViewSpec spec,Predicate<string> include=null,AssetColumn[] visible=null)
    {
        visible??=new[]{AssetColumn.Id,AssetColumn.Name,AssetColumn.Section,AssetColumn.System,AssetColumn.Level};
        IEnumerable<string[]> Rows()=>EnumerateInformationAssets(spec)
            .Where(asset=>include==null||include(asset.AssetId))
            .Select(asset=>visible.Select(column=>AssetColumnValue(asset,column)).ToArray());
        var columns=visible.Select(AssetColumnCaption).ToArray();
        UttUnifiedBimWorkbook.WriteAim2(path,columns,columns,Rows,new Dictionary<string,UttBimDefinition>(),
            null,null,"01_DanhMucTaiSan");
    }
}
