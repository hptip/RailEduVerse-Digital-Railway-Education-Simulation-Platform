using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class RailwayBimDashboard
{
    readonly string[] aim2People={"operator","reviewer","publisher","author"};
    readonly string[] aim2Roles={"Vận hành","Kiểm tra","Phát hành","Thiết kế"};
    int aim2Person;
    string Aim2Actor=>aim2People[aim2Person];
    string aim2OpenedDocument;
    int headsetProfileFilter;
    List<Aim2CandidateRepository.TrainingAsset> headsetTrainingRoster, headsetMissingRoster;
    static readonly string[] HeadsetTrainingFilters={"Có thông tin BIM","Chưa có thông tin BIM","Tất cả cấu kiện"};

    void RefreshFinalHeadsetList(Aim2CandidateRepository store)
    {
        headsetTrainingRoster ??= store.TrainingRepresentatives();
        if (headsetProfileFilter != 0) headsetMissingRoster ??= store.TrainingCatalog(true);
        IEnumerable<Aim2CandidateRepository.TrainingAsset> roster=headsetProfileFilter switch {
            0=>headsetTrainingRoster, 1=>headsetMissingRoster, _=>headsetTrainingRoster.Concat(headsetMissingRoster)
        };
        string query=search.text.Trim();
        var shown=roster.Where(entry=>entry.DisplayName.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 ||
            entry.AssetId.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).Take(106).ToArray();
        byID.Clear();
        for(int i=0;i<Mathf.Max(items.Count,shown.Length+1);i++)
        {
            if(i>=items.Count)
            {
                var created=Instantiate(itemTemplate,listContent);
                (created.GetComponent<LayoutElement>()??created.gameObject.AddComponent<LayoutElement>()).preferredHeight=74;
                items.Add(created);
            }
            var button=items[i];
            button.gameObject.SetActive(i<=shown.Length);
            button.onClick.RemoveAllListeners();
            if(i>shown.Length) continue;
            var text=button.GetComponentInChildren<TMP_Text>();
            if(i==0)
            {
                text.text=HeadsetTrainingFilters[headsetProfileFilter]+
                    (headsetProfileFilter==0?$" · {headsetTrainingRoster.Count}": " · Tìm theo tên hoặc mã");
                button.onClick.AddListener(()=>{
                    headsetProfileFilter=(headsetProfileFilter+1)%HeadsetTrainingFilters.Length;
                    RefreshFinalHeadsetList(store);
                });
                continue;
            }
            var entry=shown[i-1];
            text.text=RailwayBimVietnamese.Text(entry.DisplayName)+"\n<size=78%>"+entry.AssetId+"</size>";
            RailwayBimExplorer.ColorButton(button,entry.ViewerKey==controller.SelectedID,true);
            button.onClick.AddListener(()=>Run(()=>controller.Locate(entry.ViewerKey,true)));
            byID[entry.ViewerKey]=button;
        }
    }

    bool RenderAim2Candidate()
    {
        var candidate = controller.Aim2Candidate;
        if (candidate == null)
        {
            if(controller.Aim2StartupIssue==null)return false;
            Field("aim2-startup",controller.Aim2StartupIssue,displayLabel:"AIM 2.0");
            return true;
        }
        // Preserve the existing list and scene navigation.
        if (ActiveTab=="General") return false;
        var key=controller.GroupSelection?.Key ?? controller.SelectedBridge?.assetId ?? controller.SelectedID ?? "route:YTH";
        if(candidate.IsTraining&&controller.GroupSelection is { } group&&key.StartsWith("training:",StringComparison.Ordinal))
        {
            saveButton.gameObject.SetActive(false);
            addInspectionButton.gameObject.SetActive(false);
            addMaintenanceButton.gameObject.SetActive(false);
            lifecycleNavigation?.gameObject.SetActive(false);
            assetPanel.SetActive(true);
            title.text=group.Label;
            var typeKey=key.Split('/').Last();
            var item=candidate.TrainingRepresentatives().Find(entry=>entry.TypeId==typeKey);
            if(item==null)
                Field("training-group-count",group.AssetIds.Count.ToString("N0"),displayLabel:"Số hồ sơ đại diện trong nhóm");
            else
            {
                Field("training-type-count",item.Population.ToString("N0"),displayLabel:"Số cấu kiện cùng mẫu");
                ActionRow("Cấu kiện đại diện",("Định vị",()=>LocateInformationAsset(candidate,item.AssetId)));
                if(candidate.HasTrainingMedia)
                    ActionRow("Ảnh mẫu",("Album dùng chung",()=>OpenTrainingMedia(candidate,"Type",item.TypeId)));
                foreach(var fact in candidate.TrainingFacts(candidate.Resolve(item.AssetKey)).Where(fact=>fact.GroupName=="Chung"))
                    Field(fact.FieldKey,fact.Value,unit:fact.Unit,displayLabel:fact.Label);
            }
            return true;
        }
        var asset=candidate.Resolve(key);
        if (candidate.IsFinal106 && (asset == null || !candidate.HasTrainingProfile(asset)))
        {
            if (key == "route:YTH" && controller.GroupSelection == null) return false;
            saveButton.gameObject.SetActive(false);
            addInspectionButton.gameObject.SetActive(false);
            addMaintenanceButton.gameObject.SetActive(false);
            lifecycleNavigation?.gameObject.SetActive(false);
            if (historyPreviousButton != null) historyPreviousButton.transform.parent.gameObject.SetActive(false);
            if (stageProfileButton != null) stageProfileButton.transform.parent.gameObject.SetActive(false);
            assetPanel.SetActive(true);
            title.text=asset == null ? RailwayBimVietnamese.Text(key) :
                RailwayBimVietnamese.Text(System.Text.RegularExpressions.Regex.Replace(asset.DisplayName,@" · khu \d+ · \d+$",""));
            Field("aim2-unregistered", "Cấu kiện chưa có thông tin BIM.", displayLabel: "Hồ sơ");
            return true;
        }
        if (asset==null) return false;

        saveButton.gameObject.SetActive(false);
        addInspectionButton.gameObject.SetActive(false);
        addMaintenanceButton.gameObject.SetActive(false);
        if (historyPreviousButton!=null) historyPreviousButton.transform.parent.gameObject.SetActive(false);
        bool lifecycle=ActiveTab=="Lifecycle";
        if (lifecycleNavigation!=null) lifecycleNavigation.gameObject.SetActive(lifecycle);
        if (stageProfileButton!=null) stageProfileButton.transform.parent.gameObject.SetActive(false);
        assetPanel.SetActive(true);
        title.text=candidate.IsFinal106 ? RailwayBimVietnamese.Text(
            System.Text.RegularExpressions.Regex.Replace(asset.DisplayName,@" · khu \d+ · \d+$","")) : asset.DisplayName;
        if(!candidate.IsTraining)
            Field("aim2-mode","Dữ liệu đào tạo · bản thử v"+candidate.Version,displayLabel:"AIM 2.0");
        else if(candidate.IsFinal106 && !lifecycle)
            Field("aim2-mode","Bộ dữ liệu phục vụ đào tạo, không sử dụng thay thế hồ sơ kỹ thuật thực tế.",displayLabel:"Phạm vi sử dụng");
        Field("aim2-id",asset.AssetId,displayLabel:"Mã tài sản");
        if(!candidate.IsFinal106) Field("aim2-scope",$"{asset.Section} · {asset.System} · {asset.Level}",displayLabel:"Phạm vi");
        if (!candidate.IsTraining&&asset.ParentId!=null) Field("aim2-parent",asset.ParentId,displayLabel:"Mã cấp cha");
        if (!candidate.IsFinal106 && asset.StartM.HasValue && asset.EndM.HasValue)
            Field("aim2-distance",FormattableString.Invariant($"{asset.StartM:F2} – {asset.EndM:F2} m"),displayLabel:"Khoảng lý trình");
        if(candidate.IsTraining)
        {
            DrawTrainingProfile(candidate,asset,lifecycle);
            return true;
        }
        var records=lifecycle?candidate.Stage(asset,ActiveStage):candidate.Technical(asset);
        if (records.Count==0) Field("aim2-empty","Chưa có bản ghi phù hợp.",displayLabel:"Hồ sơ");
        for(int i=0;i<records.Count;i++)
        {
            var item=records[i];
            Field("aim2-row-"+i,item.Value,displayLabel:item.Label);
            Field("aim2-source-"+i,item.Source,displayLabel:"Nguồn / phạm vi");
        }
        return true;
    }

    void DrawTrainingProfile(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset,bool lifecycle)
    {
        string representative=store.RepresentativeId(asset);
        bool hasProfile=representative==asset.AssetId;
        if(!store.IsFinal106)
            Field("training-type",RailwayBimVietnamese.Text(asset.TypeName.Split('|')[0].Split('/').Last()),displayLabel:"Loại cấu kiện");
        var stageRecords=lifecycle?store.TrainingLifecycle(ActiveStage,asset.AssetKey):null;
        bool practice=stageRecords?.Any(row=>row.RecordId.StartsWith("PRACTICE:",StringComparison.Ordinal))==true;
        Field("training-status",hasProfile?"Cấu kiện đại diện":practice?"Có kết quả thực hành":"Chưa có hồ sơ mẫu cá thể",displayLabel:"Hồ sơ");
        if(store.HasTrainingMedia&&!lifecycle)
        {
            string target=asset.Level=="Facility"?"Facility":asset.Level=="Section"?"Section":asset.Level=="Route"?"Project":"Asset";
            string key=target=="Section"?asset.Section:target=="Project"?asset.AssetId.Split('-')[0]:asset.AssetId;
            if(store.TrainingTargetExists(target,key))
                ActionRow("Hình ảnh",("Album hồ sơ",()=>OpenTrainingMedia(store,target,key)));
            string typeId=store.TrainingTypeId(asset);
            if(store.TrainingTargetExists("Type",typeId))
                ActionRow("Hình ảnh mẫu",("Album dùng chung",()=>OpenTrainingMedia(store,"Type",typeId)));
        }
        if(!hasProfile&&!practice&&!string.IsNullOrEmpty(representative))
            ActionRow("Mẫu đại diện",("Mở hồ sơ đại diện",()=>LocateInformationAsset(store,representative)));
        if(lifecycle)
        {
            var rows=stageRecords;
#if !UNITY_WEBGL || UNITY_EDITOR
            if(hasProfile&&(store.IsFinal106||!GetComponent<RailwayBimVrPresentation>().IsVr))
            {
                string stage=ActiveStage;
                ActionRow("Hồ sơ vòng đời",("Thêm bản ghi",()=>AddTrainingRecord(store,asset,stage)));
            }
#endif
            string previous=null;
            foreach(var row in rows)
            {
                if(previous!=row.RecordId)
                {
                    Field(row.RecordId,"",displayLabel:row.Date+" · "+row.Status,section:true);
                    if(store.HasTrainingMedia)
                        ActionRow("Minh chứng",("Xem ảnh hồ sơ",()=>OpenTrainingMedia(store,"LifecycleRecord",row.RecordId)));
                    previous=row.RecordId;
                }
                Field(row.RecordId+row.FieldKey,row.Value,unit:row.Unit,displayLabel:row.Label);
#if !UNITY_WEBGL || UNITY_EDITOR
                if(!row.RecordId.StartsWith("PRACTICE:",StringComparison.Ordinal)&&
                    (store.IsFinal106||!GetComponent<RailwayBimVrPresentation>().IsVr))
                    ActionRow("",("Sửa nội dung trên",()=>EditTrainingRecord(store,row)));
#endif
            }
            if(rows.Count==0) Field("training-stage-empty","Chọn cấu kiện đại diện để xem hồ sơ vòng đời.",displayLabel:"Vòng đời");
            return;
        }

        string group=null;
        foreach(var fact in store.TrainingFacts(asset))
        {
            if(group!=fact.GroupName)
            {
                Field("training-info-"+fact.GroupName,"",displayLabel:"Thông số "+fact.GroupName.ToLowerInvariant(),section:true);
                group=fact.GroupName;
            }
            Field("training-fact-"+fact.FieldKey,fact.Value,unit:fact.Unit,displayLabel:fact.Label);
#if !UNITY_WEBGL || UNITY_EDITOR
            if(fact.Source=="SIMULATED"&&(store.IsFinal106||fact.ValueType!="Enum"&&!GetComponent<RailwayBimVrPresentation>().IsVr))
                ActionRow("",("Sửa thông số trên",()=>EditTrainingFact(store,asset,fact)));
#endif
        }
        if(!GetComponent<RailwayBimVrPresentation>().IsVr)
            ActionRow("Mã tài sản",("Giải nghĩa mã",()=>OpenAssetDecoder(store,asset.AssetId)));
#if !UNITY_WEBGL || UNITY_EDITOR
        if(hasProfile&&(store.IsFinal106||!GetComponent<RailwayBimVrPresentation>().IsVr))
            ActionRow("Thông số bổ sung",("Thêm thông số",()=>AddTrainingFact(store,asset)));
#endif
    }

    void AddTrainingFact(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset)
    {
        var panel=OpenInformationPanel("Thêm thông số mô phỏng",showCatalog:false);
        var name=DialogInput(panel,"Tên thuộc tính",.74f);
        var value=DialogInput(panel,"Giá trị",.59f);
        var unit=DialogInput(panel,"Đơn vị nếu có",.44f);
        string[] labels={"Văn bản","Số","Có / Không (TRUE/FALSE)","Ngày (YYYY-MM-DD)"};
        string[] types={"Text","Number","Boolean","Date"};
        int kind=0;
        bool shared=false;
        var type=AttributeButton(panel,labels[kind],.04f,.46f,()=>{},.26f,.36f);
        type.onClick.AddListener(()=>SetAttributeButton(type,labels[kind=(kind+1)%types.Length]));
        var scope=AttributeButton(panel,"Cấu kiện hiện tại",.50f,.96f,()=>{},.26f,.36f);
        scope.onClick.AddListener(()=>{
            shared=!shared;
            SetAttributeButton(scope,shared?$"Cùng mẫu · {store.TrainingPopulation(store.TrainingTypeId(asset)):N0} cấu kiện":"Cấu kiện hiện tại");
        });
        AttributeButton(panel,"Lưu",.04f,.43f,()=>{
            store.AddTrainingFact(asset,shared,name.text.Trim(),types[kind],unit.text.Trim(),value.text.Trim());
            ReturnFromInformationDialog();
            FinishAim2Write("Đã thêm thông số.");
            RefreshInfo();
        },.04f,.14f);
        AttributeButton(panel,"Hủy",.74f,.96f,ReturnFromInformationDialog,.04f,.14f);
    }

    void EditTrainingFact(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset,Aim2CandidateRepository.TrainingFact fact)
    {
        var panel=OpenInformationPanel(fact.Label,showCatalog:false);
        string scope=fact.GroupName=="Chung"
            ?$"Áp dụng cho {store.TrainingPopulation(fact.Owner):N0} cấu kiện cùng mẫu trên toàn công trình."
            :"Áp dụng cho duy nhất "+asset.AssetId+".";
        DialogText(panel,scope,.74f,.87f,18);
        var input=DialogInput(panel,string.IsNullOrEmpty(fact.Unit)?fact.ValueType:fact.Unit,.59f);
        input.text=fact.Value;
        AttributeButton(panel,"Lưu",.04f,.43f,()=>{
            store.EditTrainingFact(asset,fact,input.text.Trim());
            ReturnFromInformationDialog();
            FinishAim2Write("Đã lưu thông số.");
            RefreshInfo();
        },.04f,.14f);
        if(fact.FieldKey.StartsWith("TRAIN.User.",StringComparison.Ordinal))
            AttributeButton(panel,"Ngừng sử dụng",.46f,.71f,()=>{
                var confirmation=OpenInformationPanel("Ngừng sử dụng thông số",showCatalog:false);
                DialogText(confirmation,scope+" Giá trị cũ được giữ trong SQLite.",.61f,.83f,19);
                AttributeButton(confirmation,"Xác nhận",.04f,.46f,()=>{
                    store.RetireTrainingFact(asset,fact);
                    ReturnFromInformationDialog();
                    FinishAim2Write("Đã ngừng sử dụng thuộc tính.");
                    RefreshInfo();
                },.04f,.14f);
                AttributeButton(confirmation,"Hủy",.74f,.96f,()=>EditTrainingFact(store,asset,fact),.04f,.14f);
            },.04f,.14f);
        AttributeButton(panel,"Hủy",.74f,.96f,ReturnFromInformationDialog,.04f,.14f);
    }

    void EditTrainingRecord(Aim2CandidateRepository store,Aim2CandidateRepository.TrainingRecord record)
    {
        var panel=OpenInformationPanel("Sửa nội dung vòng đời",showCatalog:false);
        DialogText(panel,record.AssetId+" · "+record.Date+"\n"+record.Label,.77f,.88f,18);
        var input=DialogInput(panel,"Giá trị hoặc nội dung",.60f);
        input.text=record.Value;
        AttributeButton(panel,"Lưu nội dung",.04f,.43f,()=>{
            store.EditTrainingRecord(record,input.text);
            ReturnFromInformationDialog();
            FinishAim2Write("Đã lưu nội dung vòng đời.");
            RefreshInfo();
        },.04f,.14f);
        AttributeButton(panel,"Hủy",.74f,.96f,ReturnFromInformationDialog,.04f,.14f);
    }

    void AddTrainingRecord(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset,string stage)
    {
        var panel=OpenInformationPanel("Thêm bản ghi vòng đời",showCatalog:false);
        DialogText(panel,asset.AssetId,.81f,.89f,18);
        var date=DialogInput(panel,"Ngày · YYYY-MM-DD",.67f);
        var detail=DialogInput(panel,"Nội dung",.51f);
        AttributeButton(panel,"Lưu bản ghi",.04f,.43f,()=>{
            store.AddTrainingRecord(asset,stage,date.text.Trim(),detail.text);
            ReturnFromInformationDialog();
            FinishAim2Write("Đã thêm bản ghi vòng đời.");
            RefreshInfo();
        },.04f,.14f);
        AttributeButton(panel,"Hủy",.74f,.96f,ReturnFromInformationDialog,.04f,.14f);
    }

    void DrawAim2Properties(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset)
    {
        if(Aim2Actor=="publisher")
            ActionRow("Thuộc tính chỉnh sửa",("Thêm cho loại",()=>OpenAim2Field(store,asset,null,false)));
        foreach(var field in store.EditableFields(asset))
        {
            var selected=field;
            if(Aim2Actor=="operator")
                ActionRow(field.Caption,("Sửa giá trị",()=>OpenAim2Value(store,asset,selected)));
            else if(Aim2Actor=="publisher")
                ActionRow(field.Caption,("Quản lý trường",()=>OpenAim2Field(store,asset,selected,false)));
        }
        if(Aim2Actor=="publisher")
            foreach(var field in store.EditableFields(asset,true))
            {
                var selected=field;
                ActionRow(field.Caption+" · Ngừng sử dụng",("Khôi phục",()=>OpenAim2Field(store,asset,selected,true)));
            }
    }

    void OpenAim2Value(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset,Aim2CandidateRepository.WorkbookField field,Action back=null)
    {
        var current=store.ReadEditable(asset,field);
        var panel=back==null?OpenAttributeDialog(field.Caption):OpenInformationPanel(field.Caption);
        var value=DialogInput(panel,field.ValueType=="Boolean"?"1 = Có · 0 = Không · ? = Chưa biết":"Giá trị · ? = Chưa biết",.69f);
        value.text=field.ValueType=="Boolean" ? current.Display=="TRUE"?"1":current.Display=="FALSE"?"0":"?" : current.Display;
        AttributeButton(panel,"Lưu",.41f,.72f,()=>RunAim2(()=>{
            store.SaveEditable(asset,field,current,value.text.Trim(),Aim2Actor);(back??CloseAttributeDialog)();
        },"Đã lưu thuộc tính riêng."),.04f,.15f);
        AttributeButton(panel,"Hủy",.75f,.96f,back??CloseAttributeDialog,.04f,.15f);
    }

    void OpenAim2Field(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset,Aim2CandidateRepository.WorkbookField field,bool retired,Action back=null)
    {
        string heading=field==null?"Thêm thuộc tính theo loại":field.Caption;
        var panel=back==null?OpenAttributeDialog(heading):OpenInformationPanel(heading);
        var label=DialogInput(panel,"Tên hiển thị",.73f);
        string[] types={"Text","Number","Boolean","Date"};
        string[] names={"Văn bản","Số","Có / Không","Ngày"};
        int choice=0;
        var unit=DialogInput(panel,"Đơn vị tùy chọn",.55f);
        if(field!=null)
        {
            label.text=field.Label;unit.text=field.Unit??"";unit.readOnly=true;
            DialogText(panel,store.FieldImpact(field),.30f,.46f,18);
        }
        else
        {
            var type=AttributeButton(panel,names[0],.05f,.61f,()=>{},.34f,.45f);
            type.onClick.AddListener(()=>SetAttributeButton(type,names[choice=(choice+1)%types.Length]));
        }
        void Apply(string action)=>RunAim2(()=>{
            store.UpdateField(asset,field,action,Aim2Actor,label.text.Trim(),types[choice],string.IsNullOrEmpty(unit.text)?null:unit.text.Trim());
            (back??CloseAttributeDialog)();
        },"Đã cập nhật định nghĩa.");
        if(field==null||!retired)
            AttributeButton(panel,field==null?"Thêm":"Lưu tên",.05f,.32f,()=>Apply(field==null?"add":"rename"),.04f,.15f);
        if(field!=null)
            AttributeButton(panel,retired?"Khôi phục":"Ngừng sử dụng",.34f,.73f,()=>Apply(retired?"restore":"retire"),.04f,.15f);
        AttributeButton(panel,"Hủy",.75f,.96f,back??CloseAttributeDialog,.04f,.15f);
    }

    void DrawAim2Inspections(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset)
    {
        if(Aim2Actor=="operator")
        {
            if(store.Version==4)
            {
                foreach(var method in store.Methods(asset))
                {
                    var selected=method;
                    ActionRow(selected.Subject,("Tạo kế hoạch",()=>OpenAim2Plan(store,asset,selected)));
                }
                foreach(var plan in store.Plans(asset))
                {
                    var selected=plan;
                    ActionRow(selected.Subject+" · "+selected.Due,("Thêm kết quả",()=>OpenAim2Inspection(store,selected)));
                }
            }
            else
            {
                var plan=store.IndividualPlan(asset);
                if(plan!=null) ActionRow("Kiểm tra cá thể",("Thêm kết quả",()=>OpenAim2Inspection(store,plan)));
            }
        }
        foreach(var visit in store.Visits(asset))
        {
            var entry=visit;
            if(entry.State=="Pending"&&Aim2Actor=="reviewer")
                ActionRow(entry.Performed+" · Chờ kiểm tra",("Xác nhận kết quả",()=>RunAim2(
                    ()=>store.AcceptInspection(entry,Aim2Actor,store.AsOf),"Đã xác nhận kết quả.")));
        }
    }

    void OpenAim2Plan(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset,Aim2CandidateRepository.InspectionPlan method,Action back=null)
    {
        var panel=back==null?OpenAttributeDialog("Kế hoạch · "+method.Subject):OpenInformationPanel("Kế hoạch · "+method.Subject);
        var date=DialogInput(panel,"Ngày dự kiến YYYY-MM-DD",.68f);
        date.text=store.AsOf;
        AttributeButton(panel,"Lưu kế hoạch",.40f,.72f,()=>RunAim2(()=> {
            store.CreateInspectionPlan(asset,method.Method,date.text.Trim(),Aim2Actor);(back??CloseAttributeDialog)();
        },"Đã thêm kế hoạch."),.04f,.15f);
        AttributeButton(panel,"Hủy",.75f,.96f,back??CloseAttributeDialog,.04f,.15f);
    }

    void OpenAim2Inspection(Aim2CandidateRepository store,Aim2CandidateRepository.InspectionPlan plan,Action back=null)
    {
        var panel=back==null?OpenAttributeDialog("Kiểm tra · "+plan.Subject):OpenInformationPanel("Kiểm tra · "+plan.Subject);
        var stamp=DialogInput(panel,"Ngày YYYY-MM-DD",.69f);
        stamp.text=store.AsOf;
        var value=DialogInput(panel,plan.ValueType=="Boolean"?"Kết quả (1 = Có, 0 = Không)":"Giá trị "+plan.Unit,.52f);
        AttributeButton(panel,"Gửi kiểm tra",.42f,.72f,()=>RunAim2(()=>{
            store.RecordInspection(plan,stamp.text.Trim(),value.text.Trim(),Aim2Actor);
            (back??CloseAttributeDialog)();
        },"Đã lưu kết quả chờ xác nhận."),.04f,.15f);
        AttributeButton(panel,"Hủy",.75f,.96f,back??CloseAttributeDialog,.04f,.15f);
    }

    void DrawAim2Work(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset)
    {
        foreach(var item in store.WorkItems(asset))
        {
            var work=item;
            (string key,string label,string actor)=work.Status switch
            {
                null=>("open","Tạo phiếu","operator"),
                "Unassigned"=>("assign","Giao cho tổ vận hành","operator"),
                "InProgress"=>("repair","Ghi kết quả sửa chữa","operator"),
                "AwaitingReview"=>("verify","Xác nhận kết quả","reviewer"),
                _=>(null,null,null)
            };
            if(key!=null&&Aim2Actor==actor)
                ActionRow(work.Label+" · "+work.Performed,
                    (label,()=>{
                        if(key=="repair"&&store.Version==4)OpenAim2Repair(store,work);
                        else RunAim2(()=>store.ProgressWork(work,key,Aim2Actor,store.AsOf),"Đã cập nhật phiếu.");
                    }));
        }
    }

    void OpenAim2Repair(Aim2CandidateRepository store,Aim2CandidateRepository.Work work,Action back=null)
    {
        var panel=back==null?OpenAttributeDialog("Kết quả sửa chữa"):OpenInformationPanel("Kết quả sửa chữa");
        var notes=DialogInput(panel,"Cách xử lý và kết quả quan sát",.69f);
        AttributeButton(panel,"Gửi xác nhận",.41f,.72f,()=>RunAim2(()=>{
            store.ProgressWork(work,"repair",Aim2Actor,store.AsOf,notes.text.Trim());(back??CloseAttributeDialog)();
        },"Đã gửi kết quả."),.04f,.15f);
        AttributeButton(panel,"Hủy",.75f,.96f,back??CloseAttributeDialog,.04f,.15f);
    }

    void DrawAim2Documents(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset)
    {
        if(store.Version==4&&Aim2Actor=="author")
            ActionRow("Tài liệu mới",("Tạo bản nháp",()=>OpenAim2Document(store,asset,null)));
        foreach (var doc in store.Documents(asset))
        {
            var current=doc;
            string key=doc.Id+":"+doc.Revision;
            Field("aim2-doc-"+key,"v"+doc.Revision+" · "+CdeState(doc.State),displayLabel:doc.Name);
            ActionRow("Tài liệu",("Xem nội dung",()=>{aim2OpenedDocument=key==aim2OpenedDocument?null:key;RefreshInfo();}));
            if(aim2OpenedDocument!=key) continue;
            Field("aim2-doc-body",doc.Body,displayLabel:"Nội dung");
            if(store.Version==4&&Aim2Actor=="author"&&doc.State!="Shared")
                ActionRow("Phiên bản",("Tạo revision",()=>OpenAim2Document(store,asset,current)));
            foreach(var step in store.ApprovalHistory(doc))
                Field("aim2-approval",step.Value,displayLabel:step.Label);
            if(Aim2Actor=="reviewer" && doc.State=="WIP")
                ActionRow("Quyết định",("Chia sẻ",()=>ApplyAim2Transition(store,current,"Share")));
            if(Aim2Actor=="reviewer" && doc.State=="Shared")
                ActionRow("Quyết định",("Trả về rà soát",()=>OpenAim2Return(store,current)));
            if(Aim2Actor=="publisher" && doc.State=="Shared")
                ActionRow("Quyết định",("Phát hành",()=>ApplyAim2Transition(store,current,"Publish")));
            if(Aim2Actor=="publisher" && doc.State=="Published")
                ActionRow("Quyết định",("Lưu trữ",()=>ApplyAim2Transition(store,current,"Archive")));
        }
    }

    void ApplyAim2Transition(Aim2CandidateRepository store,Aim2CandidateRepository.Document doc,string action)=>
        RunAim2(()=>store.Transition(doc,action,Aim2Actor,store.AsOf),"Đã lưu quyết định CDE.");

    void OpenAim2Return(Aim2CandidateRepository store,Aim2CandidateRepository.Document doc)
    {
        var panel=OpenAttributeDialog("Trả về rà soát");
        var reason=DialogInput(panel,"Lý do trả về",.69f);
        AttributeButton(panel,"Trả hồ sơ",.41f,.72f,()=>RunAim2(()=>{
            store.Transition(doc,"Return",Aim2Actor,store.AsOf,reason.text.Trim());CloseAttributeDialog();
        },"Đã trả hồ sơ."),.04f,.15f);
        AttributeButton(panel,"Hủy",.75f,.96f,CloseAttributeDialog,.04f,.15f);
    }

    void OpenAim2Document(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset,Aim2CandidateRepository.Document parent)
    {
        var panel=OpenAttributeDialog("Bản nháp tài liệu");
        var name=DialogInput(panel,"Tên tài liệu",.69f);
        var body=DialogInput(panel,"Nội dung",.52f);
        if(parent!=null){name.text=parent.Name;name.readOnly=true;body.text=parent.Body;}
        AttributeButton(panel,"Lưu bản nháp",.41f,.72f,()=>RunAim2(()=>{
            store.DraftDocument(asset,parent,name.text.Trim(),body.text.Trim(),Aim2Actor);CloseAttributeDialog();
        },"Đã lưu bản nháp."),.04f,.15f);
        AttributeButton(panel,"Hủy",.75f,.96f,CloseAttributeDialog,.04f,.15f);
    }

    void RunAim2(Action operation,string message)
    {
        try { operation(); FinishAim2Write(message); RefreshInfo(); }
        catch(Exception error) { SetStatus(error.Message); }
    }

    void FinishAim2Write(string message)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        var store=controller.Aim2Candidate;
        if(store!=null){UttPersistInfrastructure(store.DatabasePath,gameObject.name,message);return;}
#endif
        SetStatus(message);
    }

    static string CdeState(string value)=>value switch
    {
        "WIP"=>"Đang soạn","Shared"=>"Đã chia sẻ","Published"=>"Đã phát hành","Archive"=>"Đã lưu trữ",
        _=>value,
    };
}

