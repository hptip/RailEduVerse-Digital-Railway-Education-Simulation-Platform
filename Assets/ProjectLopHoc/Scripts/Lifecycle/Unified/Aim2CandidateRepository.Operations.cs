using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine.Scripting;

internal sealed partial class Aim2CandidateRepository
{
    void RequireRole(string actor,string section,string role)
    {
        if(db.ExecuteScalar<int>("SELECT count(*) FROM Responsibilities WHERE UserId=? AND Section=? AND Role=?",
            actor,section,role)!=1) throw new UnauthorizedAccessException("Vai trò không có quyền tại đoạn này.");
    }

    void ActualDate(string date)
    {
        if(!DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _) ||
            string.CompareOrdinal(date,AsOf)>0) throw new ArgumentException("Ngày thực hiện không hợp lệ hoặc sau hiện trạng.");
    }

    void Audit(string actor,string id,string action,string old,string next,string date)=>
        db.Execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,?,?,?,?)",
            actor,id,action,old,next,date);

    internal InspectionPlan IndividualPlan(Asset asset)=>db.FindWithQuery<InspectionPlan>(
        "SELECT p.Id,p.Asset,p.Method,m.Subject,m.ValueType,m.Unit,s.Section,o.Commissioned " +
        "FROM InspectionPlans p JOIN InspectionMethods m ON m.Id=p.Method JOIN WorkScopes s ON s.Id=p.Scope " +
        "JOIN OperationalRecords o ON o.Work=s.Id WHERE p.Asset=? ORDER BY p.Due DESC,p.Id LIMIT 1",asset.AssetKey);

    internal List<InspectionPlan> Plans(Asset asset)=>db.Query<InspectionPlan>(
        "SELECT p.Id,p.Asset,p.Method,m.Subject,m.ValueType,m.Unit,p.Due FROM InspectionPlans p " +
        "JOIN InspectionMethods m ON m.Id=p.Method WHERE p.Asset=? ORDER BY p.Due DESC,p.Id LIMIT 30",asset.AssetKey);

    internal List<InspectionPlan> Methods(Asset asset)=>db.Query<InspectionPlan>(
        "SELECT m.Id AS Method,m.Subject,m.ValueType,m.Unit FROM InspectionMethods m "+
        "JOIN Assets a ON a.TypeKey=m.TypeKey WHERE a.AssetKey=? ORDER BY m.Subject",asset.AssetKey);

    internal void CreateInspectionPlan(Asset asset,string method,string due,string actor)
    {
        if(!DateTime.TryParseExact(due,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
            throw new ArgumentException("Ngày dự kiến phải theo dạng năm-tháng-ngày.");
        db.RunInTransaction(()=>{
            var plan=db.FindWithQuery<InspectionPlan>("SELECT o.Commissioned,w.Section FROM ScopeAssets s "+
                "JOIN WorkScopes w ON w.Id=s.Scope JOIN OperationalRecords o ON o.Work=w.Id "+
                "JOIN Assets a ON a.AssetKey=s.Asset JOIN InspectionMethods m ON m.TypeKey=a.TypeKey WHERE a.AssetKey=? AND m.Id=?",
                asset.AssetKey,method);
            if(plan==null||string.CompareOrdinal(due,plan.Commissioned)<0)throw new ArgumentException("Phương pháp hoặc ngày không áp dụng.");
            RequireRole(actor,plan.Section,"Operator");
            string id="PLAN-"+Guid.NewGuid().ToString("N");
            db.Execute("INSERT INTO InspectionPlans VALUES(?,?,?,?,?)",id,asset.AssetKey,method,asset.Scope,due);
            Audit(actor,id,"inspection-plan","","Planned",AsOf);
        });
    }

    internal List<Visit> Visits(Asset asset)=>db.Query<Visit>(
        "SELECT i.Id,i.Performed,i.Assessment,p.Asset,p.Method,i.Operator,r.State,r.Revision " +
        "FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id JOIN InspectionReviews r ON r.Inspection=i.Id " +
        "WHERE p.Asset=? ORDER BY i.Performed DESC LIMIT 20",asset.AssetKey);

    internal string RecordInspection(InspectionPlan requested,string stamp,string input,string actor)
    {
        var id=requested.Id+":"+stamp;
        db.RunInTransaction(()=>{
            var plan=ValidateInspectionPlan(requested.Id,stamp,actor);
            InsertInspection(plan,stamp,ReadMeasurement(plan,input),actor);
        });
        return id;
    }

    InspectionPlan ValidateInspectionPlan(string id,string stamp,string actor)
    {
        ActualDate(stamp);
        var plan=db.FindWithQuery<InspectionPlan>("SELECT p.Id,p.Asset,a.AssetId,p.Method,m.Subject,m.ValueType,m.Unit,s.Section,o.Commissioned " +
            "FROM InspectionPlans p JOIN Assets a ON a.AssetKey=p.Asset AND a.Retired=0 "+
            "JOIN InspectionMethods m ON m.Id=p.Method JOIN WorkScopes s ON s.Id=p.Scope " +
            "JOIN OperationalRecords o ON o.Work=s.Id WHERE p.Id=?",id);
        if(plan==null||string.CompareOrdinal(stamp,plan.Commissioned)<0)
            throw new ArgumentException("Cần kế hoạch với ngày sau khi đưa vào vận hành.");
        RequireRole(actor,plan.Section,"Operator");
        return plan;
    }

    void InsertInspection(InspectionPlan plan,string stamp,(double? Number,int? Boolean,string Text,string Grade) reading,string actor)
    {
        string id=plan.Id+":"+stamp;
        db.Execute("INSERT INTO Inspections VALUES(?,?,?,?,?,'HISTORY3')",id,plan.Id,stamp,actor,reading.Grade);
        db.Execute("INSERT INTO Measurements VALUES(?,?,?,?,'HISTORY3')",id,reading.Number,reading.Boolean,reading.Text);
        db.Execute("INSERT INTO InspectionReviews VALUES(?,'Pending',NULL,?,0)",id,stamp);
        db.Execute("INSERT INTO LifecycleEvents VALUES(?,?,?,'Operation','Kiểm tra theo kế hoạch','HISTORY3')",id,plan.Asset,stamp);
        Audit(actor,id,"inspection","","Pending",stamp);
    }

    (double? Number,int? Boolean,string Text,string Grade) ReadMeasurement(InspectionPlan plan,string raw)
    {
        if(plan.ValueType=="Number")
        {
            if(!double.TryParse(raw.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double n) ||
               !double.IsFinite(n) || plan.Unit==null) throw new ArgumentException("Cần nhập số hữu hạn theo đơn vị đã cho.");
            var rule=db.FindWithQuery<NumberRule>("SELECT json_extract(j.value,'$[0]') AS Minimum," +
                "json_extract(j.value,'$[1]') AS Maximum,json_extract(j.value,'$[2]') AS Watch," +
                "json_extract(j.value,'$[3]') AS Defect,json_extract(j.value,'$[4]') AS Signed " +
                "FROM SimulationScenarios s,json_each(s.Config,'$.measurementTrainingRanges') j WHERE j.key=?",plan.Method);
            if(rule==null || n<rule.Minimum||n>rule.Maximum) throw new ArgumentException("Giá trị ngoài miền nhập liệu đào tạo.");
            double size=rule.Signed?Math.Abs(n):n;
            return (n,null,null,size>=rule.Defect?"Defect":size>=rule.Watch?"Watch":"Normal");
        }
        if(plan.ValueType=="Boolean")
        {
            if(raw!="1" && raw!="0") throw new ArgumentException("Dùng 1 cho Có hoặc 0 cho Không.");
            bool value=raw=="1";
            return(null,value?1:0,null,value==(plan.Method=="STA/Station")?"Normal":"Defect");
        }
        if(plan.ValueType!="Text" || string.IsNullOrWhiteSpace(raw) || raw.Length>4000)
            throw new ArgumentException("Kết quả nhập không hợp lệ.");
        return(null,null,raw,"Normal");
    }

    internal void AcceptInspection(Visit visit,string actor,string date)
    {
        db.RunInTransaction(()=>{
            ActualDate(date);
            var plan=db.FindWithQuery<InspectionPlan>("SELECT p.Asset,p.Method,m.Subject,m.ValueType,s.Section,"+
                "i.Operator,r.Updated,i.Assessment FROM Inspections i JOIN InspectionPlans p ON p.Id=i.Plan "+
                "JOIN InspectionMethods m ON m.Id=p.Method JOIN WorkScopes s ON s.Id=p.Scope "+
                "JOIN InspectionReviews r ON r.Inspection=i.Id WHERE i.Id=?",visit.Id);
            if(plan==null || plan.Operator==actor || string.CompareOrdinal(date,plan.Updated)<0)
                throw new InvalidOperationException("Cần xác nhận độc lập sau ngày kiểm tra.");
            RequireRole(actor,plan.Section,"Reviewer");
            if(db.Execute("UPDATE InspectionReviews SET State='Accepted',Reviewer=?,Updated=?,Revision=Revision+1 " +
                "WHERE Inspection=? AND State='Pending' AND Revision=?",actor,date,visit.Id,visit.Revision)!=1)
                throw new InvalidOperationException("Phiếu kiểm đã đổi phiên bản.");
            db.Execute("INSERT INTO InspectionAmendments(Inspection,Actor,Date,Reason,Previous) VALUES(?,?,?,?," +
                "json_object('state','Pending','assessment',?,'numeric',null,'boolean',null,'text',null))",
                visit.Id,actor,date,"Xác nhận trên ứng dụng đào tạo",plan.Assessment);
            if(plan.Assessment=="Defect")
                db.Execute("INSERT INTO Defects VALUES(?,?,?,'Open')",visit.Id,visit.Id,plan.Method);
            RefreshProjection(plan);
            Audit(actor,visit.Id,"inspection-accept","Pending","Accepted",date);
        });
    }

    void RefreshProjection(InspectionPlan plan)
    {
        using var sha=SHA256.Create();
        string key="P-"+string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes($"{plan.Method}|Operation|{plan.Subject}"))
            .Take(10).Select(x=>x.ToString("x2",CultureInfo.InvariantCulture)));
        var latest=db.FindWithQuery<Reading>("SELECT i.Id,v.NumericValue,v.BoolValue,v.TextValue FROM Inspections i " +
            "JOIN InspectionPlans p ON p.Id=i.Plan JOIN Measurements v ON v.Inspection=i.Id " +
            "JOIN InspectionReviews r ON r.Inspection=i.Id WHERE p.Asset=? AND p.Method=? AND r.State='Accepted' " +
            "ORDER BY i.Performed DESC,i.Id DESC LIMIT 1",plan.Asset,plan.Method);
        if(latest==null || db.ExecuteScalar<string>("SELECT Inspection FROM AssetPropertyEvidence WHERE Asset=? AND Property=?",
            plan.Asset,key)==latest.Id) return;
        db.Execute("INSERT INTO PropertyValues VALUES(?,?,?,'Known',?,?,?,'SIMULATED',0) "+
            "ON CONFLICT(OwnerKey,PropertyKey) DO UPDATE SET State='Known',TextValue=excluded.TextValue,"+
            "NumberValue=excluded.NumberValue,BoolValue=excluded.BoolValue,Provenance='SIMULATED',Revision=PropertyValues.Revision+1",
            plan.Asset,key,plan.ValueType,latest.TextValue,latest.NumericValue,latest.BoolValue);
        db.Execute("INSERT INTO AssetPropertyEvidence VALUES(?,?,?) ON CONFLICT(Asset,Property) DO UPDATE SET Inspection=excluded.Inspection",
            plan.Asset,key,latest.Id);
    }

    internal List<Work> WorkItems(Asset asset)=>db.Query<Work>(
        "SELECT d.Id,t.Label,d.Status AS DefectState,w.Status,w.Revision,w.AssignedTo,w.Opened,i.Performed " +
        "FROM Defects d JOIN DefectTypes t ON t.Method=d.Method JOIN Inspections i ON i.Id=d.Inspection "+
        "JOIN InspectionPlans p ON p.Id=i.Plan LEFT JOIN MaintenancePlans mp ON mp.Defect=d.Id " +
        "LEFT JOIN WorkOrders w ON w.Plan=mp.Id WHERE p.Asset=? ORDER BY i.Performed DESC LIMIT 20",asset.AssetKey);

    [Preserve] sealed class JournalExportRow
    {
        public string RecordId {get;set;}
        public string AssetId {get;set;}
        public string EventId {get;set;}
        public string Method {get;set;}
        public string Subject {get;set;}
        public string Performed {get;set;}
        public string State {get;set;}
        public string Unit {get;set;}
        public string Value {get;set;}
    }

    internal void ExportJournal(string path,DataViewSpec view,string assetKey,bool maintenance)
    {
        string[] columns=maintenance
            ?new[]{"Mã phiếu","Mã tài sản","Mã lần kiểm tra","Công việc","Ngày thực hiện","Trạng thái","Kết quả"}
            :new[]{"Mã sự kiện","Mã tài sản","Mã phương pháp","Phương pháp kiểm tra","Ngày thực hiện","Trạng thái duyệt","Đơn vị","Giá trị"};
        UttUnifiedBimWorkbook.WriteAim2(path,columns,columns,Rows,
            new Dictionary<string,UttBimDefinition>(),null,null,maintenance?"05_BaoTri":"04_KiemTra");

        IEnumerable<string[]> Rows()
        {
            const int size=256;
            var (assets,args)=InformationQuery(view,null,-1,0,false);
            string query=maintenance
                ?@"SELECT w.Id RecordId,a.AssetId,i.Id EventId,t.Task Subject,r.Performed,w.Status State,r.Result Value
                   FROM WorkOrders w JOIN MaintenancePlans m ON m.Id=w.Plan JOIN Defects d ON d.Id=m.Defect
                   JOIN Inspections i ON i.Id=d.Inspection JOIN InspectionPlans p ON p.Id=i.Plan
                   JOIN MaintenanceTasks t ON t.Method=d.Method LEFT JOIN MaintenanceResults r ON r.WorkOrder=w.Id
                   JOIN scoped a ON a.AssetKey=p.Asset WHERE w.Id>? AND (? IS NULL OR a.AssetKey=?) ORDER BY w.Id LIMIT ?"
                :@"SELECT i.Id RecordId,a.AssetId,p.Method,m.Subject,i.Performed,r.State,m.Unit,
                   coalesce(v.TextValue,cast(v.NumericValue AS TEXT),CASE v.BoolValue WHEN 1 THEN 'Có' WHEN 0 THEN 'Không' END) Value
                   FROM Inspections i JOIN InspectionPlans p ON p.Id=i.Plan JOIN InspectionMethods m ON m.Id=p.Method
                   LEFT JOIN InspectionReviews r ON r.Inspection=i.Id LEFT JOIN Measurements v ON v.Inspection=i.Id
                   JOIN scoped a ON a.AssetKey=p.Asset WHERE i.Id>? AND (? IS NULL OR a.AssetKey=?) ORDER BY i.Id LIMIT ?";
            string cursor="";
            while(true)
            {
                var rows=db.Query<JournalExportRow>("WITH scoped AS ("+assets+") "+query,
                    args.Concat(new object[]{cursor,assetKey,assetKey,size}).ToArray());
                foreach(var row in rows)
                {
                    string state=row.State switch
                    {
                        "Pending"=>"Chờ duyệt","Accepted"=>"Đã duyệt","Voided"=>"Đã hủy",
                        "Unassigned"=>"Chưa giao","InProgress"=>"Đang thực hiện",
                        "AwaitingReview"=>"Chờ xác nhận","Completed"=>"Hoàn tất",_=>""
                    };
                    yield return maintenance
                        ?new[]{row.RecordId,row.AssetId,row.EventId,row.Subject,row.Performed,state,row.Value}
                        :new[]{row.RecordId,row.AssetId,row.Method,row.Subject,row.Performed,state,row.Unit,row.Value};
                }
                if(rows.Count<size)yield break;
                cursor=rows[rows.Count-1].RecordId;
            }
        }
    }

    Work FindMaintenanceWork(string id,bool byOrder=false)=>db.FindWithQuery<Work>(
            "SELECT d.Id,w.Id AS WorkOrderId,d.Status AS DefectState,w.Status,w.Revision,w.AssignedTo,w.Opened,a.AssetId,"+
                "p.Asset,s.Section,i.Performed,t.Task,t.Acceptance FROM Defects d JOIN Inspections i ON i.Id=d.Inspection "+
                "JOIN InspectionPlans p ON p.Id=i.Plan JOIN WorkScopes s ON s.Id=p.Scope JOIN MaintenanceTasks t ON t.Method=d.Method "+
                "JOIN Assets a ON a.AssetKey=p.Asset LEFT JOIN MaintenancePlans mp ON mp.Defect=d.Id "+
                "LEFT JOIN WorkOrders w ON w.Plan=mp.Id WHERE "+(byOrder?"w.Id=? AND a.Retired=0":"d.Id=?"),id);

    internal void ProgressWork(Work requested,string action,string actor,string date,string notes=null)
    {
        db.RunInTransaction(()=>ProgressWorkCore(FindMaintenanceWork(requested.Id),requested,action,actor,date,notes,true));
    }

    void ProgressWorkCore(Work w,Work requested,string action,string actor,string date,string notes,bool write)
    {
        ActualDate(date);
        string last=db.ExecuteScalar<string>("SELECT max(Date) FROM AuditLogs WHERE Entity=? AND Action IN ('assign','repair','verify')",requested.Id);
        if(w==null || (last!=null && string.CompareOrdinal(date,last)<0) ||
            string.CompareOrdinal(date,w.Opened??w.Performed)<0 || w.Status!=requested.Status || w.Revision!=requested.Revision)
            throw new InvalidOperationException("Phiếu lỗi, lệch ngày hoặc phiên bản đã thay đổi.");
        RequireRole(actor,w.Section,action=="verify"?"Reviewer":"Operator");
        if(action=="open" && w.Status==null && w.DefectState=="Open")
        {
            if(!write)return;
            string target=DateTime.ParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture).AddDays(30)
                .ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            db.Execute("INSERT INTO MaintenancePlans VALUES(?,?,?)",w.Id,w.Id,target);
            db.Execute("INSERT INTO WorkOrders VALUES(?,?,NULL,'Unassigned',?,0)",w.Id,w.Id,date);
            Audit(actor,w.Id,"open-work","","Unassigned",date);
            return;
        }
        (string old,string next)=action switch {
            "assign"=>("Unassigned","InProgress"),"repair"=>("InProgress","AwaitingReview"),
            "verify"=>("AwaitingReview","Completed"),_=>throw new ArgumentException("Thao tác không hợp lệ.")};
        if(w.Status!=old || action=="repair"&&w.AssignedTo!=actor || action=="verify"&&w.AssignedTo==actor)
            throw new InvalidOperationException("Sai trạng thái, người được giao hoặc người xác nhận.");
        if(action=="repair"&&Version==4&&(string.IsNullOrWhiteSpace(notes)||notes.Length>4000))
            throw new ArgumentException("Cần nhập kết quả sửa chữa.");
        if(!write)return;
        if(db.Execute("UPDATE WorkOrders SET Status=?,AssignedTo=coalesce(?,AssignedTo),Revision=Revision+1 WHERE Id=? AND Revision=?",
            next,action=="assign"?actor:null,w.WorkOrderId,w.Revision)!=1)
            throw new InvalidOperationException("Phiếu đã đổi phiên bản.");
        if(action=="repair")
        {
            string result=Version==4?notes:w.Task;
            db.Execute("INSERT INTO MaintenanceResults VALUES(?,?,?,NULL)",w.WorkOrderId,date,result);
            if(Version==4)db.Execute("INSERT INTO WorkOrderReports VALUES(?,?,?,?)",w.WorkOrderId,result,actor,date);
        }
        if(action=="verify")
        {
            if(db.Execute("UPDATE MaintenanceResults SET VerifiedBy=?,Result=Result||' · '||? WHERE WorkOrder=? AND Performed<=?",
                actor,w.Acceptance,w.WorkOrderId,date)!=1) throw new InvalidOperationException("Chưa có kết quả sửa chữa hợp lệ.");
            db.Execute("UPDATE Defects SET Status='Resolved' WHERE Id=?",w.Id);
            db.Execute("INSERT INTO LifecycleEvents VALUES(?,?,?,'Maintenance',?,'REPAIR')","REPAIR:"+w.Id,w.Asset,date,w.Task);
        }
        Audit(actor,w.Id,action,old,next,date);
    }

    [Preserve] internal sealed class InspectionPlan
    {
        public InspectionPlan(){}
        public string Id {get;set;}
        public string Asset {get;set;}
        public string AssetId {get;set;}
        public string Method {get;set;}
        public string Subject {get;set;}
        public string ValueType {get;set;}
        public string Unit {get;set;}
        public string Section {get;set;}
        public string Commissioned {get;set;}
        public string Operator {get;set;}
        public string Updated {get;set;}
        public string Assessment {get;set;}
        public string Due {get;set;}
    }
    [Preserve] internal sealed class Visit
    {
        public Visit(){}
        public string Id {get;set;}
        public string Performed {get;set;}
        public string Assessment {get;set;}
        public string State {get;set;}
        public int Revision {get;set;}
    }
    [Preserve] internal sealed class Work
    {
        public Work(){}
        public string Id {get;set;}
        public string WorkOrderId {get;set;}
        public string Label {get;set;}
        public string Status {get;set;}
        public string DefectState {get;set;}
        public int? Revision {get;set;}
        public string AssignedTo {get;set;}
        public string Opened {get;set;}
        public string Asset {get;set;}
        public string AssetId {get;set;}
        public string Section {get;set;}
        public string Performed {get;set;}
        public string Task {get;set;}
        public string Acceptance {get;set;}
    }
    [Preserve] internal sealed class NumberRule
    {
        public NumberRule(){}
        public double Minimum {get;set;}
        public double Maximum {get;set;}
        public double Watch {get;set;}
        public double Defect {get;set;}
        public bool Signed {get;set;}
    }
    [Preserve] internal sealed class Reading
    {
        public Reading(){}
        public string Id {get;set;}
        public double? NumericValue {get;set;}
        public int? BoolValue {get;set;}
        public string TextValue {get;set;}
    }
}
