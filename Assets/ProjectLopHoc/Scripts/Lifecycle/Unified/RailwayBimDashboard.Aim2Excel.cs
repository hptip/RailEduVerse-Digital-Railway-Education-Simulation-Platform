using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class RailwayBimDashboard
{
    Aim2CandidateRepository.Asset SelectedAim2Asset(Aim2CandidateRepository repository)=>
        repository.Resolve(controller.GroupSelection?.Key??controller.SelectedBridge?.assetId??controller.SelectedID);

    bool TryAim2Excel(bool importing)
    {
        var store=controller.Aim2Candidate;
        if(store==null && controller.Aim2StartupIssue==null)return false;
        if(store?.Version!=4)
        {
            SetStatus(controller.Aim2StartupIssue??"Excel AIM cần bản thử v4.");
            return true;
        }
        if(store.IsTraining)
        {
            if(!importing)DownloadAim2Excel(store.ExportTraining,"BIM_Data");
            else if(UttWebPresentation.Active&&string.IsNullOrEmpty(NextFilePath))
                UttBrowserWorkbook.PickLarge(this,path=>Run(()=>PreviewTrainingWorkbook(store,path)),SetStatus);
            else
            {
                string path=FilePath(true);
                if(!string.IsNullOrEmpty(path))PreviewTrainingWorkbook(store,path);
            }
            return true;
        }
        if(importing)
        {
            if(UttWebPresentation.Active && string.IsNullOrEmpty(NextFilePath))
                UttBrowserWorkbook.PickLarge(this,path=>Run(()=>PreviewAim2Excel(store,path)),SetStatus);
            else
            {
                string path=FilePath(true);
                if(!string.IsNullOrEmpty(path))PreviewAim2Excel(store,path);
            }
            return true;
        }
        OpenAim2Export(store);
        return true;
    }

    void PreviewTrainingWorkbook(Aim2CandidateRepository store,string path)
    {
        var plan=store.PreviewTraining(path);
        var panel=OpenInformationPanel("Xem trước thay đổi BIM",showCatalog:false);
        DialogText(panel,plan.Count==0?"Workbook không có thay đổi.":
            $"{plan.Count:N0} thay đổi · {plan.NewRecords.Count:N0} bản ghi mới · {plan.NewFacts.Count:N0} thông số mới",.80f,.89f,20);
        var summaries=plan.Facts.Select(change=>
            $"{change.Fact.OwnerName} · {change.Fact.Label}\n{change.Fact.Value} → {change.Value}").Concat(
                plan.Changes.Select(change=>$"{change.Record} · {change.Field}\n{change.Before} → {change.After}"))
            .Concat(plan.Codes.Select(change=>$"{change.Code.Code} · {change.Code.Label} → {change.Value}"))
            .Concat(plan.NewRecords.Select(row=>$"{row.Asset.AssetId} · {row.Date}\n{row.Value}"))
            .Concat(plan.NewFacts.Select(row=>$"{row.Asset.AssetId} · {row.Name}\n{row.Value} {row.Unit}"))
            .Concat(plan.MediaCaptions.Select(row=>$"{row.Item.Name} · Chú thích\n{row.Item.Description} → {row.Value}")).ToArray();
        ScrollInformation(panel,.17f,.76f,6,summaries.Length,(row,index)=>{
            InformationCell(row,summaries[index],
                .04f,.96f,.04f,1,16,false).richText=false;
        });
        var apply=AttributeButton(panel,"Xác nhận",.04f,.45f,()=>{
            int count=store.ApplyTraining(plan);
            ReturnFromInformationDialog();
            FinishAim2Write($"Đã cập nhật {count} nội dung BIM.");
            RefreshInfo();
        },.04f,.14f);
        apply.interactable=plan.Count>0 && (Application.platform!=RuntimePlatform.WebGLPlayer || Application.isEditor);
        AttributeButton(panel,"Đóng",.72f,.96f,ReturnFromInformationDialog,.04f,.14f);
    }

    void OpenAim2Export(Aim2CandidateRepository store)
    {
        string actor=Aim2Actor;
        var available=store.WorkbookSections(actor);
        var typeOptions=store.WorkbookTypes();
        var typeNames=typeOptions.ToDictionary(option=>option.Key,option=>option.Label,StringComparer.Ordinal);
        var sections=new HashSet<string>(available.Select(item=>item.Key),StringComparer.Ordinal);
        var stages=new HashSet<string>(StringComparer.Ordinal){"Technical"};
        string type=null,model=null,typeLabel="Tất cả",modelLabel="Tất cả";
        string[] stageKeys=new[]{"Technical"}.Concat(RailwayBimStages.All.Select(s=>s.key)).ToArray();
        string[] stageLabels=new[]{"Thông số"}.Concat(RailwayBimStages.All.Select(s=>s.name)).ToArray();
        ShowExport();

        void ShowExport()
        {
            var panel=OpenInformationPanel("Xuất Excel",showCatalog:false);
            AttributeButton(panel,"Danh mục toàn tuyến · chỉ đọc",.04f,.96f,
                ()=>DownloadAim2Excel(store.ExportRegistry,"AIM4_DanhMuc"),.77f,.85f);
            if(available.Count>0)
            {
                var sectionRow=DialogText(panel,"Chọn đoạn được phép nhập liệu",.69f,.76f,16);
                sectionRow.raycastTarget=false;
                for(int i=0;i<available.Count;i++)
                {
                    var option=available[i];
                    float left=.04f+i*.92f/available.Count;
                    float right=.04f+(i+1)*.92f/available.Count-.008f;
                    var chip=AttributeButton(panel,option.Label,left,right,()=>{
                        if(!sections.Add(option.Key))sections.Remove(option.Key);
                        ShowExport();
                    },.63f,.70f);
                    StyleInformationButton(chip,sections.Contains(option.Key));
                }
                AttributeButton(panel,"Loại · "+typeLabel,.04f,.49f,()=>Pick("Chọn loại tài sản",typeOptions,(key,label)=>{
                    type=key;typeLabel=label;model=null;modelLabel="Tất cả";
                }),.52f,.61f);
                var modelButton=AttributeButton(panel,"Mẫu · "+modelLabel,.51f,.96f,()=>Pick("Chọn mẫu cấu kiện",store.WorkbookModels(type),(key,label)=>{
                    model=key;modelLabel=label;
                }),.52f,.61f);
                modelButton.interactable=type!=null;
                for(int i=0;i<stageKeys.Length;i++)
                {
                    string key=stageKeys[i];
                    float top=i<4?.48f:.39f;
                    float left=.04f+(i%4)*.23f;
                    var chip=AttributeButton(panel,stageLabels[i],left,left+.22f,()=>{
                        if(!stages.Add(key))stages.Remove(key);
                        ShowExport();
                    },top-.08f,top);
                    StyleInformationButton(chip,stages.Contains(key));
                }
                AttributeButton(panel,"Chọn tất cả nhóm",.04f,.48f,()=>{stages.UnionWith(stageKeys);ShowExport();},.20f,.29f);
                var preview=AttributeButton(panel,"Xem trước",.51f,.96f,ShowPlan,.20f,.29f);
                preview.interactable=sections.Count>0&&stages.Count>0;
            }
            if(store.LastWorkbookImport(actor)!=null)
                AttributeButton(panel,"Hoàn tác lần nhập",.04f,.53f,()=>ConfirmAim2Rollback(store),.04f,.15f);
            AttributeButton(panel,"Đóng",.76f,.96f,ReturnFromInformationDialog,.04f,.15f);
        }

        void Pick(string title,List<Aim2CandidateRepository.ExportOption> options,Action<string,string> select)
        {
            var panel=OpenInformationPanel(title,showCatalog:false);
            var search=DialogInput(panel,"Tìm theo tên",.75f);
            AttributeButton(panel,"Tất cả",.04f,.96f,()=>{select(null,"Tất cả");ShowExport();},.65f,.73f);
            var list=new InformationScroll(panel,.15f,.63f,6);
            var buttons=new Button[list.Slots];
            var entries=new Aim2CandidateRepository.ExportOption[list.Slots];
            for(int i=0;i<buttons.Length;i++)
            {
                int slot=i;
                buttons[i]=AttributeButton(list.Row(i),"",.04f,.96f,()=>{
                    var option=entries[slot];
                    select(option.Key,option.Label);
                    ShowExport();
                },.08f,1);
            }
            AttributeButton(panel,"Quay lại",.69f,.96f,ShowExport,.04f,.13f);
            search.onValueChanged.AddListener(_=>Draw());
            Draw();

            void Draw()
            {
                var matching=options.Where(option=>option.Label.IndexOf(search.text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();
                list.Set(matching.Length,(slot,index)=>{
                    var option=entries[slot]=matching[index];
                    SetAttributeButton(buttons[slot],option.Label);
                },reset:true);
            }
        }

        void ShowPlan()
        {
            var parts=store.PlanWorkbooks(actor,sections.ToArray(),type,model,stages.ToArray());
            var includedStages=parts.SelectMany(part=>part.Fields.Select(field=>field.Stage)).ToHashSet(StringComparer.Ordinal);
            ShowParts();

            void ShowParts(float offset=0)
            {
                var panel=OpenInformationPanel("Xem trước hồ sơ nhập liệu",showCatalog:false);
                var stageText=string.Join(", ",stageLabels.Where((label,i)=>includedStages.Contains(stageKeys[i])));
                var missing=stageLabels.Where((label,i)=>stages.Contains(stageKeys[i])&&!includedStages.Contains(stageKeys[i])).ToArray();
                var total=parts.Where(p=>!p.RepeatsAssets).Sum(p=>p.AssetCount);
                DialogText(panel,$"{total:N0} tài sản · {parts.Count:N0} tệp\n"+
                    (stageText.Length==0?"":"Có cột: "+stageText+"\n")+
                    (missing.Length==0?"":"Chưa có cột nhập liệu: "+string.Join(", ",missing)),.68f,.86f,15);
                InformationScroll partList=null;
                partList=ScrollInformation(panel,.13f,.675f,6,parts.Count,(row,index)=>{
                    var part=parts[index];
                    InformationCell(row,$"{index+1}. Đoạn {part.Section} · {typeNames[part.Type]}\n{part.AssetCount} tài sản · {part.Fields.Count} thuộc tính",
                        .04f,.74f,.05f,1,15,false);
                    AttributeButton(row,"Cột",.76f,.96f,()=>ShowColumns(part,partList.Offset),.08f,1);
                });
                partList.Restore(offset);
                if(parts.Count==0)DialogText(panel,"Phạm vi này chưa có trường nhập liệu phù hợp.",.46f,.67f,16);
                AttributeButton(panel,"Quay lại",.72f,.96f,ShowExport,.03f,.11f);
                var download=AttributeButton(panel,parts.Count>1?"Xuất các phần (.zip)":"Xuất workbook (.xlsx)",.04f,.69f,()=>{
                    if(parts.Count==1)DownloadAim2Excel(path=>store.WriteWorkbookPart(path,parts[0],actor),"AIM4_HoSo");
                    else DownloadAim2Bundle(store,parts,actor);
                },.03f,.11f);
                download.interactable=parts.Count>0;
            }

            void ShowColumns(Aim2CandidateRepository.WorkbookPart part,float offset)
            {
                var panel=OpenInformationPanel("Các cột trong workbook",showCatalog:false);
                InformationCell(panel,"Mã tài sản · khóa liên kết",.04f,.96f,.81f,.89f,17,true);
                ScrollInformation(panel,.16f,.80f,9,part.Fields.Count,(row,index)=>{
                    var field=part.Fields[index];
                    InformationCell(row,stageLabels[Array.IndexOf(stageKeys,field.Stage)]+" · "+field.Caption,
                        .04f,.96f,.05f,1,17,false).richText=false;
                });
                AttributeButton(panel,"Quay lại",.69f,.96f,()=>ShowParts(offset),.04f,.13f);
            }
        }
    }

    void DownloadAim2Bundle(Aim2CandidateRepository store,List<Aim2CandidateRepository.WorkbookPart> parts,string actor)
    {
        bool browser=UttWebPresentation.Active&&string.IsNullOrEmpty(NextFilePath);
        string path=browser?Path.Combine(Application.temporaryCachePath,Guid.NewGuid().ToString("N")+".zip"):
            !string.IsNullOrEmpty(NextFilePath)?FilePath(false):
            SFB.StandaloneFileBrowser.SaveFilePanel("Xuất bộ hồ sơ","","AIM4_HoSo",new[]{new SFB.ExtensionFilter("Gói ZIP","zip")});
        if(string.IsNullOrEmpty(path))return;
        if(File.Exists(path))throw new IOException("Hãy chọn tên tệp mới.");
        string work=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        string workbook=work+".xlsx";
        var manifest=new List<string>{"Tệp\tPhạm vi\tLoại\tSố tài sản\tSố thuộc tính"};
        try
        {
            using(var archive=new ZipArchive(File.Create(work),ZipArchiveMode.Create))
            {
                for(int i=0;i<parts.Count;i++)
                {
                    string name=$"AIM4_Phan_{i+1:D3}.xlsx";
                    var part=parts[i];
                    try
                    {
                        int count=store.WriteWorkbookPart(workbook,part,actor);
                        var entry=archive.CreateEntry(name,System.IO.Compression.CompressionLevel.NoCompression);
                        using var source=File.OpenRead(workbook);
                        using var target=entry.Open();
                        source.CopyTo(target);
                        manifest.Add($"{name}\t{part.Scope}\t{part.Type}\t{count}\t{part.Fields.Count}");
                    }
                    finally { if(File.Exists(workbook))File.Delete(workbook); }
                }
                using var listing=new StreamWriter(archive.CreateEntry("Danh_sach_phan.tsv").Open(),new System.Text.UTF8Encoding(true));
                foreach(string line in manifest)listing.WriteLine(line);
            }
            File.Move(work,path);
            if(browser)UttBrowserWorkbook.DownloadLargeFile("AIM4_HoSo.zip",path);
            ReturnFromInformationDialog();
            FinishAim2Write($"Đã xuất {parts.Count} workbook.");
        }
        finally
        {
            if(File.Exists(work))File.Delete(work);
            if(browser&&File.Exists(path))File.Delete(path);
        }
    }

    void DownloadAim2Excel(Action<string> export,string stem,bool keepPanel=false)
    {
        string path;
        bool browser=UttWebPresentation.Active&&string.IsNullOrEmpty(NextFilePath);
        if(browser) path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid().ToString("N")+".xlsx");
        else path=FilePath(false);
        if(string.IsNullOrEmpty(path))return;
        try
        {
            export(path);
            if(browser)UttBrowserWorkbook.DownloadLargeFile(stem+".xlsx",path);
            if(!keepPanel)ReturnFromInformationDialog();
            FinishAim2Write("Đã xuất "+stem+".xlsx.");
        }
        finally { if(browser&&File.Exists(path))File.Delete(path); }
    }

    void PreviewAim2Excel(Aim2CandidateRepository store,string path)
    {
        Aim2CandidateRepository.WorkbookPlan plan;
        try
        {
            plan=store.PreviewWorkbook(path,Aim2Actor);
        }
        catch(Exception error) when(error is InvalidDataException || error is InvalidOperationException ||
            error is IOException || error is FormatException)
        {
            var errorPanel=OpenInformationPanel("Không thể xem trước workbook",showCatalog:false);
            var message=DialogText(errorPanel,error.Message,.34f,.82f,20);
            message.richText=false;
            AttributeButton(errorPanel,"Chọn tệp khác",.04f,.48f,()=>TryAim2Excel(true),.07f,.17f);
            AttributeButton(errorPanel,"Quay lại",.53f,.96f,ReturnFromInformationDialog,.07f,.17f);
            return;
        }
        if(plan.Errors.Count==0 && plan.ColumnMappings.Count>0)ShowColumnMappings();
        else ShowAim2ImportPlan(store,plan);

        void ShowColumnMappings()
        {
            var panel=OpenInformationPanel("Xác nhận cột đã đổi tên",showCatalog:false);
            DialogText(panel,$"{plan.ColumnMappings.Count} cột · Excel → Thuộc tính trong hồ sơ",.78f,.86f,17);
            ScrollInformation(panel,.16f,.76f,7,plan.ColumnMappings.Count,(row,index)=>{
                var entry=plan.ColumnMappings[index];
                InformationCell(row,entry.Workbook+" → "+entry.Existing,.04f,.96f,.05f,1,17,false).richText=false;
            });
            AttributeButton(panel,"Giữ ánh xạ và xem thay đổi",.04f,.70f,()=>{
                plan.ColumnMappingsConfirmed=true;
                ShowAim2ImportPlan(store,plan);
            },.04f,.13f);
            AttributeButton(panel,"Hủy",.73f,.96f,ReturnFromInformationDialog,.04f,.13f);
        }
    }

    void ShowAim2ImportPlan(Aim2CandidateRepository store,Aim2CandidateRepository.WorkbookPlan plan)
    {
        var panel=OpenInformationPanel("Xem trước dữ liệu Excel",showCatalog:false);
        if(plan.Errors.Count>0 || plan.Rows.Count==0)
        {
            DialogText(panel,plan.Errors.Count==0?"Workbook không có thay đổi.":
                $"Có {plan.Errors.Count} lỗi. Chưa ghi dữ liệu.",.76f,.86f,17);
            ScrollInformation(panel,.17f,.74f,7,plan.Errors.Count,(row,index)=>
                InformationCell(row,plan.Errors[index],.04f,.96f,.05f,1,17,false).richText=false);
            AttributeButton(panel,"Đóng",.76f,.96f,ReturnFromInformationDialog,.04f,.15f);
            return;
        }

        var search=DialogInput(panel,"Tìm mã, tên, đoạn, loại hoặc thuộc tính",.75f);
        search.lineType=TMPro.TMP_InputField.LineType.SingleLine;
        var summary=DialogText(panel,"",.62f,.68f,15);
        var list=new InformationScroll(panel,.16f,.53f,3);
        var rows=new TMPro.TMP_Text[list.Slots];
        var values=new TMPro.TMP_Text[list.Slots,3];
        string[] headings={"Lúc xuất","Hiện tại","Đề xuất"};
        for(int column=0;column<headings.Length;column++)
        {
            float left=.34f+column*.127f;
            InformationCell(panel,headings[column],left,left+.12f,.54f,.59f,16,true);
        }
        var toggles=new Button[list.Slots];
        var pageRows=new Aim2CandidateRepository.WorkbookChange[list.Slots];
        bool conflictsOnly=false;
        var filtered=plan.Rows.ToArray();
        Button filter=null,apply=null;
        filter=AttributeButton(panel,"Xung đột",.04f,.31f,()=>{conflictsOnly=!conflictsOnly;Filter();},.68f,.74f);
        AttributeButton(panel,"Chọn hợp lệ",.33f,.63f,()=>{
            foreach(var change in filtered.Where(change=>!change.Conflict))change.Included=true;
            Draw();
        },.68f,.74f);
        AttributeButton(panel,"Bỏ chọn",.65f,.96f,()=>{
            foreach(var change in filtered){change.Included=false;change.AcceptProposed=false;}
            Draw();
        },.68f,.74f);
        for(int i=0;i<list.Slots;i++)
        {
            int index=i;
            var row=list.Row(i);
            rows[i]=InformationCell(row,"",.04f,.33f,.05f,1,15,false);
            for(int column=0;column<headings.Length;column++)
            {
                float left=.34f+column*.127f;
                values[i,column]=InformationCell(row,"",left,left+.12f,.05f,1,15,false);
                values[i,column].overflowMode=TMPro.TextOverflowModes.Ellipsis;
            }
            rows[i].richText=false;
            rows[i].overflowMode=TMPro.TextOverflowModes.Ellipsis;
            toggles[i]=AttributeButton(row,"",.735f,.96f,()=>{
                var change=pageRows[index];
                change.Included=!change.Included;
                change.AcceptProposed=change.Conflict&&change.Included;
                Draw();
            },.10f,.90f);
        }
        apply=AttributeButton(panel,"",.04f,.69f,()=>{
            int unresolved=plan.Rows.Count(change=>change.Conflict&&!change.AcceptProposed);
            int count=store.ApplyWorkbook(plan,Aim2Actor);
            ReturnFromInformationDialog();
            RefreshInfo();
            FinishAim2Write($"Đã nhập {count} ô. Giữ giá trị hiện tại ở {unresolved} ô xung đột.");
        },.04f,.14f);
        AttributeButton(panel,"Hủy",.73f,.96f,ReturnFromInformationDialog,.04f,.14f);
        search.onValueChanged.AddListener(_=>Filter());
        Draw();

        void Filter()
        {
            string term=search.text.Trim();
            filtered=plan.Rows.Where(change=>(!conflictsOnly||change.Conflict)&&
                (term.Length==0||string.Join(" ",change.Asset.AssetId,change.Asset.DisplayName,change.Asset.Section,
                    change.Asset.TypeName,change.Field.Caption).IndexOf(term,StringComparison.CurrentCultureIgnoreCase)>=0)).ToArray();
            Draw(reset:true);
        }

        void Draw(bool reset=false)
        {
            StyleInformationButton(filter,conflictsOnly);
            int selected=plan.Rows.Count(change=>change.Included);
            int conflicts=plan.Rows.Count(change=>change.Conflict&&!change.AcceptProposed);
            summary.text=$"{filtered.Length} dòng · {conflicts} xung đột giữ nguyên";
            apply.interactable=selected>0;
            SetAttributeButton(apply,$"Xác nhận nhập {selected} ô");
            list.Set(filtered.Length,(i,index)=>{
                var change=pageRows[i]=filtered[index];
                rows[i].text=$"{change.Asset.AssetId}\n{change.Asset.DisplayName}\n{change.Field.Caption} · "+
                    (change.Conflict?"Xung đột":"Hợp lệ");
                values[i,0].text=Display(change.Before);
                values[i,1].text=Display(change.Current);
                values[i,2].text=Display(change.Next);
                SetAttributeButton(toggles[i],change.Conflict?
                    (change.AcceptProposed?"✓ Dùng Excel":"Dùng Excel"):(change.Included?"✓ Áp dụng":"Áp dụng"));
            },reset);
        }
    }

    static string Display(Aim2CandidateRepository.Cell cell) =>
        cell.Display ?? (cell.State=="Known"?cell.Json:"Chưa có dữ liệu");

    void ConfirmAim2Rollback(Aim2CandidateRepository store)
    {
        string batch=store.LastWorkbookImport(Aim2Actor);
        if(batch==null)return;
        var panel=OpenInformationPanel("Hoàn tác lần nhập gần nhất",showCatalog:false);
        DialogText(panel,"Các ô đã được sửa sau lần nhập sẽ chặn hoàn tác.",.33f,.80f,20);
        AttributeButton(panel,"Hoàn tác",.41f,.73f,()=>Run(()=>{
            int count=store.RollbackWorkbook(batch,Aim2Actor);
            ReturnFromInformationDialog();RefreshInfo();FinishAim2Write($"Đã hoàn tác {count} ô.");
        }),.04f,.15f);
        AttributeButton(panel,"Hủy",.75f,.96f,ReturnFromInformationDialog,.04f,.15f);
    }
}
