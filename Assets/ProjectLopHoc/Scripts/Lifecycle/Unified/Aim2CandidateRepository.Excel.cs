using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Xml;
using ExcelDataReader;
using UnityEngine.Scripting;

internal sealed partial class Aim2CandidateRepository
{
    const int WorkbookCells=250000;
    const int WorkbookFieldLimit=64;
    internal int ExportWorkbook(string path,Asset context,string stage,string actor,bool sameModel,int part=1)
    {
        if(Version!=4 || part<1 || File.Exists(path)) throw new InvalidOperationException("Cần bản v4, số phần và tệp đích mới.");
        RequireRole(actor,context.Section,"Operator");
        string model=sameModel?db.ExecuteScalar<string>("SELECT AssetTypeKey FROM AssetTypeAssignments WHERE AssetKey=?",context.AssetKey):null;
        string type=db.ExecuteScalar<string>("SELECT TypeKey FROM Assets WHERE AssetKey=?",context.AssetKey);
        var fields=WorkbookFields(type,new[]{stage});
        if(fields.Count==0 || fields.Count>WorkbookFieldLimit) throw new InvalidOperationException("Chọn nhóm có từ 1 đến 64 trường nhập liệu.");
        int limit=WorkbookCells/(fields.Count+1);
        return WriteWorkbookPart(path,new WorkbookPart(context.Scope,context.Section,type,model,fields,limit,checked(limit*(part-1)),0),actor);
    }

    List<WorkbookField> WorkbookFields(string type,string[] stages)=>db.Query<WorkbookField>(
        "SELECT d.PropertyKey,d.Label,d.Unit,d.ValueType,d.Stage,d.Revision FROM WorkbookFieldRules r "+
        "JOIN PropertyDefinitions d USING(PropertyKey) WHERE r.TypeKey=? AND d.Retired=0 ORDER BY d.Stage,d.Label,d.PropertyKey",type)
        .Where(field=>stages.Contains(field.Stage,StringComparer.Ordinal)).ToList();

    [Preserve] internal sealed class ExportOption
    {
        public string Key {get;set;}
        public string Label {get;set;}
    }

    internal List<ExportOption> WorkbookSections(string actor)=>db.Query<ExportOption>(
        "SELECT DISTINCT w.Section AS Key,w.Section AS Label FROM WorkScopes w JOIN Responsibilities r ON r.Section=w.Section "+
        "WHERE r.UserId=? AND r.Role='Operator' ORDER BY w.Section",actor);

    internal List<ExportOption> WorkbookTypes()
    {
        var options=db.Query<ExportOption>("SELECT a.TypeKey AS Key,min(a.DisplayName) AS Label FROM Assets a "+
            "WHERE a.Retired=0 AND EXISTS(SELECT 1 FROM WorkbookFieldRules r WHERE r.TypeKey=a.TypeKey) GROUP BY a.TypeKey");
        foreach(var option in options)
        {
            string code=option.Key.Substring(option.Key.LastIndexOf('/')+1);
            string label=RailwayBimVietnamese.Text(code);
            option.Label=label==code?option.Label.Split('·')[0].Trim():label;
        }
        return options.OrderBy(option=>option.Label,StringComparer.CurrentCulture).ThenBy(option=>option.Key).ToList();
    }

    internal List<ExportOption> WorkbookModels(string type)=>db.Query<ExportOption>(
        "SELECT x.AssetTypeKey AS Key,min(a.DisplayName)||' · '||min(a.Section) AS Label FROM Assets a "+
        "JOIN AssetTypeAssignments x ON x.AssetKey=a.AssetKey WHERE a.TypeKey=? AND a.Retired=0 "+
        "GROUP BY x.AssetTypeKey ORDER BY Label,Key",type);

    internal sealed class WorkbookPart
    {
        internal readonly string Scope,Section,Type,Model;
        internal readonly List<WorkbookField> Fields;
        internal readonly int Limit,Offset,AssetCount;
        internal readonly bool RepeatsAssets;
        internal WorkbookPart(string scope,string section,string type,string model,List<WorkbookField> fields,int limit,int offset,int assetCount,
            bool repeatsAssets=false)
        { Scope=scope;Section=section;Type=type;Model=model;Fields=fields;Limit=limit;Offset=offset;AssetCount=assetCount;RepeatsAssets=repeatsAssets; }
    }

    [Preserve] sealed class ExportGroup
    {
        public string Scope {get;set;}
        public string Section {get;set;}
        public string TypeKey {get;set;}
        public int AssetCount {get;set;}
    }

    internal List<WorkbookPart> PlanWorkbooks(string actor,string[] sections,string type,string model,string[] stages)
    {
        if(Version!=4 || sections.Length==0 || stages.Length==0)throw new ArgumentException("Chọn đoạn và nhóm thông tin.");
        var result=new List<WorkbookPart>();
        var fieldsByType=new Dictionary<string,List<WorkbookField>>(StringComparer.Ordinal);
        foreach(string section in sections.Distinct(StringComparer.Ordinal).OrderBy(value=>value,StringComparer.Ordinal))
        {
            RequireRole(actor,section,"Operator");
            var groups=db.Query<ExportGroup>("SELECT w.Id AS Scope,w.Section,a.TypeKey,count(*) AS AssetCount FROM WorkScopes w "+
                "JOIN ScopeAssets s ON s.Scope=w.Id JOIN Assets a ON a.AssetKey=s.Asset "+
                "JOIN AssetTypeAssignments x ON x.AssetKey=a.AssetKey WHERE w.Section=? AND a.Retired=0 "+
                "AND (? IS NULL OR a.TypeKey=?) AND (? IS NULL OR x.AssetTypeKey=?) "+
                "GROUP BY w.Id,w.Section,a.TypeKey ORDER BY w.Id,a.TypeKey",section,type,type,model,model);
            foreach(var group in groups)
            {
                if(!fieldsByType.TryGetValue(group.TypeKey,out var fields))
                    fieldsByType[group.TypeKey]=fields=WorkbookFields(group.TypeKey,stages);
                for(int start=0;start<fields.Count;start+=WorkbookFieldLimit)
                {
                    var columns=fields.GetRange(start,Math.Min(WorkbookFieldLimit,fields.Count-start));
                    int limit=WorkbookCells/(columns.Count+1);
                    for(int offset=0;offset<group.AssetCount;offset+=limit)
                        result.Add(new WorkbookPart(group.Scope,group.Section,group.TypeKey,model,columns,limit,offset,
                            Math.Min(limit,group.AssetCount-offset),start>0));
                }
            }
        }
        return result;
    }

