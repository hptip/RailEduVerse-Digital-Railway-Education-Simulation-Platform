using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using SQLite;

internal static class Final106Probe
{
    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static int Main(string[] args)
    {
        try { Run(args); return 0; }
        catch(Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    static void Run(string[] args)
    {
        var provider = Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages", true);
        System.Text.Encoding.RegisterProvider((System.Text.EncodingProvider)provider.GetProperty("Instance").GetValue(null));
        string source = args[0], destination = args[1], scratch = args[2];
        Directory.CreateDirectory(scratch);
        string copy = Path.Combine(scratch, "Roundtrip.sqlite");
        File.Copy(source, copy);
        foreach (var file in Directory.GetFiles(Path.Combine(Path.GetDirectoryName(source), "BIM_Media", "Originals")))
        {
            string originals = Path.Combine(scratch, "BIM_Media", "Originals");
            Directory.CreateDirectory(originals);
            File.Copy(file, Path.Combine(originals, Path.GetFileName(file)));
        }
        const string stage = "Operation";
        string railId, operationId, operationField, practiceRecord;
        using (var repository = new Aim2CandidateRepository(copy))
        {
            Require(repository.IsFinal106, "Wrong dataset");
            var roster = repository.TrainingRepresentatives();
            Require(roster.Count == 106, "Wrong roster count");
            var missing = repository.TrainingCatalog(true);
            Require(missing.Count > 0 && missing.All(item => !roster.Any(rep => rep.AssetKey == item.AssetKey)), "Missing filter overlap");
            Require(repository.TrainingCatalog(false).Count == missing.Count + 106, "All filter does not include the roster");
            Require(repository.TrainingCatalog(false).GroupBy(row=>row.ViewerKey).All(group=>group.Count()==1), "Repeated viewer key");
            var outside=repository.Resolve(missing[0].AssetKey);
            Require(!repository.HasTrainingProfile(outside) && repository.TrainingFacts(outside).Count==0 &&
                repository.TrainingLifecycle(stage,outside.AssetKey).Count==0, "Unlisted asset exposes a profile");
            foreach (var row in roster)
            {
                var asset = repository.Resolve(row.AssetKey);
                var facts = repository.TrainingFacts(asset);
                Require(facts.Any(f => f.GroupName == "Chung") && facts.Any(f => f.GroupName == "Riêng"),
                    row.AssetId+" missing technical group. resolved="+asset.AssetId+" key="+asset.AssetKey+
                    " profile="+repository.HasTrainingProfile(asset)+" groups="+string.Join(",",facts.GroupBy(f=>f.GroupName).Select(g=>g.Key+":"+g.Count())));
                foreach (var name in new[] {"Planning","Design","Construction","Operation","Maintenance","Upgrade"})
                    Require(repository.TrainingLifecycle(name, row.AssetKey).Count >= 6, row.AssetId+" missing "+name);
            }
            var rail = roster.First(row => row.TypeKey == "TRK/Rail");
            railId = rail.AssetId;
            var operation = repository.TrainingLifecycle(stage, rail.AssetKey).First(row => row.Label == "Hao mòn đứng");
            operationId = operation.RecordId;
            operationField = operation.FieldKey;
            string workbook = Path.Combine(scratch, "Edited.xlsx");
            repository.ExportTraining(destination);
            Require(repository.PreviewTraining(destination).Count == 0, "Pristine workbook does not round-trip");
            foreach (var media in repository.TrainingMedia())
                Require(repository.ReadTrainingMedia(media).Length == media.SizeBytes, "Media hash mismatch");
            File.Copy(destination, workbook);
            EditOperation(workbook, operationId, operationField, "bad-value");
            bool rejected = false;
            try { repository.PreviewTraining(workbook); }
            catch (InvalidDataException) { rejected = true; }
            Require(rejected, "Non-numeric measurement was accepted");
            EditOperation(workbook, operationId, operationField, "0.73");
            var changes = repository.PreviewTraining(workbook);
            Require(changes.Count == 1 && repository.ApplyTraining(changes) == 1, "Numeric update failed");
            repository.AddTrainingFact(repository.Resolve(railId), false, "Khoảng cách mốc thử", "Number", "mm", "10.5");
            repository.AddTrainingRecord(repository.Resolve(railId), "Maintenance", "2026-12-01", "Kiểm tra bổ sung tại mốc.");
            string fixturePath="Documentation/BIM_VR_Lifecycle_Revision2/BIM_Media/QA_Fixtures/";
            string AddImage(string file)
            {
                var bytes=File.ReadAllBytes(fixturePath+file);
                var size=Aim2CandidateRepository.TrainingImageHeader(bytes);
                return repository.AddTrainingMedia(bytes,size.width,size.height,file,"Minh chứng kiểm thử","VR_EVIDENCE",
                    "Ảnh fixture để kiểm liên kết.",null,"Asset",railId,"Kiểm thử");
            }
            string before=AddImage("Before_TestFixture.png"), after=AddImage("After_TestFixture.png");
            Aim2CandidateRepository.PracticeResult Save()=>repository.SaveTrainingPractice("FINAL106-QA",railId,
                "RAIL-QA","QA","2026-12-01","Mốc A","Dấu hiệu kiểm thử","Đối chiếu mốc","Vệ sinh điểm kê","Đã kiểm tra",before,after);
            practiceRecord=Save().MaintenanceRecord;
            Require(Save().MaintenanceRecord==practiceRecord, "Practice retry created another record");
        }
        using(var reopened = new Aim2CandidateRepository(copy))
        {
            var rail = reopened.Resolve(railId);
            Require(reopened.TrainingLifecycle(stage,rail.AssetKey).Single(row=>row.FieldKey==operationField).Value=="0.73", "Edit did not persist");
            Require(reopened.TrainingFacts(rail).Any(row=>row.Label=="Khoảng cách mốc thử"), "New technical fact did not persist");
            Require(reopened.TrainingLifecycle("Maintenance",rail.AssetKey).Any(row=>row.Value=="Kiểm tra bổ sung tại mốc."), "New lifecycle record did not persist");
            Require(reopened.TrainingLifecycle("Maintenance",rail.AssetKey).Any(row=>row.RecordId==practiceRecord) &&
                reopened.TrainingMedia("LifecycleRecord",practiceRecord).Count==2,"Practice or before/after evidence did not persist");
            Require(File.Exists(copy+".before.sqlite"), "Import backup was not written");
        }
        using(var db=new SQLiteConnection(copy,SQLiteOpenFlags.ReadOnly))
            Require(db.ExecuteScalar<string>("SELECT typeof(Value) FROM TrainingRecordValues WHERE RecordId=? AND FieldKey=?",operationId,operationField)=="real",
                "Numeric update was stored as text");
        Console.WriteLine("PASS: roster, 8 groups, catalog filters, preserved media, export/import preview, invalid number rejection, transaction, backup and reopen.");
    }

    static void EditOperation(string workbook,string record,string field,string value)
    {
        const string path="xl/worksheets/sheet6.xml";
        using var zip=ZipFile.Open(workbook,ZipArchiveMode.Update);
        var entry=zip.GetEntry(path);
        XDocument doc;
        using(var stream=entry.Open()) doc=XDocument.Load(stream);
        XNamespace ns=doc.Root.Name.Namespace;
        var row=doc.Descendants(ns+"row").Single(element=>
            Cell(element,"A")?.Value==record&&Cell(element,"G")?.Value==field);
        var cell=Cell(row,"I");
        cell.SetAttributeValue("t",null);
        cell.ReplaceNodes(new XElement(ns+"v",value));
        if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out _))
        {
            cell.SetAttributeValue("t","inlineStr");
            cell.ReplaceNodes(new XElement(ns+"is",new XElement(ns+"t",value)));
        }
        entry.Delete();
        using var output=zip.CreateEntry(path).Open();
        doc.Save(output);

        XElement Cell(XElement element,string column)=>element.Elements(ns+"c").FirstOrDefault(c=>
            (string)c.Attribute("r")==column+(string)element.Attribute("r"));
    }
}
