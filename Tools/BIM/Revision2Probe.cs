using System;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Xml;
using SQLite;

internal static class Revision2Probe
{
    static void Assert(bool value,string reason){if(!value)throw new InvalidOperationException(reason);}
    static void Reject(Action action,string label){
        try{action();}
        catch(Exception e) when(e is ArgumentException || e is InvalidDataException || e is InvalidOperationException || e is FileNotFoundException){return;}
        throw new Exception(label+" accepted invalid input");
    }

    static void CaptionWorkbook(string path,string caption)
    {
        using var zip=ZipFile.Open(path,ZipArchiveMode.Update);
        var entry=zip.GetEntry("xl/worksheets/sheet10.xml");
        var xml=new XmlDocument{XmlResolver=null};
        using(var input=entry.Open())xml.Load(input);
        var ns=new XmlNamespaceManager(xml.NameTable);
        ns.AddNamespace("s",xml.DocumentElement.NamespaceURI);
        var cell=xml.SelectSingleNode("//s:c[@r='J4']/s:is/s:t",ns);
        cell.InnerText=caption;
        entry.Delete();
        using var output=zip.CreateEntry("xl/worksheets/sheet10.xml").Open();
        xml.Save(output);
    }

    internal static void Main(string[] args)
    {
        var provider=Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages",true);
        System.Text.Encoding.RegisterProvider((System.Text.EncodingProvider)provider.GetProperty("Instance").GetValue(null));
        string dbPath=args[0], dir=args[1];
        byte[] image=File.ReadAllBytes(args[2]), second=File.ReadAllBytes(args[3]);
        if(args.Length>4&&args[4]=="seed")
        {
            using var seed=new Aim2CandidateRepository(dbPath);
            var rep=seed.TrainingRepresentatives().First(x=>x.TypeKey=="TRK/Rail");
            var info=Aim2CandidateRepository.TrainingImageHeader(image);
            if(seed.TrainingMedia("Asset",rep.AssetId).Count==0)
            {
                string id=seed.AddTrainingMedia(image,info.width,info.height,"Viewer thanh ray.png","Ảnh mô hình","MODEL_RENDER",
                    "Game View Unity của ứng viên trước; ảnh mô hình, chưa xác minh hiện trường.",null,"Asset",rep.AssetId,"Tổng thể");
                seed.LinkTrainingMedia(id,"Type",rep.TypeId,"Tham khảo mẫu");
                seed.LinkTrainingMedia(id,"Section",rep.Section,"Minh họa đoạn");
            }
            seed.ExportTraining(Path.Combine(dir,"BIM_Data.xlsx"));
            using var manifest=new StreamWriter(Path.Combine(dir,"Media_Manifest.csv"),false,new System.Text.UTF8Encoding(true));
            manifest.WriteLine("MediaID,TargetKind,TargetKey,RelativePath,Source,Role,SHA256,Bytes,Width,Height,Caption");
            foreach(var m in seed.TrainingMedia())
                manifest.WriteLine(Csv(m.MediaId,m.TargetKind,m.TargetKey,m.RelativePath,m.Source,m.Role,m.Hash,m.SizeBytes.ToString(),
                    m.Width.ToString(),m.Height.ToString(),m.Description));
            return;
        }

        Directory.CreateDirectory(dir);
        string db=Path.Combine(dir,"PracticeProbe.sqlite");
        File.Copy(dbPath,db);
        foreach(var png in Directory.GetFiles(Path.Combine(Path.GetDirectoryName(dbPath),"BIM_Media","Originals")))
        {
            string store=Path.Combine(dir,"BIM_Media","Originals");
            Directory.CreateDirectory(store);File.Copy(png,Path.Combine(store,Path.GetFileName(png)));
        }
        var header=Aim2CandidateRepository.TrainingImageHeader(second);
        string selected="YTHL-D06-TRK-TL-RAI-000020", practiceId;
        string before,after;
        using(var repo=new Aim2CandidateRepository(db))
        {
            Assert(repo.HasTrainingMedia,"Revision 2 schema not active");
            string imported=Path.Combine(dir,"BIM_Data_Edited_Compatible.xlsx");
            File.Copy(Path.Combine(Path.GetDirectoryName(dbPath),"BIM_Data.xlsx"),imported);
            CaptionWorkbook(imported,"Chú thích thử từ workbook bàn giao");
            var compatible=repo.PreviewTraining(imported);
            Assert(compatible.Count==1&&repo.ApplyTraining(compatible)==1,"Handoff workbook not compatible with its candidate");
            var rep=repo.TrainingRepresentatives().First(x=>x.TypeKey=="TRK/Rail");
            var peer=repo.Resolve(selected);
            Assert(peer!=null&&repo.RepresentativeId(peer)==rep.AssetId&&selected!=rep.AssetId,"Test occurrence is not an independent non-representative");
            using(var sql=new SQLiteConnection(db,SQLiteOpenFlags.ReadOnly))
            {
                var peers=sql.Query<SectionPeer>(@"SELECT min(a.AssetId) AssetId,a.Section FROM Assets a
JOIN AssetTypeAssignments x USING(AssetKey)
WHERE x.AssetTypeKey=?
GROUP BY a.Section ORDER BY a.Section","RV2-3DFACF0AE3D62861");
                Assert(peers.Count>=3,"Expected the same authored contact clamp in at least three sections");
                var first=repo.Resolve(peers[0].AssetId);
                repo.AddTrainingFact(first,true,"Giá trị mẫu thử xuyên đoạn","Number","mm","12");
                foreach(var mapped in peers)
                    Assert(repo.TrainingFacts(repo.Resolve(mapped.AssetId)).Any(f=>f.Label=="Giá trị mẫu thử xuyên đoạn"),"Common property not shared across sections");
                Assert(repo.TrainingFacts(peer).All(f=>f.Label!="Giá trị mẫu thử xuyên đoạn"),"Common property leaked to another type");
            }
            var baseline=repo.TrainingMedia("Asset",rep.AssetId).Single();
            var projectMedia=repo.TrainingMedia("Section",rep.Section).Single();
            Assert(projectMedia.MediaId==baseline.MediaId&&repo.TrainingMedia("Type",rep.TypeId).Single().MediaId==baseline.MediaId,"Shared image duplicated or mislinked");

            repo.UnlinkTrainingMedia(projectMedia);
            Assert(repo.ReadTrainingMedia(baseline).SequenceEqual(image),"Unlink removed shared content");
            Reject(()=>repo.LinkTrainingMedia(baseline.MediaId,"Asset","fake","Invalid"),"target");
            baseline.RelativePath="../escape.png";
            Reject(()=>repo.ReadTrainingMedia(baseline),"traversal");
            var intact=repo.TrainingMedia("Asset",rep.AssetId).Single();
            string path=Path.Combine(dir,"BIM_Media",intact.RelativePath);
            File.Move(path,path+".miss");
            Reject(()=>repo.ReadTrainingMedia(intact),"missing file");
            File.Move(path+".miss",path);
            var damaged=(byte[])image.Clone();damaged[damaged.Length-20]^=8;
            File.WriteAllBytes(path,damaged);
            Reject(()=>repo.ReadTrainingMedia(intact),"hash mismatch");
            File.WriteAllBytes(path,image);
            Reject(()=>Aim2CandidateRepository.TrainingImageHeader(new byte[32]),"image signature");

            // Existing Unity screenshots are test fixtures only. A changed PNG metadata chunk provides a distinct valid fixture.
            string note="Fixture integration test; không phải ảnh trước/sau của bảo trì thực tế.";
            before=repo.AddTrainingMedia(second,header.width,header.height,"Mock before.png","Minh chứng kiểm thử","VR_EVIDENCE",note,
                "2026-12-08","Asset",selected,"Ảnh thử trước");
            var fixture=File.ReadAllBytes(args[4]);
            var size=Aim2CandidateRepository.TrainingImageHeader(fixture);
            after=repo.AddTrainingMedia(fixture,size.width,size.height,"Mock after.png","Minh chứng kiểm thử","VR_EVIDENCE",note,
                "2026-12-08","Asset",selected,"Ảnh thử sau");
            string Save(string session)=>repo.SaveTrainingPractice(session,selected,"RAIL-QA","QA",
                "2026-12-08","Mốc kiểm tra","Mô phỏng sứt cạnh","Ghi quan sát thử","Mô phỏng xử lý bề mặt",
                "Đối chiếu tình trạng trong kịch bản",before,after).MaintenanceRecord;
            practiceId=Save("REV2-QA-1");
            Assert(practiceId==Save("REV2-QA-1"),"Retry did not retain record ID");
            Assert(practiceId!=Save("REV2-QA-2"),"A second session reused the first record");
            Assert(repo.TrainingMedia("LifecycleRecord",practiceId).Count==2,"Before/after evidence missing");
            Assert(repo.TrainingLifecycle("Maintenance",peer.AssetKey).Count==8,"Two practice outcomes not visible via lifecycle repository");
            Assert(repo.TrainingLifecycle("Maintenance",rep.AssetKey).All(row=>!row.RecordId.StartsWith("PRACTICE:")),"Practice leaked to representative");
            using(var baselineDb=new SQLiteConnection(dbPath,SQLiteOpenFlags.ReadOnly))
            {
                string original=baselineDb.ExecuteScalar<string>("SELECT Value FROM TrainingRecordValues v JOIN TrainingRecords r USING(RecordId) WHERE r.AssetKey=? AND r.Stage='Maintenance' ORDER BY FieldKey LIMIT 1",rep.AssetKey);
                Assert(repo.TrainingLifecycle("Maintenance",rep.AssetKey).Any(row=>row.Value==original),"Training baseline changed");
            }

            var workbook=Path.Combine(dir,"BIM_Data.xlsx");repo.ExportTraining(workbook);
            Assert(repo.PreviewTraining(workbook).Count==0,"Revision 2 workbook does not roundtrip");
            string edited=Path.Combine(dir,"BIM_Data_Edited.xlsx");File.Copy(workbook,edited);
            CaptionWorkbook(edited,"Mô tả đã cập nhật qua Excel");
            var edits=repo.PreviewTraining(edited);
            Assert(edits.MediaCaptions.Count==1&&repo.ApplyTraining(edits)==1,"Media caption failed Excel apply");
            Reject(()=>repo.PreviewTraining(edited),"stale spreadsheet");
        }
        string moved=dir+"-relocated";
        Directory.Move(dir,moved);
        using(var reopened=new Aim2CandidateRepository(Path.Combine(moved,Path.GetFileName(db))))
        {
            Assert(reopened.TrainingTargetExists("SimulationSession","REV2-QA-1"),"Session did not reopen");
            Assert(reopened.TrainingMedia("LifecycleRecord",practiceId).All(entry=>reopened.ReadTrainingMedia(entry).Length>0),"Evidence lost after moving storage");
            Assert(reopened.TrainingMedia().Any(entry=>entry.Description=="Mô tả đã cập nhật qua Excel"),"Caption not persisted");
        }
        using(var sql=new SQLiteConnection(Path.Combine(moved,Path.GetFileName(db)),SQLiteOpenFlags.ReadOnly)){
            Assert(sql.ExecuteScalar<string>("PRAGMA integrity_check")=="ok"&&sql.ExecuteScalar<int>("SELECT count(*) FROM pragma_foreign_key_check")==0,"Invalid database after import");
            using var rows=new StreamWriter(Path.Combine(moved,"After_Import.csv"),false,new System.Text.UTF8Encoding(true));
            rows.WriteLine("RecordId,FieldKey,BeforeValue,AfterValue,ChangedAt");
            foreach(var row in sql.Query<HistoryRow>("SELECT RecordId,FieldKey,BeforeValue,AfterValue,ChangedAt FROM TrainingHistory ORDER BY Id"))
                rows.WriteLine(Csv(row.RecordId,row.FieldKey,row.BeforeValue,row.AfterValue,row.ChangedAt));
        }
        Console.WriteLine("PASS: shared image, validation, unlink, two sessions, retry, non-representative binding, Excel caption, stale revisions and portable reopen.");
    }
    sealed class SectionPeer {public string AssetId{get;set;}public string Section{get;set;}}
    sealed class HistoryRow {
        public string RecordId{get;set;} public string FieldKey{get;set;} public string BeforeValue{get;set;}
        public string AfterValue{get;set;} public string ChangedAt{get;set;}
    }
    static string Csv(params string[] row)=>string.Join(",",row.Select(v=>"\""+(v??"").Replace("\"","\"\"")+"\""));
}