    internal int WriteWorkbookPart(string path,WorkbookPart part,string actor)
    {
        if(Version!=4 || File.Exists(path))throw new InvalidOperationException("Cần SQLite v4 và tệp đích mới.");
        RequireRole(actor,part.Section,"Operator");
        var fields=part.Fields;
        var ids=db.Query<Asset>("SELECT a.AssetKey,a.AssetId FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey "+
            "JOIN AssetTypeAssignments x ON x.AssetKey=a.AssetKey WHERE s.Scope=? AND a.TypeKey=? AND a.Retired=0 AND (? IS NULL OR x.AssetTypeKey=?) "+
            "ORDER BY a.AssetId LIMIT ? OFFSET ?",part.Scope,part.Type,part.Model,part.Model,part.Limit,part.Offset);
        if(ids.Count==0) throw new InvalidOperationException("Phần này không có hồ sơ.");
        if(part.AssetCount>0 && ids.Count!=part.AssetCount)
            throw new InvalidOperationException("Phạm vi đã thay đổi. Hãy xem trước lại.");
        string token=Guid.NewGuid().ToString("N");
        var defs=fields.ToDictionary(f=>f.PropertyKey,f=>new UttBimDefinition{FieldKey=f.PropertyKey,Label=f.Label,
            Unit=f.Unit,ValueType=f.ValueType,Stage=f.Stage,ReadOnly=0});
        db.RunInTransaction(()=>{
            db.Execute("INSERT INTO ExportSnapshots VALUES(?,?,4,?,?)",token,RegistryFingerprint,actor,part.Scope);
            foreach(var f in fields)db.Execute("INSERT INTO WorkbookBaselineColumns VALUES(?,?,?)",token,f.PropertyKey,f.Revision);
            const int batchSize=256;
            for(int start=0;start<ids.Count;start+=batchSize)
            {
                var keys=ids.Skip(start).Take(batchSize).Select(row=>(object)row.AssetKey).ToArray();
                var placeholders=string.Join(",",keys.Select(_=>"?"));
                db.Execute(@"INSERT INTO WorkbookBaseline
                    SELECT c.ExportId,a.AssetKey,c.Property,coalesce(v.State,'Unknown'),
                    CASE v.ValueType WHEN 'Number' THEN json_quote(v.NumberValue)
                         WHEN 'Boolean' THEN CASE v.BoolValue WHEN 1 THEN 'true' WHEN 0 THEN 'false' ELSE 'null' END
                         ELSE json_quote(v.TextValue) END,coalesce(v.Revision,-1)
                    FROM Assets a CROSS JOIN WorkbookBaselineColumns c
                    LEFT JOIN PropertyValues v ON v.OwnerKey=a.AssetKey AND v.PropertyKey=c.Property
                    WHERE c.ExportId=? AND a.AssetKey IN ("+placeholders+")",
                    new object[]{token}.Concat(keys).ToArray());
            }
            IEnumerable<string[]> Values()
            {
                for(int start=0;start<ids.Count;start+=batchSize)
                {
                    var batch=ids.Skip(start).Take(batchSize).ToArray();
                    var placeholders=string.Join(",",batch.Select(_=>"?"));
                    var values=db.Query<WorkbookValue>(@"SELECT b.Asset,b.Property,
                        coalesce(v.TextValue,cast(v.NumberValue AS TEXT),
                        CASE v.BoolValue WHEN 1 THEN 'TRUE' WHEN 0 THEN 'FALSE' END,'?') AS Display
                        FROM WorkbookBaseline b LEFT JOIN PropertyValues v ON v.OwnerKey=b.Asset AND v.PropertyKey=b.Property
                        WHERE b.ExportId=? AND b.Asset IN ("+placeholders+")",
                        new object[]{token}.Concat(batch.Select(row=>(object)row.AssetKey)).ToArray())
                        .ToDictionary(value=>(value.Asset,value.Property));
                    foreach(var row in batch)
                    {
                        var cells=new string[fields.Count+1];
                        cells[0]=row.AssetId;
                        for(int i=0;i<fields.Count;i++)
                            cells[i+1]=values[(row.AssetKey,fields[i].PropertyKey)].Display;
                        yield return cells;
                    }
                }
            }
            UttUnifiedBimWorkbook.WriteAim2(path,new[]{"Mã tài sản"}.Concat(fields.Select(x=>x.PropertyKey)).ToArray(),
                new[]{"Mã tài sản"}.Concat(fields.Select(x=>x.Caption)).ToArray(),Values,defs,token,RegistryFingerprint);
        });
        return ids.Count;
    }

    [Preserve] sealed class WorkbookValue
    {
        public string Asset {get;set;}
        public string Property {get;set;}
        public string Display {get;set;}
    }

    internal void ExportRegistry(string path)
    {
        if(Version!=4)throw new InvalidOperationException("Cần v4.");
        IEnumerable<string[]> Rows()
        {
            string cursor="";
            while(true)
            {
                var page=db.Query<Asset>("SELECT AssetId,DisplayName,Level,Section,System FROM Assets WHERE AssetId>? ORDER BY AssetId LIMIT 1024",cursor);
                if(page.Count==0)yield break;
                foreach(var a in page)yield return new[]{a.AssetId,a.DisplayName,a.Level,a.Section,a.System};
                cursor=page[page.Count-1].AssetId;
            }
        }
        var cols=new[]{"Mã tài sản","Tên tài sản","Cấp","Đoạn","Hệ"};
        UttUnifiedBimWorkbook.WriteAim2(path,cols,cols,Rows,new Dictionary<string,UttBimDefinition>(),null,null,
            "01_DanhMucTaiSan",RegistryWorkbookColumns,RegistryWorkbookRows);
    }

    const string InspectionInputSheet="04_NhapKiemTra";
    const string InspectionInputContract="AIM4_InspectionInput_v1";
    static readonly string[] InspectionInputColumns=
        {"Mã tài sản","Mã kế hoạch","Phương pháp","Đơn vị","Ngày kiểm tra","Giá trị đo"};

    internal void ExportInspectionInput(string path,Asset asset,string actor)
    {
        RequireRole(actor,asset.Section,"Operator");
        IEnumerable<string[]> Rows()=>Plans(asset).Select(plan=>
            new[]{asset.AssetId,plan.Id,plan.Method,plan.Unit??"","",""});
        UttUnifiedBimWorkbook.WriteAim2(path,InspectionInputColumns,InspectionInputColumns,Rows,
            new Dictionary<string,UttBimDefinition>(),InspectionInputContract,RegistryFingerprint,InspectionInputSheet);
    }

    internal abstract class JournalInput
    {
        internal string Asset,Unit,Date,Value;
        internal int Row;
        internal string Error;
        internal bool Replay;
    }

    internal sealed class InspectionInput:JournalInput
    {
        internal string Plan,Method;
    }

    internal List<InspectionInput> PreviewInspectionInput(string path,string actor)=>
        PreviewJournalInput(path,InspectionInputSheet,InspectionInputContract,InspectionInputColumns,
            cell=>new InspectionInput{Asset=cell(0),Plan=cell(1),Method=cell(2),Unit=cell(3),Date=cell(4),Value=cell(5)},
            row=>(row.Plan,row.Date),row=>CheckInspectionInput(row,actor,false));

    static List<T> PreviewJournalInput<T>(string path,string sheet,string contract,string[] columns,
        Func<Func<int,string>,T> parse,Func<T,(string,string)> key,Predicate<T> validate) where T:JournalInput
    {
        _=FileDigest(path);
        CheckWorkbook(path);
        using var stream=File.OpenRead(path);
        using var reader=ExcelReaderFactory.CreateOpenXmlReader(stream);
        if(reader.Name!=sheet||reader.FieldCount!=columns.Length||
            !reader.Read()||!reader.Read()||
            !columns.SequenceEqual(Enumerable.Range(0,reader.FieldCount).Select(i=>reader.GetValue(i) as string))||
            !reader.Read())
            throw new InvalidDataException("Mẫu nhập nhật ký không đúng cấu trúc.");
        var rows=new List<T>();
        var keys=new Dictionary<(string,string),T>();
        int number=3;
        while(reader.Read())
        {
            if(++number>1003)throw new InvalidDataException("Mỗi lần nhập hỗ trợ tối đa 1.000 dòng nhật ký.");
            string Cell(int i)=>reader.GetValue(i) switch
            {
                DateTime date=>date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
                bool value=>value?"1":"0",
                var value=>Convert.ToString(value,CultureInfo.InvariantCulture)?.Trim()??""
            };
            var row=parse(Cell);
            row.Row=number;
            if(row.Date.Length==0&&row.Value.Length==0)continue;
            rows.Add(row);
            if(!keys.TryAdd(key(row),row))
            {
                keys[key(row)].Error=row.Error="Trùng sự kiện hoặc công việc trong workbook.";
                continue;
            }
            try { row.Replay=validate(row); }
            catch(Exception ex) when(ex is ArgumentException||ex is UnauthorizedAccessException||ex is InvalidOperationException)
            { row.Error=ex.Message; }
        }
        if(!reader.NextResult()||reader.Name!="_AIM4"||!reader.Read()||!reader.Read()||!reader.Read()||!reader.Read()||
            reader.GetValue(0) as string!=contract||reader.GetValue(1) as string!=RegistryFingerprint||reader.NextResult())
            throw new InvalidDataException("Mẫu nhập nhật ký không khớp registry hoặc phiên bản.");
        return rows;
    }

    internal int ApplyInspectionInput(IReadOnlyList<InspectionInput> rows,string actor)=>
        ApplyJournalInput(rows,row=>CheckInspectionInput(row,actor,true));

    int ApplyJournalInput<T>(IReadOnlyList<T> rows,Predicate<T> apply) where T:JournalInput
    {
        if(rows.Any(row=>row.Error!=null))throw new InvalidOperationException("Cần sửa các dòng lỗi trước khi áp dụng.");
        int applied=0;
        db.RunInTransaction(()=>{
            foreach(var row in rows)
                if(!apply(row))applied++;
        });
        return applied;
    }

