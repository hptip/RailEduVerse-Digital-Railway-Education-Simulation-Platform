using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UttVr.BridgePilot;

public sealed partial class RailwayBimController
{
    internal const string UnifiedPreviewDatabaseName = "QuanLyVongDoiTaiSan.UnifiedPreview.db";
    internal UttUnifiedBimStore Unified { get; private set; }
    internal Aim2CandidateRepository Aim2Candidate { get; private set; }
    internal UttBimAsset Registered(string id) => id != null && Unified != null &&
        Unified.ByViewerKey.TryGetValue(id, out var asset) ? asset : null;

    void InitializeUnifiedPreview()
    {
        InitializeAim2Candidate();
        string path;
#if UNITY_EDITOR
        var fixture = UnityEditor.SessionState.GetString("UTTVR.Bim.UnifiedPreviewDatabase", "");
        if (string.IsNullOrEmpty(fixture)) return;
        path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Temp", Path.GetFileName(fixture));
#elif UNITY_WEBGL
        if (!Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var url) ||
            !url.Query.TrimStart('?').Split('&').Contains("bimUnified=preview", StringComparer.Ordinal)) return;
        path = Path.Combine(Application.persistentDataPath,UnifiedPreviewDatabaseName);
#else
        return;
#endif
#if UNITY_EDITOR || UNITY_WEBGL
        Unified = new UttUnifiedBimStore(path);
        if (zoneViewer?.productionLoader != null)
            zoneViewer.productionLoader.ResolveBusinessAsset = Registered;
#endif
    }

    internal void BindUnifiedZone(string id, GameObject instance)
    {
        if (Unified == null || instance == null) return;
        var adapter = instance.GetComponentInChildren<BridgeBimAdapter>(true);
        if (adapter != null && adapter.catalog != null)
        {
            var legacy = adapter.catalog.entries.Where(e => e.IsElement).ToDictionary(e => e.globalId, e => e.assetId, StringComparer.Ordinal);
            foreach (var identity in instance.GetComponentsInChildren<BridgeBimIdentity>(true))
                if (legacy.TryGetValue(identity.GlobalId, out var legacyId))
                    identity.BindBusinessIdentity(Registered(legacyId));
        }
        string station = id == "Zone_010" ? "Start" : id == "Zone_026" ? "End" : null;
        if (station == null) return;
        var building = instance.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(t => t.name == "Station_" + station + "_TrainRide");
        var asset = Registered("station:" + station);
        if (building != null && asset != null) building.name = asset.AssetId;
    }
}
