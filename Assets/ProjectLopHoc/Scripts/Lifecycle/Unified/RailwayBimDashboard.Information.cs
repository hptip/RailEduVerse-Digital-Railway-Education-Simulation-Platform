using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using AssetColumn = Aim2CandidateRepository.AssetColumn;

public sealed partial class RailwayBimDashboard
{
    sealed class InformationScroll
    {
        readonly ScrollRect scroll;
        readonly RectTransform content;
        readonly RectTransform[] rows;
        readonly int visible;
        int count, first = -1;
        Action<int,int> bind;

        internal InformationScroll(RectTransform parent,float bottom,float top,int visible)
        {
            this.visible=visible;
            var frame=RailwayBimExplorer.Rect("Danh sách cuộn",parent);
            Place(frame,0,bottom,1,top);
            scroll=frame.gameObject.AddComponent<ScrollRect>();
            var viewport=RailwayBimExplorer.Rect("Vùng hiển thị",frame);
            Place(viewport,0,0,1,1);
            viewport.gameObject.AddComponent<Image>().color=Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            content=RailwayBimExplorer.Rect("Nội dung",viewport);
            Place(content,0,1,1,1);
            content.pivot=new Vector2(.5f,1);
            scroll.viewport=viewport;
            scroll.content=content;
            scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=45;

            var track=RailwayBimExplorer.Rect("Thanh cuộn",frame);
            Place(track,.975f,0,.995f,1);
            track.gameObject.AddComponent<Image>().color=InformationSurface;
            var handle=RailwayBimExplorer.Rect("Tay nắm",track);
            Place(handle,0,0,1,1);
            var thumb=handle.gameObject.AddComponent<Image>();
            thumb.color=InformationMuted;
            var scrollbar=track.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect=handle;
            scrollbar.targetGraphic=thumb;
            scrollbar.direction=Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar=scrollbar;
            scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;

            rows=new RectTransform[visible+2];
            for(int i=0;i<rows.Length;i++)
            {
                rows[i]=RailwayBimExplorer.Rect("Dòng",content);
                Place(rows[i],0,1,1,1);
                rows[i].pivot=new Vector2(.5f,1);
            }
            scroll.onValueChanged.AddListener(_=>Draw());
        }

        internal int Slots=>rows.Length;
        internal RectTransform Row(int slot)=>rows[slot];
        internal float Offset=>content.anchoredPosition.y;

        internal void Set(int total,Action<int,int> draw,bool reset=false,int reveal=-1)
        {
            count=total;
            bind=draw;
            scroll.StopMovement();
            var height=scroll.viewport.rect.height/visible;
            var offset=reveal>=0?reveal*height:reset?0:Offset;
            content.sizeDelta=new Vector2(0,count*height);
            Restore(offset);
        }

