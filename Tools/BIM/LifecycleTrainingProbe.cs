using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;

static class LifecycleTrainingProbe
{
    static void Require(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }

    static string Text(XmlDocument doc,XmlNamespaceManager ns,string cell)=>doc
        .SelectSingleNode($"//x:c[@r='{cell}']/x:is/x:t",ns)?.InnerText;

    static void EditWorkbook(string path,string entryName,Action<XmlDocument,XmlNamespaceManager> edit)
    {
        using var zip=ZipFile.Open(path,ZipArchiveMode.Update);
        var entry=zip.GetEntry(entryName);
        var doc=new XmlDocument { XmlResolver=null };
        using(var input=entry.Open())doc.Load(input);
        var ns=new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("x",doc.DocumentElement.NamespaceURI);
        edit(doc,ns);
        entry.Delete();
        using var output=zip.CreateEntry(entryName).Open();
        doc.Save(output);
    }

    static void AppendRow(XmlDocument doc,XmlNamespaceManager ns,params (string Column,string Text)[] values)
    {
        var sheet=doc.SelectSingleNode("//x:sheetData",ns);
        int next=sheet.ChildNodes.Count+1;
        string uri=doc.DocumentElement.NamespaceURI;
        var row=doc.CreateElement("row",uri);
        row.SetAttribute("r",next.ToString());
        sheet.AppendChild(row);
        foreach(var (column,text) in values)
        {
            var cell=doc.CreateElement("c",uri);
            cell.SetAttribute("r",column+next);
            cell.SetAttribute("t","inlineStr");
            var inline=doc.CreateElement("is",uri);
            var content=doc.CreateElement("t",uri);
            content.InnerText=text;
            inline.AppendChild(content);
            cell.AppendChild(inline);
            row.AppendChild(cell);
        }
    }