    bool CheckInspectionInput(InspectionInput row,string actor,bool write)
    {
        var plan=ValidateInspectionPlan(row.Plan,row.Date,actor);
        if(plan.AssetId!=row.Asset||plan.Method!=row.Method||(plan.Unit??"")!=row.Unit)
            throw new ArgumentException("Mã tài sản, phương pháp hoặc đơn vị khác kế hoạch.");
        var reading=ReadMeasurement(plan,row.Value);
        var existing=db.FindWithQuery<Reading>("SELECT i.Id,m.NumericValue,m.BoolValue,m.TextValue FROM Inspections i "+
            "LEFT JOIN Measurements m ON m.Inspection=i.Id WHERE i.Id=?",row.Plan+":"+row.Date);
        if(existing!=null)
        {
            if(existing.NumericValue==reading.Number&&existing.BoolValue==reading.Boolean&&existing.TextValue==reading.Text)return true;
            throw new InvalidOperationException("Ngày này đã có kết quả khác. Dùng luồng hiệu chỉnh kết quả.");
        }
        if(write)InsertInspection(plan,row.Date,reading,actor);
        return false;
    }

    const string MaintenanceInputSheet="05_NhapBaoTri";
    const string MaintenanceInputContract="AIM4_MaintenanceInput_v1";
    static readonly string[] MaintenanceInputColumns=
        {"Mã tài sản","Mã phiếu bảo trì","Phiên bản phiếu","Ngày thực hiện","Kết quả sửa chữa"};

    internal void ExportMaintenanceInput(string path,DataViewSpec spec,string assetKey,string actor)
    {
        var (assets,args)=InformationQuery(spec,null,-1,0,false);
        var rows=db.Query<Work>("WITH scoped AS ("+assets+") "+
            "SELECT w.Id,a.AssetId,w.Revision FROM WorkOrders w JOIN MaintenancePlans m ON m.Id=w.Plan "+
            "JOIN Defects d ON d.Id=m.Defect JOIN Inspections i ON i.Id=d.Inspection "+
            "JOIN InspectionPlans p ON p.Id=i.Plan JOIN WorkScopes s ON s.Id=p.Scope JOIN scoped a ON a.AssetKey=p.Asset "+
            "JOIN Responsibilities r ON r.Section=s.Section AND r.UserId=? AND r.Role='Operator' "+
            "WHERE w.Status='InProgress' AND w.AssignedTo=? AND (? IS NULL OR a.AssetKey=?) ORDER BY w.Id LIMIT 1001",
            args.Concat(new object[]{actor,actor,assetKey,assetKey}).ToArray());
        if(rows.Count==0)throw new InvalidOperationException("Không có phiếu đang thực hiện được giao cho người vận hành trong phạm vi này.");
        if(rows.Count>1000)throw new InvalidOperationException("Hãy thu hẹp bộ lọc để tải tối đa 1.000 phiếu mỗi lần.");
        IEnumerable<string[]> Rows()=>rows.Select(row=>new[]{row.AssetId,row.Id,row.Revision?.ToString(CultureInfo.InvariantCulture),"",""});
        UttUnifiedBimWorkbook.WriteAim2(path,MaintenanceInputColumns,MaintenanceInputColumns,Rows,
            new Dictionary<string,UttBimDefinition>(),MaintenanceInputContract,RegistryFingerprint,MaintenanceInputSheet);
    }

    internal sealed class MaintenanceInput:JournalInput
    {
        internal string WorkId,Revision;
    }

    internal List<MaintenanceInput> PreviewMaintenanceInput(string path,string actor)=>
        PreviewJournalInput(path,MaintenanceInputSheet,MaintenanceInputContract,MaintenanceInputColumns,
            cell=>new MaintenanceInput{Asset=cell(0),WorkId=cell(1),Revision=cell(2),Date=cell(3),Value=cell(4)},
            row=>(row.WorkId,""),row=>CheckMaintenanceInput(row,actor,false));

    internal int ApplyMaintenanceInput(IReadOnlyList<MaintenanceInput> rows,string actor)=>
        ApplyJournalInput(rows,row=>CheckMaintenanceInput(row,actor,true));

    bool CheckMaintenanceInput(MaintenanceInput row,string actor,bool write)
    {
        if(Version!=4)throw new InvalidOperationException("Cần schema AIM v4.");
        if(!int.TryParse(row.Revision,NumberStyles.None,CultureInfo.InvariantCulture,out int revision))
            throw new ArgumentException("Phiên bản phiếu không hợp lệ.");
        var work=FindMaintenanceWork(row.WorkId,true);
        if(work==null||work.AssetId!=row.Asset)
            throw new ArgumentException("Mã tài sản hoặc mã phiếu không khớp.");
        RequireRole(actor,work.Section,"Operator");
        int appliedSteps=work.Status=="AwaitingReview"?1:work.Status=="Completed"?2:0;
        if(appliedSteps>0&&work.Revision==(long)revision+appliedSteps&&
            db.ExecuteScalar<int>("SELECT count(*) FROM WorkOrderReports WHERE Work=? AND Actor=? AND Date=? AND Notes=?",
                row.WorkId,actor,row.Date,row.Value)==1)return true;
        ProgressWorkCore(work,new Work{Id=work.Id,Status="InProgress",Revision=revision},"repair",actor,row.Date,row.Value,write);
        return false;
    }

