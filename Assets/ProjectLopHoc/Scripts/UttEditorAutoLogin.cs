#if UNITY_EDITOR
using UnityEngine;

/// <summary>
/// Chỉ trong Editor: khi công cụ chụp ảnh UI (UttUiShots) yêu cầu, tự đăng nhập offline trước khi nạp scene
/// để các bảng trong game hiện đủ như người dùng thật. Không có trong bản build.
/// </summary>
static class UttEditorAutoLogin
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Go()
    {
        if (!UnityEditor.SessionState.GetBool("UttUiShots.autologin", false)) return;
        string role = UnityEditor.SessionState.GetString("UttUiShots.role", "student");
        bool teacher = role == "teacher";
        UttSession.Set(teacher ? 2 : 1, teacher ? "gv01" : "sv01", teacher ? "Giảng viên Thử" : "Sinh viên Thử", role, "", true);
    }
}
#endif
