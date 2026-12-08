using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
internal static class InspectionWorkbookProbe
{
    static void Require(bool condition,string label)
    {
        if(!condition)throw new Exception(label);
        Console.WriteLine(label);
    }
    static void Change(string from,string path,params (int Row,int Column,string Value)[] edits)
    {
        File.Copy(from,path);
        using var zip=ZipFile.Open(path,ZipArchiveMode.Update);
        var part=zip.GetEntry("xl/worksheets/sheet1.xml");
        XDocument doc;
        using(var input=part.Open())doc=XDocument.Load(input);
        var ns=doc.Root.Name.Namespace;
        foreach(var edit in edits)
        {
            var row=doc.Descendants(ns+"row").ElementAt(3+edit.Row);
            var cell=row.Elements(ns+"c").ElementAt(edit.Column);
            cell.SetAttributeValue("t","inlineStr");
            cell.ReplaceNodes(new XElement(ns+"is",new XElement(ns+"t",edit.Value)));
        }
        part.Delete();
        using var stream=zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
        doc.Save(stream);
    }
    public static int Main(string[] args)
    {
        System.Text.Encoding.RegisterProvider((System.Text.EncodingProvider)Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages",true).GetProperty("Instance").GetValue(null));
        const string actor="operator";
        string input=Path.Combine(args[1],"KiemTra_Mau.xlsx"), edit=Path.Combine(args[1],"KiemTra_2Dong.xlsx"), invalid=Path.Combine(args[1],"KiemTra_SaiDonVi.xlsx"), conflict=Path.Combine(args[1],"KiemTra_XungDot.xlsx");
        using(var db=new Aim2CandidateRepository(args[0]))
        {
            var asset=db.Resolve("YTHL-D06-TRK-TL-RAI-000020");
            db.ExportInspectionInput(input,asset,actor);
            Require(db.PreviewInspectionInput(input,actor).Count==0,"Blank template produces no events");
            Change(input,edit,(0,4,"2026-11-26"),(0,5,"0.4"),(1,4,"2026-11-27"),(1,5,"0.5"));
            Change(edit,invalid,(1,3,"cm"));
            Change(edit,conflict,(1,5,"0.7"));
            var bad=db.PreviewInspectionInput(invalid,actor);
            Require(bad.Count==2&&bad.Count(r=>r.Error!=null)==1,"Wrong unit recognized with the offending row");
            try { db.ApplyInspectionInput(bad,actor); throw new Exception("Invalid workbook was applied"); }
            catch(InvalidOperationException) { Console.WriteLine("Wrong unit blocks whole apply"); }
            var plan=db.PreviewInspectionInput(edit,actor);
            Require(plan.Count==2&&plan.All(r=>r.Error==null&&!r.Replay),"Two real plans produce two new preview rows");
            Require(db.ApplyInspectionInput(plan,actor)==2,"Two event rows applied");
        }
        using(var db=new Aim2CandidateRepository(args[0]))
        {
            var replay=db.PreviewInspectionInput(edit,actor);
            Require(replay.Count==2&&replay.All(r=>r.Error==null&&r.Replay)&&db.ApplyInspectionInput(replay,actor)==0,"Reopened DB and replay is idempotent");
            var changed=db.PreviewInspectionInput(conflict,actor);
            Require(changed.Count(r=>r.Error!=null)==1,"Same event ID with different result blocked");
            Require(db.PreviewInspectionInput(edit,"reviewer").All(r=>r.Error!=null),"Reviewer cannot import operator inspection result");
        }
        return 0;
    }
}
