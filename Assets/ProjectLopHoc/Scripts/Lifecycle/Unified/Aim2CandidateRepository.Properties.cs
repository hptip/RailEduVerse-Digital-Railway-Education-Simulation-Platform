using System;
using System.Collections.Generic;
using System.Globalization;

internal sealed partial class Aim2CandidateRepository
{
    internal List<WorkbookField> EditableFields(Asset asset,bool retired=false)=>db.Query<WorkbookField>(
        "SELECT d.PropertyKey,d.Label,d.Unit,d.ValueType,d.Stage,d.Revision FROM WorkbookFieldRules p "+
        "JOIN PropertyDefinitions d USING(PropertyKey) JOIN Assets a ON a.TypeKey=p.TypeKey "+
        "WHERE a.AssetKey=? AND d.Retired=? ORDER BY d.Label",asset.AssetKey,retired?1:0);

    internal string FieldImpact(WorkbookField field)
    {
        int assets=db.ExecuteScalar<int>("SELECT count(*) FROM Assets a JOIN WorkbookFieldRules p ON p.TypeKey=a.TypeKey WHERE p.PropertyKey=?",field.PropertyKey);
        int values=db.ExecuteScalar<int>("SELECT count(*) FROM PropertyValues WHERE PropertyKey=?",field.PropertyKey);
        return $"{assets:N0} tài sản cùng loại · {values:N0} giá trị riêng đã lưu.";
    }

    internal void UpdateField(Asset asset,WorkbookField field,string action,string actor,string label=null,string kind=null,string unit=null)
    {
        if(Version!=4)throw new InvalidOperationException("Cần v4.");
        if((action=="add"||action=="rename") && (string.IsNullOrWhiteSpace(label)||label.Length>120||label.StartsWith("=")))
            throw new ArgumentException("Tên thuộc tính không hợp lệ.");
        db.RunInTransaction(()=>{
            RequireRole(actor,"D00","Publisher");
            string code=db.ExecuteScalar<string>("SELECT TypeKey FROM Assets WHERE AssetKey=?",asset.AssetKey);
            string id=field?.PropertyKey;
            if(action=="add")
            {
                if(kind!="Text"&&kind!="Number"&&kind!="Boolean"&&kind!="Date")throw new ArgumentException("Kiểu không hỗ trợ.");
                if(unit!=null&&unit.Length>24)throw new ArgumentException("Đơn vị quá dài.");
                id="USR-"+Guid.NewGuid().ToString("N");
                db.Execute("INSERT INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit) VALUES(?,?,'Technical',?,?)",id,label,kind,unit);
                db.Execute("INSERT INTO PropertyEditPolicy VALUES(?,'INSTANCE')",id);
                db.Execute("INSERT INTO WorkbookFieldRules VALUES(?,?,?,0)",id,code,unit);
                db.Execute("INSERT INTO ClassPropertyRules VALUES(?,?)",code,id);
                db.Execute("INSERT INTO PropertySources VALUES(?,'Nhập liệu đào tạo','Cấu kiện')",id);
            }
            else
            {
                if(field==null||db.ExecuteScalar<int>("SELECT count(*) FROM WorkbookFieldRules WHERE PropertyKey=?",id)!=1)
                    throw new InvalidOperationException("Trường đang được bảo vệ.");
                int changed=action switch {
                    "rename"=>db.Execute("UPDATE PropertyDefinitions SET Label=?,Revision=Revision+1 WHERE PropertyKey=? AND Revision=?",label,id,field.Revision),
                    "retire"=>db.Execute("UPDATE PropertyDefinitions SET Retired=1,Revision=Revision+1 WHERE PropertyKey=? AND Revision=?",id,field.Revision),
                    "restore"=>db.Execute("UPDATE PropertyDefinitions SET Retired=0,Revision=Revision+1 WHERE PropertyKey=? AND Revision=?",id,field.Revision),
                    _=>throw new ArgumentException("Thao tác chưa hỗ trợ.")
                };
                if(changed!=1)throw new InvalidOperationException("Định nghĩa đã thay đổi.");
            }
            Audit(actor,id,"field-"+action,"","",AsOf);
        });
    }

    internal Cell ReadEditable(Asset a,WorkbookField field)=>CurrentCell(a.AssetKey,field.PropertyKey);

    internal void SaveEditable(Asset a,WorkbookField field,Cell expected,string text,string actor)
        => SaveEditable(a,field,expected,ParseEditable(field,text),actor);

    internal Cell ParseEditable(WorkbookField field,string text)
    {
        object input=text;
        if(text!="?"&&field.ValueType=="Number")
        {
            if(!double.TryParse(text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double n))
                throw new ArgumentException("Cần nhập số theo đơn vị đã cho.");
            input=n;
        }
        if(text!="?"&&field.ValueType=="Boolean")
            input=text=="1"?true:text=="0"?false:throw new ArgumentException("Dùng 1 cho Có, 0 cho Không.");
        return ParseValue(input,field.ValueType);
    }

    internal void SaveEditableBatch(WorkbookField field,IEnumerable<(Asset asset,Cell expected)> rows,Cell next,string actor)
    {
        db.RunInTransaction(()=>{
            foreach(var row in rows)
                SaveEditable(row.asset,field,row.expected,next,actor);
        });
    }

    void SaveEditable(Asset a,WorkbookField field,Cell expected,Cell next,string actor)
    {
        db.RunInTransaction(()=>{
            RequireRole(actor,a.Section,"Operator");
            if(db.ExecuteScalar<int>("SELECT count(*) FROM WorkbookFieldRules p JOIN PropertyDefinitions d USING(PropertyKey) "+
                "JOIN Assets a ON a.TypeKey=p.TypeKey WHERE p.PropertyKey=? AND a.AssetKey=? AND d.Retired=0 AND d.Revision=?",
                field.PropertyKey,a.AssetKey,field.Revision)!=1)
                throw new InvalidOperationException("Trường đã đổi hoặc không cho sửa.");
            var now=CurrentCell(a.AssetKey,field.PropertyKey);
            if(now.Revision!=expected.Revision||!SameValue(now,expected,field.ValueType))
                throw new InvalidOperationException("Giá trị đã đổi. Hãy tải lại hồ sơ.");
            WriteWorkbookCell(a.AssetKey,field.PropertyKey,field.ValueType,next.State,next.Json);
            Audit(actor,a.AssetId+":"+field.PropertyKey,"property",now.State,next.State,AsOf);
        });
    }
}
