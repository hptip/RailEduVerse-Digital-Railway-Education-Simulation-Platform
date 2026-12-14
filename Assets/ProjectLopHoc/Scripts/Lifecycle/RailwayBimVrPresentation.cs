using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Unity.XR.CoreUtils;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using TMPro;

/// <summary>Scene-scoped presentation. Tracked HMD pose is never written by this adapter.</summary>
public sealed class RailwayBimVrPresentation:MonoBehaviour
{
    public RailwayBimController controller;public RailwayBimDashboard dashboard;public Canvas dashboardCanvas;public GameObject localRigPrefab;
    const float MinLocomotionSpeed = .2f;
    const float MaxLocomotionSpeed = 12f;
    [Range(MinLocomotionSpeed, MaxLocomotionSpeed)] public float locomotionSpeed = 8f;
    [Range(15,60)] public float snapTurnDegrees=30;[Range(.1f,.6f)] public float deadzone=.22f;
    public bool locomotionEnabled=true;public float panelDistance=1.25f;
    public bool IsVr{get;private set;}public XROrigin Origin{get;private set;}public bool PanelVisible=>visible;
    public bool LeftCollapsed{get;private set;}public bool AssetCollapsed{get;private set;}
    bool visible=true,pendingView,manualEditorMode,turnArmed=true,panelPlaced;double nextDeviceCheck;float nextTurn;Vector3 panelForward;
    GameObject ownedRig;Camera desktop;XRRayInteractor[] rays=Array.Empty<XRRayInteractor>();RailwayBimVrKeyboard keyboard;SceneQuickMenu sceneMenu;
    InputAction togglePanel,moveInput,turnInput,gripInput;
    sealed class RaySettings{public XRRayInteractor ray;public XRInteractionManager manager;public float distance;public bool ui;public int inputMode;public XRInputValueReader<Vector2> scroll;}
    bool CanNavigate => IsVr && locomotionEnabled && Origin?.Camera != null &&
        (!visible || gripInput.IsPressed()) && !keyboard.IsOpen &&
        !UttActionPanel.IsOpen && !UttProfilePanel.IsOpen && !(sceneMenu != null && sceneMenu.IsMenuOpen);

    sealed class PanelScroll : IXRInputValueReader<Vector2>
    {
        readonly RailwayBimVrPresentation presentation;
        readonly InputAction stick;

        public PanelScroll(RailwayBimVrPresentation presentation, InputAction stick)
        {
            this.presentation = presentation;
            this.stick = stick;
        }

        public Vector2 ReadValue() => TryReadValue(out var value) ? value : Vector2.zero;

