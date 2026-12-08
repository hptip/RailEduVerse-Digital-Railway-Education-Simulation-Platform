using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Tối ưu scene có model rất chi tiết (Showroom, Yên Tử) mà KHÔNG giảm độ chi tiết khi nhìn gần:
/// - Chi tiết nhỏ (ốc vít, tay nắm, chi tiết cabin…) chỉ vẽ khi camera ở đủ gần (theo kích thước vật: vật càng nhỏ, khoảng hiện càng ngắn).
/// - Tắt bóng đổ của chi tiết nhỏ (mỗi vật đổ bóng phải vẽ thêm một lần; bóng của vật nhỏ gần như không thấy).
/// (Không đổi vật liệu lúc chạy: trong Editor thay đổi đó bị ghi vào file .mat; URP đã tự gộp lệnh vẽ bằng SRP Batcher.)
/// Kiểm tra rải đều qua nhiều khung hình (không tốn CPU đột biến). Mức đồ hoạ Thấp ẩn sớm hơn, Cao ẩn muộn hơn.
/// </summary>
public sealed class UttDetailCuller : MonoBehaviour
{
    static readonly string[] Scenes = { "Showroom", "YenTuHaLongXanh", "YenTuHaLongXanh_SaBan" };
    const float SmallSize = 0.6f;     // vật có đường chéo khung bao < 0,6 m là "chi tiết nhỏ"
    const float DistPerMetre = 40f;   // khoảng hiện = kích thước × 40 (vật 0,1 m hiện trong 4 m; 0,5 m trong 20 m)
    const float MinDist = 3f;

    struct Item { public Renderer r; public Transform t; public Vector3 lc; public float d2; }
    readonly List<Item> _items = new List<Item>();
    int _cursor;
    public static string Report = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) Attach(s); };
        Attach(SceneManager.GetActiveScene());
    }

    static void Attach(Scene s)
    {
        if (System.Array.IndexOf(Scenes, s.name) < 0) return;
        var go = new GameObject("UttDetailCuller");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<UttDetailCuller>();
    }

    void Start()
    {
        float scale = new[] { 0.6f, 1f, 1.5f }[(int)UttRenderProfile.Current];
        int small = 0, shadowsOff = 0;
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r == null || !r.enabled || r.GetComponentInParent<Canvas>() != null) continue;
            float size = r.bounds.size.magnitude;
            if (size >= SmallSize || size <= 0f) continue;
            if (r.shadowCastingMode != ShadowCastingMode.Off) { r.shadowCastingMode = ShadowCastingMode.Off; shadowsOff++; }
            float d = Mathf.Max(MinDist, size * DistPerMetre) * scale;
            _items.Add(new Item { r = r, t = r.transform, lc = r.localBounds.center, d2 = d * d });
            small++;
        }
        Report = $"{SceneManager.GetActiveScene().name}: {small} chi tiết nhỏ ẩn theo khoảng cách, tắt bóng {shadowsOff}";
        Debug.Log("[UttDetailCuller] " + Report);
    }

    void Update()
    {
        if (_items.Count == 0) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 p = cam.transform.position;
        int n = Mathf.Min(_items.Count, 400); // mỗi khung kiểm tra 400 vật – rải đều
        for (int k = 0; k < n; k++)
        {
            if (_cursor >= _items.Count) _cursor = 0;
            var it = _items[_cursor++];
            if (it.r == null) continue;
            // tâm theo transform (đúng cả với vật trên tàu đang chạy, kể cả khi renderer đang tắt)
            Vector3 c = it.t.TransformPoint(it.lc);
            bool show = (c - p).sqrMagnitude <= it.d2;
            if (it.r.enabled != show) it.r.enabled = show;
        }
    }
}
