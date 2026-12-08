using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Thiết lập rendering và hiệu năng theo nền tảng, dùng chung mọi scene. 3 mức đồ hoạ: Thấp / Trung bình / Cao
/// (mặc định: Quest = Trung bình, Web = Cao trên máy mạnh). Lưu lựa chọn của người dùng (PlayerPrefs).
/// - Quest (OpenXR): foveated rendering cố định, độ phân giải mắt theo mức, MSAA 4×, tắt HDR và hậu kỳ, giảm khoảng cách bóng đổ,
///   bias LOD thấp hơn, không giới hạn khung hình theo Application.targetFrameRate (kính tự đồng bộ).
/// - Web: render scale theo mức và độ phân giải màn hình, MSAA 2×, bóng đổ vừa phải.
/// Chỉ đổi BẢN SAO của URP Asset lúc chạy (không ghi đè asset trong project khi chạy Editor).
/// Đổi mức: menu nổi VR (nút ☰) hoặc phím F9 trên Web.
/// </summary>
public static class UttRenderProfile
{
    public enum Level { Thap, TrungBinh, Cao }
    const string Pref = "utt.render.level";
    static readonly string[] Names = { "Thấp", "Trung bình", "Cao" };
    static UniversalRenderPipelineAsset _runtime;
    static bool _hooked;

    public static Level Current { get; private set; } = Level.Cao;
    public static string LevelName => Names[(int)Current];
    static bool Vr => !UttWebPresentation.Active && (XRSettings.isDeviceActive || Application.platform == RuntimePlatform.Android);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        int def = Vr ? (int)Level.TrungBinh : SystemInfo.graphicsMemorySize >= 3000 ? (int)Level.Cao : (int)Level.TrungBinh;
        Current = (Level)Mathf.Clamp(PlayerPrefs.GetInt(Pref, def), 0, 2);
        if (!_hooked) { SceneManager.sceneLoaded += (_, __) => Apply(); _hooked = true; }
        Apply();
        if (!Vr) new GameObject("UttRenderHotkey").AddComponent<Hotkey>();
    }

    public static void Cycle()
    {
        Current = (Level)(((int)Current + 2) % 3); // Cao → Trung bình → Thấp → Cao
        PlayerPrefs.SetInt(Pref, (int)Current); PlayerPrefs.Save();
        Apply();
        UttChat.Notice("Chất lượng đồ hoạ: " + LevelName);
    }

    static UniversalRenderPipelineAsset Asset()
    {
        var src = (GraphicsSettings.currentRenderPipeline ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
        if (src == null) return null;
        if (Application.isEditor) return null; // không chỉnh asset gốc trong Editor
        if (_runtime == null)
        {
            _runtime = Object.Instantiate(src);
            _runtime.name = src.name + " (runtime)";
            QualitySettings.renderPipeline = _runtime;
        }
        return _runtime;
    }

    public static void Apply()
    {
        int lv = (int)Current;
        var urp = Asset();
        string scene = SceneManager.GetActiveScene().name;
        bool heavy = scene == "YenTuHaLongXanh" || scene == "QuanLyVongDoiTaiSan" || scene == "Showroom";
        if (Vr)
        {
            XRSettings.eyeTextureResolutionScale = new[] { 0.8f, 1.0f, 1.15f }[lv] * (heavy ? 0.95f : 1f);
            var displays = new System.Collections.Generic.List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            foreach (var d in displays) d.foveatedRenderingLevel = new[] { 1f, 0.75f, 0.5f }[lv];
            QualitySettings.lodBias = new[] { 0.6f, 0.8f, 1.0f }[lv];
            QualitySettings.shadowDistance = new[] { 0f, 20f, 35f }[lv];
            if (urp != null)
            {
                urp.renderScale = 1f;
                urp.msaaSampleCount = lv == 0 ? 2 : 4;
                urp.supportsHDR = false;
                urp.shadowDistance = QualitySettings.shadowDistance;
            }
            Application.targetFrameRate = -1;
            foreach (var cam in Camera.allCameras)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data == null) continue;
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None; // dùng MSAA
            }
        }
        else
        {
            float big = Screen.width * Screen.height > 2560 * 1440 ? 0.85f : 1f;
            QualitySettings.lodBias = new[] { 0.7f, 1.0f, 1.3f }[lv];
            QualitySettings.shadowDistance = new[] { 25f, 50f, 80f }[lv];
            if (urp != null)
            {
                urp.renderScale = new[] { 0.7f, 0.85f, 1f }[lv] * big;
                urp.msaaSampleCount = lv == 2 ? 2 : 1;
                urp.shadowDistance = QualitySettings.shadowDistance;
            }
            foreach (var cam in Camera.allCameras)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null && lv == 0) data.renderPostProcessing = false;
            }
        }
    }

    sealed class Hotkey : MonoBehaviour
    {
        void Awake() => DontDestroyOnLoad(gameObject);
#if ENABLE_INPUT_SYSTEM
        void Update() { if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame) Cycle(); }
#endif
    }
}
