using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UttVr.BridgePilot;

public sealed partial class RailwayBimController
{
    internal RailwayBimSelectionScope GroupSelection { get; private set; }
    internal RailwayBimViewModes ViewModes { get; } = new();
    internal bool HighlightEnabled { get; private set; } = true;
    internal bool ConditionColors { get; private set; }
    readonly Dictionary<Renderer, MaterialPropertyBlock> conditionBlocks = new();
    readonly RailwayBimInteriorVisibility interiors = new();
    const RailwayBimViewMode RevealsInterior = RailwayBimViewMode.Xray | RailwayBimViewMode.Exploded |
        RailwayBimViewMode.Section | RailwayBimViewMode.Isolation;
    internal bool HasViewSelection => GroupSelection != null || SelectedID != null || SelectedBridge != null;
    internal bool CanExplodeSelection => GroupSelection == null &&
        (SelectedBridge?.IsElement == true || SelectedBridge == null && Level == 2 && SelectedID != null);
    internal bool CanExplodeAssembly
    {
        get
        {
            if (GroupSelection == null || GroupSelection.AssetIds.Count < 2 || GroupSelection.AssetIds.Count > 24 ||
                zoneViewer?.productionLoader?.ShowingVisual == true) return false;
            var keys = ScopeRenderers().Select(renderer => renderer.GetComponentInParent<BridgeBimIdentity>())
                .Where(identity => identity != null).Select(identity => AssetIdForIdentity(identity.GlobalId))
                .Where(id => id != null).ToHashSet(StringComparer.Ordinal);
            return keys.SetEquals(GroupSelection.AssetIds);
        }
    }
    readonly Dictionary<(int mesh, Vector3 scale), RailwayBimQuantities.Result> measured = new();

    internal bool TrySelectedQuantities(out RailwayBimQuantities.Result result)
    {
        result = default;
        IEnumerable<Renderer> sources = SelectedBridge != null ? bridge.SelectedRenderers :
            SelectedID != null ? Visible(SelectedID)?.GetComponentsInChildren<Renderer>() : null;
        var filters = sources?.OfType<MeshRenderer>().Select(r => r.GetComponent<MeshFilter>())
            .Where(f => f != null).Distinct().ToArray();
        if (filters == null || filters.Length != 1) return false;
        var filter = filters[0];
        var mesh = ViewModes.CanonicalMesh(filter);
        if (mesh == null || !mesh.isReadable || mesh.vertexCount > 100_000) return false;
        var scale = filter.transform.lossyScale;
        var key = (mesh.GetInstanceID(), scale);
        if (!measured.TryGetValue(key, out result))
        {
            result = RailwayBimQuantities.Measure(mesh, scale);
            measured.Add(key, result);
        }
        return result.SurfaceArea > 0;
    }

    internal void SelectGroup(RailwayBimSelectionScope scope)
    {
        ReleaseViewEffects();
        RestoreIsolation();
        bridge?.Clear();
        if (ViewingDetailedZone && Level > 0) SetOverview();
        SelectedID = null;
        GroupSelection = scope;
        zoneViewer?.PrepareGroupView();
        zoneViewer?.OpenScope(scope);
        zoneViewer?.RefineGroupView(scope);
        RefreshScopeView();
        RailwayBimExplorer.Audit($"BimScope,{scope.Key},{scope.AssetIds.Count},{string.Join("|", scope.Zones)}");
        Changed?.Invoke();
    }

    internal void ToggleBimMode(RailwayBimViewMode mode)
    {
        if (!HasViewSelection || mode == RailwayBimViewMode.Exploded && !CanExplodeSelection) return;
        ViewModes.Toggle(mode);
        ApplyViewModes();
        RailwayBimExplorer.Audit($"BimMode,{mode},{ViewModes.IsActive(mode)},{GroupSelection?.Key ?? SelectedBridge?.assetId ?? SelectedID},{outline.HighlightedRenderers}");
        Changed?.Invoke();
    }

    internal void ToggleAssemblyExplode()
    {
        if (!CanExplodeAssembly) return;
        ViewModes.Toggle(RailwayBimViewMode.Exploded);
        ApplyViewModes();
        Changed?.Invoke();
    }