public sealed partial class RailwayBimDashboard
{
    UnityEngine.Texture2D trainingMediaTexture;
    static readonly string[] TrainingMediaSources={"FIELD_PHOTO","TECHNICAL_REFERENCE","MODEL_RENDER","VR_EVIDENCE","SIMULATED"};
    static readonly string[] TrainingMediaSourceLabels={"Ảnh thực địa","Ảnh kỹ thuật","Ảnh render model","Minh chứng VR","Ảnh minh họa"};

    void OpenTrainingMedia(Aim2CandidateRepository store,string target,string key,string filter="")
    {
        var panel=OpenInformationPanel(target=="Type"?"Hình ảnh dùng chung theo mẫu":"Hình ảnh hồ sơ",showCatalog:false);
        DialogText(panel,key,.82f,.89f,16);
        var entries=store.TrainingMedia(target,key);
        var sources=entries.Select(row=>row.Source).Distinct().Prepend("").ToArray();
        int selected=Array.IndexOf(sources,filter);
        AttributeButton(panel,filter==""?"Nguồn ảnh · Tất cả":"Nguồn ảnh · "+MediaSourceLabel(filter),.04f,.55f,
            ()=>OpenTrainingMedia(store,target,key,sources[(selected+1)%sources.Length]),.73f,.80f);
        var rows=entries.Where(item=>filter==""||item.Source==filter).ToArray();
        if(rows.Length==0)DialogText(panel,"Chưa có ảnh gắn với hồ sơ này.",.55f,.64f,18);
        ScrollInformation(panel,.17f,.70f,6,rows.Length,(row,index)=>{
            var item=rows[index];
            var button=AttributeButton(row,$"{item.Name} · {MediaSourceLabel(item.Source)}\n{item.Role} · {item.Captured ?? "Chưa có ngày chụp"}",
                .20f,.96f,()=>ViewTrainingMedia(store,item,()=>OpenTrainingMedia(store,target,key,filter)),.05f,1);
            var thumbnail=RailwayBimExplorer.Rect("Ảnh thu nhỏ",row);
            Place(thumbnail,.04f,.07f,.18f,.97f);
            try
            {
                var bytes=store.ReadTrainingThumbnail(item);
                if(bytes!=null)thumbnail.gameObject.AddComponent<RailwayTrainingThumbnail>().Load(bytes);
            }
            catch(System.IO.IOException) { button.name="Ảnh thu nhỏ không khả dụng"; }
        });
        if(UnityEngine.Application.platform!=UnityEngine.RuntimePlatform.WebGLPlayer&&
           UnityEngine.Application.platform!=UnityEngine.RuntimePlatform.Android&&
           !GetComponent<RailwayBimVrPresentation>().IsVr)
            AttributeButton(panel,"Thêm ảnh",.04f,.45f,()=>AddTrainingMedia(store,target,key),.04f,.14f);
        AttributeButton(panel,"Đóng",.74f,.96f,ReturnFromInformationDialog,.04f,.14f);
    }

