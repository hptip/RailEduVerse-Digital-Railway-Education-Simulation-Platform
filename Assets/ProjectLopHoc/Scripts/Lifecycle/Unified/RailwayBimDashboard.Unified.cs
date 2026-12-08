using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class RailwayBimDashboard
{
    string unifiedDraftContext;
    int unifiedDraftRevision;
    readonly Dictionary<string, UttBimValue> unifiedDraft = new(StringComparer.Ordinal);
    readonly Dictionary<string, UttBimDefinition> unifiedNewFields = new(StringComparer.Ordinal);
    readonly Dictionary<string, UttBimValue> unifiedRendered = new(StringComparer.Ordinal);
    UttBimImport unifiedImport;
    bool unifiedWorkbookBusy, unifiedWorkbookCanceled;
    IEnumerator<string> unifiedWorkbookIterator;
    Action unifiedWorkbookCleanup;
    Coroutine unifiedWorkbookCoroutine;
    UttUnifiedBimStore UnifiedStore => controller.Unified;
    UttBimAsset UnifiedAsset => controller.Registered(controller.GroupSelection?.Key ?? controller.SelectedBridge?.assetId ?? controller.SelectedID);
    string UnifiedStage => ActiveTab=="Lifecycle" ? ActiveStage : "Technical";
    string UnifiedContext => UnifiedAsset?.AssetKey+"|"+UnifiedStage+"|"+ActiveTab+"|"+StageView;

    bool RenderUnified()
    {
        if (UnifiedStore == null) return false;
        if (unifiedDraftContext != null && unifiedDraftContext != UnifiedContext) ClearUnifiedDraft();
        unifiedRendered.Clear();
        if (ActiveTab=="General") return false;
        var asset=UnifiedAsset;
        bool life=ActiveTab=="Lifecycle";
        saveButton.gameObject.SetActive(unifiedDraftContext!=null);
        saveButton.interactable=unifiedDraftContext!=null;
        addInspectionButton.gameObject.SetActive(false);
        addMaintenanceButton.gameObject.SetActive(false);
        if(historyPreviousButton!=null)historyPreviousButton.transform.parent.gameObject.SetActive(false);
        if(lifecycleNavigation!=null)lifecycleNavigation.gameObject.SetActive(asset!=null&&life);
        if(stageProfileButton!=null)stageProfileButton.transform.parent.gameObject.SetActive(asset!=null&&life);
        if(stageRecordsButton!=null)stageRecordsButton.gameObject.SetActive(false);
        if(asset==null)return true;
        assetPanel.SetActive(true);
        title.text=(explorer?.SelectionLabel(asset.ViewerKey)??asset.DisplayName)+"\n<size=67%>"+asset.AssetId+"</size>";
        if(life&&StageView=="History")
        {
            ActionRow("Nhật ký",("Thêm sự kiện",OpenUnifiedEvent));
            foreach(var row in UnifiedStore.History(asset.AssetKey,ActiveStage,50))
                Field(row.DateISO+" · "+row.EventType,row.Description+"\n"+row.Result);
            return true;
        }
        bool editing=unifiedDraftContext!=null;
        if(editing)
            ActionRow("Thuộc tính",("Thêm",OpenUnifiedProperty),("Sửa / Xóa",OpenUnifiedDelete),("Hủy",() => { ClearUnifiedDraft();RefreshInfo(); }));
        else
            ActionRow("Hồ sơ BIM",("Chỉnh sửa",() =>
            {
                unifiedDraftContext=UnifiedContext;
                unifiedDraftRevision=UnifiedStore.Revision;
                RefreshInfo();
            }));
        var values=UnifiedStore.Values(asset);
        foreach(var change in unifiedDraft)values[change.Key]=change.Value;
        Field("AssetID",asset.AssetId);
        if(!life)
        {
            if(asset.ParentKey!=null)Field("ParentAssetID",UnifiedStore.ByKey[asset.ParentKey].AssetId);
            if(asset.StartM.HasValue&&asset.EndM.HasValue)
                Field("Lý trình",FormattableString.Invariant($"{asset.StartM:F3} – {asset.EndM:F3} m"));
            if(editing)
            {
                var value=values[UttUnifiedBimStore.TitleField];
                Field(UttUnifiedBimStore.TitleField,value.Text,true,displayLabel:"Tên tài sản");
                unifiedRendered.Add(UttUnifiedBimStore.TitleField,value);
            }
        }
        foreach(var pair in values.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            if(pair.Key==UttUnifiedBimStore.TitleField||pair.Value.State==BimValueState.NotApplicable)continue;
            var definition=UnifiedDefinition(pair.Key);
            if(definition.Stage!=UnifiedStage)continue;
            bool edit=editing&&definition.ReadOnly==0;
            Field(pair.Key,edit?pair.Value.Excel:pair.Value.View,edit,definition.Unit,pair.Value.Label??definition.Label);
            if(edit)unifiedRendered.Add(pair.Key,pair.Value);
        }
        return true;
    }

    UttBimDefinition UnifiedDefinition(string key) => unifiedNewFields.TryGetValue(key,out var field)?field:UnifiedStore.Definitions[key];

    void ActionRow(string label,params (string Label, Action Handler)[] buttons)
    {
        Field("UnifiedActions","",displayLabel:label,section:true);
        var row=rows[usedRows-1];
        if(row.actions!=null)Destroy(row.actions);
        var actions=RailwayBimExplorer.Rect("Unified BIM",row.view.transform);
        Place(actions,.35f,.06f,.98f,.94f);
        row.actions=actions.gameObject;
        for(int i=0;i<buttons.Length;i++)
            AttributeButton(actions,buttons[i].Label,(float)i/buttons.Length,(float)(i+1)/buttons.Length-.02f,buttons[i].Handler);
    }

    void CaptureUnifiedEdits()
    {
        foreach(var pair in unifiedRendered)
        {
            if(!Inputs.TryGetValue(pair.Key,out var input)||input.text==pair.Value.Excel)continue;
            unifiedDraft[pair.Key]=pair.Key==UttUnifiedBimStore.TitleField
                ? new UttBimValue(BimValueState.Known,input.text.Trim())
                : UnifiedStore.Parse(UnifiedDefinition(pair.Key),input.text,label:pair.Value.Label);
        }
    }

    void ClearUnifiedDraft()
    {
        unifiedDraftContext=null;
        unifiedDraft.Clear();
        unifiedNewFields.Clear();
        unifiedRendered.Clear();
    }

    void SaveUnified()
    {
        if(unifiedDraftContext!=UnifiedContext||UnifiedAsset==null)return;
        CaptureUnifiedEdits();
        var asset=UnifiedAsset;
        var old=UnifiedStore.Values(asset);
        var edits=unifiedDraft.Where(pair=>unifiedNewFields.ContainsKey(pair.Key)||!old.TryGetValue(pair.Key,out var previous)||
            !previous.Equals(pair.Value)||previous.Label!=pair.Value.Label).Select(pair=>
            new UttBimEdit{AssetKey=asset.AssetKey,FieldKey=pair.Key,Value=pair.Value}).ToArray();
        UnifiedStore.Apply(unifiedDraftRevision,"UI",null,edits,unifiedNewFields.Values.ToArray());
        ClearUnifiedDraft();
        explorer?.NamesChanged(asset.ViewerKey);
        Refresh();
        FinishUnifiedWrite($"Đã lưu {edits.Length} thay đổi.");
    }

    void FinishUnifiedWrite(string message)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        SetStatus("Đang lưu BIM trong trình duyệt…");
        var path=Path.Combine(Application.persistentDataPath,RailwayBimController.UnifiedPreviewDatabaseName);
        UttPersistInfrastructure(path,gameObject.name,message);
#else
        SetStatus(message);
#endif
    }


    void OpenUnifiedProperty()
    {
        CaptureUnifiedEdits();
        var panel=OpenAttributeDialog("Thêm thuộc tính");
        var label=DialogInput(panel,"Tên tiếng Việt",.73f);
        var value=DialogInput(panel,"Giá trị hoặc ?",.60f);
        var unit=DialogInput(panel,"Đơn vị",.47f);
        var typeButton=AttributeButton(panel,"Văn bản",.04f,.58f,()=>{},.21f,.32f);
        string[] types={"Text","Number","Date","Boolean"};
        string[] names={"Văn bản","Số","Ngày","Có/Không"};
        int index=0;
        typeButton.onClick.AddListener(()=>SetAttributeButton(typeButton,names[index=(index+1)%types.Length]));
        AttributeButton(panel,"Thêm vào phiếu",.39f,.73f,()=>{
            var type=types[index];
            var key="Custom."+Guid.NewGuid().ToString("N");
            var definition=new UttBimDefinition{FieldKey=key,Stage=UnifiedStage,Label=label.text.Trim(),ValueType=type,
                Unit=unit.text.Trim(),Choices="",Meaning="Thuộc tính nghiệp vụ của "+UnifiedAsset.AssetId};
            var parsed=UnifiedStore.Parse(definition,value.text);
            if(parsed.State==BimValueState.NotApplicable)throw new ArgumentException("Nhập giá trị hoặc ?.");
            unifiedNewFields.Add(key,definition);
            unifiedDraft.Add(key,parsed);
            CloseAttributeDialog();
            RefreshInfo();
        },.03f,.14f);
        AttributeButton(panel,"Hủy",.75f,.96f,CloseAttributeDialog,.03f,.14f);
    }

    void OpenUnifiedDelete()
    {
        CaptureUnifiedEdits();
        var panel=OpenAttributeDialog("Sửa hoặc xóa thuộc tính");
        var field=DialogInput(panel,"Tên thuộc tính đang hiển thị",.73f);
        var label=DialogInput(panel,"Tên mới khi đổi nhãn",.58f);
        var newType=DialogInput(panel,"Kiểu mới: Text, Number, Date, Boolean",.43f);
        var newUnit=DialogInput(panel,"Đơn vị mới, dùng - để bỏ đơn vị",.29f);
        string Match()
        {
            string input=field.text.Trim();
            var choices=unifiedRendered.Where(p=>p.Key!=UttUnifiedBimStore.TitleField &&
                (p.Key==input||string.Equals(p.Value.Label??UnifiedDefinition(p.Key).Label,input,StringComparison.CurrentCultureIgnoreCase)))
                .Select(p=>p.Key).ToArray();
            if(choices.Length!=1)throw new ArgumentException("Cần một tên thuộc tính duy nhất trong phiếu.");
            return choices[0];
        }
        AttributeButton(panel,"Áp dụng sửa",.04f,.31f,()=>{
            var key=Match();
            var newLabel=label.text.Trim();
            var previous=unifiedDraft.TryGetValue(key,out var value)?value:unifiedRendered[key];
            if(newLabel.Length>192)throw new ArgumentException("Tên mới không hợp lệ.");
            if(newType.text.Trim().Length>0||newUnit.text.Trim().Length>0)
            {
                var prior=UnifiedDefinition(key);
                if(UnifiedStore.Definitions.ContainsKey(key))UnifiedStore.ValidatePrivateDefinitionChange(UnifiedAsset.AssetKey,key);
                var type=newType.text.Trim().Length==0 ? prior.ValueType : newType.text.Trim();
                string unit=newUnit.text.Trim();
                if(unit=="-")unit="";
                else if(unit=="")unit=type=="Number"?prior.Unit:"";
                var updated=new UttBimDefinition{FieldKey=key,Stage=prior.Stage,Label=prior.Label,ValueType=type,Unit=unit,
                    Choices=prior.Choices,Meaning=prior.Meaning};
                string sourceUnit=type=="Number"&&prior.ValueType=="Number"&&prior.Unit.Length>0&&unit.Length>0?prior.Unit:null;
                previous=UnifiedStore.Parse(updated,previous.Excel,sourceUnit,previous.Label);
                unifiedNewFields[key]=updated;
            }
            unifiedDraft[key]=new UttBimValue(previous.State,previous.Text,newLabel.Length==0?previous.Label:newLabel);
            CloseAttributeDialog();RefreshInfo();
        },.03f,.14f);
        AttributeButton(panel,"Xóa trong phiếu",.33f,.73f,()=>{
            var key=Match();
            unifiedNewFields.Remove(key);
            if(!UnifiedStore.Definitions.ContainsKey(key))unifiedDraft.Remove(key);
            else unifiedDraft[key]=new UttBimValue(BimValueState.NotApplicable);
            CloseAttributeDialog();RefreshInfo();
        },.03f,.14f);
        AttributeButton(panel,"Hủy",.75f,.96f,CloseAttributeDialog,.03f,.14f);
    }

    void OpenUnifiedEvent()
    {
        var asset=UnifiedAsset;
        var stage=ActiveStage;
        var revision=UnifiedStore.Revision;
        var panel=OpenAttributeDialog("Sự kiện vòng đời");
        var type=DialogInput(panel,"Loại sự kiện",.73f);
        var date=DialogInput(panel,"Ngày YYYY-MM-DD",.60f);
        var body=DialogInput(panel,"Nội dung",.47f);
        var result=DialogInput(panel,"Kết quả",.34f);
        AttributeButton(panel,"Lưu sự kiện",.41f,.73f,()=>{
            var item=new UttBimHistory{AssetKey=asset.AssetKey,EventID="EV-"+Guid.NewGuid().ToString("N"),Stage=stage,
                EventType=type.text.Trim(),DateISO=date.text.Trim(),Description=body.text.Trim(),Result=result.text.Trim()};
            UnifiedStore.Apply(revision,"UI",null,Array.Empty<UttBimEdit>(),history:new[]{item});
            CloseAttributeDialog();RefreshInfo();
            FinishUnifiedWrite("Đã lưu sự kiện vòng đời.");
        },.03f,.14f);
        AttributeButton(panel,"Hủy",.75f,.96f,CloseAttributeDialog,.03f,.14f);
    }

    void PreviewUnified(string path)
    {
        unifiedImport=null;
        applyButton.interactable=false;
        ShowUnifiedPreview(UttUnifiedBimWorkbook.Preview(UnifiedStore,path));
    }

    void BeginBrowserUnifiedPreview(string path)
    {
        if(unifiedWorkbookBusy)return;
        var local=Path.Combine(Application.temporaryCachePath,Guid.NewGuid().ToString("N")+".xlsx");
        // The browser picker owns its path. Move the temporary file before its receiver is disposed.
        File.Move(path,local);
        unifiedImport=null;
        applyButton.interactable=false;
        var plan=new UttBimImport();
        StartUnifiedWorkbook("Xem trước Excel",UttUnifiedBimWorkbook.PreviewSteps(UnifiedStore,local,plan,()=>unifiedWorkbookCanceled),
            ()=>ShowUnifiedPreview(plan),()=>File.Delete(local));
    }

    void BeginBrowserUnifiedExport()
    {
        if(unifiedWorkbookBusy)return;
        Directory.CreateDirectory(Application.temporaryCachePath);
        var local=Path.Combine(Application.temporaryCachePath,Guid.NewGuid().ToString("N")+".xlsx");
        StartUnifiedWorkbook("Xuất toàn tuyến",UttUnifiedBimWorkbook.ExportSteps(UnifiedStore,local,
            Guid.NewGuid().ToString("N"),()=>unifiedWorkbookCanceled),()=>{
                UttBrowserWorkbook.DownloadLargeFile("YTHL-BIM-AIM.xlsx",local);
                FinishUnifiedWrite("Đã xuất workbook toàn tuyến và lưu bản đối chiếu.");
            },()=>File.Delete(local));
    }

    void StartUnifiedWorkbook(string titleText,IEnumerable<string> steps,Action success,Action cleanup)
    {
        unifiedWorkbookBusy=true;
        unifiedWorkbookCanceled=false;
        unifiedWorkbookIterator=steps.GetEnumerator();
        unifiedWorkbookCleanup=cleanup;
        var panel=OpenAttributeDialog(titleText,keepVisibleAcrossTabs:true);
        var progress=DialogText(panel,"Đang chuẩn bị workbook…",.25f,.84f,20);
        AttributeButton(panel,"Hủy",.70f,.96f,()=>unifiedWorkbookCanceled=true,.04f,.15f);
        unifiedWorkbookCoroutine=StartCoroutine(DriveUnifiedWorkbook(progress,success));
    }

    IEnumerator DriveUnifiedWorkbook(TMP_Text progress,Action success)
    {
        yield return null;
        bool completed=false;
        string problem=null;
        float started=Time.realtimeSinceStartup;
        long startMemory=GC.GetTotalMemory(false), peakMemory=startMemory;
        while(!unifiedWorkbookCanceled)
        {
            try
            {
                if(!unifiedWorkbookIterator.MoveNext()){completed=true;break;}
                if(progress!=null)progress.text=unifiedWorkbookIterator.Current;
                peakMemory=Math.Max(peakMemory,GC.GetTotalMemory(false));
            }
            catch(OperationCanceledException){break;}
            catch(Exception error){problem=error.Message;break;}
            yield return null;
        }
        unifiedWorkbookCoroutine=null;
        CloseAttributeDialog();
        if(completed)
        {
            RailwayBimExplorer.Audit(FormattableString.Invariant($"UnifiedWorkbook,{Time.realtimeSinceStartup-started:F2},{startMemory},{peakMemory}"));
            Run(success);
        }
        else SetStatus(problem==null?"Đã hủy workbook.":"Lỗi: "+problem);
        StopUnifiedWorkbook();
    }

    void StopUnifiedWorkbook()
    {
        if(unifiedWorkbookCoroutine!=null)StopCoroutine(unifiedWorkbookCoroutine);
        unifiedWorkbookCoroutine=null;
        try{unifiedWorkbookIterator?.Dispose();}
        finally
        {
            unifiedWorkbookIterator=null;
            unifiedWorkbookBusy=false;
            var cleanup=unifiedWorkbookCleanup;
            unifiedWorkbookCleanup=null;
            cleanup?.Invoke();
        }
    }

    void ShowUnifiedPreview(UttBimImport plan)
    {
        unifiedImport=plan;
        SetStatus(plan.Rows.Count==0?"Workbook không có thay đổi.":$"Đã đối chiếu workbook · {plan.Rows.Count} mục.");
        var panel=OpenAttributeDialog("Xem trước Excel",keepVisibleAcrossTabs:true);
        var details=DialogText(panel,"",.25f,.86f,18);
        details.richText=false;
        var totals=plan.Rows.GroupBy(r=>r.Kind).Select(g=>g.Key+" "+g.Count()).ToArray();
        int page=0, report=0;
        string[] reportNames={ "Chi tiết", "Theo sheet", "Theo loại", "Theo công trình", "Theo thuộc tính" };
        UttBimAsset Asset(UttBimDiff row)=>row.AssetId!=null&&UnifiedStore.ById.TryGetValue(row.AssetId,out var asset)?asset:null;
        string Facility(UttBimDiff row)
        {
            var asset=Asset(row);
            while(asset?.ParentKey!=null)
            {
                if(asset.Level is "Facility" or "System")return asset.DisplayName;
                if(!UnifiedStore.ByKey.TryGetValue(asset.ParentKey,out asset))break;
            }
            return asset?.DisplayName??"Chưa xác định";
        }
        var reports=new Dictionary<int,string[]>();
        string[] Groups()
        {
            if(reports.TryGetValue(report,out var existing))return existing;
            string Group(UttBimDiff row)=>report switch
            {
                1=>row.Sheet,
                2=>Asset(row)?.TypeKey,
                3=>Facility(row),
                _=>row.Field
            };
            return reports[report]=plan.Rows.GroupBy(row=>Group(row)??"Chưa xác định")
                .OrderByDescending(group=>group.Count()).ThenBy(group=>group.Key,StringComparer.Ordinal)
                .Select(group=>group.Key+" · "+group.Count()).ToArray();
        }
        int PageCount()=>report==0?plan.Rows.Count:(Groups().Length+6)/7;
        UttBimDiff Current() => plan.Rows.Count==0?null:plan.Rows[page];
        Button confirm=null;
        void UpdatePage()
        {
            applyButton.interactable=!plan.HasErrors&&plan.Rows.Count>0;
            if(confirm!=null)confirm.interactable=applyButton.interactable;
            if(report!=0)
            {
                var groups=Groups();
                details.text=groups.Length==0?"Không có thay đổi.":reportNames[report]+$" · {page+1}/{PageCount()}\n\n"+
                    string.Join("\n",groups.Skip(page*7).Take(7));
                return;
            }
            var row=Current();
            details.text=totals.Length==0?"Không có thay đổi.":
                string.Join(" · ",totals)+$"\n{page+1}/{plan.Rows.Count}\n\n"+
                $"{row.Kind} · {(row.Included?"Đang chọn":"Bỏ chọn")}\n{row.AssetId} · {row.AssetName}\n"+
                $"{row.Sheet} {row.Edit?.Address} · {row.Field} ({row.Stage})\n"+
                $"Đã xuất: {row.Before}\nHiện tại: {row.Current}\nExcel: {row.After}\n{row.Reason}";
        }
        var reportButton=AttributeButton(panel,reportNames[0],.55f,.96f,()=>{},.87f,.95f);
        reportButton.onClick.AddListener(()=>{
            report=(report+1)%reportNames.Length;
            page=0;
            SetAttributeButton(reportButton,reportNames[report]);
            UpdatePage();
        });
        AttributeButton(panel,"‹",.04f,.18f,()=>{page=Math.Max(0,page-1);UpdatePage();},.14f,.24f);
        AttributeButton(panel,"›",.20f,.34f,()=>{page=Math.Min(Math.Max(PageCount()-1,0),page+1);UpdatePage();},.14f,.24f);
        AttributeButton(panel,"Chọn / bỏ",.38f,.62f,()=>{
            if(report==0&&Current() is {Kind:not "Lỗi"} row)row.Included=!row.Included;
            UpdatePage();
        },.14f,.24f);
        AttributeButton(panel,"Dùng Excel",.65f,.96f,()=>{
            if(report==0&&Current() is {Kind:"Xung đột",Edit:not null} row){row.Kind="Sửa";row.Included=true;}
            UpdatePage();
        },.14f,.24f);
        confirm=AttributeButton(panel,"Áp dụng đã chọn",.36f,.73f,Apply,.03f,.12f);
        AttributeButton(panel,"Hủy",.75f,.96f,()=>{
            unifiedImport=null;applyButton.interactable=false;CloseAttributeDialog();
        },.03f,.12f);
        UpdatePage();
    }
}
