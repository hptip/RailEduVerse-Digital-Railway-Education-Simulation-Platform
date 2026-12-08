using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Chụp ảnh giao diện (kể cả UI Screen Space Overlay) của các scene trong Play Mode để rà soát UI/UX trước – sau.
/// Kích hoạt: tạo file Temp/UttUiShots.request, mỗi dòng: TênScene|tên_ảnh. Ảnh: Logs/ui_tên_ảnh.png. Tiến trình: Logs/UttUiShots.txt.
/// Trạng thái giữ qua lần nạp lại domain khi vào Play Mode (SessionState).
/// </summary>
[InitializeOnLoad]
static class UttUiShots
{
    const string Request = "Temp/UttUiShots.request";
    const string Status = "Logs/UttUiShots.txt";
    const string KQ = "UttUiShots.queue", KI = "UttUiShots.index", KT = "UttUiShots.at", KS = "UttUiShots.stage";

    static UttUiShots() => EditorApplication.update += Tick;

    static string[] Queue => SessionState.GetString(KQ, "").Split('\n');
    static int Index { get => SessionState.GetInt(KI, -1); set => SessionState.SetInt(KI, value); }
    static float At { get => SessionState.GetFloat(KT, 0f); set => SessionState.SetFloat(KT, value); }
    static int Stage { get => SessionState.GetInt(KS, 0); set => SessionState.SetInt(KS, value); } // 0 rảnh, 1 chờ chụp, 2 chờ ghi, 3 chờ thoát

    static void Tick()
    {
        if (EditorApplication.isCompiling) return;
        if (Stage == 0)
        {
            if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetString(KQ, File.ReadAllText(Request).Replace("\r", "").Trim());
            File.Delete(Request);
            File.WriteAllText(Status, "BẮT ĐẦU\n");
            Index = -1; Next();
            return;
        }
        float now = (float)EditorApplication.timeSinceStartup;
        // trường thứ 5: phím bấm trước khi chụp (mở bảng), qua bàn phím ảo của UttVrRig
        if (Stage == 1 && EditorApplication.isPlaying && now >= At - 3f && !SessionState.GetBool("UttUiShots.keyDone", false))
        {
            SessionState.SetBool("UttUiShots.keyDone", true);
            string k = SessionState.GetString("UttUiShots.key", "");
            if (k == "Panel") UttActionPanel.Toggle();
            else if (k.Length > 0 && System.Enum.TryParse<UnityEngine.InputSystem.Key>(k, true, out var key)) UttKeyPulse.Press(key);
        }
        if (Stage == 1 && EditorApplication.isPlaying && now >= At)
        {
            string tag = Tag(Queue[Index]);
            ScreenCapture.CaptureScreenshot(Path.Combine("Logs", "ui_" + tag + ".png"));
            File.AppendAllText(Status, $"chụp {tag}\n");
            Stage = 2; At = now + 1.5f;
        }
        else if (Stage == 2 && now >= At)
        {
            Stage = 3;
            EditorApplication.isPlaying = false;
        }
        else if (Stage == 3 && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Next();
        }
        else if (Stage == 1 && !EditorApplication.isPlayingOrWillChangePlaymode && now > At + 60f)
        {
            File.AppendAllText(Status, "không vào được Play Mode, bỏ qua\n"); Next();
        }
    }

    static string Tag(string line) { var p = line.Split('|'); return p.Length > 1 ? p[1].Trim() : p[0].Trim(); }

    static void Next()
    {
        var q = Queue;
        int i = Index + 1;
        while (i < q.Length && string.IsNullOrWhiteSpace(q[i])) i++;
        Index = i;
        if (i >= q.Length) { File.AppendAllText(Status, "XONG\n"); Stage = 0; SessionState.SetBool("UttUiShots.autologin", false); SessionState.SetBool("UttUiShots.web", false); SessionState.SetBool("UttUiShots.vr", false); return; }
        string scene = q[i].Split('|')[0].Trim();
        var parts = q[i].Split('|');
        // trường thứ 3 (student / teacher): tự đăng nhập offline với vai trò đó trước khi vào scene
        SessionState.SetBool("UttUiShots.autologin", parts.Length > 2);
        SessionState.SetString("UttUiShots.role", parts.Length > 2 ? parts[2].Trim() : "student");
        // trường thứ 4 = web: xem trước giao diện bản Web trong Editor
        SessionState.SetBool("UttUiShots.web", parts.Length > 3 && parts[3].Trim() == "web");
        SessionState.SetBool("UttUiShots.vr", parts.Length > 3 && parts[3].Trim() == "vr");
        SessionState.SetString("UttUiShots.key", parts.Length > 4 ? parts[4].Trim() : "");
        SessionState.SetBool("UttUiShots.keyDone", false);
        string path = $"Assets/ProjectLopHoc/Scenes/{scene}.unity";
        if (!File.Exists(path)) { File.AppendAllText(Status, "thiếu " + path + "\n"); Next(); return; }
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        Stage = 1;
        At = (float)EditorApplication.timeSinceStartup + 10f; // chờ scene và UI dựng xong
        EditorApplication.isPlaying = true;
    }
}