    void AddTrainingMedia(Aim2CandidateRepository store,string target,string key)
    {
        string path=SFB.StandaloneFileBrowser.OpenFilePanel("Chọn ảnh BIM","",
            new[]{new SFB.ExtensionFilter("PNG hoặc JPEG","png","jpg","jpeg")},false).FirstOrDefault();
        if(string.IsNullOrEmpty(path))return;
        var file=new System.IO.FileInfo(path);
        if(file.Length>16*1024*1024)throw new System.IO.InvalidDataException("Ảnh vượt 16 MiB.");
        var bytes=System.IO.File.ReadAllBytes(path);
        var header=Aim2CandidateRepository.TrainingImageHeader(bytes);
        var panel=OpenInformationPanel("Thêm ảnh",showCatalog:false);
        int sourceIndex=2;
        var source=AttributeButton(panel,TrainingMediaSourceLabels[sourceIndex],.04f,.96f,()=>{},.71f,.81f);
        source.onClick.AddListener(()=>SetAttributeButton(source,TrainingMediaSourceLabels[sourceIndex=(sourceIndex+1)%TrainingMediaSources.Length]));
        var description=DialogInput(panel,"Chú thích",.58f);
        var date=DialogInput(panel,"Ngày chụp YYYY-MM-DD · tùy chọn",.46f);
        var role=DialogInput(panel,"Vai trò · ví dụ Trước bảo trì",.34f);
        AttributeButton(panel,"Lưu ảnh",.04f,.45f,()=>{
            var texture=new UnityEngine.Texture2D(2,2,UnityEngine.TextureFormat.RGBA32,false);
            try
            {
                if(!UnityEngine.ImageConversion.LoadImage(texture,bytes,true)||texture.width!=header.width||texture.height!=header.height)
                    throw new System.IO.InvalidDataException("Unity không giải mã được ảnh.");
                string media=store.AddTrainingMedia(bytes,texture.width,texture.height,file.Name,"Ảnh",TrainingMediaSources[sourceIndex],
                    description.text.Trim(),date.text.Trim(),target,key,string.IsNullOrWhiteSpace(role.text)?"Ảnh hồ sơ":role.text.Trim());
                SaveTrainingThumbnail(store,media,texture);
            }
            finally { Destroy(texture); }
            OpenTrainingMedia(store,target,key);
        },.04f,.14f);
        AttributeButton(panel,"Hủy",.74f,.96f,()=>OpenTrainingMedia(store,target,key),.04f,.14f);
    }