        internal void Restore(float offset)
        {
            content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,Mathf.Max(0,content.rect.height-scroll.viewport.rect.height)));
            first=-1;
            Draw();
        }

        void Draw()
        {
            float height=scroll.viewport.rect.height/visible;
            if(bind==null||height<=0)return;
            bool resized=!Mathf.Approximately(content.sizeDelta.y,count*height);
            if(resized)content.sizeDelta=new Vector2(0,count*height);
            int start=Mathf.Clamp(Mathf.FloorToInt(Offset/height),0,Mathf.Max(0,count-visible));
            if(start==first&&!resized)return;
            first=start;
            for(int i=0;i<rows.Length;i++)
            {
                int index=start+i;
                var row=rows[i];
                row.gameObject.SetActive(index<count);
                if(index>=count)continue;
                row.anchoredPosition=new Vector2(0,-index*height);
                row.sizeDelta=new Vector2(0,height);
                bind(i,index);
            }
        }
    }

    InformationScroll ScrollInformation(RectTransform panel,float bottom,float top,int visible,int count,
        Action<RectTransform,int> draw)
    {
        var list=new InformationScroll(panel,bottom,top,visible);
        list.Set(count,(slot,index)=>{
            var row=list.Row(slot);
            for(int i=row.childCount-1;i>=0;i--)
            {
                var child=row.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            draw(row,index);
        });
        return list;
    }

    Camera informationCamera;
    static readonly Color32 InformationBackground=new(243,247,250,255);
    static readonly Color32 InformationSurface=new(235,243,249,255);
    static readonly Color32 InformationMuted=new(74,101,125,255);
    static readonly Color32 InformationInk=new(20,43,64,255);
    RectTransform informationBody;
    RectTransform informationCanvas;
    internal static bool StandaloneInformationOpen { get; private set; }

    internal static void OpenInformationFromMenu()
    {
        var viewer=FindFirstObjectByType<RailwayBimDashboard>();
        if(StandaloneInformationOpen)return;
        if(viewer!=null&&viewer.explorer!=null&&viewer.controller.Aim2Candidate is { Version:4 } store)
        {
            viewer.OpenInformationManagement(store,viewer.SelectedAim2Asset(store)?.AssetId);
            return;
        }
        var root=new GameObject("Quản lý thông tin AIM",typeof(RectTransform));
        root.SetActive(false);
        var canvas=root.AddComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=500;
        var scaler=root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1366,768);
        root.AddComponent<GraphicRaycaster>();
        if(EventSystem.current==null)
        {
            var events=new GameObject("Điều khiển giao diện AIM",typeof(EventSystem));
            events.transform.SetParent(root.transform,false);
#if ENABLE_INPUT_SYSTEM
            events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
        }
        var dashboard=root.AddComponent<RailwayBimDashboard>();
        dashboard.informationCanvas=(RectTransform)root.transform;
        dashboard.controller=root.AddComponent<RailwayBimController>();
        dashboard.controller.InformationOnly=true;
        var templates=RailwayBimExplorer.Rect("Mẫu giao diện",root.transform);
        templates.gameObject.SetActive(false);
        var button=RailwayBimExplorer.Rect("Nút",templates);
        dashboard.itemTemplate=button.gameObject.AddComponent<Button>();
        dashboard.itemTemplate.targetGraphic=button.gameObject.AddComponent<Image>();
        var label=RailwayBimExplorer.Rect("Nhãn",button).gameObject.AddComponent<TextMeshProUGUI>();
        RailwayBimExplorer.Fill(label.rectTransform,6,0,6,0);
        label.font=UttProjectFonts.Vietnamese??TMP_Settings.defaultFontAsset;
        label.raycastTarget=false;
        var field=RailwayBimExplorer.Rect("Ô nhập",templates);
        var input=dashboard.inputTemplate=field.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic=field.gameObject.AddComponent<Image>();
        input.lineType=TMP_InputField.LineType.SingleLine;
        input.textViewport=RailwayBimExplorer.Rect("Vùng nhập",field);
        RailwayBimExplorer.Fill(input.textViewport,9,2,9,2);
        input.textViewport.gameObject.AddComponent<RectMask2D>();
        input.textComponent=RailwayBimExplorer.Text("Giá trị",input.textViewport,dashboard.itemTemplate,16);
        RailwayBimExplorer.Fill(input.textComponent.rectTransform);
        var placeholder=RailwayBimExplorer.Text("Gợi ý",input.textViewport,dashboard.itemTemplate,16);
        RailwayBimExplorer.Fill(placeholder.rectTransform);
        input.placeholder=placeholder;
        dashboard.status=RailwayBimExplorer.Text("Thông báo AIM",root.transform,dashboard.itemTemplate,15);
        Place(dashboard.status.rectTransform,.025f,0,.975f,.06f);
        dashboard.status.color=InformationInk;
        StandaloneInformationOpen=true;
        Cursor.lockState=CursorLockMode.None;
        Cursor.visible=true;
        root.SetActive(true);
    }

    void ShowStandaloneInformation()
    {
        if(controller.Aim2Candidate is { Version:4 } store)
        {
            OpenInformationManagement(store,null);
            return;
        }
        var panel=OpenInformationPanel("Quản lý thông tin");
        DialogText(panel,controller.Aim2StartupIssue??"Chưa cấu hình kho AIM v4 cho phiên Editor.",.32f,.82f,21);
        InformationButton(panel,"Quay lại",.04f,.35f,CloseStandaloneInformation,.07f,.17f,true);
    }

    void CloseStandaloneInformation()
    {
        StandaloneInformationOpen=false;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    void ReturnFromInformationDialog()
    {
        if(informationCanvas!=null && controller.Aim2Candidate is { Version:4 } store)
            OpenInformationManagement(store,null);
        else
            CloseAttributeDialog();
    }

    RectTransform OpenInformationPanel(string title,bool home=false,bool showCatalog=true)
    {
        var panel=OpenAttributeDialog(title,keepVisibleAcrossTabs:true);
        if(informationCanvas!=null)status.transform.SetAsLastSibling();
        panel.GetComponent<Image>().color=InformationBackground;
        var heading=panel.GetComponentInChildren<TMP_Text>(true);
        Place(heading.rectTransform,.04f,.923f,.96f,.985f);
        heading.fontSize=32;
        heading.fontStyle=FontStyles.Bold;
        var presentation=GetComponent<RailwayBimVrPresentation>();
        if(explorer!=null&&presentation!=null&&!presentation.IsVr)
        {
            panel.SetParent(presentation.dashboardCanvas.transform,false);
            Place(panel,0,0,1,1);
            panel.SetAsLastSibling();
            var camera=controller.cameraController?.GetComponent<Camera>();
            if(camera!=null&&camera.enabled){informationCamera=camera;camera.enabled=false;}
        }
        if(home)return panel;
        var header=RailwayBimExplorer.Decoration("Thanh điều hướng",panel,new Color32(18,43,67,255));
        Place(header.rectTransform,0,.90f,1,1);
        heading.transform.SetAsLastSibling();
        Place(heading.rectTransform,.025f,.90f,.76f,1);
        heading.fontSize=26;
        heading.color=Color.white;
        var store=controller.Aim2Candidate;
        if(showCatalog&&store!=null)
            InformationButton(panel,"Danh mục tài sản",.79f,.975f,()=>OpenInformationManagement(store,null),.916f,.978f,true);
        informationBody=RailwayBimExplorer.Rect("Nội dung quản lý",panel);
        Place(informationBody,.021f,.022f,.979f,.88f);
        informationBody.gameObject.AddComponent<Image>().color=Color.white;
        return informationBody;
    }

    Button InformationButton(RectTransform panel,string caption,float left,float right,Action action,float bottom,float top,
        bool primary=false,bool row=false)
    {
        var button=AttributeButton(panel,caption,left,right,action,bottom,top);
        StyleInformationButton(button,primary);
        var label=button.GetComponentInChildren<TMP_Text>(true);
        label.enableAutoSizing=false;
        label.fontSize=16;
        label.fontStyle=row?FontStyles.Normal:FontStyles.Bold;
        label.alignment=row?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Midline;
        label.margin=Vector4.zero;
        if(row)label.text="";
        return button;
    }

    static void StyleInformationButton(Button button,bool primary)
    {
        var colors=button.colors;
        colors.normalColor=primary?new Color32(18,97,166,255):InformationSurface;
        colors.highlightedColor=primary?new Color32(15,82,142,255):new Color32(210,232,252,255);
        colors.selectedColor=colors.highlightedColor;
        colors.pressedColor=primary?new Color32(12,65,116,255):new Color32(183,217,247,255);
        colors.disabledColor=new Color32(220,228,235,255);
        button.colors=colors;
        button.GetComponentInChildren<TMP_Text>(true).color=primary?Color.white:InformationInk;
    }

    TMP_Text InformationCell(RectTransform parent,string value,float left,float right,float bottom,float top,
        float size,bool secondary)
    {
        var text=RailwayBimExplorer.Text("Cột dữ liệu",parent,itemTemplate,size);
        text.richText=false;
        text.text=value;
        Place(text.rectTransform,left,bottom,right,top);
        text.color=secondary?InformationMuted:InformationInk;
        text.raycastTarget=false;
        return text;
    }

    TMP_InputField InformationInput(RectTransform panel,string placeholder,float left,float right,float bottom,float top)
    {
        var input=DialogInput(panel,placeholder,bottom);
        Place((RectTransform)input.transform,left,bottom,right,top);
        if(input.targetGraphic!=null)input.targetGraphic.color=InformationSurface;
        input.textComponent.color=InformationInk;
        input.textComponent.fontSize=17;
        input.textComponent.alignment=TextAlignmentOptions.MidlineLeft;
        if(input.placeholder is TMP_Text hint)
        {
            hint.color=InformationMuted;
            hint.fontSize=17;
            hint.alignment=TextAlignmentOptions.MidlineLeft;
        }
        return input;
    }

    void RestoreInformationCamera()
    {
        if(informationCamera!=null)informationCamera.enabled=true;
        informationCamera=null;
    }

    readonly System.Collections.Generic.HashSet<string> expandedInformationNodes=new(StringComparer.Ordinal);
    readonly HashSet<string> informationMarkedAssets=new(StringComparer.Ordinal);
    Aim2CandidateRepository.DataViewSpec informationAllMatching;
    int informationMatchingCount;
    static string pendingInformationViewerKey;
    string informationScope,informationScopeName,informationType,informationSearch="",informationTreeTerm="",informationSelected;
    string informationSystem,informationModel;
    bool informationDescending,informationTreeHidden;
    static readonly AssetColumn[] defaultInformationColumns={AssetColumn.Name,AssetColumn.Id,AssetColumn.Section,AssetColumn.System,AssetColumn.Level};
    readonly List<AssetColumn> informationColumns=new();
    readonly HashSet<AssetColumn> informationHiddenColumns=new();
    readonly Dictionary<AssetColumn,int> informationColumnWeights=new();
    string informationPreferencesKey;
    int informationLifecycleStage;
    string informationTab="Overview";
    Aim2CandidateRepository informationStore;

    [Serializable] sealed class InformationColumnPreferences
    {
        public AssetColumn[] Order;
        public AssetColumn[] Hidden;
        public int[] Widths;
        public bool Descending;
        public bool TreeHidden;
    }

    void LoadInformationColumns()
    {
        informationColumns.Clear();
        informationColumns.AddRange(defaultInformationColumns);
        informationHiddenColumns.Clear();
        informationHiddenColumns.Add(AssetColumn.Level);
        informationColumnWeights.Clear();
        foreach(var column in defaultInformationColumns)
            informationColumnWeights[column]=column==AssetColumn.Name||column==AssetColumn.Id?5:2;
        informationDescending=informationTreeHidden=false;
        string json=PlayerPrefs.GetString(informationPreferencesKey,"");
        if(json.Length==0)return;
        InformationColumnPreferences prefs;
        try { prefs=JsonUtility.FromJson<InformationColumnPreferences>(json); }
        catch(ArgumentException) { return; }
        if(prefs?.Order==null||prefs.Hidden==null||prefs.Widths==null||
            prefs.Order.Length!=defaultInformationColumns.Length||prefs.Widths.Length!=prefs.Order.Length||
            !new HashSet<AssetColumn>(prefs.Order).SetEquals(defaultInformationColumns)||
            prefs.Hidden.Any(column=>!informationColumnWeights.ContainsKey(column))||
            prefs.Hidden.Distinct().Count()>=prefs.Order.Length||prefs.Widths.Any(width=>width<2||width>10))return;
        informationColumns.Clear();
        informationColumns.AddRange(prefs.Order);
        informationHiddenColumns.Clear();
        informationHiddenColumns.UnionWith(prefs.Hidden);
        for(int i=0;i<prefs.Order.Length;i++)informationColumnWeights[prefs.Order[i]]=prefs.Widths[i];
        informationDescending=prefs.Descending;
        informationTreeHidden=prefs.TreeHidden;
    }

    void SaveInformationColumns()
    {
        var prefs=new InformationColumnPreferences
        {
            Order=informationColumns.ToArray(),
            Hidden=informationHiddenColumns.ToArray(),
            Widths=informationColumns.Select(column=>informationColumnWeights[column]).ToArray(),
            Descending=informationDescending,
            TreeHidden=informationTreeHidden
        };
        PlayerPrefs.SetString(informationPreferencesKey,JsonUtility.ToJson(prefs));
        PlayerPrefs.Save();
    }

    void OpenInformationManagement(Aim2CandidateRepository store,string selectedId)
    {
        string prefsKey="RailEduVerse.AIM.AssetGrid.v1."+UttSession.UserId+"."+UttSession.Username;
        if(informationStore!=store||informationPreferencesKey!=prefsKey)
        {
            informationStore=store;
            informationPreferencesKey=prefsKey;
            LoadInformationColumns();
            expandedInformationNodes.Clear();
            informationMarkedAssets.Clear();
            informationAllMatching=null;
            informationScope=informationScopeName=informationType=informationSelected=null;
            informationSystem=informationModel=null;
            informationSearch=informationTreeTerm="";
            informationLifecycleStage=0;
            informationTab="Overview";
        }
        bool revealSelected=!string.IsNullOrEmpty(selectedId)&&selectedId!=informationSelected;
        if(revealSelected)informationSelected=selectedId;

        const int gridVisibleRows=9,treeVisibleRows=12;
        var panel=OpenInformationPanel("Quản lý thông tin",true);
        panel.GetComponent<Image>().color=new Color32(243,247,250,255);
        var heading=panel.GetComponentInChildren<TMP_Text>(true);
        Bar(panel,.0f,1f,.912f,1f,new Color32(18,43,67,255));
        heading.transform.SetAsLastSibling();
        Place(heading.rectTransform,.025f,.925f,.71f,.985f);
        heading.fontSize=29;

        var navy=new Color32(20,43,64,255);
        var muted=new Color32(74,101,125,255);
        var selection=new Color32(226,241,255,255);
        var surface=new Color32(255,255,255,255);
        var tree=Card("Cây BIM",.021f,.213f,.085f,.812f);
        var grid=Card("Danh mục tài sản",.223f,.722f,.085f,.812f);
        var detail=Card("Hồ sơ tài sản",.732f,.980f,.085f,.812f);
        tree.gameObject.SetActive(!informationTreeHidden);
        if(informationTreeHidden)Place(grid,.021f,.085f,.722f,.812f);
        Action home=()=>OpenInformationManagement(store,null);
        Action refreshGrid=null,refreshAsset=null;

        LightButton(panel,informationCanvas!=null?"Quay lại ứng dụng":"Khám phá BIM",.82f,.978f,
            informationCanvas!=null?CloseStandaloneInformation:CloseAttributeDialog,.927f,.981f,true);
        LightButton(panel,informationTreeHidden?"Mở cây BIM":"Thu gọn cây BIM",.64f,.805f,()=>{
            informationTreeHidden=!informationTreeHidden;
            SaveInformationColumns();
            home();
        },.927f,.981f,true);
        LightButton(panel,"Danh mục tài sản",.021f,.153f,()=>{refreshGrid();refreshAsset();},.837f,.890f,true);
        LightButton(panel,"Mẫu cấu kiện",.160f,.268f,()=>OpenInformationModels(store),.837f,.890f);
        LightButton(panel,"Nhật ký",.275f,.357f,()=>OpenInformationJournal(store,informationSelected),.837f,.890f);
        LightButton(panel,"Danh mục mã",.364f,.470f,()=>OpenRegistryCatalog(store),.837f,.890f);
        LightButton(panel,"Giải mã AssetID",.477f,.604f,()=>OpenAssetDecoder(store,informationSelected),.837f,.890f);
        LightButton(panel,"Xuất Excel",.611f,.712f,()=>OpenAim2Export(store),.837f,.890f);
        LightButton(panel,"Nhập Excel",.719f,.816f,()=>TryAim2Excel(true),.837f,.890f);
        var role=LightButton(panel,"Vai trò · "+aim2Roles[aim2Person],.823f,.978f,()=>{},.837f,.890f);
        role.onClick.AddListener(()=>{
            SetAttributeButton(role,"Vai trò · "+aim2Roles[aim2Person=(aim2Person+1)%aim2Roles.Length]);
            refreshGrid();
        });

        Label(tree,"Cây BIM",.06f,.96f,.899f,.99f,20,true);
        var findTree=Input(tree,"Tìm nhánh hoặc mã",.06f,.94f,.812f,.892f,informationTreeTerm);
        var treeList=new InformationScroll(tree,.026f,.799f,treeVisibleRows);
        var treeRows=new (Button toggle,Button select,TMP_Text text)[treeList.Slots];
        var visibleTree=new (Aim2CandidateRepository.InformationNode node,int depth)[treeList.Slots];

        var branchCache=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<Aim2CandidateRepository.InformationNode>>(StringComparer.Ordinal);
        var roots=store.InformationChildren(null);
        if(expandedInformationNodes.Count==0)
            foreach(var root in roots)expandedInformationNodes.Add(root.AssetKey);

        Label(grid,"Danh mục tài sản",.036f,.96f,.900f,.99f,21,true);
        LightButton(grid,"Cột hiển thị",.77f,.964f,OpenColumns,.920f,.983f);
        var scopeTitle=Label(grid,"",.036f,.49f,.847f,.904f,14,false);
        var findAsset=Input(grid,"Tìm tên hoặc AssetID",.036f,.65f,.738f,.822f,informationSearch);
        var types=store.InformationTypes();
        var typeLabel=informationType==null?"Mọi loại":types.FirstOrDefault(t=>t.Key==informationType)?.Label??"Mọi loại";
        LightButton(grid,"Bộ lọc",.77f,.964f,OpenFilters,.845f,.906f);
        var selectAll=LightButton(grid,"Chọn kết quả lọc",.50f,.75f,()=>{},.845f,.906f);
        LightButton(grid,typeLabel,.67f,.964f,()=>PickType(),.738f,.822f);
        Bar(grid,.035f,.965f,.653f,.719f,new Color32(237,244,249,255));
        Label(grid,"Chọn",.05f,.135f,.653f,.719f,13,false);
        var visibleColumns=informationColumns.Where(column=>!informationHiddenColumns.Contains(column)).ToArray();
        var edges=new float[visibleColumns.Length+1];
        int totalWeight=visibleColumns.Sum(column=>informationColumnWeights[column]);
        edges[0]=.15f;
        for(int i=0;i<visibleColumns.Length;i++)
        {
            var column=visibleColumns[i];
            edges[i+1]=edges[i]+.805f*informationColumnWeights[column]/totalWeight;
            string caption=Aim2CandidateRepository.AssetColumnCaption(column);
            if(column==AssetColumn.Id)
                LightButton(grid,informationDescending?"Mã tài sản ↓":"Mã tài sản ↑",edges[i],edges[i+1],()=>{
                    informationDescending=!informationDescending;
                    
                    SaveInformationColumns();
                    home();
                },.653f,.719f);
            else
                Label(grid,caption,edges[i]+.006f,edges[i+1],.653f,.719f,14,true);
        }

        var gridList=new InformationScroll(grid,.120f,.650f,gridVisibleRows);
        var assets=new Aim2CandidateRepository.Asset[gridList.Slots];
        var rows=new (Button mark,Button button,TMP_Text[] cells)[gridList.Slots];
        var noRows=Label(grid,"Không tìm thấy tài sản trong phạm vi này.",.055f,.94f,.455f,.59f,17,false);
        var countLabel=Label(grid,"",.59f,.96f,.028f,.104f,14,false);
        Aim2CandidateRepository.DataViewSpec drawnView=null;
        List<Aim2CandidateRepository.Asset> gridWindow=null;
        int gridWindowStart=0,gridCount=0;
        var export=LightButton(grid,"Xuất kết quả lọc",.035f,.352f,()=>
            DownloadAim2Excel(path=>store.ExportInformationAssets(path,CurrentView(),
                SelectionCount()==0?null:IsMarked,visibleColumns),"AIM4_KetQuaLoc",true),.028f,.104f,true);
        var batch=LightButton(grid,"Sửa hàng loạt",.365f,.559f,()=>OpenInformationBatch(store),.028f,.104f);

        var detailTitle=Label(detail,"Hồ sơ tài sản",.06f,.94f,.874f,.98f,20,true);
        var detailId=Label(detail,"",.06f,.94f,.814f,.877f,13,false);
        var tabButtons=new Button[3];
        var tabs=new[]{("Overview","Tổng quan"),("Technical","Thông số"),("Lifecycle","Vòng đời")};
        for(int i=0;i<tabs.Length;i++)
        {
            var entry=tabs[i];
            float left=.06f+i*.3f;
            tabButtons[i]=LightButton(detail,entry.Item2,left,left+.28f,()=>{
                informationTab=entry.Item1;refreshAsset();
            },.727f,.796f);
        }
        var stageButtons=new Button[6];
        for(int i=0;i<stageButtons.Length;i++)
        {
            int slot=i;
            float left=.06f+i*.15f;
            stageButtons[i]=LightButton(detail,(i+1).ToString(),left,left+.13f,()=>{
                informationLifecycleStage=slot;refreshAsset();
            },.648f,.711f);
            stageButtons[i].name=RailwayBimStages.All[i].name;
        }
        var recordTitle=Label(detail,"",.06f,.94f,.574f,.643f,15,true);
        var detailList=new InformationScroll(detail,.112f,.56f,4);
        var recordLabels=new (TMP_Text key,TMP_Text value)[detailList.Slots];
        for(int i=0;i<recordLabels.Length;i++)
        {
            var row=detailList.Row(i);
            recordLabels[i]=(Label(row,"",.06f,.94f,.53f,1,12,false),
                Label(row,"",.06f,.94f,.04f,.55f,15,true));
        }
        var decode=LightButton(detail,"Giải mã",.06f,.34f,()=>OpenAssetDecoder(store,informationSelected),.024f,.099f);
        var locate=LightButton(detail,"Định vị BIM",.36f,.64f,()=>LocateInformationAsset(store,informationSelected),.024f,.099f);
        var edit=LightButton(detail,"Mở hồ sơ",.66f,.94f,()=>{
            var stage=informationTab=="Lifecycle"?RailwayBimStages.All[informationLifecycleStage].key:"Technical";
            OpenInformationAsset(store,informationSelected,stage);
        },.024f,.099f,true);

        refreshGrid=DrawGrid;refreshAsset=DrawAsset;
        for(int i=0;i<treeRows.Length;i++)
        {
            int slot=i;
            var row=treeList.Row(i);
            var toggle=LightButton(row,"",.05f,.13f,()=>{
                var key=visibleTree[slot].node.AssetKey;
                if(!expandedInformationNodes.Add(key))expandedInformationNodes.Remove(key);
                DrawTree();
            },.06f,1);
            var choose=LightButton(row,"",.15f,.95f,()=>{
                var node=visibleTree[slot].node;
                var scope=node.ParentKey==null?null:node.AssetKey;
                if(informationScope!=scope)ClearInformationSelection();
                informationScope=scope;
                informationScopeName=node.DisplayName;
                informationSelected=node.AssetId;
                
                DrawTree();DrawGrid();DrawAsset();
            },.06f,1);
            var label=choose.GetComponentInChildren<TMP_Text>(true);
            label.alignment=TextAlignmentOptions.MidlineLeft;
            treeRows[i]=(toggle,choose,label);
        }
        for(int i=0;i<rows.Length;i++)
        {
            int slot=i;
            var container=gridList.Row(i);
            var mark=LightButton(container,"",.039f,.131f,()=>{
                var id=assets[slot].AssetId;
                if(!informationMarkedAssets.Add(id))informationMarkedAssets.Remove(id);
                DrawGrid();
            },.06f,1);
            var button=LightButton(container,"",.138f,.965f,()=>{
                informationSelected=assets[slot].AssetId;
                Reveal(assets[slot].AssetKey);DrawGrid();DrawAsset();
            },.06f,1);
            var row=(RectTransform)button.transform;
            var cells=new TMP_Text[visibleColumns.Length];
            for(int j=0;j<cells.Length;j++)
            {
                float left=(edges[j]-.138f)/.827f;
                float right=(edges[j+1]-.138f)/.827f;
                var column=visibleColumns[j];
                cells[j]=Label(row,"",left+.006f,right-.006f,0,1,column==AssetColumn.Id?11:14,column==AssetColumn.Name);
                cells[j].textWrappingMode=TextWrappingModes.NoWrap;
            }
            rows[i]=(mark,button,cells);
        }
        findTree.onValueChanged.AddListener(term=>Run(()=>{
            informationTreeTerm=term;DrawTree(reset:true);
        }));
        findAsset.onValueChanged.AddListener(term=>Run(()=>{
            ClearInformationSelection();
            informationSearch=term;DrawGrid();
        }));
        selectAll.onClick.AddListener(()=>Run(()=>{
            if(informationAllMatching!=null)informationAllMatching=null;
            else
            {
                informationAllMatching=CurrentView();
                informationMatchingCount=store.CountInformationAssets(informationAllMatching);
            }
            informationMarkedAssets.Clear();
            DrawGrid();
        }));

        if(revealSelected&&store.Resolve(selectedId) is {} selected)Reveal(selected.AssetKey);
        else DrawTree();
        DrawGrid();DrawAsset();

        RectTransform Card(string label,float left,float right,float bottom,float top)
        {
            var rect=RailwayBimExplorer.Rect(label,panel);
            Place(rect,left,bottom,right,top);
            rect.gameObject.AddComponent<Image>().color=surface;
            return rect;
        }

        void Bar(RectTransform parent,float left,float right,float bottom,float top,Color color)
        {
            var background=RailwayBimExplorer.Decoration("Nền",parent,color);
            Place(background.rectTransform,left,bottom,right,top);
        }

        TMP_Text Label(RectTransform parent,string value,float left,float right,float bottom,float top,float size,bool strong)
        {
            var text=InformationCell(parent,value,left,right,bottom,top,size,false);
            text.color=strong?navy:muted;
            if(strong)text.fontStyle=FontStyles.Bold;
            return text;
        }

        Button LightButton(RectTransform parent,string value,float left,float right,Action action,float bottom,float top,bool primary=false)
        {
            var button=InformationButton(parent,value,left,right,action,bottom,top,primary);
            if(primary)return button;
            var label=button.GetComponentInChildren<TMP_Text>(true);
            label.color=navy;
            label.fontSize=14;
            var colors=button.colors;
            colors.normalColor=surface;colors.highlightedColor=selection;colors.selectedColor=selection;
            colors.pressedColor=new Color32(194,224,251,255);colors.disabledColor=new Color32(237,243,248,255);
            button.colors=colors;
            return button;
        }

        TMP_InputField Input(RectTransform parent,string placeholder,float left,float right,float bottom,float top,string value)
        {
            var input=InformationInput(parent,placeholder,left,right,bottom,top);
            input.text=value;
            input.targetGraphic.color=new Color32(237,244,249,255);
            input.textComponent.color=navy;
            input.textComponent.margin=new Vector4(7f,0f,5f,0f);
            input.placeholder.color=muted;
            return input;
        }

        void Mark(Button button,bool selected)
        {
            var colors=button.colors;
            colors.normalColor=selected?selection:surface;
            button.colors=colors;
        }

        void Reveal(string assetKey)
        {
            foreach(var item in store.InformationAncestors(assetKey))
                if(item.AssetKey!=assetKey)expandedInformationNodes.Add(item.AssetKey);
            DrawTree(informationSelected);
        }

        void DrawTree(string reveal=null,bool reset=false)
        {
            var flattened=new System.Collections.Generic.List<(Aim2CandidateRepository.InformationNode node,int depth)>();
            string term=informationTreeTerm.Trim();
            var hits=term.Length==0?null:store.SearchInformationTree(term).ToLookup(n=>n.ParentKey);
            foreach(var root in hits==null?roots.AsEnumerable():hits[null])Add(root,0);
            int revealIndex=reveal==null?-1:flattened.FindIndex(row=>row.node.AssetId==reveal);
            treeList.Set(flattened.Count,(i,index)=>{
                var row=treeRows[i];
                var item=visibleTree[i]=flattened[index];
                row.select.gameObject.SetActive(item.node!=null);
                row.toggle.gameObject.SetActive(item.node?.HasChildren==1&&hits==null);
                if(item.node==null)return;
                float left=.05f+.047f*Math.Min(item.depth,5);
                var toggleRect=(RectTransform)row.toggle.transform;
                var selectRect=(RectTransform)row.select.transform;
                Place(toggleRect,left,toggleRect.anchorMin.y,left+.085f,toggleRect.anchorMax.y);
                Place(selectRect,left+.089f,selectRect.anchorMin.y,.96f,selectRect.anchorMax.y);
                SetAttributeButton(row.toggle,expandedInformationNodes.Contains(item.node.AssetKey)?"−":"+");
                row.toggle.name="Mở nhánh "+item.node.AssetId;
                row.select.name="Cây BIM "+item.node.AssetId;
                row.text.text=item.node.DisplayName;
                Mark(row.select,item.node.AssetId==informationSelected);
            },reset,revealIndex);

            void Add(Aim2CandidateRepository.InformationNode node,int depth)
            {
                flattened.Add((node,depth));
                if(hits!=null){foreach(var child in hits[node.AssetKey])Add(child,depth+1);return;}
                if(node.HasChildren==0||!expandedInformationNodes.Contains(node.AssetKey))return;
                if(!branchCache.TryGetValue(node.AssetKey,out var children))
                    branchCache[node.AssetKey]=children=store.InformationChildren(node.AssetKey);
                foreach(var child in children)Add(child,depth+1);
            }
        }

        Aim2CandidateRepository.DataViewSpec CurrentView()=>
            new(informationSearch,null,informationType,informationScope,informationSystem,informationModel,informationDescending);

        bool IsMarked(string id)=>(informationAllMatching!=null)^informationMarkedAssets.Contains(id);
        int SelectionCount()=>informationAllMatching==null?informationMarkedAssets.Count:
            Math.Max(0,informationMatchingCount-informationMarkedAssets.Count);

        void DrawGrid()
        {
            var view=CurrentView();
            bool reset=drawnView==null||drawnView.Search!=view.Search||drawnView.Type!=view.Type||drawnView.Scope!=view.Scope||
                drawnView.System!=view.System||drawnView.Model!=view.Model||drawnView.Descending!=view.Descending;
            if(reset)
            {
                drawnView=view;
                gridWindow=null;
                gridCount=store.CountInformationAssets(view);
            }
            var markedView=informationAllMatching;
            if(markedView!=null&&(markedView.Search!=view.Search||markedView.Scope!=view.Scope||
                markedView.Type!=view.Type||markedView.System!=view.System||markedView.Model!=view.Model))
            {
                informationAllMatching=null;
                informationMarkedAssets.Clear();
            }
            scopeTitle.text=informationScopeName??"Toàn tuyến Yên Tử – Hạ Long Xanh";
            if(informationType!=null)scopeTitle.text+="  /  "+typeLabel;
            noRows.gameObject.SetActive(gridCount==0);
            countLabel.text=$"{gridCount:N0} tài sản";
            int selectedCount=SelectionCount();
            SetAttributeButton(selectAll,informationAllMatching==null?"Chọn kết quả lọc":"Bỏ chọn tất cả");
            selectAll.interactable=gridCount>0||informationAllMatching!=null;
            SetAttributeButton(export,selectedCount==0?"Xuất kết quả lọc":"Xuất phần đã chọn");
            SetAttributeButton(batch,selectedCount==0?"Sửa hàng loạt":$"Sửa {selectedCount:N0} tài sản");
            batch.interactable=Aim2Actor=="operator"&&store.Version==4&&selectedCount>0;
            gridList.Set(gridCount,(i,index)=>{
                if(gridWindow==null||index<gridWindowStart||index>=gridWindowStart+gridWindow.Count)
                {
                    gridWindowStart=index/64*64;
                    gridWindow=store.InformationAssets(view,null,64,gridWindowStart);
                }
                var row=rows[i];
                var value=assets[i]=gridWindow.ElementAtOrDefault(index-gridWindowStart);
                row.button.gameObject.SetActive(value!=null);
                row.mark.gameObject.SetActive(value!=null);
                if(value==null)return;
                bool marked=IsMarked(value.AssetId);
                row.mark.name="Đánh dấu "+value.AssetId;
                SetAttributeButton(row.mark,marked?"Đã chọn":"+");
                Mark(row.mark,marked);
                row.button.name="Tài sản "+value.AssetId;
                for(int column=0;column<visibleColumns.Length;column++)
                    row.cells[column].text=Aim2CandidateRepository.AssetColumnValue(value,visibleColumns[column]);
                Mark(row.button,value.AssetId==informationSelected);
            },reset);
        }

        void DrawAsset()
        {
            var asset=store.Resolve(informationSelected);
            detailTitle.text=asset?.DisplayName??"Hồ sơ tài sản";
            detailId.text=asset?.AssetId??"Chọn một tài sản để xem hồ sơ.";
            decode.interactable=locate.interactable=edit.interactable=asset!=null;
            for(int i=0;i<tabs.Length;i++)
            {
                tabButtons[i].interactable=asset!=null;
                Mark(tabButtons[i],tabs[i].Item1==informationTab);
            }
            bool lifecycle=asset!=null&&informationTab=="Lifecycle";
            for(int i=0;i<stageButtons.Length;i++)
            {
                stageButtons[i].gameObject.SetActive(lifecycle);
                Mark(stageButtons[i],i==informationLifecycleStage);
            }
            var stage=RailwayBimStages.All[informationLifecycleStage];
            var records=asset==null?new System.Collections.Generic.List<Aim2CandidateRepository.Row>():
                informationTab switch {
                    "Technical"=>store.Technical(asset),
                    "Lifecycle"=>store.Stage(asset,stage.key),
                    _=>new System.Collections.Generic.List<Aim2CandidateRepository.Row>{
                        new(){Label="Mẫu cấu kiện",Value=asset.TypeName},
                        new(){Label="Cấp tài sản",Value=RailwayBimVietnamese.Text(asset.Level)},
                        new(){Label="Đoạn / hệ thống",Value=asset.Section+" / "+asset.System},
                        new(){Label="Mã tài sản cha",Value=asset.ParentId}
                    }
                };
            recordTitle.text=asset==null?"":records.Count==0?"Chưa có dữ liệu":
                lifecycle?stage.name:informationTab=="Technical"?"Thông số áp dụng":"Nhận diện";
            detailList.Set(records.Count,(i,index)=>{
                var record=records[index];
                recordLabels[i].key.text=record.Label;
                recordLabels[i].value.text=string.IsNullOrWhiteSpace(record.Value)?"Chưa có dữ liệu":record.Value;
            },reset:true);
        }

        void PickType()
        {
            var picker=OpenInformationPanel("Loại tài sản");
            ScrollInformation(picker,.23f,.86f,10,types.Count,(row,index)=>{
                var item=types[index];
                InformationButton(row,item.Label+" · "+RailwayBimVietnamese.Text(item.Key.Split('/').Last()),
                    .04f,.96f,()=>Apply(item.Key),.08f,1);
            });
            InformationButton(picker,"Mọi loại",.65f,.96f,()=>Apply(null),.14f,.21f);
            InformationButton(picker,"Hủy",.75f,.96f,home,.035f,.105f);

            void Apply(string type)
            {
                if(informationType!=type)
                {
                    informationModel=null;
                    ClearInformationSelection();
                }
                informationType=type;home();
            }
        }

        void OpenColumns()
        {
            var editor=OpenInformationPanel("Cột hiển thị");
            InformationButton(editor,"Khôi phục mặc định",.04f,.36f,()=>{
                PlayerPrefs.DeleteKey(informationPreferencesKey);
                PlayerPrefs.Save();
                LoadInformationColumns();
                
                OpenColumns();
            },.05f,.15f);
            for(int i=0;i<informationColumns.Count;i++)
            {
                int index=i;
                var column=informationColumns[i];
                float top=.87f-i*.13f;
                var name=Aim2CandidateRepository.AssetColumnCaption(column);
                bool hidden=informationHiddenColumns.Contains(column);
                var toggle=InformationButton(editor,(hidden?"Hiện · ":"Ẩn · ")+name,.04f,.40f,()=>{
                    if(!informationHiddenColumns.Remove(column))informationHiddenColumns.Add(column);
                    OpenColumns();
                },top-.1f,top);
                toggle.interactable=hidden||informationHiddenColumns.Count<informationColumns.Count-1;
                var up=InformationButton(editor,"↑ "+name,.42f,.51f,()=>Move(index,-1),top-.1f,top);
                var down=InformationButton(editor,"↓ "+name,.53f,.62f,()=>Move(index,1),top-.1f,top);
                up.interactable=index>0;
                down.interactable=index+1<informationColumns.Count;
                var narrow=InformationButton(editor,"− "+name,.64f,.78f,()=>Resize(column,-1),top-.1f,top);
                var widen=InformationButton(editor,"+ "+name,.80f,.96f,()=>Resize(column,1),top-.1f,top);
                narrow.interactable=!hidden&&informationColumnWeights[column]>2;
                widen.interactable=!hidden&&informationColumnWeights[column]<10;
            }
            InformationButton(editor,"Lưu và về danh mục",.66f,.96f,()=>{
                SaveInformationColumns();
                home();
            },.05f,.15f,true);

            void Move(int index,int direction)
            {
                var column=informationColumns[index];
                informationColumns.RemoveAt(index);
                informationColumns.Insert(index+direction,column);
                OpenColumns();
            }

            void Resize(AssetColumn column,int direction)
            {
                informationColumnWeights[column]+=direction;
                OpenColumns();
            }
        }

        void OpenFilters()
        {
            var filter=OpenInformationPanel("Bộ lọc tài sản");
            var systems=store.RegistryCodes().Where(c=>c.GroupName=="Hệ thống").ToArray();
            InformationButton(filter,informationSystem==null?"Mọi hệ thống":"Hệ thống · "+informationSystem,
                .04f,.48f,()=>{
                    var index=Array.FindIndex(systems,entry=>entry.Code==informationSystem)+1;
                    informationSystem=index<systems.Length?systems[index].Code:null;
                    ClearInformationSelection();
                    
                    OpenFilters();
                },.78f,.89f);
            InformationButton(filter,"Loại · "+typeLabel,.52f,.96f,()=>PickType(),.78f,.89f);
            if(informationType!=null)
            {
                var models=store.WorkbookModels(informationType);
                string label=models.FirstOrDefault(m=>m.Key==informationModel)?.Label??"Mọi mẫu";
                InformationButton(filter,label,.04f,.96f,()=>{
                    var index=models.FindIndex(m=>m.Key==informationModel)+1;
                    informationModel=index<models.Count?models[index].Key:null;
                    ClearInformationSelection();
                    
                    OpenFilters();
                },.62f,.73f);
            }
            InformationButton(filter,"Xem kết quả",.04f,.48f,home,.06f,.16f,true);
            InformationButton(filter,"Xóa bộ lọc loại, mẫu và hệ thống",.52f,.96f,()=>{
                informationType=informationModel=informationSystem=null;
                ClearInformationSelection();
                
                home();
            },.06f,.16f);
        }
    }

    void ClearInformationSelection()
    {
        informationMarkedAssets.Clear();
        informationAllMatching=null;
    }

    void LocateInformationAsset(Aim2CandidateRepository store,string id)
    {
        var asset=store.Resolve(id);
        string key=asset==null?null:store.InformationViewerKey(asset);
        if(string.IsNullOrEmpty(key))throw new InvalidOperationException("Tài sản chưa có liên kết với BIM Viewer.");
        if(informationCanvas!=null)
        {
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="QuanLyVongDoiTaiSan"&&
                FindObjectsByType<RailwayBimDashboard>(FindObjectsSortMode.None).FirstOrDefault(d=>d.informationCanvas==null&&d.controller.Ready) is {} viewer)
            {
                viewer.FocusInformationViewerKey(key);
                CloseStandaloneInformation();
                return;
            }
            pendingInformationViewerKey=key;
            if(!SceneQuickMenu.OpenBimViewer())
            {
                pendingInformationViewerKey=null;
                throw new InvalidOperationException("Không mở được Khám phá BIM từ khu vực hiện tại.");
            }
            CloseStandaloneInformation();
            return;
        }
        CloseAttributeDialog();
        FocusInformationViewerKey(key);
    }

    void ApplyPendingInformationFocus()
    {
        if(string.IsNullOrEmpty(pendingInformationViewerKey)||informationCanvas!=null)return;
        string key=pendingInformationViewerKey;
        pendingInformationViewerKey=null;
        FocusInformationViewerKey(key);
    }

    void FocusInformationViewerKey(string key)
    {
        if(controller.zoneViewer?.OpenInfrastructureAsset(key,true)==true)return;
        if(explorer?.TrySelectGroup(key)==true)return;
        SelectInExplorer(key,true);
    }

    void OpenInformationBatch(Aim2CandidateRepository store)
    {
        const int maxPreviewRows=1000;
        var selectedIds=informationAllMatching==null?informationMarkedAssets.OrderBy(id=>id,StringComparer.Ordinal):
            store.EnumerateInformationAssets(informationAllMatching).Select(a=>a.AssetId).Where(id=>!informationMarkedAssets.Contains(id));
        var ids=selectedIds.Take(maxPreviewRows+1).ToArray();
        if(ids.Length>maxPreviewRows)
            throw new InvalidOperationException("Xem trước sửa hàng loạt hỗ trợ tối đa 1.000 tài sản mỗi lần. Hãy thu hẹp bộ lọc.");
        var assets=ids.Select(store.Resolve).ToArray();
        if(assets.Length==0||assets.Any(asset=>asset==null))
            throw new InvalidOperationException("Danh sách tài sản đã thay đổi. Hãy chọn lại.");
        var shared=store.EditableFields(assets[0]).ToDictionary(field=>field.PropertyKey);
        foreach(var asset in assets.Skip(1))
        {
            var keys=new HashSet<string>(store.EditableFields(asset).Select(field=>field.PropertyKey));
            foreach(string key in shared.Keys.Where(key=>!keys.Contains(key)).ToArray())shared.Remove(key);
        }
        var fields=shared.Values.OrderBy(field=>field.Caption,StringComparer.CurrentCulture).ToArray();
        var panel=OpenInformationPanel("Sửa hàng loạt");
        DialogText(panel,$"{assets.Length:N0} tài sản được chọn · Chọn một thuộc tính áp dụng chung",.808f,.887f,18);
        ScrollInformation(panel,.14f,.77f,8,fields.Length,(row,index)=>{
            var field=fields[index];
            InformationButton(row,field.Caption,.04f,.96f,()=>EnterValue(field),.08f,1);
        });
        if(fields.Length==0)DialogText(panel,"Các tài sản đã chọn chưa có thuộc tính chung có thể sửa.",.44f,.62f,20);
        InformationButton(panel,"Về danh mục",.73f,.96f,()=>OpenInformationManagement(store,null),.047f,.115f);

        void EnterValue(Aim2CandidateRepository.WorkbookField field)
        {
            var editor=OpenInformationPanel("Giá trị mới · "+field.Caption);
            var input=InformationInput(editor,field.ValueType=="Boolean"?"1 = Có, 0 = Không, ? = Chưa biết":
                "Nhập giá trị hoặc ? nếu chưa biết",.04f,.96f,.65f,.75f);
            InformationButton(editor,"Xem trước",.04f,.32f,()=>{
                var value=store.ParseEditable(field,input.text.Trim());
                var changes=assets.Select(asset=>(asset,expected:store.ReadEditable(asset,field))).ToArray();
                Preview(field,value,changes);
            },.075f,.16f,true);
            InformationButton(editor,"Quay lại",.74f,.96f,()=>OpenInformationBatch(store),.075f,.16f);
        }

        void Preview(Aim2CandidateRepository.WorkbookField field,Aim2CandidateRepository.Cell value,
            (Aim2CandidateRepository.Asset asset,Aim2CandidateRepository.Cell expected)[] changes)
        {
            var preview=OpenInformationPanel("Xác nhận sửa hàng loạt");
            DialogText(preview,$"{field.Caption} · {changes.Length:N0} tài sản",.81f,.89f,20);
            ScrollInformation(preview,.13f,.77f,8,changes.Length,(row,index)=>{
                var change=changes[index];
                InformationCell(row,change.asset.AssetId,.05f,.42f,.05f,1,16,false);
                InformationCell(row,change.expected.Display+"  →  "+value.Display,.45f,.95f,.05f,1,18,false);
            });
            InformationButton(preview,"Xác nhận cập nhật",.04f,.44f,()=>{
                store.SaveEditableBatch(field,changes,value,Aim2Actor);
                FinishAim2Write($"Đã cập nhật {changes.Length:N0} tài sản.");
                informationMarkedAssets.Clear();
                informationAllMatching=null;
                OpenInformationManagement(store,null);
            },.038f,.108f,true);
            InformationButton(preview,"Hủy",.74f,.96f,()=>EnterValue(field),.038f,.108f);
        }
    }

    void OpenInformationModels(Aim2CandidateRepository store,string term="")
    {
        var panel=OpenInformationPanel("Mẫu cấu kiện");
        var find=InformationInput(panel,"Tìm tên mẫu hoặc mã",.04f,.65f,.797f,.871f);
        find.text=term;
        InformationButton(panel,"Tìm",.69f,.96f,()=>OpenInformationModels(store,find.text),.797f,.871f);
        find.onSubmit.AddListener(value=>Run(()=>OpenInformationModels(store,value)));
        var models=store.RegistryCodes().Where(code=>code.GroupName=="Mẫu cấu kiện"&&
            (code.Code+" "+code.Label+" "+code.Namespace).IndexOf(term.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();
        ScrollInformation(panel,.15f,.75f,9,models.Length,(row,index)=>{
            var model=models[index];
            InformationButton(row,$"{model.Label}  ·  {model.Code}  ·  {model.Used:N0} tài sản",
                .04f,.96f,()=>OpenInformationModel(store,model,()=>OpenInformationModels(store,term)),.08f,1);
        });
        if(models.Length==0)DialogText(panel,"Không tìm thấy mẫu phù hợp.",.48f,.62f,18);
        InformationButton(panel,"Về danh mục",.72f,.96f,()=>OpenInformationManagement(store,null),.065f,.13f);
    }

    void OpenInformationModel(Aim2CandidateRepository store,Aim2CandidateRepository.RegistryCode model,Action back)
    {
        var panel=OpenInformationPanel("Hồ sơ mẫu cấu kiện");
        DialogText(panel,model.Label+"  ·  "+model.Code+"  ·  "+model.Used.ToString("N0")+" tài sản",.80f,.89f,20);
        var records=store.InformationTypeProperties(model.Code);
        ScrollInformation(panel,.15f,.772f,7,records.Count,(row,index)=>{
            var record=records[index];
            InformationCell(row,record.Label,.05f,.45f,.05f,1,17,true);
            InformationCell(row,record.Value,.47f,.94f,.05f,1,18,false);
        });
        if(records.Count==0)DialogText(panel,"Mẫu này chưa có thông số áp dụng.",.45f,.60f,18);
        InformationButton(panel,"Quay lại",.74f,.96f,back,.065f,.13f);
    }

    void OpenInformationJournal(Aim2CandidateRepository store,string assetId,string view="Inspection")
    {
        var panel=OpenInformationPanel("Nhật ký kiểm tra và bảo trì");
        var asset=store.Resolve(assetId);
        InformationButton(panel,"Về danh mục",.72f,.96f,()=>OpenInformationManagement(store,null),.04f,.115f);
        DialogText(panel,asset==null?informationScopeName??"Toàn tuyến":asset.DisplayName+"  ·  "+asset.AssetId,.816f,.90f,18);
        var inspection=InformationButton(panel,"Kiểm tra",.04f,.31f,()=>OpenInformationJournal(store,assetId),.73f,.80f);
        var maintenance=InformationButton(panel,"Bảo trì",.34f,.61f,()=>OpenInformationJournal(store,assetId,"Maintenance"),.73f,.80f);
        StyleInformationButton(inspection,view=="Inspection");
        StyleInformationButton(maintenance,view=="Maintenance");
        bool work=view=="Maintenance";
        var spec=asset==null
            ?new Aim2CandidateRepository.DataViewSpec(informationSearch,null,informationType,informationScope,informationSystem,informationModel)
            :new Aim2CandidateRepository.DataViewSpec("",null,null,null);
        if(store.Version==4&&Aim2Actor=="operator")
        {
            if(asset!=null||work)
                InformationButton(panel,"Tải mẫu nhập",.04f,.45f,()=>DownloadAim2Excel(
                    path=>{
                        if(work)store.ExportMaintenanceInput(path,spec,asset?.AssetKey,Aim2Actor);
                        else store.ExportInspectionInput(path,asset,Aim2Actor);
                    },work?"AIM4_MauNhapBaoTri":"AIM4_MauNhapKiemTra",true),.905f,.98f);
            InformationButton(panel,work?"Nhập kết quả bảo trì":"Nhập kết quả kiểm tra",.51f,.96f,()=>{
                Action<string> preview=path=>Run(()=>OpenJournalInputPreview(store,path,assetId,work));
                if(UttWebPresentation.Active&&string.IsNullOrEmpty(NextFilePath))
                    UttBrowserWorkbook.PickLarge(this,preview,SetStatus);
                else
                {
                    var path=FilePath(true);
                    if(!string.IsNullOrEmpty(path))preview(path);
                }
            },.905f,.98f);
        }
        InformationButton(panel,"Xuất nhật ký Excel",.64f,.96f,()=>{
            DownloadAim2Excel(path=>store.ExportJournal(path,spec,asset?.AssetKey,work),
                work?"AIM4_NhatKyBaoTri":"AIM4_NhatKyKiemTra",true);
        },.73f,.80f,true);
        if(asset==null)
        {
            DialogText(panel,"Chọn tài sản để xem từng sự kiện, hoặc xuất Excel theo bộ lọc hiện tại.",.42f,.65f,20);
            return;
        }
        Action back=()=>OpenInformationJournal(store,assetId,view);
        var actions=new System.Collections.Generic.List<(string label,Action invoke)>();
        if(view=="Inspection")
        {
            if(Aim2Actor=="operator")
            {
                foreach(var plan in store.Plans(asset))
                    actions.Add(($"Ghi kiểm tra  ·  {plan.Subject}  ·  {plan.Due}",()=>OpenAim2Inspection(store,plan,back)));
                foreach(var method in store.Methods(asset))
                    actions.Add(($"Tạo kế hoạch  ·  {method.Subject}",()=>OpenAim2Plan(store,asset,method,back)));
            }
            foreach(var visit in store.Visits(asset))
            {
                bool review=visit.State=="Pending"&&Aim2Actor=="reviewer";
                actions.Add(($"{visit.Performed}  ·  {visit.Assessment}"+(review?"  ·  Xác nhận kết quả":""),
                    review?()=>{store.AcceptInspection(visit,Aim2Actor,store.AsOf);FinishAim2Write("Đã xác nhận kiểm tra.");back();}:null));
            }
        }
        else
        {
            foreach(var item in store.WorkItems(asset))
            {
                var (operation,label,actor)=item.Status switch
                {
                    null=>("open","Tạo phiếu","operator"),
                    "Unassigned"=>("assign","Giao cho tổ vận hành","operator"),
                    "InProgress"=>("repair","Ghi kết quả","operator"),
                    "AwaitingReview"=>("verify","Xác nhận","reviewer"),
                    _=>(null,"Đã hoàn tất",null)
                };
                bool permitted=operation!=null&&Aim2Actor==actor;
                actions.Add(($"{item.Label}  ·  {item.Performed}"+(permitted?"  ·  "+label:""),permitted?()=> {
                    if(operation=="repair"){OpenAim2Repair(store,item,back);return;}
                    store.ProgressWork(item,operation,Aim2Actor,store.AsOf);
                    FinishAim2Write("Đã cập nhật bảo trì.");back();
                }:null));
            }
        }
        ScrollInformation(panel,.13f,.69f,7,actions.Count,(row,index)=>{
            var entry=actions[index];
            if(entry.invoke==null)InformationCell(row,entry.label,.055f,.95f,.05f,1,17,false);
            else InformationButton(row,entry.label,.04f,.96f,entry.invoke,.08f,1);
        });
        if(actions.Count==0)DialogText(panel,"Chưa có bản ghi cho tài sản này.",.42f,.59f,18);
    }

    void OpenJournalInputPreview(Aim2CandidateRepository store,string path,string assetId,bool maintenance)
    {
        var actor=Aim2Actor;
        IReadOnlyList<Aim2CandidateRepository.JournalInput> rows=maintenance
            ?store.PreviewMaintenanceInput(path,actor):store.PreviewInspectionInput(path,actor);
        string view=maintenance?"Maintenance":"Inspection";
        string kind=maintenance?"bảo trì":"kiểm tra";
        Action back=()=>OpenInformationJournal(store,assetId,view);
        int errors=rows.Count(row=>row.Error!=null);
        int added=rows.Count(row=>row.Error==null&&!row.Replay);
        Draw();

        void Draw()
        {
            var panel=OpenInformationPanel("Xem trước kết quả "+kind);
            DialogText(panel,$"{added} sự kiện mới · {rows.Count} dòng cần xem xét · {errors} lỗi",
                .83f,.94f,18);
            ScrollInformation(panel,.13f,.80f,7,rows.Count,(container,index)=>{
                var row=rows[index];
                string result=row.Error??(row.Replay?"Đã có cùng kết quả":"Ghi kết quả chờ duyệt");
                string id=row is Aim2CandidateRepository.MaintenanceInput repair?repair.WorkId:((Aim2CandidateRepository.InspectionInput)row).Plan;
                InformationCell(container,$"Dòng {row.Row} · {row.Asset} · {id}\n{row.Date} · {row.Value} {row.Unit} · {result}",
                    .04f,.96f,.05f,1,16,false);
            });
            var apply=InformationButton(panel,"Áp dụng",.04f,.40f,()=>{
                if(Aim2Actor!=actor)throw new InvalidOperationException("Vai trò đã thay đổi.");
                int count=maintenance?store.ApplyMaintenanceInput(rows.Cast<Aim2CandidateRepository.MaintenanceInput>().ToArray(),actor):
                    store.ApplyInspectionInput(rows.Cast<Aim2CandidateRepository.InspectionInput>().ToArray(),actor);
                back();
                FinishAim2Write($"Đã ghi {count} kết quả {kind} chờ duyệt.");
            },.04f,.11f,true);
            apply.interactable=errors==0&&added>0;
            InformationButton(panel,"Quay lại",.70f,.96f,back,.04f,.11f);
        }
    }
    void OpenInformationAsset(Aim2CandidateRepository store,string id,string stage="Technical")
    {
        var asset=store.Resolve(id)??throw new InvalidOperationException("Không tìm thấy tài sản.");
        var panel=OpenInformationPanel(asset.DisplayName);
        InformationButton(panel,asset.AssetId,.04f,.50f,()=>OpenAssetDecoder(store,asset.AssetId),.78f,.84f);
        var groups=new[]{("Technical","Thông số")}.Concat(RailwayBimStages.All.Select(item=>(item.key,item.name))).ToArray();
        for(int i=0;i<groups.Length;i++)
        {
            var group=groups[i];
            float left=.04f+i*.92f/groups.Length;
            var button=InformationButton(panel,group.Item2,left,left+.12f,()=>OpenInformationAsset(store,id,group.Item1),.68f,.75f);
            StyleInformationButton(button,stage==group.Item1);
        }
        var records=stage=="Technical"?store.Technical(asset):store.Stage(asset,stage);
        if(records.Count==0)DialogText(panel,"Chưa có dữ liệu cho nhóm này.",.47f,.64f,20);
        ScrollInformation(panel,.18f,.66f,7,records.Count,(row,index)=>{
            var record=records[index];
            InformationCell(row,record.Label+"   "+record.Value,.04f,.96f,.04f,1,19,false).richText=false;
        });
        InformationButton(panel,"Danh mục tài sản",.04f,.43f,()=>OpenInformationManagement(store,id),.02f,.08f);
        if(store.Version==4)
            InformationButton(panel,"Quản lý thuộc tính",.46f,.96f,()=>OpenInformationFields(store,asset,stage),.10f,.16f);
        InformationButton(panel,"Về Viewer và định vị",.52f,.96f,()=>LocateInformationAsset(store,id),.02f,.08f);
    }

    void OpenInformationFields(Aim2CandidateRepository store,Aim2CandidateRepository.Asset asset,string stage)
    {
        var panel=OpenInformationPanel("Thuộc tính · "+asset.AssetId);
        Action back=()=>OpenInformationFields(store,asset,stage);
        var fields=store.EditableFields(asset).Select(field=>(field,retired:false))
            .Concat(store.EditableFields(asset,true).Select(field=>(field,retired:true)))
            .Where(item=>item.field.Stage==stage).ToArray();
        InformationButton(panel,aim2Roles[aim2Person],.04f,.39f,()=>{
            aim2Person=(aim2Person+1)%aim2Roles.Length;
            back();
        },.79f,.86f);
        if(Aim2Actor=="publisher"&&stage=="Technical")
            InformationButton(panel,"Thêm theo loại",.43f,.96f,()=>OpenAim2Field(store,asset,null,false,back),.79f,.86f);
        ScrollInformation(panel,.12f,.73f,9,fields.Length,(row,index)=>{
            var item=fields[index];
            var button=InformationButton(row,item.field.Caption+(item.retired?" · Ngừng sử dụng":""),.04f,.96f,()=>{
                if(Aim2Actor=="publisher")OpenAim2Field(store,asset,item.field,item.retired,back);
                else OpenAim2Value(store,asset,item.field,back);
            },.08f,1);
            button.interactable=Aim2Actor=="publisher"||(Aim2Actor=="operator"&&!item.retired);
        });
        if(fields.Length==0)DialogText(panel,"Chưa có thuộc tính có thể chỉnh sửa trong nhóm này.",.49f,.68f,20);
        InformationButton(panel,"Quay lại hồ sơ",.59f,.96f,()=>OpenInformationAsset(store,asset.AssetId,stage),.04f,.10f);
    }

    void OpenAssetDecoder(Aim2CandidateRepository store,string id)
    {
        var panel=OpenInformationPanel("Giải mã AssetID",showCatalog:!store.IsTraining);
        var input=InformationInput(panel,"Nhập AssetID hoặc bí danh",.04f,.73f,.82f,.93f);
        input.text=id??"";
        var status=InformationCell(panel,"",.04f,.96f,.70f,.80f,19,false);
        float[] columns={.04f,.23f,.38f,.70f,.96f};
        string[] titles={"Thành phần","Mã","Diễn giải","Nguồn"};
        var cells=new TMP_Text[6,4];
        for(int column=0;column<titles.Length;column++)
        {
            InformationCell(panel,titles[column],columns[column],columns[column+1],.61f,.68f,16,true).fontStyle=FontStyles.Bold;
            for(int row=0;row<6;row++)
            {
                float top=.59f-row*.073f;
                cells[row,column]=InformationCell(panel,"",columns[column],columns[column+1],top-.07f,top,16,false);
            }
        }
        Aim2CandidateRepository.Asset match=null;
        var open=InformationButton(panel,"Mở hồ sơ",.04f,.31f,()=>{
            if(store.IsTraining)LocateInformationAsset(store,match.AssetId);
            else OpenInformationManagement(store,match.AssetId);
        },.04f,.12f,true);
        var copy=InformationButton(panel,"Sao chép AssetID",.34f,.61f,()=>GUIUtility.systemCopyBuffer=match.AssetId,.04f,.12f);
        InformationButton(panel,"Tra cứu",.76f,.96f,Draw,.82f,.93f,true);
        if(store.IsTraining)
            InformationButton(panel,"Danh mục mã",.41f,.70f,()=>OpenRegistryCatalog(store),.13f,.20f);
        InformationButton(panel,"Đóng",.76f,.96f,ReturnFromInformationDialog,.04f,.12f);
        input.onSubmit=new TMP_InputField.SubmitEvent();
        input.onSubmit.AddListener(_=>Run(Draw));
        input.onValueChanged.AddListener(_=>{
            match=null;
            open.interactable=copy.interactable=false;
            status.text="";
            foreach(var cell in cells)cell.text="";
        });
        Draw();

        void Draw()
        {
            string term=input.text.Trim();
            match=store.Resolve(term);
            var tokens=store.DecodeAssetId(term).Where(row=>row.Category!=null).ToArray();
            if(match!=null)
            {
                string provenance=term==match.AssetId?"Đã cấp":$"Bí danh {term} →";
                status.text=$"{provenance}   {match.AssetId}   ·   {match.DisplayName}";
            }
            else if(term.Length==0)status.text="Nhập mã để xem cấu trúc định danh.";
            else if(tokens.Length==0)status.text="Không tìm được mã hoặc bí danh duy nhất.";
            else status.text="Chưa xác nhận đã cấp.";
            open.interactable=copy.interactable=match!=null;
            for(int row=0;row<6;row++)
            {
                var token=tokens.ElementAtOrDefault(row);
                cells[row,0].text=token?.Category??"";
                cells[row,1].text=token?.Label??"";
                cells[row,2].text=token?.Value??"";
                cells[row,3].text=token?.Source??"";
            }
        }
    }

    void OpenRegistryCatalog(Aim2CandidateRepository store)
    {
        var codes=store.RegistryCodes().ToArray();
        var groups=codes.Select(code=>code.GroupName).Distinct().ToArray();
        int group=-1;
        var panel=OpenInformationPanel("Danh mục mã",showCatalog:!store.IsTraining);
        InformationButton(panel,"Bí danh và mã cũ",.04f,.42f,()=>OpenInformationAliases(store),.75f,.82f);
        var query=DialogInput(panel,"Tìm mã hoặc tên tiếng Việt",.74f);
        Place((RectTransform)query.transform,.44f,.75f,.96f,.82f);
        InformationButton(panel,"Ma trận thuộc tính",.04f,.40f,()=>OpenInformationMatrix(store),.65f,.72f);
        var currentFilter=DialogText(panel,"",.66f,.73f,21);
        Place(currentFilter.rectTransform,.42f,.65f,.62f,.72f);
        var list=new InformationScroll(panel,.20f,.64f,10);
        var entries=new Aim2CandidateRepository.RegistryCode[list.Slots];
        var rows=new Button[list.Slots];
        for(int i=0;i<rows.Length;i++)
        {
            int slot=i;
            rows[i]=InformationButton(list.Row(i),"",.04f,.96f,()=>RegistryCodeDetails(store,entries[slot]),.08f,1);
        }
        InformationButton(panel,"Đổi nhóm",.63f,.96f,()=>{group=(group+2)%(groups.Length+1)-1;Draw();},.65f,.72f);
        InformationButton(panel,"Xuất danh mục mã",.55f,.96f,()=>DownloadAim2Excel(store.ExportRegistryCodes,"AIM4_DanhMucMa",true),.11f,.18f);
        if(Aim2Actor=="publisher"&&store.Version==4)
        {
            InformationButton(panel,"Xuất để cập nhật",.04f,.33f,()=>DownloadAim2Excel(
                path=>store.ExportRegistryCodeEdits(path,Aim2Actor),"AIM4_CapNhatDanhMucMa",true),.85f,.92f);
            InformationButton(panel,"Nhập cập nhật mã",.35f,.64f,()=>{
                if(UttWebPresentation.Active&&string.IsNullOrEmpty(NextFilePath))
                    UttBrowserWorkbook.PickLarge(this,path=>Run(()=>PreviewCodeWorkbook(store,path)),SetStatus);
                else
                {
                    var path=FilePath(true);
                    if(!string.IsNullOrEmpty(path))PreviewCodeWorkbook(store,path);
                }
            },.85f,.92f);
            var batch=store.LastCodeWorkbookImport(Aim2Actor);
            if(batch!=null)
                InformationButton(panel,"Hoàn tác nhập mã",.66f,.96f,()=>{
                    var confirmation=OpenInformationPanel("Hoàn tác lần nhập danh mục mã");
                    DialogText(confirmation,"Khôi phục diễn giải và trạng thái của các mã trong lần nhập gần nhất.",.48f,.70f,21);
                    AttributeButton(confirmation,"Xác nhận hoàn tác",.04f,.49f,()=>{
                        int count=store.RollbackRegistryCodeEdits(batch,Aim2Actor);
                        FinishAim2Write($"Đã hoàn tác {count} mã.");
                        OpenRegistryCatalog(store);
                    },.07f,.16f);
                    AttributeButton(confirmation,"Hủy",.70f,.96f,()=>OpenRegistryCatalog(store),.07f,.16f);
                },.85f,.92f);
        }
        if(!store.IsTraining)
            InformationButton(panel,"Quản lý thông tin",.04f,.42f,()=>OpenInformationManagement(store,null),.03f,.10f);
        if(store.IsTraining?Application.platform!=RuntimePlatform.WebGLPlayer:Aim2Actor=="publisher"&&store.Version==4)
            InformationButton(panel,"Thêm mã",.44f,.73f,()=>OpenNewRegistryCode(store),.03f,.10f);
        InformationButton(panel,"Đóng",.76f,.96f,ReturnFromInformationDialog,.03f,.10f);
        query.onValueChanged.AddListener(_=>Draw());
        Draw();
        void Draw()
        {
            var term=query.text.Trim();
            var result=codes.Where(code=>(group<0||code.GroupName==groups[group])&&
                string.Join(" ",code.Code,code.Label,code.Namespace).IndexOf(term,StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();
            currentFilter.text=$"{(group<0?"Tất cả các nhóm":groups[group])} · {result.Length:N0} mã";
            list.Set(result.Length,(i,index)=>{
                var code=entries[i]=result[index];
                SetAttributeButton(rows[i],$"{code.Code} · {code.Label}   |   {code.GroupName}   |   {code.Used:N0} tài sản"+
                    (code.Retired==1?"   ·   Ngừng sử dụng":""));
            },reset:true);
        }
    }

    void OpenInformationMatrix(Aim2CandidateRepository store)
    {
        int stageIndex=0;
        var stages=new[]{(key:(string)null,name:"Tất cả nhóm"),(key:"Technical",name:"Thông số")}
            .Concat(RailwayBimStages.All.Select(stage=>(stage.key,stage.name))).ToArray();
        var panel=OpenInformationPanel("Ma trận thuộc tính");
        var stageButton=InformationButton(panel,stages[0].name,.04f,.42f,()=>{},.81f,.91f);
        var status=InformationCell(panel,"",.44f,.96f,.81f,.91f,17,true);
        var list=new InformationScroll(panel,.16f,.75f,9);
        var lines=Enumerable.Range(0,list.Slots)
            .Select(i=>InformationCell(list.Row(i),"",.04f,.96f,.04f,1,17,false)).ToArray();
        InformationButton(panel,"Danh mục mã",.67f,.96f,()=>OpenRegistryCatalog(store),.06f,.14f,true);
        stageButton.onClick.AddListener(()=>Run(()=>{
            stageIndex=(stageIndex+1)%stages.Length;
            Draw();
        }));
        Draw();

        void Draw()
        {
            var stage=stages[stageIndex];
            SetAttributeButton(stageButton,stage.name);
            var items=store.InformationMatrixPage(informationType,stage.key,0,-1);
            status.text=items.Count==0?"Không có thuộc tính áp dụng.":$"{items.Count:N0} thuộc tính áp dụng theo loại";
            list.Set(items.Count,(slot,index)=>{
                var item=items[index];
                string mode=item.EditMode switch
                {
                    "INSTANCE"=>"Theo tài sản",
                    "TYPE"=>"Theo mẫu",
                    "EVENT"=>"Qua sự kiện",
                    _=>"Chỉ đọc"
                };
                lines[slot].text=$"{item.System}/{item.TypeCode}   ·   {item.Label} {item.Unit}   ·   "+
                    $"{(item.Required==1?"Bắt buộc":"Tùy chọn")}   ·   {mode}";
            },reset:true);
        }
    }

    void OpenInformationAliases(Aim2CandidateRepository store)
    {
        var panel=OpenInformationPanel("Bí danh và mã cũ");
        var query=InformationInput(panel,"Tìm bí danh hoặc phạm vi",.04f,.96f,.82f,.92f);
        var status=InformationCell(panel,"",.04f,.96f,.73f,.81f,17,true);
        var list=new InformationScroll(panel,.16f,.72f,10);
        var lines=Enumerable.Range(0,list.Slots)
            .Select(i=>InformationCell(list.Row(i),"",.04f,.96f,.04f,1,16,false)).ToArray();
        InformationButton(panel,"Danh mục mã",.67f,.96f,()=>OpenRegistryCatalog(store),.06f,.14f,true);
        query.onValueChanged.AddListener(_=>Run(Draw));
        Draw();

        void Draw()
        {
            var items=store.LegacyRegistryPage(query.text.Trim(),0,-1);
            status.text=items.Count==0?"Không tìm thấy bí danh.":$"{items.Count:N0} bí danh · Phạm vi / Bí danh / Mã tài sản";
            list.Set(items.Count,(slot,index)=>{
                var item=items[index];
                lines[slot].text=$"{item.Namespace}   ·   {item.Code}   →   "+
                    (item.Used==1?item.Label:$"{item.Used} tài sản phù hợp");
            },reset:true);
        }
    }

    void PreviewCodeWorkbook(Aim2CandidateRepository store,string path)
    {
        string actor=Aim2Actor;
        var changes=store.PreviewRegistryCodeEdits(path,actor);
        Draw();

        void Draw()
        {
            var panel=OpenInformationPanel("Xem trước cập nhật mã");
            var status=DialogText(panel,"",.73f,.85f,19);
            Button apply=null;
            ScrollInformation(panel,.12f,.71f,5,changes.Count,(row,index)=>{
                var change=changes[index];
                string View(string label,int state)=>$"{label} [{(state==1?"Ngừng sử dụng":"Đang dùng")}]";
                string Caption()=>$"{change.Current.Code} · {change.Current.Namespace} · "+
                    $"{(change.Selected?"Đã chọn":"Bỏ qua")}{(change.Conflict?" · Xung đột":"")}\n"+
                    $"{View(change.Before.Label,change.Before.Retired)} → {View(change.Current.Label,change.Current.Retired)} → "+
                    View(change.Label,change.Retired);
                var button=InformationButton(row,Caption(),.04f,.96f,()=>{},.06f,1);
                StyleInformationButton(button,change.Selected);
                button.onClick.AddListener(()=>{
                    change.Selected=!change.Selected;
                    SetAttributeButton(button,Caption());
                    StyleInformationButton(button,change.Selected);
                    RefreshSelection();
                });
            });
            apply=InformationButton(panel,"Xác nhận áp dụng",.04f,.47f,()=>{
                if(Aim2Actor!=actor)throw new InvalidOperationException("Vai trò đã thay đổi.");
                int count=store.ApplyRegistryCodeEdits(changes,actor);
                FinishAim2Write($"Đã cập nhật {count} mã.");
                OpenRegistryCatalog(store);
            },.03f,.10f);
            RefreshSelection();

            void RefreshSelection()
            {
                var selected=changes.Where(change=>change.Selected).ToArray();
                status.text=$"{changes.Count} mã thay đổi · {selected.Length} mã đã chọn\n"+
                    $"{selected.Sum(change=>change.Current.Used):N0} lượt tài sản dùng các mã được chọn";
                apply.interactable=selected.Length>0;
            }
            InformationButton(panel,"Hủy",.71f,.96f,()=>OpenRegistryCatalog(store),.03f,.10f);
        }
    }

    void OpenNewRegistryCode(Aim2CandidateRepository store)
    {
        var groups=store.RegistryCodes().Select(entry=>entry.GroupName).Distinct().ToArray();
        var panel=OpenInformationPanel("Thêm mã danh mục",showCatalog:!store.IsTraining);
        int selected=0;
        var group=InformationButton(panel,groups[selected],.04f,.96f,()=>{},.75f,.84f);
        group.onClick.AddListener(()=>SetAttributeButton(group,groups[selected=(selected+1)%groups.Length]));
        var scope=DialogInput(panel,"Phạm vi mã",.65f);
        var code=DialogInput(panel,"Mã",.52f);
        var label=DialogInput(panel,"Tên diễn giải tiếng Việt",.39f);
        InformationButton(panel,"Lưu mã mới",.04f,.55f,()=>{
            if(store.IsTraining)store.AddTrainingCode(groups[selected],scope.text.Trim(),code.text.Trim(),label.text.Trim());
            else store.AddRegistryCode(groups[selected],scope.text,code.text,label.text,Aim2Actor);
            FinishAim2Write("Đã thêm mã danh mục.");
            OpenRegistryCatalog(store);
        },.05f,.15f);
        InformationButton(panel,"Hủy",.61f,.96f,()=>OpenRegistryCatalog(store),.05f,.15f);
    }

    void RegistryCodeDetails(Aim2CandidateRepository store,Aim2CandidateRepository.RegistryCode code)
    {
        var panel=OpenInformationPanel(code.Code+" · "+code.GroupName,showCatalog:!store.IsTraining);
        DialogText(panel,$"{code.Used:N0} tài sản liên quan · Nguồn: {code.Source}\n"+
            $"Phạm vi: {code.Namespace} · Phiên bản: {code.Revision}\n"+
            "Cấu trúc AssetID: dự án – đoạn – hệ thống – vị trí – loại – số thứ tự.",.43f,.66f,20);
        var label=DialogInput(panel,"Tên diễn giải",.70f);
        label.text=code.Label??"";
        bool retired=code.Retired==1;
        bool canEdit=store.IsTraining?Application.platform!=RuntimePlatform.WebGLPlayer:
            Aim2Actor=="publisher"&&store.Version==4&&code.GroupName!="Legacy";
        if(!store.IsTraining)
        {
            var state=InformationButton(panel,retired?"Khôi phục":"Ngừng sử dụng",.04f,.42f,()=>{},.31f,.40f);
            state.onClick.AddListener(()=>{retired=!retired;SetAttributeButton(state,retired?"Khôi phục":"Ngừng sử dụng");});
            state.interactable=canEdit;
        }
        var save=InformationButton(panel,"Xác nhận lưu diễn giải",.04f,.59f,()=>{
            if(store.IsTraining)store.EditTrainingCode(code,label.text.Trim());
            else store.SaveRegistryCode(code,label.text,retired,Aim2Actor);
            FinishAim2Write("Đã lưu danh mục mã.");
            OpenRegistryCatalog(store);
        },.06f,.15f);
        label.interactable=save.interactable=canEdit;
        InformationButton(panel,"Quay lại",.64f,.96f,()=>OpenRegistryCatalog(store),.06f,.15f);
    }
}