    public static void Main(string[] args)
    {
        var provider=Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages",true);
        System.Text.Encoding.RegisterProvider((System.Text.EncodingProvider)provider.GetProperty("Instance").GetValue(null));
        string source=args[0], dir=args[1];
        string copy=Path.Combine(dir,"probe.sqlite");
        if(File.Exists(copy))throw new IOException("Output already exists.");
        File.Copy(source,copy);
        string workbook=Path.Combine(dir,"BIM_Data.xlsx");
        string edited=Path.Combine(dir,"BIM_Data_Edited.xlsx");
        string record, field;
        const string updated="Mô phỏng: kiểm tra lại chất lượng tiếp xúc ở mốc đã định.";
        using(var repo=new Aim2CandidateRepository(copy))
        {
            Require(repo.IsTraining,"Expected a training candidate.");
            var roster=repo.TrainingRepresentatives();
            Require(roster.Count>0&&roster.Select(x=>x.TypeId).Distinct().Count()==roster.Count,"Duplicate type representative.");
            var asset=repo.Resolve(roster.First(x=>x.TypeKey=="TRK/Rail").AssetId);
            var peer=repo.Resolve("YTHL-D06-TRK-TL-RAI-000020");
            Require(peer!=null&&asset.AssetId!=peer.AssetId&&repo.RepresentativeId(peer)==asset.AssetId,"Same-type peer not verified.");
            Require(repo.TrainingFacts(asset).Any(f=>f.FieldKey=="TRAIN.Condition")&&
                    repo.TrainingFacts(peer).All(f=>f.FieldKey!="TRAIN.Condition"),"Private fields leaked to peer.");
            repo.ExportTraining(workbook);
            Require(repo.PreviewTraining(workbook).Count==0,"Unchanged workbook should not alter the database.");
            File.Copy(workbook,edited);
            EditWorkbook(edited,"xl/worksheets/sheet6.xml",(doc,ns)=>{
                var node=doc.SelectSingleNode("//x:c[@r='I4']/x:is/x:t",ns);
                node.InnerText=updated;
                Require(!string.IsNullOrEmpty(Text(doc,ns,"A4")),"Record key was not exported.");
                AppendRow(doc,ns,("B",asset.AssetId),("D","2026-05-01"),
                    ("E","MỚI"),("I","Kiểm tra đầu ray theo kịch bản bổ sung."));
            });
            EditWorkbook(edited,"xl/worksheets/sheet2.xml",(doc,ns)=>{
                var row=doc.SelectNodes("//x:row",ns).Cast<XmlElement>().First(item=>{
                    string number=item.GetAttribute("r");
                    return Text(doc,ns,"H"+number)=="Number"&&Text(doc,ns,"I"+number)=="SIMULATED";
                });
                string number=row.GetAttribute("r");
                var cell=doc.SelectSingleNode($"//x:c[@r='F{number}']/x:v",ns);
                cell.InnerText=(double.Parse(cell.InnerText,System.Globalization.CultureInfo.InvariantCulture)+1)
                    .ToString(System.Globalization.CultureInfo.InvariantCulture);
                AppendRow(doc,ns,("A",asset.AssetId),("C","Riêng mới"),("E","Số vị trí kiểm tra bổ sung"),
                    ("F","2"),("H","Number"),("I","SIMULATED"));
            });
            EditWorkbook(edited,"xl/worksheets/sheet9.xml",(doc,ns)=>{
                var value=doc.SelectSingleNode("//x:row[number(@r)>3]/x:c[starts-with(@r,'D')]/x:is/x:t",ns);
                value.InnerText="Diễn giải thử nghiệm";
            });
            var plan=repo.PreviewTraining(edited);
            Require(plan.Count==5&&plan.Changes.Count==1&&plan.Facts.Count==1&&plan.Codes.Count==1&&plan.NewRecords.Count==1&&plan.NewFacts.Count==1,
                "Lifecycle, technical, code and new record changes expected.");
            record=plan.Changes[0].Record;
            field=plan.Changes[0].Field;
            Require(repo.ApplyTraining(plan)==5,"Apply failed.");
            Require(repo.TrainingFacts(asset).Any(f=>f.Label=="Số vị trí kiểm tra bổ sung"&&
                double.Parse(f.Value,System.Globalization.CultureInfo.InvariantCulture)==2),"New Excel property is missing.");
            Require(repo.RegistryCodes().Any(code=>code.Label=="Diễn giải thử nghiệm"),"Workbook code update was lost.");
            repo.AddTrainingCode("Loại cấu kiện","","TRAIN-QA","Mã nghiệm thu thử");
            Require(repo.RegistryCodes().Any(code=>code.Code=="TRAIN-QA"),"New exercise code was not persisted.");
            try {repo.PreviewTraining(edited);throw new InvalidOperationException("Stale workbook accepted.");}
            catch(InvalidDataException) {}
            repo.AddTrainingFact(asset,true,"Điều kiện kiểm tra mẫu","Number","mm","2.5");
            Require(repo.TrainingFacts(peer).Any(f=>f.Label=="Điều kiện kiểm tra mẫu"&&f.Value=="2.5"),"Type change failed to reach peer.");
            var other=repo.Resolve(roster.First(x=>x.TypeKey!="TRK/Rail").AssetId);
            Require(repo.TrainingFacts(other).All(f=>f.Label!="Điều kiện kiểm tra mẫu"),"Type change leaked to another type.");
            var custom=repo.TrainingFacts(asset).Single(f=>f.Label=="Điều kiện kiểm tra mẫu");
            repo.EditTrainingFact(asset,custom,"3.5");
            Require(repo.TrainingFacts(peer).Any(f=>f.FieldKey==custom.FieldKey&&f.Value=="3.5"),"Type edit did not propagate.");
            custom=repo.TrainingFacts(asset).Single(f=>f.FieldKey==custom.FieldKey);
            repo.RetireTrainingFact(asset,custom);
            Require(repo.TrainingFacts(peer).All(f=>f.FieldKey!=custom.FieldKey),"Retired field still visible.");
            repo.AddTrainingRecord(asset,"Operation","2026-04-01","Quan sát lại phần đầu thanh ray ở mốc mô phỏng.");
            Require(repo.TrainingLifecycle("Operation",asset.AssetKey).Select(r=>r.RecordId).Distinct().Count()==3,"Added lifecycle records missing.");
            var current=repo.TrainingFacts(asset).Single(f=>f.FieldKey=="TRAIN.Condition");
            repo.EditTrainingFact(asset,current,"Theo dõi bổ sung trong kịch bản");
            Require(repo.TrainingFacts(peer).All(f=>f.FieldKey!="TRAIN.Condition"),"Instance change leaked to peer.");
            var fresh=Path.Combine(dir,"Fresh.xlsx");
            repo.ExportTraining(fresh);
            var rollback=repo.PreviewTraining(fresh);
            Require(rollback.Count==0,"New export did not roundtrip.");
            rollback.Changes.Add((record,field,updated,"Must roll back"));
            rollback.Changes.Add(("missing","missing","missing","Must fail"));
            try {repo.ApplyTraining(rollback);throw new Exception("Failed transaction was committed.");}
            catch(InvalidOperationException) {}
            Require(repo.PreviewTraining(fresh).Count==0,"Revision or staged data persisted after failed transaction.");
        }
        using(var reopened=new Aim2CandidateRepository(copy))
        {
            Require(reopened.TrainingLifecycle("Operation").Any(r=>r.RecordId==record&&r.FieldKey==field&&r.Value==updated),
                "Workbook change did not persist after reopening SQLite.");
        }
        using(var audit=new SQLite.SQLiteConnection(copy,SQLite.SQLiteOpenFlags.ReadOnly))
        {
            audit.Execute("ATTACH DATABASE ? AS baseline",Path.GetFullPath(source));
            foreach(var table in new[]{"Assets","AssetAlias","AssetCoverage","AssetTypeAssignments","ModelBinding","GeometryMeasurements"})
            {
                Require(audit.ExecuteScalar<int>($"SELECT count(*) FROM (SELECT * FROM main.{table} EXCEPT SELECT * FROM baseline.{table})")==0 &&
                    audit.ExecuteScalar<int>($"SELECT count(*) FROM (SELECT * FROM baseline.{table} EXCEPT SELECT * FROM main.{table})")==0,
                    "Registry changed after edits: "+table);
            }
            Require(audit.ExecuteScalar<string>("PRAGMA integrity_check")=="ok","Edited copy failed SQLite integrity.");
            Require(audit.ExecuteScalar<int>("SELECT count(*) FROM pragma_foreign_key_check")==0,"Edited copy has invalid foreign keys.");
        }
        Console.WriteLine("PASS: Workbook export/import/reopen, stale version, type-instance isolation, retire, multiple lifecycle records, transaction rollback and registry checks.");
    }
}

