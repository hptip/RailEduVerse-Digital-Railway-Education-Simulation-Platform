using System;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Đóng băng các font TextMeshPro dùng chung thành atlas TĨNH (Static) có sẵn đủ bộ chữ tiếng Việt.
/// Lý do: font Dynamic bị Unity tự ghi thêm ký tự vào file .asset mỗi khi bấm Play trên từng máy → mỗi máy một phiên bản →
/// git trộn hai phiên bản thành file hỏng (lỗi font sau khi pull). Font Static không bao giờ tự thay đổi.
/// Chạy: Tools → UTTVR → Fonts → Đóng băng font tiếng Việt (Static). Cần thêm ký tự mới: sửa Chars bên dưới rồi chạy lại, commit 1 lần.
/// </summary>
[InitializeOnLoad]
static class UttFontFreeze
{
    const string Dir = "Assets/TextMesh Pro/Resources/Fonts & Materials/";
    static readonly string[] Fonts = { "LiberationSans SDF - Fallback.asset", "Roboto Vietnamese SDF.asset", "UTT Vietnamese SDF.asset" };
    const string Request = "Temp/UttFontFreeze.request";
    const string Report = "Logs/UttFontFreeze.txt";

    static UttFontFreeze() => EditorApplication.update += Watch;

    static void Watch()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(Request);
        try { Freeze(); }
        catch (Exception e) { File.WriteAllText(Report, "LỖI: " + e); Debug.LogException(e); }
    }

    /// <summary>ASCII, Latin-1, toàn bộ chữ tiếng Việt có dấu và các ký hiệu giao diện đang dùng.</summary>
    static string Chars()
    {
        var sb = new StringBuilder();
        for (int c = 32; c < 127; c++) sb.Append((char)c);
        for (int c = 160; c < 256; c++) sb.Append((char)c);
        for (int c = 0x1EA0; c <= 0x1EF9; c++) sb.Append((char)c);              // ạ ả ấ … ỹ
        sb.Append("ĂăÂâĐđÊêÔôƠơƯưĨĩŨũ");
        sb.Append("–—‘’“”•·…→←↑↓−×÷≤≥±°²³µ₫€✓✔✘⚠▶◀►◆■□●○★");
        return new string(sb.ToString().Distinct().ToArray());
    }

    [MenuItem("Tools/UTTVR/Fonts/Đóng băng font tiếng Việt (Static)")]
    static void Freeze()
    {
        string chars = Chars();
        var log = new StringBuilder();
        foreach (var name in Fonts)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Dir + name);
            if (font == null) { log.AppendLine($"BỎ QUA (không thấy): {name}"); continue; }
            var mode = font.atlasPopulationMode;
            string missing = "";
            if (mode != AtlasPopulationMode.Static)
            {
                font.TryAddCharacters(chars, out missing);
                font.atlasPopulationMode = AtlasPopulationMode.Static;
                EditorUtility.SetDirty(font);
                foreach (var t in font.atlasTextures) if (t != null) EditorUtility.SetDirty(t);
            }
            else
            {
                missing = new string(chars.Where(c => !font.HasCharacter(c)).ToArray());
            }
            log.AppendLine($"{name}: {mode} → {font.atlasPopulationMode}, {font.characterTable.Count} ký tự, {font.atlasTextures.Length} atlas" +
                           (string.IsNullOrEmpty(missing) ? "" : $", font gốc không có: {missing}"));
        }
        AssetDatabase.SaveAssets();
        log.AppendLine("XONG");
        File.WriteAllText(Report, log.ToString());
        Debug.Log("[UttFontFreeze]\n" + log);
    }
}