    void ViewTrainingMedia(Aim2CandidateRepository store,Aim2CandidateRepository.MediaEntry item,Action back)
    {
        var bytes=store.ReadTrainingMedia(item);
        var panel=OpenInformationPanel(item.Name,showCatalog:false);
        trainingMediaTexture=new UnityEngine.Texture2D(2,2,UnityEngine.TextureFormat.RGBA32,false);
        if(!UnityEngine.ImageConversion.LoadImage(trainingMediaTexture,bytes,true))
        {
            Destroy(trainingMediaTexture);
            trainingMediaTexture=null;
            throw new System.IO.InvalidDataException("Unity không giải mã được ảnh đã lưu.");
        }
        if(UnityEngine.Application.platform!=UnityEngine.RuntimePlatform.WebGLPlayer)
            SaveTrainingThumbnail(store,item.MediaId,trainingMediaTexture);
        var frame=RailwayBimExplorer.Rect("Khung ảnh",panel);
        Place(frame,.04f,.24f,.96f,.82f);
        var display=RailwayBimExplorer.Rect("Ảnh",frame);
        var image=display.gameObject.AddComponent<UnityEngine.UI.RawImage>();
        image.texture=trainingMediaTexture;
        image.raycastTarget=false;
        var fit=display.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
        fit.aspectMode=UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio=(float)item.Width/item.Height;
        DialogText(panel,MediaSourceLabel(item.Source)+" · "+item.Role+"  "+item.Description,.17f,.22f,15).richText=false;
        if(UnityEngine.Application.platform!=UnityEngine.RuntimePlatform.WebGLPlayer&&
            !GetComponent<RailwayBimVrPresentation>().IsVr)
        {
            AttributeButton(panel,"Sửa chú thích",.04f,.30f,()=>{
                var editor=OpenInformationPanel("Chú thích ảnh",showCatalog:false);
                var input=DialogInput(editor,"Chú thích dùng chung",.65f);
                input.text=item.Description;
                AttributeButton(editor,"Lưu",.04f,.46f,()=>{store.CaptionTrainingMedia(item,input.text.Trim());back();},.04f,.14f);
                AttributeButton(editor,"Hủy",.74f,.96f,back,.04f,.14f);
            },.04f,.14f);
            AttributeButton(panel,"Gỡ liên kết",.34f,.62f,()=>{
                var confirm=OpenInformationPanel("Gỡ liên kết ảnh",showCatalog:false);
                DialogText(confirm,"Chỉ gỡ liên kết đang xem. Tệp ảnh và các liên kết khác vẫn được giữ.",.64f,.82f,18);
                AttributeButton(confirm,"Xác nhận",.04f,.48f,()=>{store.UnlinkTrainingMedia(item);back();},.04f,.14f);
                AttributeButton(confirm,"Hủy",.74f,.96f,back,.04f,.14f);
            },.04f,.14f);
            AttributeButton(panel,"Chuyển liên kết",.04f,.35f,()=>MoveTrainingMediaLink(store,item,back),.82f,.89f);
        }
        AttributeButton(panel,"Quay lại",.74f,.96f,back,.04f,.14f);
    }