    internal void ReleaseViewEffects() { RestoreConditionColors(); ViewModes.RestoreGeometry(); interiors.Restore(); }
    internal void ReleaseZoneEffects() { RestoreConditionColors(); ViewModes.ReleaseZone(); interiors.Reset(); }
    internal void RefreshScopeView() => ApplyViewModes();

    internal bool TryAnnotationPoint(out Vector3 point)
    {
        point = default;
        if (GroupSelection != null || !TryScopeBounds(ScopeRenderers(), out var bounds)) return false;
        point = bounds.center + Vector3.up * bounds.extents.y;
        return true;
    }

    internal void SetHighlight(bool value) { HighlightEnabled = value; RefreshOutline(); }
    internal void SetConditionColors(bool value) { ConditionColors = value; ApplyViewModes(); }

    void RestoreConditionColors()
    {
        foreach (var original in conditionBlocks)
            if (original.Key != null) original.Key.SetPropertyBlock(original.Value);
        conditionBlocks.Clear();
    }

    void ApplyConditionColors(IEnumerable<Renderer> candidates)
    {
        if (!ConditionColors || ViewModes.IsActive(RailwayBimViewMode.Xray)) return;
        var values = Operations?.Conditions(BimV3Operations.Official);
        if (values == null) return;
        var property = Shader.PropertyToID("_BaseColor");
        var legacy = Shader.PropertyToID("_Color");
        var changes = new MaterialPropertyBlock();
        foreach (var renderer in candidates)
        {
            var identity = renderer.GetComponentInParent<BridgeBimIdentity>();
            var rail = renderer.GetComponentInParent<BimAssetProxy>();
            string id = identity == null ? rail?.assetID : AssetIdForIdentity(identity.GlobalId);
            if (id == null || rail != null && Level != 2) continue;
            var original = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(original);
            conditionBlocks.Add(renderer, original);
            renderer.GetPropertyBlock(changes);
            values.TryGetValue(id, out var condition);
            var color = RailwayBimTree.NormalizeSearch(condition) switch
            {
                "binh thuong" => new Color32(73, 153, 101, 255),
                "theo doi" => new Color32(211, 164, 53, 255),
                "can xu ly" => new Color32(194, 74, 70, 255),
                _ => new Color32(117, 126, 136, 255)
            };
            changes.SetColor(property, color);
            changes.SetColor(legacy, color);
            renderer.SetPropertyBlock(changes);
        }
    }

    Dictionary<string, string> assetIdsByIdentity;
    string AssetIdForIdentity(string id)
    {
        assetIdsByIdentity ??= (zoneViewer?.productionLoader?.catalog?.entries ?? Array.Empty<BridgeBimEntry>())
            .Concat(zoneViewer?.modularBridgeCatalog?.entries ?? Array.Empty<BridgeBimEntry>()).Where(entry => entry.IsElement)
            .GroupBy(entry => entry.globalId, StringComparer.Ordinal).ToDictionary(group => group.Key,
                group => group.First().assetId, StringComparer.Ordinal);
        return assetIdsByIdentity.TryGetValue(id, out var assetId) ? assetId : null;
    }

    void ApplyViewModes()
    {
        ReleaseViewEffects();
        if (ViewModes.IsActive(RailwayBimViewMode.Exploded) && !CanExplodeSelection && !CanExplodeAssembly)
            ViewModes.Toggle(RailwayBimViewMode.Exploded);
        bool inspecting = ViewModes.IsActive(RevealsInterior);
        if (inspecting && zoneViewer?.productionLoader?.SetVisualPresentation(false) == true)
            RailwayBimExplorer.Audit($"BimDepthLOD,{GroupSelection?.Key},Detailed");
        var selected = ScopeRenderers();
        var candidates = CandidateRenderers().ToArray();
        if (!inspecting && (ActiveInfrastructure != null || SelectedBridge != null || GroupSelection != null || Level == 2))
        {
            var solids = candidates.Where(renderer => renderer.GetComponentInParent<BridgeBimIdentity>() != null ||
                Level == 2 && detailRoot != null && renderer.transform.IsChildOf(detailRoot)).ToArray();
            interiors.Cull(solids, GroupSelection == null ? selected : Array.Empty<Renderer>());
            interiors.UpdateCamera(cameraController.transform.position);
        }
        ViewModes.Apply(cameraController, selected, candidates);
        ApplyConditionColors(candidates);
        cameraController.SetClippingContext(candidates);
        if (HighlightEnabled) outline.Show(selected); else outline.Clear();
    }

