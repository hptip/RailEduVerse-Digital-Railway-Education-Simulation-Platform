using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
internal static class MasterWorkbookProbe
{
    public static int Main(string[] args)
    {
        System.Text.Encoding.RegisterProvider((System.Text.EncodingProvider)Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages",true).GetProperty("Instance").GetValue(null));
        const string actor="operator";
        string db=args[0],dir=args[1];
        foreach(string kind in new[]{"TRK/Rail","BRG/IfcPile","TUN/Lining","SBG/SubgradeLayer","OCL/Mast"})
        {
            string prefix=kind.Split('/')[0],report=Path.Combine(dir,prefix+".xlsx"),edited=Path.Combine(dir,prefix+"_Edited.xlsx");
            int expected;
            using(var repo=new Aim2CandidateRepository(db))
            {
                var asset=repo.InformationAssets("",null,kind,0,1).Single();
                int count=repo.ExportWorkbook(report,repo.Resolve(asset.AssetId),"Technical",actor,false);
                File.Copy(report,edited);
                expected=Edit(edited);
                var plan=repo.PreviewWorkbook(edited,actor);
                Check(expected>=3&&plan.Errors.Count==0&&plan.Rows.Count==expected,
                    prefix+" preview: "+expected+" changes in "+count+" assets");
                Check(repo.ApplyWorkbook(plan,actor)==expected,prefix+" apply");
            }
            using(var repo=new Aim2CandidateRepository(db))
            {
                var reopened=repo.PreviewWorkbook(edited,actor);
                Check(reopened.Errors.Count==0&&reopened.Rows.Count==0,prefix+" persisted after database reopen");
                Check(repo.RollbackWorkbook(repo.LastWorkbookImport(actor),actor)==expected,prefix+" undo");
                Check(repo.PreviewWorkbook(edited,actor).Rows.Count==expected,prefix+" restored original values");
            }
        }
        return 0;
    }
    static void Check(bool value,string message)
    {
        if(!value)throw new Exception(message);
        Console.WriteLine(message);
    }
    static int Edit(string target)
    {
        using var zip=ZipFile.Open(target,ZipArchiveMode.Update);
        const string name="xl/worksheets/sheet1.xml";
        var part=zip.GetEntry(name);
        XDocument sheet;
        using(var stream=part.Open())sheet=XDocument.Load(stream);
        var ns=sheet.Root.Name.Namespace;
        int changes=0;
        foreach(var row in sheet.Descendants(ns+"row").Skip(3).Take(3))
            foreach(var cell in row.Elements(ns+"c").Skip(1))
            {
                cell.SetAttributeValue("t","inlineStr");
                cell.ReplaceNodes(new XElement(ns+"is",new XElement(ns+"t","Kiểm thử hồ sơ AIM "+(++changes))));
            }
        part.Delete();
        using(var stream=zip.CreateEntry(name).Open())sheet.Save(stream);
        return changes;
    }
}
