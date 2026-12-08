using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
internal static class MaintenanceWorkbookProbe
{
    static void Check(bool value,string text)
    {
        if(!value)throw new Exception(text);
        Console.WriteLine(text);
    }
    static void Edit(string template,string file,params (int,int,string)[] edits)
    {
        File.Copy(template,file);
        using var zip=ZipFile.Open(file,ZipArchiveMode.Update);
        const string name="xl/worksheets/sheet1.xml";
        var item=zip.GetEntry(name);XDocument doc;
        using(var input=item.Open())doc=XDocument.Load(input);
        var ns=doc.Root.Name.Namespace;
        foreach(var (row,column,value) in edits)
        {
            var cell=doc.Descendants(ns+"row").ElementAt(row+3).Elements(ns+"c").ElementAt(column);
            cell.SetAttributeValue("t","inlineStr");
            cell.ReplaceNodes(new XElement(ns+"is",new XElement(ns+"t",value)));
        }
        item.Delete();
        using var output=zip.CreateEntry(name).Open();doc.Save(output);
    }
    public static int Main(string[] args)
    {
        System.Text.Encoding.RegisterProvider((System.Text.EncodingProvider)Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages",true).GetProperty("Instance").GetValue(null));
        const string actor="operator", date="2026-11-29";
        string template=Path.Combine(args[1],"BaoTri_Mau.xlsx"),valid=Path.Combine(args[1],"BaoTri_2Dong.xlsx"),wrong=Path.Combine(args[1],"BaoTri_SaiPhienBan.xlsx"),stale=Path.Combine(args[1],"BaoTri_XungDot.xlsx");
        using(var repo=new Aim2CandidateRepository(args[0]))
        {
            repo.ExportMaintenanceInput(template,new Aim2CandidateRepository.DataViewSpec("",null,null,null),null,actor);
            Check(repo.PreviewMaintenanceInput(template,actor).Count==0,"Blank template preserves existing reports");
            Edit(template,valid,(0,3,date),(0,4,"Đã kiểm tra và vệ sinh cụm thứ nhất"),(1,3,date),(1,4,"Đã siết liên kết cụm thứ hai"));
            Edit(valid,wrong,(1,2,"999"));
            var wrongRows=repo.PreviewMaintenanceInput(wrong,actor);
            Check(wrongRows.Count(r=>r.Error!=null)==1,"Stale work revision rejected before apply");
            Check(repo.PreviewMaintenanceInput(valid,"reviewer").All(r=>r.Error!=null),"Reviewer cannot submit operator repair");
            var plan=repo.PreviewMaintenanceInput(valid,actor);
            Check(plan.Count==2&&plan.All(r=>r.Error==null&&!r.Replay),"Two assigned repairs staged");
            Check(repo.ApplyMaintenanceInput(plan,actor)==2,"Two repairs submitted as one transaction");
            Edit(template,stale,(2,3,date),(2,4,"Kết quả thứ ba"),(3,3,date),(3,4,"Phiếu thay đổi sau xem trước"));
            var stalePlan=repo.PreviewMaintenanceInput(stale,actor);
            Check(stalePlan.Count==2&&stalePlan.All(r=>r.Error==null),"Two remaining repairs staged");
            var pending=stalePlan[1];
            var asset=repo.Resolve(pending.Asset);
            var work=repo.WorkItems(asset).Single(w=>w.Id==pending.WorkId);
            repo.ProgressWork(work,"repair",actor,date,"Kết quả ghi riêng trước khi áp dụng");
            try { repo.ApplyMaintenanceInput(stalePlan,actor); throw new Exception("Concurrent change was overwritten"); }
            catch(InvalidOperationException) { Console.WriteLine("Concurrent repair blocks stale apply"); }
            Check(repo.PreviewMaintenanceInput(stale,actor)[0].Error==null&&!repo.PreviewMaintenanceInput(stale,actor)[0].Replay,"First row rolled back after second-row conflict");
        }
        using(var repo=new Aim2CandidateRepository(args[0]))
        {
            var rows=repo.PreviewMaintenanceInput(valid,actor);
            Check(rows.Count==2&&rows.All(r=>r.Replay)&&repo.ApplyMaintenanceInput(rows,actor)==0,"Reopen and replay create no duplicates");
        }
        return 0;
    }
}
