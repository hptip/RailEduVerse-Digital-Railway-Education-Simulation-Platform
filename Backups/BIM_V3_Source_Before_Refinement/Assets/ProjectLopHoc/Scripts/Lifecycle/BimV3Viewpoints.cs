using System;
using System.Collections;
using UnityEngine;

[Serializable]
internal sealed class BimV3Viewpoint
{
    public string Namespace, AssetId, Group, Zone;
    public RailwayBimCamera.View Camera;
    public int Level, Modes, Axis;
    public float Explode, Opacity, Offset;
    public bool Reverse, Highlight, Condition;
}

internal sealed class BimV3Bookmark
{
    public BimV3Bookmark() { }
    public string Id { get; set; }
    public string Name { get; set; }
    public string Payload { get; set; }
}

public sealed partial class RailwayBimController
{
    Coroutine restoringViewpoint;
    internal BimV3Viewpoint CaptureViewpoint()
    {
        if (cameraController.xrPresentation) throw new InvalidOperationException("Lưu góc nhìn dành cho camera desktop.");
        var asset = SelectedBridge?.assetId ?? SelectedID;
        var key = asset == null ? default : ProfileKey(asset);
        return new BimV3Viewpoint
        {
            AssetId = key.AssetID, Namespace = key.Namespace, Group = GroupSelection?.Key,
            Zone = zoneViewer?.ActiveZone, Camera = cameraController.current, Level = cameraController.mode,
            Modes = (int)ViewModes.Active, Axis = ViewModes.SectionAxis, Explode = ViewModes.ExplodeFactor,
            Opacity = ViewModes.Opacity, Offset = ViewModes.SectionOffset, Reverse = ViewModes.SectionReverse,
            Highlight = HighlightEnabled, Condition = ConditionColors
        };
    }

    internal void RestoreViewpoint(BimV3Viewpoint view, Func<string, bool> selectGroup)
    {
        if (view == null || cameraController.xrPresentation) return;
        if (restoringViewpoint != null) StopCoroutine(restoringViewpoint);
        ReleaseViewEffects();
        ViewModes.Reset();
        if (!string.IsNullOrEmpty(view.Group))
        {
            if (!selectGroup(view.Group)) throw new InvalidOperationException("Nhóm trong góc nhìn đã thay đổi.");
        }
        else if (!string.IsNullOrEmpty(view.AssetId)) Locate(view.AssetId, false);
        else
        {
            ClearSelection();
            if (!string.IsNullOrEmpty(view.Zone)) zoneViewer?.Open(view.Zone, false);
        }
        if (ViewpointReady(view)) ApplyViewpoint(view);
        else restoringViewpoint = StartCoroutine(WaitForViewpoint(view));
    }

    bool ViewpointReady(BimV3Viewpoint view)
    {
        if (zoneViewer?.TransitionPending == true) return false;
        if (!string.IsNullOrEmpty(view.Group)) return GroupSelection?.Key == view.Group;
        if (!string.IsNullOrEmpty(view.AssetId))
            return (SelectedBridge?.assetId ?? SelectedID) == view.AssetId && ProfileKey(view.AssetId).Namespace == view.Namespace;
        return string.IsNullOrEmpty(view.Zone) || zoneViewer?.ActiveZone == view.Zone;
    }

    IEnumerator WaitForViewpoint(BimV3Viewpoint view)
    {
        var expires = Time.realtimeSinceStartupAsDouble + 20;
        Message("Đang tải phạm vi của góc nhìn đã lưu…");
        do { yield return null; }
        while (!ViewpointReady(view) && Time.realtimeSinceStartupAsDouble < expires);
        restoringViewpoint = null;
        if (ViewpointReady(view)) ApplyViewpoint(view);
        else Message("Chưa tải được đầy đủ phạm vi của góc nhìn.");
    }

    void ApplyViewpoint(BimV3Viewpoint view)
    {
        HighlightEnabled = view.Highlight; ConditionColors = view.Condition;
        ViewModes.SectionAxis = view.Axis;
        ViewModes.ExplodeFactor = Mathf.Clamp(view.Explode, 0, 3);
        ViewModes.Opacity = Mathf.Clamp(view.Opacity, .05f, .95f);
        ViewModes.SectionOffset = Mathf.Clamp(view.Offset, -1, 1);
        ViewModes.SectionReverse = view.Reverse;
        if (HasViewSelection) ViewModes.SetModes((RailwayBimViewMode)view.Modes);
        cameraController.RestoreViewpoint(view.Camera, view.Level);
        RefreshScopeView();
        Changed?.Invoke();
    }
}
