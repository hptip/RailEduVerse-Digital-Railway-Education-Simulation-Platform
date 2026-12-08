using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

var root=GameObject.Find("Quản lý thông tin AIM");
if(root==null)throw new InvalidOperationException("Open standalone AIM from Classroom before running this probe.");
var canvas=root.GetComponent<Canvas>();
var events=EventSystem.current;
if(canvas==null||events==null)throw new InvalidOperationException("AIM canvas or EventSystem missing.");
var evidence=new List<object>();

Button Find(string name)=>root.GetComponentsInChildren<Button>().Single(b=>b.name==name);

void Click(string name)
{
    var button=Find(name);
    if(!button.interactable)throw new InvalidOperationException("Disabled button: "+name);
    Canvas.ForceUpdateCanvases();
    var rect=(RectTransform)button.transform;
    var point=RectTransformUtility.WorldToScreenPoint(
        canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,rect.TransformPoint(rect.rect.center));
    var pointer=new PointerEventData(events){position=point,button=PointerEventData.InputButton.Left};
    var hits=new List<RaycastResult>();
    events.RaycastAll(pointer,hits);
    if(hits.Count==0)throw new InvalidOperationException("No UI hit: "+name);
    var handler=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
    if(handler!=button.gameObject)
        throw new InvalidOperationException(name+" was covered by "+hits[0].gameObject.name);
    if(!ExecuteEvents.Execute(handler,pointer,ExecuteEvents.pointerClickHandler))
        throw new InvalidOperationException("Click handler missing: "+name);
    evidence.Add(new {control=name,x=point.x,y=point.y});
}

if(UnityEngine.Object.FindObjectsByType<RailwayBimZoneViewer>(FindObjectsSortMode.None).Length!=0||
    UnityEngine.Object.FindObjectsByType<RailwayZoneStreamingManager>(FindObjectsSortMode.None).Length!=0)
    throw new InvalidOperationException("The data-only workspace loaded a BIM or railway stream.");

string asset="YTHL-D06-TRK-TL-RAI-000020";
int stage=UnityEditor.SessionState.GetInt("UITest.AIM.PointerStage",0);
switch(stage)
{
    case 0:
        Click("Cột hiển thị");
        break;
    case 1:
        if(root.GetComponentsInChildren<Button>().Count(b=>b.name.StartsWith("Hiện · ")||b.name.StartsWith("Ẩn · "))!=5)
            throw new InvalidOperationException("Expected five column options.");
        Click("Danh mục tài sản");
        break;
    case 2:
        var search=root.GetComponentsInChildren<TMP_InputField>().Single(input=>
            (input.placeholder as TMP_Text)?.text=="Tìm tên hoặc AssetID");
        search.text=asset;
        Click("Tài sản "+asset);
        break;
    case 3:
        if(!root.GetComponentsInChildren<TMP_Text>().Any(t=>t.text==asset))
            throw new InvalidOperationException("Details do not contain selected AssetID.");
        Click("Chọn kết quả lọc");
        break;
    case 4:
        if(Find("Xuất kết quả lọc").GetComponentInChildren<TMP_Text>().text!="Xuất phần đã chọn")
            throw new InvalidOperationException("Filtered selection did not control export.");
        Click("Nhật ký");
        break;
    case 5:
        Click("Bảo trì");
        break;
    case 6:
        if(!root.GetComponentsInChildren<Button>().Any(b=>b.name=="Nhập kết quả bảo trì"))
            throw new InvalidOperationException("Maintenance input action is unavailable.");
        break;
    default:
        throw new InvalidOperationException("Reset UITest.AIM.PointerStage before rerunning.");
}
UnityEditor.SessionState.SetInt("UITest.AIM.PointerStage",stage+1);
return new {scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,asset,
    stage,done=stage==6,method="EventSystem screen-coordinate raycast and pointer click; search text injected",evidence};