    internal WorkbookPlan PreviewWorkbook(string path,string actor)
    {
        if(Version!=4)throw new InvalidOperationException("Cần v4.");
        var plan=new WorkbookPlan{Digest=FileDigest(path),Actor=actor};
        CheckWorkbook(path);
        using var stream=File.OpenRead(path);
        using var reader=ExcelReaderFactory.CreateOpenXmlReader(stream);
        if(reader.Name!="Cấu kiện" || !reader.Read() || !reader.Read() || reader.FieldCount>65)
            throw new InvalidDataException("Workbook AIM2 không hợp lệ.");
        var keys=Enumerable.Range(0,reader.FieldCount).Select(i=>reader.GetValue(i) as string).ToArray();
        if(keys.Distinct().Count()!=keys.Length || Array.IndexOf(keys,"Mã tài sản")<0 || !reader.Read())
            throw new InvalidDataException("Sai tiêu đề workbook.");
        var labels=Enumerable.Range(0,reader.FieldCount).Select(i=>reader.GetValue(i) as string).ToArray();
        // Metadata follows the user-facing sheet. Read it without materializing the whole workbook.
        using(var metas=ExcelReaderFactory.CreateOpenXmlReader(File.OpenRead(path)))
        {
            if(!metas.NextResult()||metas.Name!="_AIM4"||!metas.Read()||!metas.Read()||!metas.Read()||!metas.Read()||
               metas.GetValue(1) as string!=RegistryFingerprint)
                throw new InvalidDataException("Thiếu snapshot hoặc sai registry.");
            plan.Snapshot=metas.GetValue(0) as string;
            if(metas.NextResult())throw new InvalidDataException("Workbook có sheet dư.");
        }
        var snapshot=db.FindWithQuery<WorkbookScope>("SELECT e.Scope,w.Section FROM ExportSnapshots e JOIN WorkScopes w ON w.Id=e.Scope "+
             "WHERE e.Id=? AND e.Actor=? AND e.RegistryHash=? AND e.Revision=4",plan.Snapshot,actor,RegistryFingerprint);
        if(snapshot==null)throw new InvalidDataException("Snapshot đã mất hoặc thuộc người dùng khác.");
        plan.Section=snapshot.Section;
        RequireRole(actor,snapshot.Section,"Operator");
        var cols=new WorkbookField[keys.Length];
        for(int i=0;i<keys.Length;i++)
        {
            if(keys[i]=="Mã tài sản")continue;
            cols[i]=db.FindWithQuery<WorkbookField>("SELECT d.PropertyKey,d.Label,d.Unit,d.ValueType,d.Revision "+
                "FROM WorkbookBaselineColumns b JOIN PropertyDefinitions d ON d.PropertyKey=b.Property "+
                "JOIN WorkbookFieldRules r USING(PropertyKey) WHERE b.ExportId=? AND b.Property=? AND d.Retired=0 "+
                "AND d.Revision=b.DefinitionRevision",plan.Snapshot,keys[i]);
            if(cols[i]==null)
                throw new InvalidDataException("Có cột ngoài snapshot hoặc định nghĩa thuộc tính đã thay đổi. Hãy xuất lại.");
            if(cols[i].Caption!=labels[i])
            {
                if(string.IsNullOrWhiteSpace(labels[i]))
                    throw new InvalidDataException("Cột nhập liệu thiếu tên hiển thị.");
                plan.ColumnMappings.Add((labels[i],cols[i].Caption));
            }
        }
        int idCol=Array.IndexOf(keys,"Mã tài sản"), count=0;
        var seen=new HashSet<string>();
        while(reader.Read())
        {
            if(++count*keys.Length>WorkbookCells)throw new InvalidDataException("Vượt số ô mỗi phần. Hãy chia workload.");
            var id=reader.GetValue(idCol) as string;
            if(string.IsNullOrWhiteSpace(id))
            {
                if(Enumerable.Range(0,keys.Length).Any(i=>reader.GetValue(i)!=null))plan.Errors.Add("Có dòng thiếu mã tài sản.");
                continue;
            }
            var asset=db.FindWithQuery<Asset>("SELECT a.AssetKey,a.AssetId,a.DisplayName,a.Section,t.Name AS TypeName "+
                "FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey "+
                "JOIN AssetTypeAssignments aa ON aa.AssetKey=a.AssetKey JOIN AssetTypes t USING(AssetTypeKey) "+
                "WHERE a.AssetId=? AND s.Scope=? AND EXISTS(SELECT 1 FROM WorkbookBaseline b WHERE b.Asset=a.AssetKey AND b.ExportId=?)",id,snapshot.Scope,plan.Snapshot);
            if(asset==null || !seen.Add(id)){plan.Errors.Add("Mã ngoài snapshot hoặc bị trùng: "+id);continue;}
            var baseline=db.Query<WorkbookComparison>(@"SELECT b.Property,b.State,b.Value AS Json,b.Revision,
                coalesce(v.State,'Unknown') AS CurrentState,coalesce(v.Revision,-1) AS CurrentRevision,
                CASE v.ValueType WHEN 'Number' THEN json_quote(v.NumberValue)
                     WHEN 'Boolean' THEN CASE v.BoolValue WHEN 1 THEN 'true' WHEN 0 THEN 'false' ELSE 'null' END
                     ELSE json_quote(v.TextValue) END AS CurrentJson,
                coalesce(v.TextValue,cast(v.NumberValue AS TEXT),
                    CASE v.BoolValue WHEN 1 THEN 'TRUE' WHEN 0 THEN 'FALSE' END,'?') AS CurrentDisplay
                FROM WorkbookBaseline b LEFT JOIN PropertyValues v ON v.OwnerKey=b.Asset AND v.PropertyKey=b.Property
                WHERE b.ExportId=? AND b.Asset=?",plan.Snapshot,asset.AssetKey).ToDictionary(cell=>cell.Property);
            for(int i=0;i<keys.Length;i++)
            {
                if(cols[i]==null)continue;
                var raw=reader.GetValue(i);
                if(raw==null || raw is string s&&s.Length==0)continue;
                var def=cols[i];
                if(!baseline.TryGetValue(def.PropertyKey,out var comparison))
                {plan.Errors.Add(id+" có ô ngoài phạm vi.");continue;}
                var before=new Cell{State=comparison.State,Json=comparison.Json,Revision=comparison.Revision};
                Cell next;
                try{next=ParseValue(raw,def.ValueType);}
                catch(ArgumentException){plan.Errors.Add(id+" · "+def.Label+": kiểu không hợp lệ.");continue;}
                var current=new Cell{State=comparison.CurrentState,Json=comparison.CurrentJson,
                    Revision=comparison.CurrentRevision,Display=comparison.CurrentDisplay};
                if(SameValue(next,before,def.ValueType)||SameValue(next,current,def.ValueType))continue;
                bool conflict=current.Revision!=before.Revision||!SameValue(current,before,def.ValueType);
                plan.Rows.Add(new WorkbookChange{Asset=asset,Field=def,Before=before,Current=current,Next=next,
                    Conflict=conflict,Included=!conflict});
            }
            if(plan.Errors.Count>50)throw new InvalidDataException("Workbook có nhiều hơn 50 lỗi.");
        }
        return plan;
    }

    [Preserve] sealed class WorkbookComparison
    {
        public string Property {get;set;}
        public string State {get;set;}
        public string Json {get;set;}
        public int Revision {get;set;}
        public string CurrentState {get;set;}
        public string CurrentJson {get;set;}
        public int CurrentRevision {get;set;}
        public string CurrentDisplay {get;set;}
    }

    internal int ApplyWorkbook(WorkbookPlan plan,string actor)
    {
        if(plan.Actor!=actor||plan.Errors.Count>0)throw new InvalidOperationException("Bản xem trước có lỗi hoặc đã đổi vai trò.");
        if(plan.ColumnMappings.Count>0&&!plan.ColumnMappingsConfirmed)
            throw new InvalidOperationException("Cần xác nhận ánh xạ cột đã đổi tên.");
        var selected=plan.Rows.Where(r=>r.Included&&(!r.Conflict||r.AcceptProposed)).ToArray();
        if(selected.Length==0)return 0;
        int count=0;
        db.RunInTransaction(()=>{
            RequireRole(actor,plan.Section,"Operator");
            string day=AsOf;
            string selection=Digest(string.Join("\n",selected.Select(x=>x.Asset.AssetKey+":"+x.Field.PropertyKey).OrderBy(x=>x,StringComparer.Ordinal)));
            if(db.ExecuteScalar<int>("SELECT count(*) FROM WorkbookImportReceipts WHERE Snapshot=? AND WorkbookDigest=? AND SelectionDigest=?",
                plan.Snapshot,plan.Digest,selection)>0)return;
            string batch=Guid.NewGuid().ToString("N");
            db.Execute("INSERT INTO ImportJobs VALUES(?,?,?,'Applied')",batch,plan.Snapshot,Digest(plan.Digest+selection));
            foreach(var row in selected)
            {
                var now=CurrentCell(row.Asset.AssetKey,row.Field.PropertyKey);
                if(now.Revision!=row.Current.Revision || !SameValue(now,row.Current,row.Field.ValueType) ||
                    db.ExecuteScalar<int>("SELECT count(*) FROM WorkbookFieldRules a JOIN PropertyDefinitions d USING(PropertyKey) "+
                        "WHERE a.PropertyKey=? AND d.Revision=? AND d.Retired=0",row.Field.PropertyKey,row.Field.Revision)!=1)
                    throw new InvalidOperationException("Dữ liệu đổi sau khi xem trước.");
                var next=row.Next;
                db.Execute("INSERT INTO ImportChanges VALUES(?,?,?,?,json_array(?,json(?),?,json(?)))",batch,row.Asset.AssetKey,
                    row.Field.PropertyKey,now.Revision,next.State,next.Json,now.State,now.Json);
                WriteWorkbookCell(row.Asset.AssetKey,row.Field.PropertyKey,row.Field.ValueType,next.State,next.Json);
                count++;
            }
            db.Execute("INSERT INTO WorkbookImportReceipts VALUES(?,?,?,?)",plan.Snapshot,plan.Digest,selection,batch);
            Audit(actor,batch,"excel","","Applied",day);
        });
        return count;
    }

    internal string LastWorkbookImport(string actor)=>db.ExecuteScalar<string>(
        "SELECT j.Id FROM AuditLogs a JOIN ImportJobs j ON j.Id=a.Entity JOIN ExportSnapshots e ON e.Id=j.Snapshot "+
        "WHERE a.Actor=? AND e.Actor=? AND a.Action='excel' AND a.NewState='Applied' "+
        "AND NOT EXISTS(SELECT 1 FROM WorkbookRollbacks r WHERE r.ImportId=j.Id) ORDER BY a.Id DESC LIMIT 1",actor,actor);

    internal int RollbackWorkbook(string batch,string actor)
    {
        int count=0;
        db.RunInTransaction(()=>{
            var ctx=db.FindWithQuery<WorkbookScope>("SELECT e.Id AS Scope,w.Section FROM ImportJobs j "+
                "JOIN ExportSnapshots e ON e.Id=j.Snapshot JOIN WorkScopes w ON w.Id=e.Scope "+
                "WHERE j.Id=? AND e.Actor=? AND NOT EXISTS(SELECT 1 FROM WorkbookRollbacks r WHERE r.ImportId=j.Id)",batch,actor);
            if(ctx==null)throw new InvalidOperationException("Lần nhập không còn khả dụng để hoàn tác.");
            RequireRole(actor,ctx.Section,"Operator");
            var rows=db.Query<WorkbookUndo>("SELECT c.Asset,c.Property,c.BaseRevision,c.Proposal,"+
                "coalesce(json_extract(c.Proposal,'$[2]'),b.State) AS State,"+
                "CASE WHEN json_array_length(c.Proposal)>=4 THEN c.Proposal -> '$[3]' ELSE b.Value END AS Json,d.ValueType "+
                "FROM ImportChanges c JOIN WorkbookBaseline b ON b.ExportId=? AND b.Asset=c.Asset AND b.Property=c.Property "+
                "JOIN PropertyDefinitions d ON d.PropertyKey=c.Property AND d.Retired=0 WHERE c.ImportId=?",ctx.Scope,batch);
            if(rows.Count!=db.ExecuteScalar<int>("SELECT count(*) FROM ImportChanges WHERE ImportId=?",batch))
                throw new InvalidOperationException("Schema đã thay đổi.");
            foreach(var row in rows)
            {
                var now=CurrentCell(row.Asset,row.Property);
                if(now.Revision!=row.BaseRevision+1 || db.ExecuteScalar<int>("SELECT json_extract(?, '$[0]')=? AND "+
                    "json_extract(?, '$[1]') IS json_extract(?, '$')",row.Proposal,now.State,row.Proposal,now.Json)!=1)
                    throw new InvalidOperationException("Giá trị đã thay đổi sau khi nhập.");
                WriteWorkbookCell(row.Asset,row.Property,row.ValueType,row.State,row.Json);
                count++;
            }
            db.Execute("INSERT INTO WorkbookRollbacks VALUES(?,?,?)",batch,actor,AsOf);
            Audit(actor,batch,"excel","Applied","RolledBack",AsOf);
        });
        return count;
    }

    Cell CurrentCell(string asset,string field)=>db.FindWithQuery<Cell>(
        "SELECT State,Revision,CASE ValueType WHEN 'Number' THEN json_quote(NumberValue) "+
        "WHEN 'Boolean' THEN CASE BoolValue WHEN 1 THEN 'true' WHEN 0 THEN 'false' ELSE 'null' END "+
        "ELSE json_quote(TextValue) END AS Json,coalesce(TextValue,cast(NumberValue AS TEXT),"+
        "CASE BoolValue WHEN 1 THEN 'TRUE' WHEN 0 THEN 'FALSE' END,'?') AS Display FROM PropertyValues WHERE OwnerKey=? AND PropertyKey=?",asset,field)
        ?? new Cell{State="Unknown",Json="null",Revision=-1,Display="?"};

    Cell ParseValue(object raw,string kind)
    {
        if(raw is string marker&&marker=="?")return new Cell{State="Unknown",Json="null",Display="?"};
        if(kind=="Number" && (raw is double||raw is int||raw is long) &&
           double.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out var number) &&
           double.IsFinite(number))
            return new Cell{State="Known",Json=number.ToString("R",CultureInfo.InvariantCulture),Display=number.ToString(CultureInfo.InvariantCulture)};
        if(kind=="Boolean" && raw is bool b)
            return new Cell{State="Known",Json=b?"true":"false",Display=b?"TRUE":"FALSE"};
        if(kind=="Date" && raw is DateTime date && date.TimeOfDay==TimeSpan.Zero)raw=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        if(raw is string value && value.Length<=4000 && (kind=="Text"||kind=="Date"&&DateTime.TryParseExact(value,"yyyy-MM-dd",
            CultureInfo.InvariantCulture,DateTimeStyles.None,out _)))
            return new Cell{State="Known",Json=db.ExecuteScalar<string>("SELECT json_quote(?)",value),Display=value};
        throw new ArgumentException("Invalid value");
    }

