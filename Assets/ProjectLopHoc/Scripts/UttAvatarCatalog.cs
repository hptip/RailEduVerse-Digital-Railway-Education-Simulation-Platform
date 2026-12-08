using UnityEngine;

/// <summary>
/// Danh sách model nhân vật người chơi chọn được (bản Web, menu E → Cài đặt → Nhân vật).
///  0 = model mặc định gán trong prefab người chơi (GV), các model còn lại nằm trong Resources/Avatars.
/// Lựa chọn lưu theo từng tài khoản và được gửi qua mạng (FirstPersonController.NetAvatar)
/// để người khác thấy đúng model mình chọn. Tất cả dùng chung Animator Controller GV_Animator (Humanoid).
/// </summary>
public static class UttAvatarCatalog
{
    public static readonly string[] Names = { "Mặc định", "Chisa", "Master Chief" };
    static readonly string[] ResourcePaths = { null, "Avatars/Chisa/Chisa", "Avatars/MasterChief/Master Chief" };

    public static int Count => Names.Length;

    const string PrefKey = "utt.web.avatar.";
    static readonly GameObject[] Cache = new GameObject[3];
    static readonly bool[] Missing = new bool[3];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        for (int i = 0; i < Cache.Length; i++) { Cache[i] = null; Missing[i] = false; }
        _cachedKey = null;
    }

    public static int Clamp(int index) => index < 0 || index >= Count ? 0 : index;

    static string Key => PrefKey + (string.IsNullOrEmpty(UttSession.Username) ? "guest" : UttSession.Username);

    static string _cachedKey;
    static int _cachedValue;

    /// <summary>Model đang chọn của tài khoản đăng nhập trên máy này (đọc mỗi khung hình nên có bộ nhớ đệm).</summary>
    public static int Selected
    {
        get
        {
            string key = Key;
            if (key != _cachedKey)
            {
                _cachedKey = key;
                _cachedValue = Clamp(PlayerPrefs.GetInt(key, 0));
            }
            return _cachedValue;
        }
        set
        {
            string key = Key;
            _cachedKey = key;
            _cachedValue = Clamp(value);
            PlayerPrefs.SetInt(key, _cachedValue);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Prefab của model số index; không tải được thì trả về model mặc định.</summary>
    public static GameObject Prefab(int index, GameObject fallback)
    {
        index = Clamp(index);
        if (index == 0 || ResourcePaths[index] == null) return fallback;
        if (Cache[index] == null && !Missing[index])
        {
            Cache[index] = Resources.Load<GameObject>(ResourcePaths[index]);
            if (Cache[index] == null)
            {
                Missing[index] = true;
                Debug.LogWarning($"[UttAvatarCatalog] Không tải được model '{ResourcePaths[index]}', dùng model mặc định.");
            }
        }
        return Cache[index] != null ? Cache[index] : fallback;
    }
}
