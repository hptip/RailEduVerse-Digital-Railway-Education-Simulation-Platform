using System.Linq;
using UnityEditor;

/// <summary>
/// Giữ các scene chính luôn có trong Build Settings (menu chuyển khu vực nạp scene theo tên – thiếu là không vào được).
/// Thêm lại tự động nếu bị mất sau khi merge.
/// </summary>
[InitializeOnLoad]
static class UttBuildScenesGuard
{
    static readonly string[] Required =
    {
        "Assets/ProjectLopHoc/Scenes/ThucHanhBaoTri.unity",
    };

    static UttBuildScenesGuard() => EditorApplication.delayCall += Ensure;

    static void Ensure()
    {
        var list = EditorBuildSettings.scenes.ToList();
        bool changed = false;
        foreach (var path in Required)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
            var e = list.FirstOrDefault(s => s.path == path);
            if (e == null) { list.Add(new EditorBuildSettingsScene(path, true)); changed = true; }
            else if (!e.enabled) { e.enabled = true; changed = true; }
        }
        if (changed) { EditorBuildSettings.scenes = list.ToArray(); UnityEngine.Debug.Log("[UttBuildScenesGuard] Đã thêm lại scene vào Build Settings."); }
    }
}