    bool SameValue(Cell a,Cell b,string kind)=>a.State==b.State && db.ExecuteScalar<int>(
        "SELECT json_extract(?,'$') IS json_extract(?,'$')",a.Json,b.Json)==1;

    void WriteWorkbookCell(string asset,string field,string kind,string state,string json)
    {
        db.Execute("INSERT INTO PropertyValues VALUES(?,?,?,?,CASE WHEN ? IN ('Text','Date') THEN json_extract(?,'$') END,"+
            "CASE WHEN ?='Number' THEN json_extract(?,'$') END,CASE WHEN ?='Boolean' THEN json_extract(?,'$') END,'SIMULATED',0) "+
            "ON CONFLICT(OwnerKey,PropertyKey) DO UPDATE SET State=excluded.State,TextValue=excluded.TextValue,"+
            "NumberValue=excluded.NumberValue,BoolValue=excluded.BoolValue,Revision=PropertyValues.Revision+1",
            asset,field,kind,state,kind,json,kind,json,kind,json);
    }

    static void CheckWorkbook(string path)
    {
        using var z=ZipFile.OpenRead(path);
        if(z.Entries.Count>80 || z.Entries.Sum(e=>e.Length)>80L*1024*1024 ||
           z.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=z.Entries.Count)
            throw new InvalidDataException("Workbook vượt ngân sách giải nén của một phần.");
        foreach(var e in z.Entries)
        {
            string n=e.FullName.ToLowerInvariant();
            if(n.Contains("vbaproject")||n.Contains("externallink")||n.Contains("embeddings"))
                throw new InvalidDataException("Workbook có macro hoặc liên kết ngoài.");
            if(!n.EndsWith(".xml")&&!n.EndsWith(".rels"))continue;
            using var input=e.Open();
            using var xml=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});
            while(xml.Read())
                if(xml.NodeType==XmlNodeType.Element && (xml.LocalName=="f" ||
                   xml.GetAttribute("TargetMode")=="External" || xml.GetAttribute("t")=="e" && xml.LocalName=="c"))
                    throw new InvalidDataException("Workbook có công thức, lỗi ô hoặc liên kết ngoài.");
        }
    }

    static string FileDigest(string path)
    {
        if(new FileInfo(path).Length>64L*1024*1024)throw new InvalidDataException("Tệp vượt kích thước mỗi phần.");
        using var sha=SHA256.Create();
        using var input=File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(input));
    }
    static string Digest(string s)
    {
        using var sha=SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s)));
    }

    internal sealed class WorkbookPlan
    {
        internal string Actor,Snapshot,Digest,Section;
        internal readonly List<WorkbookChange> Rows=new();
        internal readonly List<string> Errors=new();
        internal readonly List<(string Workbook,string Existing)> ColumnMappings=new();
        internal bool ColumnMappingsConfirmed;
    }
    internal sealed class WorkbookChange {internal Asset Asset;internal WorkbookField Field;internal Cell Before,Current,Next;
        internal bool Included,Conflict,AcceptProposed;}
    [Preserve] internal sealed class WorkbookField
    {
        public WorkbookField(){}
        public string PropertyKey {get;set;} public string Label {get;set;} public string ValueType {get;set;}
        public string Unit {get;set;} public string Stage {get;set;} public int Revision {get;set;}
        internal string Caption=>Label+(string.IsNullOrEmpty(Unit)?"":" ("+Unit+")");
    }
    [Preserve] internal sealed class WorkbookScope {public WorkbookScope(){} public string Scope {get;set;} public string Section {get;set;}}
    [Preserve] internal sealed class Cell
    {
        public Cell(){} public string State {get;set;} public string Json {get;set;} public int Revision {get;set;}
        public string Display {get;set;}
    }
    [Preserve] internal sealed class WorkbookUndo
    {
        public WorkbookUndo(){} public string Asset {get;set;} public string Property {get;set;} public string Proposal {get;set;}
        public string State {get;set;} public string Json {get;set;} public string ValueType {get;set;} public int BaseRevision {get;set;}
    }
}