        public bool TryReadValue(out Vector2 value)
        {
            value = presentation.CanNavigate ? Vector2.zero : stick.ReadValue<Vector2>();
            return value != Vector2.zero;
        }
    }
    readonly List<RaySettings> savedRays=new List<RaySettings>();
    readonly List<HandPointer> handPointers = new List<HandPointer>();
    Material pointerMaterial;
    Vector3 previousOriginPosition;Quaternion previousOriginRotation;XROrigin preservedOrigin;bool reusedRig,originSnapshotTaken,previousCameraEnabled,previousListenerEnabled;StereoTargetEyeMask previousStereo;
    sealed class RectState
    {
        public RectTransform rect;public Transform parent;public Vector2 min,max,offsetMin,offsetMax,pivot,size;public Vector3 scale,position;public Quaternion rotation;
        public RectState(RectTransform r){rect=r;parent=r.parent;min=r.anchorMin;max=r.anchorMax;offsetMin=r.offsetMin;offsetMax=r.offsetMax;pivot=r.pivot;size=r.sizeDelta;scale=r.localScale;position=r.localPosition;rotation=r.localRotation;}
        public void Restore(){if(rect==null)return;rect.SetParent(parent,false);rect.anchorMin=min;rect.anchorMax=max;rect.pivot=pivot;rect.sizeDelta=size;rect.offsetMin=offsetMin;rect.offsetMax=offsetMax;rect.localScale=scale;rect.localPosition=position;rect.localRotation=rotation;}
    }
    sealed class Pane{public RectState original;public Canvas canvas;public Vector2 size;public Vector3 offset;public float scale;}
    readonly List<Pane> panes=new List<Pane>();RectState desktopLeft,desktopAsset,statusOriginal;Pane leftPane,assetPane;
    public IReadOnlyList<Canvas> WorldPanels=>panes.Select(p=>p.canvas).ToArray();
    void Awake()
    {
        desktop=controller.cameraController.GetComponent<Camera>();sceneMenu=FindFirstObjectByType<SceneQuickMenu>();
        togglePanel=new InputAction("Bảng tài sản",InputActionType.Button,"<XRController>{LeftHand}/primaryButton");togglePanel.Enable();
        moveInput=new InputAction("Di chuyển BIM",InputActionType.Value,"<XRController>{LeftHand}/{Primary2DAxis}");moveInput.Enable();
        turnInput=new InputAction("Xoay BIM",InputActionType.Value,"<XRController>{RightHand}/{Primary2DAxis}");turnInput.Enable();
        gripInput=new InputAction("Giữ grip để di chuyển BIM",InputActionType.Button,"<XRController>/{GripButton}");
        gripInput.AddBinding("<XRController>/{Grip}");
        gripInput.Enable();
        controller.cameraController.ViewRequested+=RequestView;keyboard=gameObject.AddComponent<RailwayBimVrKeyboard>();keyboard.presentation=this;keyboard.dashboard=dashboard;
        if(dashboard.leftNav!=null)desktopLeft=new RectState((RectTransform)dashboard.leftNav.transform);desktopAsset=new RectState((RectTransform)dashboard.assetPanel.transform);
    }
    IEnumerator Start(){while(!controller.Ready&&controller.enabled)yield return null;if(WantsHeadset())SetVrMode(true);}
    internal bool WantsHeadset()=>!UttWebPresentation.Active && (Application.platform==RuntimePlatform.Android||XRSettings.isDeviceActive);
    bool pendingSelection;
    internal void CancelView() => pendingView = pendingSelection = false;

    void RequestView()
    {
        if (!IsVr) return;
        pendingSelection = false;
        pendingView = true;
    }