    void MoveTrainingMediaLink(Aim2CandidateRepository store,Aim2CandidateRepository.MediaEntry item,Action back)
    {
        var panel=OpenInformationPanel("Chuyển liên kết ảnh",showCatalog:false);
        string[] kinds={"Project","Section","Facility","Type","Asset","LifecycleRecord","SimulationSession"};
        string[] labels={"Dự án","Đoạn tuyến","Công trình","Mẫu","Tài sản","Hồ sơ vòng đời","Phiên thực hành"};
        int selected=Math.Max(0,Array.IndexOf(kinds,item.TargetKind));
        var category=AttributeButton(panel,labels[selected],.04f,.96f,()=>{},.72f,.81f);
        category.onClick.AddListener(()=>SetAttributeButton(category,labels[selected=(selected+1)%kinds.Length]));
        var key=DialogInput(panel,"Nhập mã hồ sơ đích",.57f);
        key.text=item.TargetKey;
        AttributeButton(panel,"Xác nhận chuyển",.04f,.48f,()=>{
            store.MoveTrainingMediaLink(item,kinds[selected],key.text.Trim(),item.Role);
            back();
        },.04f,.14f);
        AttributeButton(panel,"Hủy",.74f,.96f,back,.04f,.14f);
    }

    static string MediaSourceLabel(string source)
    {
        int index=Array.IndexOf(TrainingMediaSources,source);
        return index<0?source:TrainingMediaSourceLabels[index];
    }

