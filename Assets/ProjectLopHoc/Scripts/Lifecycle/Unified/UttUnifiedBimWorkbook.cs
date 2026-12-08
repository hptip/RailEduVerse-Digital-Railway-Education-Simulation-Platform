using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using ExcelDataReader;

internal sealed class UttBimDiff
{
    internal UttBimEdit Edit;
    internal string AssetId, AssetName, Sheet, Field, Stage, Before, Current, After, Reason, Kind;
    internal bool Included = true;
}

internal sealed class UttBimImport
{
    internal readonly List<UttBimDiff> Rows = new();
    internal readonly List<UttBimHistory> History = new();
    internal readonly Dictionary<string, UttBimDefinition> Definitions = new(StringComparer.Ordinal);
    internal string ExportId;
    internal int Revision;
    internal bool HasErrors => Rows.Any(x => x.Kind == "Lỗi" || x.Kind == "Xung đột" && x.Included);
    internal void Apply(UttUnifiedBimStore db)
    {
        if (HasErrors) throw new InvalidOperationException("Cần xử lý lỗi hoặc bỏ chọn xung đột trước khi nhập.");
        var selected=Rows.Where(r=>r.Included).ToArray();
        var eventIds=selected.Where(r=>r.Sheet=="NhatKy").Select(r=>r.Field).ToHashSet(StringComparer.Ordinal);
        db.Apply(Revision,"Excel",ExportId,selected.Where(r=>r.Edit!=null).Select(r=>r.Edit).ToArray(),
            Definitions.Values.ToArray(),History.Where(e=>eventIds.Contains(e.EventID)).ToArray());
    }
}

internal static class UttUnifiedBimWorkbook
{
    const string Kind = "YTHL-AIM-1";
    const string Namespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    const string AssetPrefix = "TS_";
    static readonly string[] IdentityKeys = { "AssetID", UttUnifiedBimStore.TitleField, "ParentID", "Section" };
    static readonly string[] IdentityLabels = { "Mã tài sản", "Tên tài sản", "Mã cha", "Đoạn quản lý" };
    static readonly string[] HistoryKeys = { "EventID","AssetID","Stage","EventType","DateISO","Description","Result","Document","Notes" };
    static readonly string[] HistoryLabels = { "Mã sự kiện","Mã tài sản","Giai đoạn","Loại sự kiện","Ngày","Nội dung","Kết quả","Tài liệu","Ghi chú" };
    static readonly string[] IdentityLabelsHistory = { "EventID", "AssetID" };

    sealed class Sheet
    {
        internal string Name;
        internal string[] Keys, Labels;
        internal Func<IEnumerable<string[]>> Rows;
        internal bool Protected;
        internal bool Hidden;
        internal string Type;
        internal Func<string[],int,string> CellType;
        internal int EditableColumn = -1;
        internal Func<string[],int,bool> EditableCell;
        internal bool HideInternalColumns;
    }