    internal void RequestSelectionView()
    {
        if (!IsVr) return;
        pendingView = false;
        pendingSelection = true;
    }
    static bool Typing()=>EventSystem.current?.currentSelectedGameObject?.GetComponent<TMP_InputField>()?.isFocused==true;
    void Update()
    {
        if(Application.isEditor&&Keyboard.current?.f8Key.wasPressedThisFrame==true){manualEditorMode=true;SetVrMode(!IsVr);}
        if(Keyboard.current?.f2Key.wasPressedThisFrame==true&&!Typing())SetPanelVisible(!visible);
        if(!manualEditorMode&&Time.realtimeSinceStartupAsDouble>nextDeviceCheck){nextDeviceCheck=Time.realtimeSinceStartupAsDouble+1;if(!IsVr&&WantsHeadset())SetVrMode(true);}
        if(!IsVr||!controller.Ready)return;
        if(togglePanel.WasPressedThisFrame()&&!UttVrRig.Active)SetPanelVisible(!visible); // VR: bảng tài sản mở từ Bảng điều khiển chung (F2)
        StepLocomotion(moveInput.ReadValue<Vector2>(),turnInput.ReadValue<Vector2>(),Time.unscaledDeltaTime);
    }
    public void StepLocomotion(Vector2 move,Vector2 turn,float deltaTime)
    {
        if (Mathf.Abs(turn.x) < .3f) turnArmed = true;
        if (!CanNavigate) return;
        var rig = Origin.transform;
        var startPosition = rig.position;
        var startRotation = rig.rotation;
        float travel = Mathf.Clamp(locomotionSpeed, MinLocomotionSpeed, MaxLocomotionSpeed) * Mathf.Min(deltaTime, .05f);
        var head=Origin.Camera.transform;var forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;var right=Vector3.Cross(Vector3.up,forward);
        if(move.magnitude>deadzone)
        {
            float magnitude=Mathf.Clamp01((move.magnitude-deadzone)/(1-deadzone));var direction=(forward*move.y+right*move.x).normalized;
            var delta=direction*travel*magnitude;
            Origin.transform.position+=delta;
        }
        // Inspection flight moves the Origin, never the tracked HMD local pose.
        if(Mathf.Abs(turn.y)>deadzone&&Mathf.Abs(turn.y)>Mathf.Abs(turn.x))
            Origin.transform.position+=Vector3.up*(Mathf.Sign(turn.y)*(Mathf.Abs(turn.y)-deadzone)/(1-deadzone)*travel);
        if(turnArmed&&Mathf.Abs(turn.x)>.7f&&Time.unscaledTime>=nextTurn){Origin.transform.RotateAround(head.position,Vector3.up,Mathf.Sign(turn.x)*snapTurnDegrees);turnArmed=false;nextTurn=Time.unscaledTime+.25f;}
        if (visible && panes.Count > 0 && (rig.position != startPosition || rig.rotation != startRotation))
        {
            var turnDelta = rig.rotation * Quaternion.Inverse(startRotation);
            foreach (var pane in panes)
            {
                var panel = pane.canvas.transform;
                panel.SetPositionAndRotation(rig.position + turnDelta * (panel.position - startPosition), turnDelta * panel.rotation);
            }
            panelForward = turnDelta * panelForward;
        }
    }
    void LateUpdate()
    {
        if (!IsVr || !controller.Ready) return;
        if (pendingView) { pendingView = false; MoveToCurrentView(); }
        foreach (var pointer in handPointers) UpdateHandPointer(pointer);
        foreach(var ray in rays)
        {
            if(ray==null||!ray.isActiveAndEnabled||!ray.selectInput.ReadWasPerformedThisFrame())continue;
            if(ray.TryGetCurrentUIRaycastResult(out var ui)&&(IsBimPanelHit(ui)||!ray.TryGetCurrent3DRaycastHit(out var solid)||ui.distance<=solid.distance+.02f))continue;
            var origin=ray.rayOriginTransform!=null?ray.rayOriginTransform:ray.transform;controller.UsePointer(new Ray(origin.position,origin.forward));
        }
        // A pointer selection this frame supersedes any earlier tree request.
        if (pendingSelection && controller.zoneViewer?.LoadingSelection != true)
        {
            pendingSelection = false;
            if (controller.outline.TryGetOffscreenTarget(out var target))
                FrameOffscreenPart(target);
        }
    }
    sealed class HandPointer
    {
        public XRRayInteractor Ray;
        public LineRenderer Beam;
        public LineRenderer Reticle;
    }

    void ConfigureHandPointer(XRRayInteractor ray)
    {
        if (ray.lineType != XRRayInteractor.LineType.StraightLine || ray.name.IndexOf("Teleport", StringComparison.OrdinalIgnoreCase) >= 0)
            return;

        var aim = ray.rayOriginTransform != null ? ray.rayOriginTransform.GetComponent<XRNodePoseDriver>() : null;
        if (aim == null) return;

        var pointer = new HandPointer { Ray = ray };
        handPointers.Add(pointer);

        if (pointerMaterial == null)
        {
            var shader = Shader.Find("UTT/UI On Top");
            if (shader == null) return;
            pointerMaterial = new Material(shader) { renderQueue = 3200 };
        }
        pointer.Beam = CreatePointerLine("BIM UI Ray", .004f, 2);
        pointer.Reticle = CreatePointerLine("BIM UI Reticle", .003f, 16);
        pointer.Reticle.loop = true;
        pointer.Reticle.sortingOrder = 1;
    }

    LineRenderer CreatePointerLine(string lineName, float width, int points)
    {
        var line = new GameObject(lineName).AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.sharedMaterial = pointerMaterial;
        line.useWorldSpace = true;
        line.positionCount = points;
        line.startWidth = line.endWidth = width;
        line.startColor = line.endColor = new Color32(165, 240, 255, 255);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return line;
    }

    bool IsBimPanelHit(RaycastResult hit)
    {
        if (!visible || hit.gameObject == null) return false;
        var target = hit.gameObject.transform;
        if (dashboardCanvas != null && target.IsChildOf(dashboardCanvas.transform)) return true;
        foreach (var pane in panes)
            if (pane.canvas != null && target.IsChildOf(pane.canvas.transform)) return true;
        return false;
    }

