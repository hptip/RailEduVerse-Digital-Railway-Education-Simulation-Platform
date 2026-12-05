using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tự cấu hình các model nhân vật chọn được trong Resources/Avatars (Chisa, Master Chief…):
///  - Rig = Humanoid để dùng chung animation Idle / Walking / Running của model GV.
///  - Không nhập animation, camera, đèn, blend shape có sẵn trong file (giảm dung lượng bản Web).
///  - Vật liệu URP Lit, tự gắn ảnh màu T_..._D.png trong thư mục Textures cạnh model.
///  - Ảnh tối đa 1024 px.
/// Thêm model mới: tạo thư mục Resources/Avatars/TenModel/ chứa file .fbx và thư mục Textures,
/// rồi khai báo trong UttAvatarCatalog.
/// </summary>
public sealed class UttAvatarImport : AssetPostprocessor
{
    const string Root = "Assets/ProjectLopHoc/Resources/Avatars/";

    static bool IsAvatarPath(string path) => path.Replace('\\', '/').StartsWith(Root);

    void OnPreprocessModel()
    {
        if (!IsAvatarPath(assetPath)) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importBlendShapes = false;
        mi.importVisibility = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        mi.isReadable = false;
        mi.meshCompression = ModelImporterMeshCompression.Medium;
    }

    void OnPreprocessTexture()
    {
        if (!IsAvatarPath(assetPath)) return;
        var ti = (TextureImporter)assetImporter;
        ti.maxTextureSize = 1024;
        ti.sRGBTexture = true;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = true;
    }

    void OnPostprocessMaterial(Material material)
    {
        if (!IsAvatarPath(assetPath) || material == null) return;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader != null) material.shader = shader;

        string texDir = Path.GetDirectoryName(assetPath).Replace('\\', '/') + "/Textures";
        string key = material.name;
        if (key.StartsWith("MI_")) key = key.Substring(3);
        else if (key.StartsWith("M_")) key = key.Substring(2);

        Texture2D baseMap = null;
        if (AssetDatabase.IsValidFolder(texDir))
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string n = Path.GetFileNameWithoutExtension(p);
                if (!n.EndsWith(key + "_D")) continue;
                context.DependsOnSourceAsset(p);
                baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                break;
            }
        }

        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", 0.25f);
        material.SetFloat("_Metallic", 0f);
        if (baseMap != null)
        {
            material.SetTexture("_BaseMap", baseMap);
            material.SetTexture("_MainTex", baseMap);
        }
        else
        {
            Debug.LogWarning($"[UttAvatarImport] Không tìm thấy ảnh màu cho vật liệu '{material.name}' trong {texDir}");
        }

        // Tóc, mái, mắt, phần trong suốt: cắt theo kênh alpha (rẻ hơn trong suốt thật trên WebGL).
        string lower = key.ToLowerInvariant();
        bool cutout = lower.Contains("alpha") || lower.Contains("hair") || lower.Contains("bangs") || lower.Contains("eye");
        if (cutout && baseMap != null)
        {
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cull", 0f); // hai mặt cho tóc
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
    }
}