internal sealed partial class Aim2CandidateRepository
{
    internal sealed class TrainingImport
    {
        internal int Revision;
        internal readonly List<(string Record,string Field,string Before,string After)> Changes=new();
        internal readonly List<(TrainingFact Fact,string Value)> Facts=new();
        internal readonly List<(RegistryCode Code,string Value)> Codes=new();
        internal readonly List<(Asset Asset,string Stage,string Date,string Value)> NewRecords=new();
        internal readonly List<(Asset Asset,bool Shared,string Name,string Kind,string Unit,string Value)> NewFacts=new();
        internal readonly List<(MediaEntry Item,string Value)> MediaCaptions=new();
        internal int Count=>Changes.Count+Facts.Count+Codes.Count+NewRecords.Count+NewFacts.Count+MediaCaptions.Count;
    }

    internal TrainingImport PreviewTraining(string path)
    {
        CheckWorkbook(path);
        var plan=new TrainingImport {Revision=TrainingRevision};
        var sheets=new HashSet<string>(StringComparer.Ordinal);
        var keys=new HashSet<(string,string)>();
        using var stream=File.OpenRead(path);
        using var reader=ExcelReaderFactory.CreateOpenXmlReader(stream);
        do
        {
            string name=reader.Name;
            if(!sheets.Add(name))throw new InvalidDataException("Sheet bị trùng: "+name);
            if(!reader.Read()||!reader.Read()||!reader.Read())
                throw new InvalidDataException("Sheet thiếu tiêu đề: "+name);
            if(name=="_BIM")
            {
                if(!reader.Read()||Text(0)!=(IsFinal106?"3":HasTrainingMedia?"2":"1")||Text(1)!=plan.Revision.ToString(CultureInfo.InvariantCulture)||Text(2)!=RegistryFingerprint)
                    throw new InvalidDataException("Workbook khác registry, khác phiên bản hoặc đã cũ. Hãy xuất lại để so sánh.");
                continue;
            }
            int stageIndex=Array.IndexOf(TrainingSheets,name);
            if(name=="10_HinhAnh"&&HasTrainingMedia)
            {
                var all=TrainingMedia().ToDictionary(m=>(m.MediaId,m.TargetKind,m.TargetKey,m.Role));
                var seen=new HashSet<(string,string,string,string)>();
                while(reader.Read())
                {
                    var key=(Text(0),Text(1),Text(2),Text(10));
                    if(key==("","","",""))continue;
                    if(!seen.Add(key)||!all.TryGetValue(key,out var item)||!TrainingTargetExists(item.TargetKind,item.TargetKey)||
                       Text(3)!=(item.TargetKind=="LifecycleRecord"?item.TargetKey:"")||Text(4)!=item.Kind||
                       Text(5)!=item.Name||Text(6)!=item.RelativePath||Text(7)!=(item.Captured??"")||Text(8)!=item.Source)
                        throw new InvalidDataException("Khóa, metadata hoặc đường dẫn ảnh không khớp.");
                    ReadTrainingMedia(item);
                    string value=Text(9).Trim();
                    if(value.Length==0||value==item.Description)continue;
                    if(value.Length>2000||value=="#DELETE")throw new InvalidDataException("Chú thích ảnh không hợp lệ.");
                    var previous=plan.MediaCaptions.Find(row=>row.Item.MediaId==item.MediaId);
                    if(previous.Item==null)plan.MediaCaptions.Add((item,value));
                    else if(previous.Value!=value)throw new InvalidDataException("Một ảnh có hai chú thích đề xuất khác nhau.");
                }
                continue;
            }
            if(name=="02_ThongSo")
            {
                var facts=TrainingRepresentatives().SelectMany(a=>TrainingFacts(Resolve(a.AssetKey)))
                    .ToDictionary(f=>(f.Owner,f.FieldKey));
                var byType=TrainingRepresentatives().ToDictionary(a=>a.TypeId,StringComparer.Ordinal);
                var seen=new HashSet<(string,string)>();
                var newNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                while(reader.Read())
                {
                    var key=(Text(0),Text(3));
                    string value=Text(5);
                    if(string.IsNullOrWhiteSpace(key.Item1)&&string.IsNullOrWhiteSpace(value))continue;
                    string group=Text(2);
                    if(key.Item2==""&&(group=="Chung mới"||group=="Riêng mới"))
                    {
                        bool shared=group=="Chung mới";
                        var asset=shared?(byType.TryGetValue(key.Item1,out var representative)?Resolve(representative.AssetKey):null):Resolve(key.Item1);
                        if(asset==null||!shared&&asset.AssetId!=key.Item1||Text(8)!=""&&Text(8)!="SIMULATED")
                            throw new InvalidDataException("Thông số mới cần mã mẫu hoặc mã tài sản chính xác.");
                        string label=Text(4).Trim(),kind=Text(7),unit=Text(6).Trim();
                        CheckNewTrainingFact(asset,shared,label,kind,unit,value);
                        if(!newNames.Add(key.Item1+"\n"+group+"\n"+label))
                            throw new InvalidDataException("Thông số mới bị trùng: "+label);
                        plan.NewFacts.Add((asset,shared,label,kind,unit,value));
                        continue;
                    }
                    if(!seen.Add(key)||!facts.TryGetValue(key,out var fact)||
                       Text(2)!=fact.GroupName||Text(4)!=fact.Label||Text(6)!=(fact.Unit??"")||
                       Text(7)!=fact.ValueType||Text(8)!=fact.Source)
                        throw new InvalidDataException("Thông số không khớp mã, nhóm, tên, đơn vị hoặc nguồn: "+key);
                    if(string.IsNullOrWhiteSpace(value)||value==fact.Value||
                       fact.ValueType=="Boolean"&&string.Equals(value,fact.Value,StringComparison.OrdinalIgnoreCase)||
                       fact.ValueType=="Number"&&double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var numeric)&&
                       double.TryParse(fact.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out var baseline)&&numeric==baseline)continue;
                    if(fact.Source!="SIMULATED")
                        throw new InvalidDataException("Không sửa thông số có nguồn model hoặc tham chiếu: "+fact.Label);
                    ParseTrainingValue(fact.ValueType,value);
                    plan.Facts.Add((fact,value));
                }
                continue;
            }
            if(name=="09_DanhMucMa")
            {
                var catalog=RegistryCodes().ToDictionary(CodeIdentity);
                var seen=new HashSet<(string,string,string)>();
                while(reader.Read())
                {
                    var key=(Text(0),Text(1),Text(2));
                    if(key==("","",""))continue;
                    string value=Text(3).Trim();
                    if(!seen.Add(key)||!catalog.TryGetValue(key,out var code)||Text(4)!=code.Source)
                        throw new InvalidDataException("Khóa hoặc nguồn danh mục mã không hợp lệ: "+key);
                    if(value.Length==0||value==code.Label)continue;
                    if(value.Length>160||value=="#DELETE")throw new InvalidDataException("Diễn giải mã không hợp lệ.");
                    plan.Codes.Add((code,value));
                }
                continue;
            }
            if(stageIndex<0)
            {
                if(name!="01_CauKien"&&name!="02_ThongSo"&&name!="09_DanhMucMa")
                    throw new InvalidDataException("Sheet không được nhận diện: "+name);
                continue;
            }
            for(int i=0;i<TrainingRecordColumns.Length;i++)
                if(Text(i)!=TrainingRecordColumns[i])throw new InvalidDataException("Sai tiêu đề sheet "+name);
            var expected=TrainingLifecycle(TrainingStages[stageIndex]).ToDictionary(r=>(r.RecordId,r.FieldKey));
            while(reader.Read())
            {
                string record=Text(0), field=Text(6), value=Text(8);
                if(string.IsNullOrWhiteSpace(record)&&string.IsNullOrWhiteSpace(value))continue;
                if(record==""&&Text(4)=="MỚI")
                {
                    var asset=Resolve(Text(1));
                    if(asset==null||asset.AssetId!=Text(1)||Text(9)!=""||Text(5)!=""&&Text(5)!="SIMULATED")
                        throw new InvalidDataException($"{name}, dòng {reader.Depth+1}: cần mã đại diện và nguồn SIMULATED.");
                    string stage=TrainingStages[stageIndex], date=Text(3);
                    CheckTrainingRecord(asset,stage,date,value);
                    if(plan.NewRecords.Any(r=>r.Asset.AssetKey==asset.AssetKey&&r.Stage==stage&&r.Date==date&&r.Value==value))
                        throw new InvalidDataException($"{name}, dòng {reader.Depth+1}: bản ghi mới bị trùng.");
                    plan.NewRecords.Add((asset,stage,date,value));
                    continue;
                }
                if(!keys.Add((record,field))||!expected.TryGetValue((record,field),out var current)||
                    Text(1)!=current.AssetId||Text(3)!=current.Date||Text(4)!=current.Status||
                    Text(5)!=current.Provenance||Text(9)!=(current.Unit??"")||Text(7)!=current.Label)
                    throw new InvalidDataException($"{name}, dòng {reader.Depth+1}: khóa, ngày, trạng thái hoặc đơn vị không khớp.");
                string kind=TrainingRecordValueType(field);
                if(string.IsNullOrWhiteSpace(value)||TrainingValuesEqual(kind,value,current.Value))continue;
                if(value.Length>4000||value=="#DELETE"||record.StartsWith("PRACTICE:",StringComparison.Ordinal))
                    throw new InvalidDataException($"{name}, dòng {reader.Depth+1}: nội dung không hợp lệ.");
                ParseTrainingValue(kind,value);
                plan.Changes.Add((record,field,current.Value,value));
            }
        }while(reader.NextResult());
        if(!sheets.Contains("_BIM"))throw new InvalidDataException("Thiếu metadata workbook.");
        return plan;