    void SaveTrainingThumbnail(Aim2CandidateRepository store,string mediaId,UnityEngine.Texture source)
    {
        float scale=UnityEngine.Mathf.Min(1f,256f/UnityEngine.Mathf.Max(source.width,source.height));
        int width=UnityEngine.Mathf.Max(1,UnityEngine.Mathf.RoundToInt(source.width*scale));
        int height=UnityEngine.Mathf.Max(1,UnityEngine.Mathf.RoundToInt(source.height*scale));
        var prior=UnityEngine.RenderTexture.active;
        var buffer=UnityEngine.RenderTexture.GetTemporary(width,height,0,UnityEngine.RenderTextureFormat.ARGB32);
        var image=new UnityEngine.Texture2D(width,height,UnityEngine.TextureFormat.RGB24,false);
        try
        {
            UnityEngine.Graphics.Blit(source,buffer);
            UnityEngine.RenderTexture.active=buffer;
            image.ReadPixels(new UnityEngine.Rect(0,0,width,height),0,0);
            image.Apply();
            store.SaveTrainingThumbnail(mediaId,UnityEngine.ImageConversion.EncodeToPNG(image));
        }
        catch(System.IO.IOException) { SetStatus("Đã lưu ảnh gốc. Không tạo được ảnh thu nhỏ."); }
        finally
        {
            UnityEngine.RenderTexture.active=prior;
            UnityEngine.RenderTexture.ReleaseTemporary(buffer);
            Destroy(image);
        }
    }
}

sealed class RailwayTrainingThumbnail : UnityEngine.MonoBehaviour
{
    UnityEngine.Texture2D texture;
    internal void Load(byte[] bytes)
    {
        var dimensions=Aim2CandidateRepository.TrainingImageHeader(bytes);
        if(dimensions.width>256||dimensions.height>256)return;
        texture=new UnityEngine.Texture2D(2,2,UnityEngine.TextureFormat.RGBA32,false);
        if(!UnityEngine.ImageConversion.LoadImage(texture,bytes,true))return;
        var image=gameObject.AddComponent<UnityEngine.UI.RawImage>();
        image.raycastTarget=false;
        image.texture=texture;
    }
    void OnDestroy(){if(texture!=null)Destroy(texture);}
}