    void UpdateHandPointer(HandPointer pointer)
    {
        if (pointer.Beam == null) return;
        RaycastResult hit = default;
        bool onPanel = pointer.Ray != null && pointer.Ray.isActiveAndEnabled &&
            pointer.Ray.TryGetCurrentUIRaycastResult(out hit) && IsBimPanelHit(hit);
        pointer.Beam.enabled = pointer.Reticle.enabled = onPanel;
        if (!onPanel) return;

        var origin = pointer.Ray.rayOriginTransform;
        var panel = hit.module.transform;
        pointer.Beam.SetPosition(0, origin.position);
        pointer.Beam.SetPosition(1, hit.worldPosition);
        const float radius = .009f;
        for (int i = 0; i < pointer.Reticle.positionCount; i++)
        {
            float angle = i * (2 * Mathf.PI / pointer.Reticle.positionCount);
            pointer.Reticle.SetPosition(i, hit.worldPosition +
                radius * (panel.right * Mathf.Cos(angle) + panel.up * Mathf.Sin(angle)));
        }
    }
    static void Fill(RectTransform rect){rect.pivot=new Vector2(.5f,.5f);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;rect.localPosition=Vector3.zero;}
    Pane AddPane(string name,RectTransform content,Vector2 size,Vector3 offset,float scale=.0011f)
    {
        if(content==null)return null;var g=new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(TrackedDeviceGraphicRaycaster));g.transform.SetParent(transform,false);
        var canvas=g.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=Origin.Camera;canvas.sortingOrder=20;
        var pane=new Pane{original=new RectState(content),canvas=canvas,size=size,offset=offset,scale=scale};((RectTransform)canvas.transform).sizeDelta=size;canvas.transform.localScale=Vector3.one*scale;content.SetParent(canvas.transform,false);Fill(content);panes.Add(pane);return pane;
    }
    /// <summary>Có lớp VR chung (UttVrRig): hiện giao diện giống bản Web thay cho các bảng VR tách riêng kiểu cũ.</summary>
    static bool UseWebLayout => UttVrRig.Active;
    public void SetVrMode(bool enabled)
    {
        if(Application.isEditor)manualEditorMode=true;if(IsVr==enabled)return;
        if(enabled)
        {
            Origin=FindFirstObjectByType<XROrigin>();if(Origin==null&&localRigPrefab!=null){ownedRig=Instantiate(localRigPrefab);ownedRig.name="XR Origin (VR)";Origin=ownedRig.GetComponent<XROrigin>();}
            if(Origin==null||Origin.Camera==null){controller.Message("Không tìm thấy XR Origin có camera");return;}
            reusedRig=ownedRig==null;if(reusedRig&&!originSnapshotTaken){originSnapshotTaken=true;preservedOrigin=Origin;previousOriginPosition=Origin.transform.position;previousOriginRotation=Origin.transform.rotation;previousCameraEnabled=Origin.Camera.enabled;previousStereo=Origin.Camera.stereoTargetEye;previousListenerEnabled=Origin.Camera.GetComponent<AudioListener>()?.enabled??false;}
            IsVr=true;controller.cameraController.xrPresentation=true;desktop.enabled=false;var listener=desktop.GetComponent<AudioListener>();if(listener!=null)listener.enabled=false;
            Origin.Camera.enabled=true;Origin.Camera.stereoTargetEye=StereoTargetEyeMask.Both;var xrListener=Origin.Camera.GetComponent<AudioListener>();if(xrListener!=null)xrListener.enabled=true;
            var manager=Origin.GetComponentInChildren<XRInteractionManager>();if(manager==null)manager=Origin.gameObject.AddComponent<XRInteractionManager>();
            rays=Origin.GetComponentsInChildren<XRRayInteractor>(true);savedRays.Clear();foreach(var ray in rays)
            {
#pragma warning disable CS0618
                savedRays.Add(new RaySettings{ray=ray,manager=ray.interactionManager,distance=ray.maxRaycastDistance,ui=ray.enableUIInteraction,inputMode=(int)ray.inputCompatibilityMode,scroll=ray.uiScrollInput});ray.forceDeprecatedInput=false;
#pragma warning restore CS0618
                var stick = ray.name.IndexOf("Left",StringComparison.OrdinalIgnoreCase) >= 0 ? moveInput : turnInput;
                var scroll = new XRInputValueReader<Vector2>("Cuộn bảng",XRInputValueReader.InputSourceMode.ObjectReference);
                scroll.SetObjectReference(new PanelScroll(this, stick));
                ray.uiScrollInput=scroll;ray.interactionManager=manager;ray.enableUIInteraction=true;ray.maxRaycastDistance=1500;
                ConfigureHandPointer(ray);
            }
            foreach(var target in controller.overviewRoot.GetComponentsInChildren<XRSimpleInteractable>(true))target.interactionManager=manager;foreach(var target in controller.GetComponentsInChildren<XRSimpleInteractable>(true))target.interactionManager=manager;
            // Lớp VR chung (UttVrRig): dùng NGUYÊN giao diện bản Web – không tách bảng con; UttVrRig biến canvas này thành bảng nổi.
            dashboard.SetExplorerVrLayout(true, UseWebLayout);
            if (UseWebLayout) { }
            else if (dashboard.ExplorerPanel is { } explorerPanel)
            {
                AddPane("BIM VR · Khám phá", explorerPanel, new Vector2(820,820), new Vector3(-.36f,-.06f,panelDistance), .00125f);
            }
            else
            {
            leftPane=AddPane("BIM VR · Danh sách",dashboard.leftNav!=null?(RectTransform)dashboard.leftNav.transform:null,new Vector2(520,920),new Vector3(-.88f,-.12f,panelDistance));
            assetPane=AddPane("BIM VR · Hồ sơ",(RectTransform)dashboard.assetPanel.transform,new Vector2(760,1080),new Vector3(1.02f,-.12f,panelDistance));
            var commandPane=AddPane("BIM VR · Thao tác",dashboard.commandPanel,new Vector2(1040,320),new Vector3(0,.52f,panelDistance+.06f));
            if(commandPane!=null)
            {
                dashboard.commandPanel.anchorMax=new Vector2(1,.68f);
                var statusPanel=(RectTransform)dashboard.status.transform.parent;
                statusOriginal=new RectState(statusPanel);statusPanel.SetParent(commandPane.canvas.transform,false);Fill(statusPanel);statusPanel.anchorMin=new Vector2(0,.72f);
            }
            ApplySidebar(false);ApplySidebar(true);
            }
            dashboardCanvas.gameObject.SetActive(UseWebLayout&&visible);pendingView=true;SetPanelVisible(visible);
            controller.Message("VR · Cò: chọn · Giữ grip: cần trái di chuyển, cần phải xoay và đổi độ cao · B: bảng điều khiển · Y: menu tổng.");
        }
        else
        {
            keyboard.Close();RestoreRaySettings();statusOriginal?.Restore();statusOriginal=null;foreach(var pane in panes){pane.original.Restore();if(pane.canvas!=null)Destroy(pane.canvas.gameObject);}panes.Clear();leftPane=assetPane=null;
            dashboard.SetExplorerVrLayout(false, false);
            CancelView();
            IsVr=false;controller.cameraController.xrPresentation=false;desktop.enabled=true;var listener=desktop.GetComponent<AudioListener>();if(listener!=null)listener.enabled=true;
            if(reusedRig&&Origin?.Camera!=null){Origin.Camera.enabled=false;var xrListener=Origin.Camera.GetComponent<AudioListener>();if(xrListener!=null)xrListener.enabled=false;}
            if(ownedRig!=null)Destroy(ownedRig);ownedRig=null;Origin=null;dashboardCanvas.gameObject.SetActive(visible);ApplySidebar(false);ApplySidebar(true);controller.cameraController.SetFreeMode(!visible);
        }
    }
    void RestoreRaySettings()
    {
        foreach (var pointer in handPointers)
        {
            if (pointer.Beam != null) Destroy(pointer.Beam.gameObject);
            if (pointer.Reticle != null) Destroy(pointer.Reticle.gameObject);
        }
        handPointers.Clear();
        if (pointerMaterial != null) Destroy(pointerMaterial);
        pointerMaterial = null;
        foreach(var saved in savedRays)
        {
            if(saved.ray!=null){
#pragma warning disable CS0618
                saved.ray.inputCompatibilityMode=(XRBaseInputInteractor.InputCompatibilityMode)saved.inputMode;
#pragma warning restore CS0618
                saved.ray.maxRaycastDistance=saved.distance;saved.ray.enableUIInteraction=saved.ui;if(saved.manager!=null)saved.ray.interactionManager=saved.manager;saved.ray.uiScrollInput=saved.scroll;}
        }
        savedRays.Clear();
    }
    public void SetPanelVisible(bool value)
    {
        visible=value;if(!value){keyboard.Close();pendingView=false;EventSystem.current?.SetSelectedGameObject(null);}
        dashboardCanvas.gameObject.SetActive(value&&(!IsVr||UseWebLayout));foreach(var pane in panes)if(pane.canvas!=null)pane.canvas.gameObject.SetActive(value);
        if(value&&IsVr)PlacePanel();if(!IsVr)controller.cameraController.SetFreeMode(!value);
    }
    public void ToggleSidebar(bool asset){if(asset)AssetCollapsed=!AssetCollapsed;else LeftCollapsed=!LeftCollapsed;ApplySidebar(asset);}
    void ApplySidebar(bool asset)
    {
        if (dashboard.ExplorerPanel != null) return;
        bool collapsed=asset?AssetCollapsed:LeftCollapsed;var body=asset?dashboard.assetBody:dashboard.leftBody;var button=asset?dashboard.collapseAssetButton:dashboard.collapseNavButton;
        if(body!=null)body.SetActive(!collapsed);if(button!=null){button.GetComponentInChildren<TMP_Text>().text=collapsed?(asset?"Mở hồ sơ":"Mở danh sách"):"Thu gọn";var r=(RectTransform)button.transform;r.anchorMin=collapsed?new Vector2(.035f,.06f):new Vector2(.80f,.936f);r.anchorMax=collapsed?new Vector2(.965f,.94f):new Vector2(.98f,.995f);r.offsetMin=r.offsetMax=Vector2.zero;}
        var pane=asset?assetPane:leftPane;if(IsVr&&pane!=null){((RectTransform)pane.canvas.transform).sizeDelta=new Vector2(pane.size.x,collapsed?64:pane.size.y);PlacePanel(true);}
        else if(!IsVr){var original=asset?desktopAsset:desktopLeft;if(original!=null){original.Restore();if(collapsed)original.rect.anchorMin=new Vector2(original.min.x,original.max.y-.07f);}}
    }
    // keepDirection reuses the facing the panels were opened with, so selecting an asset while looking at a side
    // panel does not swing every panel (and the inspection view) to wherever the head happens to point.
    public void PlacePanel()=>PlacePanel(false);
    void PlacePanel(bool keepDirection)
    {
        if(Origin?.Camera==null)return;keyboard.Close();var head=Origin.Camera.transform;var forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.1f)forward=Origin.transform.forward;
        if(keepDirection&&panelPlaced)forward=panelForward;else{panelForward=forward;panelPlaced=true;}var right=Vector3.Cross(Vector3.up,forward);
        foreach(var pane in panes)
        {
            Vector3 point=head.position+right*pane.offset.x+Vector3.up*pane.offset.y+forward*pane.offset.z;var rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(point-head.position,Vector3.up).normalized,Vector3.up);
            bool collapsed=pane==leftPane?LeftCollapsed:pane==assetPane&&AssetCollapsed;if(collapsed)point+=Vector3.up*(pane.size.y-64)*pane.scale*.5f;
            pane.canvas.transform.SetPositionAndRotation(point,rotation);
        }
    }
    static bool InView(Camera eye, Vector3 point, Camera.MonoOrStereoscopicEye side)
    {
        var p = eye.WorldToViewportPoint(point, side);
        return p.z > eye.nearClipPlane && p.z < eye.farClipPlane &&
               p.x > .05f && p.x < .95f && p.y > .05f && p.y < .95f;
    }

    void FrameOffscreenPart(Bounds target)
    {
        var eye = Origin?.Camera;
        if (!eye) return;
        var head = eye.transform;
        float distance = Mathf.Max(1.2f, eye.nearClipPlane + .2f,
            RailwayBimCamera.FitDistance(target, head.rotation, eye.fieldOfView, eye.aspect, .72f, .72f));
        Physics.SyncTransforms();
        for (int i = 0; i < 12 && distance < eye.farClipPlane; i++, distance *= 1.35f)
        {
            var position = target.center - head.forward * distance;
            position.y = Mathf.Max(position.y, target.max.y + .3f);
            if (Physics.CheckSphere(position, .15f, ~0, QueryTriggerInteraction.Ignore)) continue;

            // Predict the translated view in both eyes without changing the tracked pose.
            var delta = position - head.position;
            var point = target.center - delta;
            if (eye.stereoEnabled
                ? !InView(eye, point, Camera.MonoOrStereoscopicEye.Left) ||
                  !InView(eye, point, Camera.MonoOrStereoscopicEye.Right)
                : !InView(eye, point, Camera.MonoOrStereoscopicEye.Mono)) continue;

            Origin.transform.position += delta;
            if (visible) PlacePanel(true);
            return;
        }
        controller.Message("Không tìm được góc nhìn an toàn. Hãy nhìn ngang và chọn lại cấu kiện.");
    }

    void MoveToCurrentView()
    {
        if(Origin?.Camera==null)return;var head=Origin.Camera.transform;var bounds=controller.cameraController.FocusBounds;var direction=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;if(direction.sqrMagnitude<.1f)direction=Origin.transform.forward;
        if(visible&&panelPlaced)direction=panelForward;
        var inspectionRotation=Quaternion.LookRotation(direction,Vector3.up)*Quaternion.Euler(24,0,0);
        float distance=Mathf.Clamp(RailwayBimCamera.FitDistance(bounds,inspectionRotation,Origin.Camera.fieldOfView,Origin.Camera.aspect,.86f,.86f),.4f,850);
        Vector3 position=bounds.center-direction*distance+Vector3.up*Mathf.Max(bounds.extents.y+.22f,distance*.44f);
        // A non-convex collider may not report a sphere wholly inside its volume. Stay above the selected bounds
        // and raise an inspection point above broad ground surfaces without mistaking thin overhead wires for ground.
        foreach(var hit in Physics.RaycastAll(position+Vector3.up*250,Vector3.down,500,~0,QueryTriggerInteraction.Ignore))
        {var renderer=hit.collider.GetComponent<Renderer>();if(hit.collider is TerrainCollider||hit.collider.GetComponent<BimAssetProxy>()==null&&renderer!=null&&renderer.bounds.size.x>10&&renderer.bounds.size.z>10)position.y=Mathf.Max(position.y,hit.point.y+.25f);}
        for(int i=0;i<5&&Physics.CheckSphere(position,.08f,~0,QueryTriggerInteraction.Ignore);i++)position+=-direction*.18f+Vector3.up*.12f;
        Origin.transform.position+=position-head.position; // no local HMD position/rotation or forced headset yaw
        if(visible)PlacePanel(true);
    }
    void OnDestroy()
    {
        RestoreRaySettings();
        if(originSnapshotTaken&&preservedOrigin!=null){preservedOrigin.transform.SetPositionAndRotation(previousOriginPosition,previousOriginRotation);if(preservedOrigin.Camera!=null){preservedOrigin.Camera.enabled=previousCameraEnabled;preservedOrigin.Camera.stereoTargetEye=previousStereo;var listener=preservedOrigin.Camera.GetComponent<AudioListener>();if(listener!=null)listener.enabled=previousListenerEnabled;}}
        if(controller?.cameraController!=null){controller.cameraController.ViewRequested-=RequestView;controller.cameraController.xrPresentation=false;}
        togglePanel?.Dispose();moveInput?.Dispose();turnInput?.Dispose();gripInput?.Dispose();if(ownedRig!=null)Destroy(ownedRig);
    }
}