        string Text(int index)
        {
            if(index>=reader.FieldCount)return "";
            object value=reader.GetValue(index);
            return value is DateTime date?date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture):
                Convert.ToString(value,CultureInfo.InvariantCulture)??"";
        }
    }

    internal int ApplyTraining(TrainingImport plan)
    {
        if(!IsTraining||plan.Revision!=TrainingRevision)throw new InvalidOperationException("Dữ liệu đã đổi. Hãy xuất lại.");
        if(plan.Count==0)return 0;
#if UNITY_WEBGL && !UNITY_EDITOR
        throw new NotSupportedException("Cần kiểm chứng sao lưu SQLite trên Web trước khi cho phép ghi.");
#else
        BackupTraining();
        db.RunInTransaction(()=>{
            if(db.Execute("UPDATE TrainingSchema SET Revision=Revision+1 WHERE Revision=?",plan.Revision)!=1)
                throw new InvalidOperationException("Dữ liệu đã đổi trong khi xem trước.");
            foreach(var change in plan.Changes)
            {
                var typed=ParseTrainingValue(TrainingRecordValueType(change.Field),change.After);
                if(db.Execute("UPDATE TrainingRecordValues SET Value=? WHERE RecordId=? AND FieldKey=? AND cast(Value AS TEXT)=?",
                    typed.number??typed.text??change.After.ToUpperInvariant(),change.Record,change.Field,change.Before)!=1)
                    throw new InvalidOperationException("Hồ sơ đã thay đổi trong khi xem trước.");
                db.Execute("INSERT INTO TrainingHistory(RecordId,FieldKey,BeforeValue,AfterValue,ChangedAt) VALUES(?,?,?,?,?)",
                    change.Record,change.Field,change.Before,change.After,DateTime.UtcNow.ToString("O"));
            }
            foreach(var change in plan.Facts) WriteTrainingFact(change.Fact,change.Value);
            foreach(var change in plan.Codes) WriteTrainingCode(change.Code,change.Value);
            foreach(var change in plan.MediaCaptions) WriteMediaCaption(change.Item,change.Value);
            foreach(var fact in plan.NewFacts)
            {
                CheckNewTrainingFact(fact.Asset,fact.Shared,fact.Name,fact.Kind,fact.Unit,fact.Value);
                WriteNewTrainingFact(fact.Asset,fact.Shared,fact.Name,fact.Kind,fact.Unit,fact.Value);
            }
            foreach(var row in plan.NewRecords)
            {
                CheckTrainingRecord(row.Asset,row.Stage,row.Date,row.Value);
                WriteTrainingRecord(row.Asset,row.Stage,row.Date,row.Value);
            }
        });
        return plan.Count;
#endif
    }

    internal void EditTrainingRecord(TrainingRecord row,string value)
    {
        value=value.Trim();
        if(value.Length==0||value.Length>4000||value=="#DELETE")
            throw new ArgumentException("Nhập nội dung từ 1 đến 4.000 ký tự.");
        var plan=new TrainingImport {Revision=TrainingRevision};
        if(!TrainingValuesEqual(TrainingRecordValueType(row.FieldKey),value,row.Value))
            plan.Changes.Add((row.RecordId,row.FieldKey,row.Value,value));
        ApplyTraining(plan);
    }

    static bool TrainingValuesEqual(string kind,string value,string current)
    {
        if (value == current) return true;
        if (kind == "Boolean") return string.Equals(value,current,StringComparison.OrdinalIgnoreCase);
        return kind == "Number" && double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var x) &&
            double.TryParse(current,NumberStyles.Float,CultureInfo.InvariantCulture,out var y) && x == y;
    }

    void BackupTraining()
    {
        string backup=DatabasePath+".before.sqlite";
        string pending=backup+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            db.Backup(pending);
            if(File.Exists(backup))File.Replace(pending,backup,null);
            else File.Move(pending,backup);
        }
        finally
        {
            if(File.Exists(pending))File.Delete(pending);
        }
    }

    void WriteTrainingCode(RegistryCode code,string label)
    {
        db.Execute(@"INSERT INTO CodeCatalogEdits(GroupName,Namespace,Code,Label,Source,Retired,Revision)
VALUES(?,?,?,?,?,?,1) ON CONFLICT(GroupName,Namespace,Code) DO UPDATE SET Label=excluded.Label,Revision=Revision+1",
            code.GroupName,code.Namespace,code.Code,label,code.Source,code.Retired);
        db.Execute("INSERT INTO TrainingHistory(RecordId,FieldKey,BeforeValue,AfterValue,ChangedAt) VALUES(?,?,?,?,?)",
            code.GroupName+"/"+code.Namespace+"/"+code.Code,"Diễn giải",code.Label,label,DateTime.UtcNow.ToString("O"));
    }

    internal void EditTrainingCode(RegistryCode code,string label)
    {
        if(!IsTraining||label.Length==0||label.Length>160||label=="#DELETE")
            throw new ArgumentException("Nhập diễn giải từ 1 đến 160 ký tự.");
        var current=RegistryCodes().SingleOrDefault(entry=>CodeIdentity(entry)==CodeIdentity(code));
        if(current==null||current.Label!=code.Label)throw new InvalidOperationException("Diễn giải mã đã đổi.");
        var plan=new TrainingImport {Revision=TrainingRevision};
        if(label!=current.Label)plan.Codes.Add((current,label));
        ApplyTraining(plan);
    }

    internal void AddTrainingCode(string group,string scope,string code,string label)
    {
        if(!IsTraining||label.Length==0||label.Length>160||scope.Length>80||
           !System.Text.RegularExpressions.Regex.IsMatch(code,@"\A[A-Z0-9][A-Z0-9_.-]{0,31}\z")||
           !RegistryCodes().Any(item=>item.GroupName==group))
            throw new ArgumentException("Mã, phạm vi hoặc diễn giải không hợp lệ.");
        if(RegistryCodes().Any(item=>CodeIdentity(item)==(group,scope,code)))
            throw new InvalidOperationException("Mã đã tồn tại trong phạm vi này.");
        BackupTraining();
        db.RunInTransaction(()=>{
            WriteTrainingCode(new RegistryCode{GroupName=group,Namespace=scope,Code=code,Source="SIMULATED"},label);
            db.Execute("UPDATE TrainingSchema SET Revision=Revision+1");
        });
    }

    static (object text,object number,object boolean) ParseTrainingValue(string kind,string value)
    {
        if(string.IsNullOrWhiteSpace(value)||value.Length>4000||value=="#DELETE")
            throw new InvalidDataException("Giá trị không hợp lệ.");
        switch(kind)
        {
            case "Number":
                if(double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&!double.IsNaN(n)&&!double.IsInfinity(n))
                    return (null,n,null);
                break;
            case "Boolean":
                if(bool.TryParse(value,out var flag))return (null,null,flag?1:0);
                break;
            case "Date":
                if(DateTime.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
                    return (value,null,null);
                break;
            case "Text":
            case "Enum":
                return (value,null,null);
        }
        throw new InvalidDataException("Giá trị không đúng kiểu "+kind+".");
    }

    void WriteTrainingFact(TrainingFact fact,string value)
    {
        if(fact.Source!="SIMULATED")throw new InvalidOperationException("Thuộc tính chỉ đọc.");
        var parsed=ParseTrainingValue(fact.ValueType,value);
        int rows=fact.GroupName=="Chung"
            ?db.Execute("UPDATE TypeProperties SET TextValue=?,NumberValue=?,BoolValue=? WHERE AssetTypeKey=? AND PropertyKey=? AND State='Known'",
                parsed.text,parsed.number,parsed.boolean,fact.Owner,fact.FieldKey)
            :db.Execute("UPDATE PropertyValues SET TextValue=?,NumberValue=?,BoolValue=?,Revision=Revision+1 "+
                "WHERE OwnerKey=(SELECT AssetKey FROM Assets WHERE AssetId=?) AND PropertyKey=? AND State='Known'",
                parsed.text,parsed.number,parsed.boolean,fact.Owner,fact.FieldKey);
        if(rows!=1)throw new InvalidOperationException("Thuộc tính đã thay đổi.");
        db.Execute("INSERT INTO TrainingHistory(RecordId,FieldKey,BeforeValue,AfterValue,ChangedAt) VALUES(?,?,?,?,?)",
            fact.Owner,fact.FieldKey,fact.Value,value,DateTime.UtcNow.ToString("O"));
    }

    internal int TrainingPopulation(string typeId)=>db.ExecuteScalar<int>(
        "SELECT count(*) FROM AssetTypeAssignments x JOIN Assets a USING(AssetKey) WHERE a.Retired=0 AND x.AssetTypeKey=?",typeId);

    internal string TrainingTypeId(Asset asset)=>db.ExecuteScalar<string>(
        "SELECT AssetTypeKey FROM AssetTypeAssignments WHERE AssetKey=?",asset.AssetKey);

    internal void AddTrainingFact(Asset asset,bool shared,string name,string kind,string unit,string value)
    {
        CheckNewTrainingFact(asset,shared,name,kind,unit,value);
        BackupTraining();
        db.RunInTransaction(()=>{
            CheckNewTrainingFact(asset,shared,name,kind,unit,value);
            WriteNewTrainingFact(asset,shared,name,kind,unit,value);
            db.Execute("UPDATE TrainingSchema SET Revision=Revision+1");
        });
    }

    void CheckNewTrainingFact(Asset asset,bool shared,string name,string kind,string unit,string value)
    {
        if(!IsTraining||name.Length==0||name.Length>120||unit.Length>24||
            (IsFinal106 ? !HasTrainingProfile(asset) : !shared&&RepresentativeId(asset)!=asset.AssetId))
            throw new ArgumentException("Tên, đơn vị hoặc phạm vi không hợp lệ.");
        ParseTrainingValue(kind,value);
        string group=shared?"Chung":"Riêng";
        if(TrainingFacts(asset).Any(f=>f.GroupName==group&&string.Equals(f.Label,name,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Tên thuộc tính đã có trong phạm vi này.");
    }

    void WriteNewTrainingFact(Asset asset,bool shared,string name,string kind,string unit,string value)
    {
        var parsed=ParseTrainingValue(kind,value);
        string key="TRAIN.User."+Guid.NewGuid().ToString("N");
        string owner=shared?TrainingTypeId(asset):asset.AssetKey;
        db.Execute("INSERT INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit) VALUES(?,?,'Technical',?,?)",
            key,name,kind,unit);
        if(shared)
            db.Execute("INSERT INTO TypeProperties VALUES(?,?,?,'Known',?,?,?,(SELECT Id FROM GenerationRules ORDER BY Id LIMIT 1))",
                owner,key,kind,parsed.text,parsed.number,parsed.boolean);
        else
            db.Execute("INSERT INTO PropertyValues VALUES(?,?,?,'Known',?,?,?,'SIMULATED',0)",
                owner,key,kind,parsed.text,parsed.number,parsed.boolean);
        db.Execute("INSERT INTO TrainingHistory(RecordId,FieldKey,AfterValue,ChangedAt) VALUES(?,?,?,?)",
            owner,key,value,DateTime.UtcNow.ToString("O"));
    }

    internal void EditTrainingFact(Asset asset,TrainingFact fact,string value)
    {
        var current=TrainingFacts(asset).Find(row=>row.Owner==fact.Owner&&row.FieldKey==fact.FieldKey);
        if(current==null||current.Value!=fact.Value)throw new InvalidOperationException("Thông số đã đổi.");
        var plan=new TrainingImport {Revision=TrainingRevision};
        if(value!=current.Value)plan.Facts.Add((current,value));
        ApplyTraining(plan);
    }

    internal void RetireTrainingFact(Asset asset,TrainingFact fact)
    {
        if(!IsTraining||!fact.FieldKey.StartsWith("TRAIN.User.",StringComparison.Ordinal)||
            !TrainingFacts(asset).Any(f=>f.Owner==fact.Owner&&f.FieldKey==fact.FieldKey&&f.Value==fact.Value))
            throw new InvalidOperationException("Thuộc tính được bảo vệ hoặc đã đổi.");
        BackupTraining();
        db.RunInTransaction(()=>{
            if(db.Execute("UPDATE PropertyDefinitions SET Retired=1,Revision=Revision+1 WHERE PropertyKey=? AND Retired=0",fact.FieldKey)!=1)
                throw new InvalidOperationException("Thuộc tính đã ngừng dùng.");
            db.Execute("INSERT INTO TrainingHistory(RecordId,FieldKey,BeforeValue,ChangedAt) VALUES(?,?,?,?)",
                fact.Owner,fact.FieldKey,fact.Value,DateTime.UtcNow.ToString("O"));
            db.Execute("UPDATE TrainingSchema SET Revision=Revision+1");
        });
    }

    internal void AddTrainingRecord(Asset asset,string stage,string date,string value)
    {
        value=value.Trim();
        CheckTrainingRecord(asset,stage,date,value);
        BackupTraining();
        db.RunInTransaction(()=>{
            CheckTrainingRecord(asset,stage,date,value);
            WriteTrainingRecord(asset,stage,date,value);
            db.Execute("UPDATE TrainingSchema SET Revision=Revision+1");
        });
    }

    void CheckTrainingRecord(Asset asset,string stage,string date,string value)
    {
        if(!IsTraining||RepresentativeId(asset)!=asset.AssetId||Array.IndexOf(TrainingStages,stage)<0||
           !DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)||
           value.Length==0||value.Length>4000)
            throw new ArgumentException("Hồ sơ cần mã đại diện, ngày YYYY-MM-DD và nội dung.");
        int rank=Array.IndexOf(TrainingStages,stage);
        for(int i=0;i<TrainingStages.Length;i++)
        {
            if(i==rank)continue;
            string bound=db.ExecuteScalar<string>(
                (i<rank?"SELECT MAX(Date)":"SELECT MIN(Date)")+" FROM TrainingRecords WHERE AssetKey=? AND Stage=?",
                asset.AssetKey,TrainingStages[i]);
            if(bound!=null&&(i<rank?string.CompareOrdinal(date,bound)<0:string.CompareOrdinal(date,bound)>0))
                throw new InvalidOperationException("Ngày không phù hợp với thứ tự các giai đoạn đã có.");
        }
    }

    void WriteTrainingRecord(Asset asset,string stage,string date,string value)
    {
        string key="TRAIN:"+asset.AssetId+":"+stage+":"+Guid.NewGuid().ToString("N");
        db.Execute("INSERT INTO TrainingRecords VALUES(?,?,?,?,?,?)",key,asset.AssetKey,stage,date,"Bản ghi bổ sung","SIMULATED");
        db.Execute("INSERT INTO TrainingRecordValues VALUES(?,?,?,?,?)",key,"Note","Ghi nhận",value,"");
        db.Execute("INSERT INTO TrainingHistory(RecordId,FieldKey,AfterValue,ChangedAt) VALUES(?,?,?,?)",
            key,"Note",value,DateTime.UtcNow.ToString("O"));
    }
}