    internal static void WriteTraining(string path,
        IEnumerable<(string name,string[] columns,string[][] rows)> data,int revision,string registry,bool media=false,bool final=false)
    {
        var sheets=data.Select(tab=>new Sheet {
            Name=tab.name, Keys=tab.columns, Labels=tab.columns, Rows=()=>tab.rows, Protected=!media,HideInternalColumns=media,
            EditableColumn=Array.IndexOf(tab.columns,"Mã hồ sơ")>=0?Array.IndexOf(tab.columns,"Giá trị"):-1,
            EditableCell=(row,column)=>tab.name=="02_ThongSo"&&tab.columns[column]=="Giá trị"&&row[8]=="SIMULATED"||
                tab.name=="09_DanhMucMa"&&tab.columns[column]=="Tên tiếng Việt"||
                tab.name=="10_HinhAnh"&&tab.columns[column]=="Mô tả",
            CellType=(row,column)=>tab.columns[column]=="Ngày"||tab.columns[column]=="Ngày chụp"?"Date":tab.columns[column]=="Số lượng cùng mẫu"?"Number":
                tab.columns[column]=="Giá trị"&&tab.name=="02_ThongSo"?row[7]:
                final&&tab.columns[column]=="Giá trị"&&tab.columns[0]=="Mã hồ sơ"?Aim2CandidateRepository.TrainingRecordValueType(row[6]):null
        }).ToList();
        sheets.Add(new Sheet{Name="_BIM",Hidden=true,Keys=new[]{"Phiên bản","Revision","Registry"},
            Labels=new[]{"Phiên bản","Revision","Registry"},Rows=()=>new[]{new[]{final?"3":media?"2":"1",revision.ToString(),registry}}});
        string pending=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            foreach(var _ in Write(pending,sheets,new Dictionary<string,UttBimDefinition>(),null)) {}
            if(File.Exists(path))File.Replace(pending,path,null);
            else File.Move(pending,path);
        }
        finally { if(File.Exists(pending))File.Delete(pending); }
    }

    internal static void WriteAim2(string path,string[] keys,string[] labels,
        Func<IEnumerable<string[]>> rows,Dictionary<string,UttBimDefinition> defs,
        string snapshot,string registry,string sheetName="Cấu kiện",string[] codeColumns=null,
        Func<IEnumerable<string[]>> codeRows=null)
    {
        var data=new Sheet {Name=sheetName,Keys=keys,Labels=labels,Rows=rows,Type="AIM2"};
        var sheets=new List<Sheet>{data};
        if(codeRows!=null)
            sheets.Add(new Sheet{Name="06_DanhMucMa",Keys=codeColumns,Labels=codeColumns,Rows=codeRows,Type="AIM2"});
        if(snapshot!=null)
            sheets.Add(new Sheet{Name="_AIM4",Hidden=true,Keys=new[]{"Snapshot","Registry"},
                Labels=new[]{"Snapshot","Registry"},Rows=()=>new[]{new[]{snapshot,registry}}});
        foreach(var _ in Write(path,sheets,defs,null)) {}
    }

    static string SheetName(string type, string typeCode) => AssetPrefix + type.Split('/')[0] + "_" + typeCode;

    internal static string Export(UttUnifiedBimStore db,string path,Func<bool> cancel=null)
    {
        var exportId=Guid.NewGuid().ToString("N");
        foreach(var _ in ExportSteps(db,path,exportId,cancel)) {}
        return exportId;
    }

    internal static IEnumerable<string> ExportSteps(UttUnifiedBimStore db,string path,string exportId,Func<bool> cancel)
    {
        var pendingPath=path+"."+exportId+".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        bool transaction=false;
        try
        {
            db.Db.BeginTransaction();
            transaction=true;
            var revision=db.Revision;
            db.Db.Execute("INSERT INTO ExportSnapshots VALUES(?,?,?,?)",exportId,revision,db.RegistryHash,DateTime.UtcNow.ToString("O"));
            // Applicable absent values are Unknown. Snapshot explicit values and the independently editable name.
            db.Db.Execute(@"INSERT INTO ExportSnapshotCells
 SELECT ?,AssetKey,FieldKey,State,CASE WHEN NumberValue IS NOT NULL THEN CAST(NumberValue AS TEXT)
 WHEN BoolValue IS NOT NULL THEN CASE BoolValue WHEN 1 THEN 'TRUE' ELSE 'FALSE' END ELSE TextValue END
 FROM AssetValues",exportId);
            db.Db.Execute("INSERT INTO ExportSnapshotCells SELECT ?,AssetKey,?,2,DisplayName FROM Assets WHERE Retired=0",
                exportId,UttUnifiedBimStore.TitleField);
            var sheets=Sheets(db,exportId,revision);
            foreach(var progress in Write(pendingPath,sheets,db.Definitions,cancel))yield return progress;
            if(cancel?.Invoke()==true)throw new OperationCanceledException();
            db.Db.Commit();
            transaction=false;
            if (File.Exists(path)) File.Replace(pendingPath,path,null);
            else File.Move(pendingPath,path);
        }
        finally
        {
            if(transaction)db.Db.Rollback();
            if(File.Exists(pendingPath))File.Delete(pendingPath);
        }
    }

    static List<Sheet> Sheets(UttUnifiedBimStore db,string exportId,int revision)
    {
        var groups=db.Assets.GroupBy(a=>a.TypeKey).OrderBy(g=>g.Key,StringComparer.Ordinal).ToArray();
        var sheetByType=groups.ToDictionary(g=>g.Key,g=>SheetName(g.Key,g.First().TypeCode),StringComparer.Ordinal);
        if (sheetByType.Values.Distinct(StringComparer.Ordinal).Count()!=groups.Length) throw new InvalidOperationException("Mã bảng tài sản trùng.");
        var sheets=new List<Sheet>
        {
            new() { Name="00_HuongDan", Keys=new[]{"Topic","Instructions"}, Labels=new[]{"Chủ đề","Hướng dẫn"},
                Rows=()=> new[] {
                    new[]{"Tìm tài sản","Lọc 01_DanhMuc theo đoạn và loại, rồi mở sheet tương ứng."},
                    new[]{"Nhập số","Dùng đơn vị trên tiêu đề, hoặc giá trị typed từ Excel."},
                    new[]{"Ô dữ liệu","? là chưa có dữ liệu. Trống là không áp dụng. Bỏ hàng/cột/sheet sẽ giữ dữ liệu hiện có."},
                    new[]{"Định danh","Giữ ID, mã cha, mã đoạn và dòng mã cột ẩn. Mỗi thuộc tính chỉ chỉnh trong sheet loại."},
                    new[]{"Thuộc tính mới","Tên cột riêng mặc định là Văn bản trong Thông số. Ví dụ dạng có nhóm và kiểu: Thiết kế | Bề dày lớp phủ | Số | mm."},
                    new[]{"Nhật ký","Thêm hàng ở NhatKy, để mã sự kiện trống khi tạo mới. Dùng ngày YYYY-MM-DD."},
                    new[]{"Trả workbook","Lưu XLSX với nguyên metadata xuất. Preview trước khi xác nhận."},
                }},
            new() { Name="01_DanhMuc", Keys=new[]{"AssetID","DisplayName","ParentID","Section","Type","Sheet"},
                Labels=new[]{"Mã tài sản","Tên tài sản","Mã cha","Đoạn","Loại","Sheet nhập liệu"}, Protected=true,
                Rows=()=>db.Assets.Select(a=>new[]{a.AssetId,a.DisplayName,ParentId(db,a),a.Section,a.TypeKey,sheetByType[a.TypeKey]}) },
            new() { Name="02_MaPhanLoai", Keys=new[]{"Type","Code","Sheet"}, Labels=new[]{"Loại","Mã loại","Sheet"},
                Rows=()=>groups.Select(g=>new[]{g.Key,g.First().TypeCode,sheetByType[g.Key]}) },
        };
        foreach (var group in groups)
        {
            var type=group.Key;
            var columns=db.DefaultFields(type).Concat(db.Db.QueryScalars<string>(
                "SELECT DISTINCT v.FieldKey FROM AssetValues v JOIN Assets a USING(AssetKey) WHERE a.TypeKey=?",type))
                .Distinct(StringComparer.Ordinal).OrderBy(f=>Array.IndexOf(UttUnifiedBimStore.Stages,db.Definitions[f].Stage))
                .ThenBy(f=>f,StringComparer.Ordinal).ToArray();
            var name=sheetByType[type];
            foreach(var key in IdentityKeys.Concat(columns))
                db.Db.Execute("INSERT INTO ExportSnapshotColumns VALUES(?,?,?)",exportId,name,key);
            sheets.Add(new Sheet { Name=name,Type=type,Protected=true,Keys=IdentityKeys.Concat(columns).ToArray(),
                Labels=IdentityLabels.Concat(columns.Select(f=>Label(db.Definitions[f]))).ToArray(),
                Rows=()=>TypeRows(db,group,columns) });
        }
        sheets.Add(new Sheet { Name="NhatKy",Keys=HistoryKeys,Labels=HistoryLabels,Protected=true,
            Rows=()=>db.Db.DeferredQuery<UttBimHistory>("SELECT * FROM AssetHistory ORDER BY DateISO,EventID")
                .Select(e=>new[]{e.EventID,db.ByKey[e.AssetKey].AssetId,e.Stage,e.EventType,e.DateISO,e.Description,e.Result,e.Document,e.Notes}) });
        sheets.Add(new Sheet { Name="TuDienThuocTinh", Keys=new[]{"FieldKey","Label","Stage","Type","Unit","Meaning"},
            Labels=new[]{"Mã thuộc tính","Tên","Giai đoạn","Kiểu","Đơn vị","Ý nghĩa"}, Protected=true,
            Rows=()=>db.Definitions.Values.OrderBy(f=>f.FieldKey,StringComparer.Ordinal).Select(f=>new[]{f.FieldKey,f.Label,f.Stage,f.ValueType,f.Unit,f.Meaning}) });
        sheets.Add(new Sheet { Name="99_Metadata",Keys=new[]{"Key","Value"},Labels=new[]{"Khóa","Giá trị"},Protected=true,
            Rows=()=>new[]{new[]{"WorkbookKind",Kind},new[]{"ExportId",exportId},new[]{"RegistryHash",db.RegistryHash},
                new[]{"ExportRevision",revision.ToString(CultureInfo.InvariantCulture)}} });
        return sheets;
    }

    static IEnumerable<string[]> TypeRows(UttUnifiedBimStore db,IEnumerable<UttBimAsset> assets,string[] fields)
    {
        foreach(var a in assets)
        {
            var values=db.Values(a);
            yield return new[]{a.AssetId,a.DisplayName,ParentId(db,a),a.Section}.Concat(fields.Select(f=>values.TryGetValue(f,out var v)?v.Excel:"")).ToArray();
        }
    }

    static string ParentId(UttUnifiedBimStore db,UttBimAsset a) => a.ParentKey == null ? "" : db.ByKey[a.ParentKey].AssetId;
    static string Label(UttBimDefinition f)=>f.Label+(string.IsNullOrEmpty(f.Unit)?"": " ("+f.Unit+")");
    static string GroupLabel(string stage) => stage=="Technical"?"Thông số":RailwayBimStages.All.FirstOrDefault(s=>s.key==stage)?.name??"Nhận dạng";

    static IEnumerable<string> Write(string path,List<Sheet> sheets,Dictionary<string,UttBimDefinition> defs,Func<bool> cancel)
    {
        using var fs=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        using var zip=new ZipArchive(fs,ZipArchiveMode.Create);
        void Entry(string name,Action<XmlWriter> run)
        {
            using var target=zip.CreateEntry(name,CompressionLevel.Fastest).Open();
            using var x=XmlWriter.Create(target,new XmlWriterSettings{Encoding=new UTF8Encoding(false),CheckCharacters=true});
            x.WriteStartDocument();
            run(x);
            x.WriteEndDocument();
        }
        Entry("[Content_Types].xml",x=>{
            x.WriteStartElement("Types","http://schemas.openxmlformats.org/package/2006/content-types");
            Element(x,"Default",("Extension","rels"),("ContentType","application/vnd.openxmlformats-package.relationships+xml"));
            Element(x,"Default",("Extension","xml"),("ContentType","application/xml"));
            void Part(string part,string type)=>Element(x,"Override",("PartName",part),("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml."+type+"+xml"));
            Part("/xl/workbook.xml","sheet.main"); Part("/xl/styles.xml","styles");
            for(int i=1;i<=sheets.Count;i++)Part($"/xl/worksheets/sheet{i}.xml","worksheet");
            x.WriteEndElement();
        });
        void Relations(string path,IEnumerable<(string,string,string)> entries)=>Entry(path,x=>{
            x.WriteStartElement("Relationships","http://schemas.openxmlformats.org/package/2006/relationships");
            foreach(var (id,type,target) in entries)Element(x,"Relationship",("Id",id),("Type",Rel+"/"+type),("Target",target));
            x.WriteEndElement();
        });
        Relations("_rels/.rels",new[]{("rId1","officeDocument","xl/workbook.xml")});
        Relations("xl/_rels/workbook.xml.rels",sheets.Select((_,i)=>($"rId{i+1}","worksheet",$"worksheets/sheet{i+1}.xml"))
            .Append(("styles","styles","styles.xml")));
        Entry("xl/styles.xml",Styles);
        Entry("xl/workbook.xml",x=>{
            x.WriteStartElement("workbook",Namespace);x.WriteAttributeString("xmlns","r",null,Rel);x.WriteStartElement("sheets");
            for(int i=0;i<sheets.Count;i++){
                x.WriteStartElement("sheet");
                x.WriteAttributeString("name",sheets[i].Name);x.WriteAttributeString("sheetId",(i+1).ToString());
                if(sheets[i].Hidden)x.WriteAttributeString("state","veryHidden");
                x.WriteAttributeString("r","id",Rel,$"rId{i+1}");x.WriteEndElement();
            }x.WriteEndElement();x.WriteEndElement();
        });
        var links=sheets.Where(s=>s.Type!=null).Select(s=>s.Name).ToArray();
        for(int i=0;i<sheets.Count;i++)
        {
            var sheet=sheets[i];
            using var target=zip.CreateEntry($"xl/worksheets/sheet{i+1}.xml",CompressionLevel.Fastest).Open();
            using var x=XmlWriter.Create(target,new XmlWriterSettings{Encoding=new UTF8Encoding(false),CheckCharacters=true});
            x.WriteStartDocument();
            foreach(int count in WriteSheet(x,sheet,defs,links,cancel))
                yield return $"Xuất {i+1}/{sheets.Count} · {sheet.Name} · {count:N0} hàng";
            x.WriteEndDocument();
        }
    }

    static void Styles(XmlWriter x)
    {
        x.WriteStartElement("styleSheet",Namespace);
        x.WriteStartElement("fonts");x.WriteAttributeString("count","1");x.WriteStartElement("font");Element(x,"sz",("val","11"));Element(x,"name",("val","Calibri"));x.WriteEndElement();x.WriteEndElement();
        x.WriteStartElement("fills");x.WriteAttributeString("count","2");
        foreach(var pattern in new[]{"none","gray125"}){x.WriteStartElement("fill");Element(x,"patternFill",("patternType",pattern));x.WriteEndElement();}
        x.WriteEndElement();
        x.WriteStartElement("borders");x.WriteAttributeString("count","1");x.WriteStartElement("border");x.WriteEndElement();x.WriteEndElement();
        x.WriteStartElement("cellStyleXfs");x.WriteAttributeString("count","1");Element(x,"xf",("numFmtId","0"),("fontId","0"),("fillId","0"),("borderId","0"));x.WriteEndElement();
        x.WriteStartElement("cellXfs");x.WriteAttributeString("count","4");
        for(int i=0;i<4;i++){
            x.WriteStartElement("xf");x.WriteAttributeString("numFmtId",i>=2?"14":"0");
            foreach(var id in new[]{"fontId","fillId","borderId","xfId"})x.WriteAttributeString(id,"0");
            if(i>=2)x.WriteAttributeString("applyNumberFormat","1");
            if(i%2==1){x.WriteAttributeString("applyProtection","1");Element(x,"protection",("locked","0"));}
            x.WriteEndElement();
        }
        x.WriteEndElement();
        x.WriteStartElement("cellStyles");x.WriteAttributeString("count","1");Element(x,"cellStyle",("name","Normal"),("xfId","0"),("builtinId","0"));x.WriteEndElement();
        x.WriteStartElement("dxfs");x.WriteAttributeString("count","1");x.WriteStartElement("dxf");x.WriteStartElement("fill");x.WriteStartElement("patternFill");x.WriteAttributeString("patternType","solid");Element(x,"fgColor",("rgb","FFFFE5AA"));x.WriteEndElement();x.WriteEndElement();x.WriteEndElement();x.WriteEndElement();
        x.WriteEndElement();
    }

    static IEnumerable<int> WriteSheet(XmlWriter x,Sheet s,Dictionary<string,UttBimDefinition> defs,string[] links,Func<bool> cancel)
    {
        x.WriteStartElement("worksheet",Namespace);
        x.WriteStartElement("sheetViews");x.WriteStartElement("sheetView");x.WriteAttributeString("workbookViewId","0");
        Element(x,"pane",("xSplit","1"),("ySplit","3"),("topLeftCell","B4"),("activePane","bottomRight"),("state","frozen"));
        x.WriteEndElement();x.WriteEndElement();
        x.WriteStartElement("cols");
        bool historySheet=s.Name=="NhatKy";
        for(int col=0;col<s.Keys.Length;col++){
            var index=(col+1).ToString();
            x.WriteStartElement("col");x.WriteAttributeString("min",index);x.WriteAttributeString("max",index);
            x.WriteAttributeString("width",col==0?"34":col==1?"46":"28");x.WriteAttributeString("customWidth","1");
            if(s.HideInternalColumns&&(s.Keys[col]=="Mã mẫu"||s.Keys[col]=="Mã thuộc tính"||s.Keys[col]=="Mã nội dung"))
                x.WriteAttributeString("hidden","1");
            if(s.Type!=null&&col>=4)x.WriteAttributeString("outlineLevel","1");
            if(historySheet&&col>0)x.WriteAttributeString("style","1");
            x.WriteEndElement();
        }
        if(s.Type!=null)
            Element(x,"col",("min",(s.Keys.Length+1).ToString()),("max",(s.Keys.Length+3).ToString()),
                ("width","31"),("style","1"),("customWidth","1"));
        x.WriteEndElement();x.WriteStartElement("sheetData");
        int n=0;
        void Row(string[] values,bool hidden=false){
            n++;
            if(n%256==0&&cancel?.Invoke()==true)throw new OperationCanceledException();
            x.WriteStartElement("row");x.WriteAttributeString("r",n.ToString());if(hidden)x.WriteAttributeString("hidden","1");
            for(int col=0;col<values.Length;col++){
                var value=values[col]??"";
                if(value.Length==0&&n>3&&s.Type==null)continue;
                var key=s.Keys[col];
                var field=defs.TryGetValue(key,out var d)?d:null;
                var valueType=n>3?s.CellType?.Invoke(values,col)??field?.ValueType:null;
                bool isDate=valueType=="Date"&&DateTime.TryParseExact(value,"yyyy-MM-dd",
                    CultureInfo.InvariantCulture,DateTimeStyles.None,out _);
                bool unlocked=n>3&&(s.Type!=null&&(key==UttUnifiedBimStore.TitleField||field?.ReadOnly==0)
                    ||s.Name=="NhatKy"&&!IdentityLabelsHistory.Contains(key)||col==s.EditableColumn||s.EditableCell?.Invoke(values,col)==true);
                x.WriteStartElement("c");x.WriteAttributeString("r",Address(col+1,n));
                if(isDate)x.WriteAttributeString("s",unlocked?"3":"2");
                else if(unlocked)x.WriteAttributeString("s","1");
                else if(historySheet&&col>0)x.WriteAttributeString("s","0");
                if(isDate)x.WriteElementString("v",DateTime.ParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture).ToOADate().ToString(CultureInfo.InvariantCulture));
                else if(valueType=="Number"&&value!=""&&value!="?")x.WriteElementString("v",value);
                else if(valueType=="Boolean"&&(value=="TRUE"||value=="FALSE")){
                    x.WriteAttributeString("t","b");x.WriteElementString("v",value=="TRUE"?"1":"0");
                }
                else {
                    x.WriteAttributeString("t","inlineStr");x.WriteStartElement("is");x.WriteStartElement("t");
                    x.WriteAttributeString("xml","space",null,"preserve");x.WriteString(value);x.WriteEndElement();x.WriteEndElement();
                }
                x.WriteEndElement();
            }
            x.WriteEndElement();
        }
        var groups=s.Keys.Select(k=>s.Type==null?s.Name:defs.TryGetValue(k,out var d)?GroupLabel(d.Stage):"Nhận dạng").ToArray();
        Row(groups);
        Row(s.Keys,true); Row(s.Labels);
        foreach(var row in s.Rows())
        {
            Row(row);
            if(n%128==0)yield return n;
        }
        if(s.Name=="00_HuongDan")foreach(var link in links)Row(new[]{"Mở danh mục",link});
        x.WriteEndElement();
        if(s.Protected)Element(x,"sheetProtection",("sheet","1"),("autoFilter","0"),("sort","0"),
            ("insertColumns","0"),("insertRows",historySheet?"0":"1"));
        if(n>3)Element(x,"autoFilter",("ref","A3:"+Address(s.Keys.Length,n)));
        var merged=new List<string>();
        for(int first=0;first<groups.Length;)
        {
            int next=first+1;
            while(next<groups.Length&&groups[next]==groups[first])next++;
            if(next>first+1)merged.Add(Address(first+1,1)+":"+Address(next,1));
            first=next;
        }
        if(merged.Count>0)
        {
            x.WriteStartElement("mergeCells");x.WriteAttributeString("count",merged.Count.ToString());
            foreach(var range in merged)Element(x,"mergeCell",("ref",range));
            x.WriteEndElement();
        }
        if(s.Type!=null&&n>3&&s.Keys.Length>4){
            x.WriteStartElement("conditionalFormatting");x.WriteAttributeString("sqref","E4:"+Address(s.Keys.Length,n));
            x.WriteStartElement("cfRule");x.WriteAttributeString("type","expression");x.WriteAttributeString("priority","1");x.WriteAttributeString("dxfId","0");
            x.WriteElementString("formula","E4=\"?\"");x.WriteEndElement();x.WriteEndElement();
            var enums=s.Keys.Select((key,i)=>(field:defs.TryGetValue(key,out var d)?d:null,column:i+1))
                .Where(v=>v.field?.ReadOnly==0&&(v.field.ValueType is "Enum" or "Boolean")).ToArray();
            if(enums.Length>0){
                x.WriteStartElement("dataValidations");x.WriteAttributeString("count",enums.Length.ToString());
                foreach(var (field,column) in enums){
                    x.WriteStartElement("dataValidation");x.WriteAttributeString("type","list");x.WriteAttributeString("allowBlank","1");
                    x.WriteAttributeString("showErrorMessage","1");x.WriteAttributeString("sqref",Address(column,4)+":"+Address(column,n));
                    x.WriteElementString("formula1","\""+(field.ValueType=="Boolean"?"TRUE,FALSE":field.Choices.Replace('|',','))+",?\"");
                    x.WriteEndElement();
                }x.WriteEndElement();
            }
        }
        if(s.Name=="00_HuongDan"&&links.Length>0){
            x.WriteStartElement("hyperlinks");
            for(int i=0;i<links.Length;i++)Element(x,"hyperlink",("ref","B"+(n-links.Length+i+1)),("location","'"+links[i]+"'!A1"));
            x.WriteEndElement();
        }
        x.WriteEndElement();
    }

    static void Element(XmlWriter x,string name,params (string Key,string Value)[] attrs)
    {
        x.WriteStartElement(name);
        foreach(var a in attrs)x.WriteAttributeString(a.Key,a.Value);
        x.WriteEndElement();
    }

    static string Address(int column,int row)
    {
        string name="";
        while(column>0){column--;name=(char)('A'+column%26)+name;column/=26;}
        return name+row.ToString(CultureInfo.InvariantCulture);
    }

    [UnityEngine.Scripting.Preserve]
    sealed class SnapshotCell
    {
        public string FieldKey {get;set;}
        public string Value {get;set;}
        public int State {get;set;}
    }

    internal static UttBimImport Preview(UttUnifiedBimStore db,string path,Func<bool> cancel=null)
    {
        var plan=new UttBimImport();
        foreach(var _ in PreviewSteps(db,path,plan,cancel)) {}
        return plan;
    }

    internal static IEnumerable<string> PreviewSteps(UttUnifiedBimStore db,string path,UttBimImport plan,Func<bool> cancel)
    {
        plan.Revision=db.Revision;
        foreach(var progress in CheckPackage(path,cancel))yield return progress;
        using(var stream=File.OpenRead(path))
        using(var reader=ExcelReaderFactory.CreateOpenXmlReader(stream))
        {
            do {
                if(reader.Name!="99_Metadata") continue;
                int n=0;
                var data=new Dictionary<string,string>(StringComparer.Ordinal);
                while(reader.Read())if(++n>3 && reader.FieldCount>=2)data.Add(Cell(reader,0),Cell(reader,1));
                data.TryGetValue("ExportId",out plan.ExportId);
                if(!data.TryGetValue("WorkbookKind",out var kind)||kind!=Kind||
                    !data.TryGetValue("RegistryHash",out var hash)||hash!=db.RegistryHash||
                    db.Db.ExecuteScalar<int>("SELECT count(*) FROM ExportSnapshots WHERE ExportId=? AND RegistryHash=?",plan.ExportId,hash)!=1)
                    throw new InvalidDataException("Workbook thiếu snapshot tương thích. Hãy xuất từ cơ sở dữ liệu này trước.");
                break;
            }while(reader.NextResult());
        }
        if(string.IsNullOrEmpty(plan.ExportId))throw new InvalidDataException("Thiếu metadata của workbook.");
        var allAssets=new HashSet<string>(StringComparer.Ordinal);
        var events=new HashSet<string>(StringComparer.Ordinal);
        var sheets=new HashSet<string>(StringComparer.Ordinal);
        using var input=File.OpenRead(path);
        using var workbook=ExcelReaderFactory.CreateOpenXmlReader(input);
        do {
            if(!sheets.Add(workbook.Name))throw new InvalidDataException("Tên sheet trùng.");
            if(workbook.Name=="NhatKy")
            {
                foreach(int n in ReadEvents(db,plan,workbook,events,cancel))yield return $"Đọc nhật ký · {n:N0} hàng";
                continue;
            }
            if(!workbook.Name.StartsWith(AssetPrefix,StringComparison.Ordinal))continue;
            foreach(int n in ReadType(db,plan,workbook,allAssets,cancel))yield return $"Đối chiếu {workbook.Name} · {n:N0} hàng";
        }while(workbook.NextResult());
        if(plan.Revision!=db.Revision)throw new InvalidOperationException("Hồ sơ đã thay đổi trong khi đọc workbook.");
    }

    static IEnumerable<int> ReadType(UttUnifiedBimStore db,UttBimImport plan,IExcelDataReader reader,HashSet<string> assets,Func<bool> cancel)
    {
        if(!reader.Read()||!reader.Read())throw new InvalidDataException("Thiếu dòng mã thuộc tính.");
        var keys=Enumerable.Range(0,reader.FieldCount).Select(i=>Cell(reader,i)).ToArray();
        if(!reader.Read())throw new InvalidDataException("Thiếu tiêu đề.");
        var labels=Enumerable.Range(0,keys.Length).Select(i=>Cell(reader,i)).ToArray();
        var baseKeys=db.Db.QueryScalars<string>("SELECT FieldKey FROM ExportSnapshotColumns WHERE ExportId=? AND SheetKey=?",plan.ExportId,reader.Name)
            .ToHashSet(StringComparer.Ordinal);
        if(baseKeys.Count==0||!keys.Contains("AssetID"))throw new InvalidDataException("Sheet loại hoặc cột AssetID không hợp lệ: "+reader.Name);
        for(int i=0;i<keys.Length;i++){
            if(keys[i]!=""||labels[i]=="")continue;
            var column=labels[i].Split('|').Select(part=>part.Trim()).ToArray();
            string stage="Technical", label=column[0], kind="Text", unit="";
            if(column.Length>1)
            {
                if(column.Length is <3 or >4)throw new InvalidDataException("Dùng cú pháp Nhóm | Tên thuộc tính | Kiểu | Đơn vị.");
                stage=UttUnifiedBimStore.Stages.FirstOrDefault(s=>string.Equals(GroupLabel(s),column[0],StringComparison.CurrentCultureIgnoreCase))
                    ?? throw new InvalidDataException("Nhóm thuộc tính Excel không hợp lệ: "+column[0]);
                label=column[1];
                kind=column[2] switch
                {
                    "Văn bản" or "Text"=>"Text",
                    "Số" or "Number"=>"Number",
                    "Ngày" or "Date"=>"Date",
                    "Có/Không" or "Boolean"=>"Boolean",
                    _=>throw new InvalidDataException("Kiểu thuộc tính Excel không hợp lệ: "+column[2])
                };
                if(column.Length==4)unit=column[3];
            }
            string unique=stage=="Technical"?label:stage+"|"+label;
            string field="Custom."+Hash(reader.Name+"|"+unique).Substring(0,24);
            var existing=db.Definitions.TryGetValue(field,out var d)?d:null;
            if(existing!=null&&(existing.Label!=label||existing.Stage!=stage||existing.ValueType!=kind||existing.Unit!=unit))
                throw new InvalidDataException("Định nghĩa thuộc tính mới xung đột với cột đã nhập trước đó.");
            if(existing==null&&!plan.Definitions.ContainsKey(field))plan.Definitions.Add(field,new UttBimDefinition
                {FieldKey=field,Stage=stage,Label=label,ValueType=kind,Unit=unit,Choices="",Meaning="Thuộc tính thêm bằng workbook"});
            UttUnifiedBimStore.ValidateDefinition(existing??plan.Definitions[field]);
            labels[i]=unit.Length==0?label:label+" ("+unit+")";
            keys[i]=field;
        }
        if(keys.Where(k=>k!="").GroupBy(k=>k,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new InvalidDataException("Cột trùng FieldKey.");
        int idColumn=Array.IndexOf(keys,"AssetID");
        int number=3;
        while(reader.Read()){
            number++;
            if(number%256==0&&cancel?.Invoke()==true)throw new OperationCanceledException();
            if(number%128==0)yield return number;
            string id=Cell(reader,idColumn);
            if(id.Length==0 && Enumerable.Range(0,keys.Length).All(i=>Cell(reader,i)==""))continue;
            if(!UttUnifiedBimStore.AssetIdPattern.IsMatch(id)||!db.ById.TryGetValue(id,out var asset)||
                !assets.Add(id)||reader.Name!=SheetName(asset.TypeKey,asset.TypeCode)||!db.BoundKeys.Contains(asset.AssetKey)){
                plan.Rows.Add(Error(reader.Name,Address(idColumn+1,number),id,"ID sai, trùng, không tồn tại, sai sheet hoặc thiếu binding."));
                continue;
            }
            var current=db.Values(asset);
            var snapshot=db.Db.Query<SnapshotCell>("SELECT FieldKey,State,Value FROM ExportSnapshotCells WHERE ExportId=? AND AssetKey=?",plan.ExportId,asset.AssetKey)
                .ToDictionary(r=>r.FieldKey,StringComparer.Ordinal);
            var applied=db.DefaultFields(asset.TypeKey).ToHashSet(StringComparer.Ordinal);
            int firstChange=plan.Rows.Count;
            for(int i=0;i<keys.Length;i++)
            {
                string key=keys[i],raw=Cell(reader,i);
                if(key==""||key=="AssetID")continue;
                var address=Address(i+1,number);
                if(key=="ParentID"||key=="Section"){
                    if(raw!=(key=="ParentID"?ParentId(db,asset):asset.Section))
                        plan.Rows.Add(Error(reader.Name,address,id,"Không thể đổi khóa cha hoặc đoạn."));
                    continue;
                }
                try {
                    UttBimDefinition def=null;
                    bool title=key==UttUnifiedBimStore.TitleField;
                    if(!title&&!db.Definitions.TryGetValue(key,out def)&&!plan.Definitions.TryGetValue(key,out def))
                        throw new ArgumentException("Không nhận dạng được mã thuộc tính: "+key);
                    bool exported=baseKeys.Contains(key);
                    if(raw.Length==0&&!exported)continue;
                    var incoming=title ? new UttBimValue(BimValueState.Known,raw) : db.Parse(def,raw,HeaderUnit(def,labels[i]));
                    if(title&&string.IsNullOrWhiteSpace(raw))throw new ArgumentException("Tên tài sản không thể trống.");
                    current.TryGetValue(key,out var now);
                    var original=exported&&snapshot.TryGetValue(key,out var cell)
                        ? (cell.State==2 && def!=null ? db.Parse(def,cell.Value) : new UttBimValue((BimValueState)cell.State,cell.Value))
                        : new UttBimValue(exported&&applied.Contains(key)?BimValueState.Unknown:BimValueState.NotApplicable);
                    if(incoming.Equals(original)||incoming.Equals(now))continue;
                    if(def?.ReadOnly!=0&&def!=null)throw new ArgumentException("Thuộc tính chỉ đọc.");
                    bool conflict=!now.Equals(original);
                    var edit=new UttBimEdit{AssetKey=asset.AssetKey,FieldKey=key,Address=address,Value=incoming};
                    plan.Rows.Add(new UttBimDiff{Edit=edit,AssetId=id,AssetName=asset.DisplayName,Sheet=reader.Name,Field=def?.Label??"Tên tài sản",
                        Stage=def?.Stage??"Identity",Before=original.Excel,Current=now.Excel,After=incoming.Excel,
                        Kind=conflict?"Xung đột":incoming.State==BimValueState.NotApplicable?"Xóa":now.State==BimValueState.NotApplicable?"Thêm":"Sửa",
                        Reason=conflict?"Cả workbook và hồ sơ đã đổi từ lần xuất.":""});
                }
                catch(ArgumentException e){plan.Rows.Add(Error(reader.Name,address,id,e.Message));}
            }
            if(firstChange!=plan.Rows.Count)
            {
                var proposed=new Dictionary<string,UttBimValue>(current,StringComparer.Ordinal);
                for(int i=firstChange;i<plan.Rows.Count;i++)
                    if(plan.Rows[i] is {Kind:not "Xung đột",Edit:not null} row)proposed[row.Edit.FieldKey]=row.Edit.Value;
                try{UttUnifiedBimStore.ValidateRanges(proposed);}
                catch(ArgumentException e){plan.Rows.Add(Error(reader.Name,Address(idColumn+1,number),id,e.Message));}
            }
        }
    }

    static IEnumerable<int> ReadEvents(UttUnifiedBimStore db,UttBimImport plan,IExcelDataReader reader,HashSet<string> ids,Func<bool> cancel)
    {
        if(!reader.Read()||!reader.Read())throw new InvalidDataException("Thiếu tiêu đề nhật ký.");
        var columns=Enumerable.Range(0,reader.FieldCount).Where(i=>Cell(reader,i)!="")
            .ToDictionary(i=>Cell(reader,i),i=>i,StringComparer.Ordinal);
        if(HistoryKeys.Any(k=>!columns.ContainsKey(k)))throw new InvalidDataException("Thiếu cột nhật ký.");
        if(!reader.Read())throw new InvalidDataException("Thiếu tiêu đề nhật ký.");
        int number=3;
        while(reader.Read()){
            number++;
            if(number%256==0&&cancel?.Invoke()==true)throw new OperationCanceledException();
            if(number%128==0)yield return number;
            var values=HistoryKeys.Select(k=>Cell(reader,columns[k])).ToArray();
            if(values.All(v=>v==""))continue;
            string address=Address(columns["EventID"]+1,number);
            try{
                if(!db.ById.TryGetValue(values[1],out var asset))throw new ArgumentException("AssetID nhật ký không hợp lệ.");
                string id=values[0];
                if(id=="")id="EV-"+Hash(plan.ExportId+"|"+string.Concat(values.Select(v=>v.Length+":"+v))).Substring(0,32);
                if(!ids.Add(id))throw new ArgumentException("Sự kiện trùng.");
                var history=new UttBimHistory {EventID=id,AssetKey=asset.AssetKey,Stage=values[2],EventType=values[3],DateISO=values[4],
                    Description=values[5],Result=values[6],Document=values[7],Notes=values[8]};
                db.ValidateHistory(history);
                var saved=db.Db.FindWithQuery<UttBimHistory>("SELECT * FROM AssetHistory WHERE EventID=?",id);
                if(saved!=null){
                    if(saved.AssetKey==asset.AssetKey&&saved.Stage==history.Stage&&saved.EventType==history.EventType&&saved.DateISO==history.DateISO&&
                        saved.Description==history.Description&&saved.Result==history.Result&&saved.Document==history.Document&&saved.Notes==history.Notes)continue;
                    plan.Rows.Add(new UttBimDiff{AssetId=asset.AssetId,AssetName=asset.DisplayName,Sheet=reader.Name,Field=id,Stage=history.Stage,
                        Kind="Xung đột",After=history.Description,Reason="Giữ nguyên sự kiện đã ghi. Thêm hàng mới để ghi bổ sung."});
                    continue;
                }
                if(values[0]!="")throw new ArgumentException("Để mã sự kiện mới trống.");
                plan.History.Add(history);
                plan.Rows.Add(new UttBimDiff{AssetId=asset.AssetId,AssetName=asset.DisplayName,Sheet=reader.Name,Field=id,Stage=history.Stage,Kind="Thêm",After=history.Description});
            }catch(ArgumentException e){plan.Rows.Add(Error(reader.Name,address,values[1],e.Message));}
        }
    }

    static UttBimDiff Error(string sheet,string address,string id,string reason)=>
        new(){AssetId=id,Sheet=sheet,Field=address,Kind="Lỗi",Reason=reason};

    static string Cell(IExcelDataReader reader,int i)
    {
        if(i<0||i>=reader.FieldCount)return "";
        var value=reader.GetValue(i);
        if(value is DateTime date)return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        if(value is bool boolean)return boolean?"TRUE":"FALSE";
        return (Convert.ToString(value,CultureInfo.InvariantCulture)??"").Trim();
    }

    static string HeaderUnit(UttBimDefinition definition,string label)
    {
        if (definition.Unit.Length==0)return "";
        int opening=label.LastIndexOf('(');
        if (opening<0||!label.EndsWith(")",StringComparison.Ordinal))
            throw new ArgumentException("Tiêu đề thiếu đơn vị chuẩn.");
        return label.Substring(opening+1,label.Length-opening-2).Trim();
    }

    static string Hash(string value)
    {
        using var sha=SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","").ToLowerInvariant();
    }

    static IEnumerable<string> CheckPackage(string path,Func<bool> cancel)
    {
        using var source=File.OpenRead(path);
        using var zip=new ZipArchive(source,ZipArchiveMode.Read);
        if(zip.Entries.Any(e=>e.FullName.Contains("vbaProject",StringComparison.OrdinalIgnoreCase)
            ||e.FullName.StartsWith("xl/externalLinks/",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Workbook có macro hoặc liên kết ngoài.");
        foreach(var part in zip.Entries.Where(e=>e.FullName.StartsWith("xl/worksheets/",StringComparison.Ordinal)
                     &&e.FullName.EndsWith(".xml",StringComparison.OrdinalIgnoreCase))){
            using var stream=part.Open();
            using var x=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});
            int count=0;
            while(x.Read()){
                if(x.NodeType!=XmlNodeType.Element||x.LocalName!="c")continue;
                if(++count%4096==0){
                    if(cancel?.Invoke()==true)throw new OperationCanceledException();
                    yield return $"Kiểm tra Excel · {part.Name} · {count:N0} ô";
                }
                var address=x.GetAttribute("r")??"";
                if(x.GetAttribute("t")=="e")throw new InvalidDataException(part.Name+" "+address+": ô Excel có lỗi.");
                if(x.IsEmptyElement)continue;
                using var cell=x.ReadSubtree();
                bool formula=false,cache=false;
                while(cell.Read()){
                    if(cell.NodeType!=XmlNodeType.Element)continue;
                    if(cell.LocalName=="f")formula=true;
                    if(cell.LocalName=="v"&&!cell.IsEmptyElement)cache=cell.ReadElementContentAsString().Length>0;
                }
                if(formula&&!cache)throw new InvalidDataException(part.Name+" "+address+": công thức chưa tính. Dán giá trị trước khi nhập.");
            }
        }
    }
}