    void LateUpdate()
    {
        if (!UttWebPresentation.Active || cameraController == null) return;
        interiors.UpdateCamera(cameraController.transform.position);
        var loader = zoneViewer?.productionLoader;
        if (GroupSelection == null || loader == null || loader.LoadedCount == 0 || ViewModes.IsActive(RevealsInterior)) return;
        float distant = Mathf.Max(48, cameraController.FocusBounds.size.magnitude * 2f);
        float distance = cameraController.current.distance;
        if (loader.SetVisualPresentation(distance > distant || loader.ShowingVisual && distance > distant * .72f))
        {
            RailwayBimExplorer.Audit($"BimDepthLOD,{GroupSelection.Key},{(loader.ShowingVisual ? "Visual" : "Detailed")}");
            ApplyViewModes();
        }
    }

    IEnumerable<Renderer> CandidateRenderers()
    {
        IEnumerable<Renderer> From(Transform root) => root == null
            ? Array.Empty<Renderer>() : root.GetComponentsInChildren<MeshRenderer>(false);
        var rail = From(overviewRoot).Concat(From(blockRoot)).Concat(From(detailRoot));
        if (zoneViewer == null) return rail.Where(RailwayBimOutline.IsRenderable);
        var context = zoneViewer.VisibleZones.SelectMany(zone => From(zone.transform))
            .Concat(From(zoneViewer.productionLoader?.transform)).Concat(From(zoneViewer.detailedEnvironment));
        return rail.Concat(context).Distinct().Where(RailwayBimOutline.IsRenderable);
    }

    Renderer[] ScopeRenderers()
    {
        if (GroupSelection == null)
        {
            var current = SelectedBridge != null ? bridge.SelectedRenderers : SelectedID != null
                ? Visible(SelectedID)?.GetComponentsInChildren<Renderer>() : null;
            return current?.Where(RailwayBimOutline.IsRenderable).Distinct().ToArray() ?? Array.Empty<Renderer>();
        }
        var ids = GroupSelection.AssetIds;
        var batches = zoneViewer?.productionLoader?.occurrences
            .Where(part => ids.Contains(part.assetId) && part.visualBatch != "HIDDEN_IN_VISUAL")
            .Select(part => part.visualBatch).ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>();
        var bridgeKeys = zoneViewer?.modularBridgeCatalog?.entries.Where(e => e.IsElement && ids.Contains(e.assetId))
            .Select(e => e.globalId).ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>();
        var effectiveIds = new HashSet<string>(ids, StringComparer.Ordinal);
        foreach (string id in ids)
            if (Store.Assets.TryGetValue(id, out var asset))
            {
                if (!string.IsNullOrEmpty(asset.SegmentID)) effectiveIds.Add(asset.SegmentID);
                if (!string.IsNullOrEmpty(asset.BlockID)) effectiveIds.Add(asset.BlockID);
            }
        return CandidateRenderers().Where(renderer =>
        {
            if (batches.Contains(renderer.name) && renderer.transform.parent?.name == "Infrastructure_Production_v1")
                return true;
            var identity = renderer.GetComponentInParent<BridgeBimIdentity>();
            if (identity != null) return ids.Contains(identity.GlobalId) || bridgeKeys.Contains(identity.GlobalId);
            var rail = renderer.GetComponentInParent<BimAssetProxy>();
            return rail != null && !string.IsNullOrEmpty(rail.assetID) && effectiveIds.Contains(rail.assetID);
        }).ToArray();
    }

    bool TryScopeBounds(IReadOnlyList<Renderer> selected, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (var renderer in selected)
        {
            if (!found) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            found = true;
        }
        if (GroupSelection != null && zoneViewer != null && (!found || GroupSelection.WholeRoute))
            foreach (var zone in zoneViewer.zones.Where(z => GroupSelection.Zones.Contains(z.id)))
            {
                if (!found) bounds = zone.focus;
                else bounds.Encapsulate(zone.focus);
                found = true;
            }
        return found;
    }
}
