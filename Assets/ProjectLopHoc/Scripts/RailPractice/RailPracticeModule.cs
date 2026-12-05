using UnityEngine;

/// <summary>
/// Một module đường ray SKL trong scene Thực hành bảo trì (3 thanh ngang bê tông, 6 cụm liên kết).
/// Do công cụ Editor "UTT/Thực hành bảo trì/Dựng scene" tạo ra; các chi tiết có thể bị gây lỗi được liệt kê ở đây.
/// </summary>
public sealed class RailPracticeModule : MonoBehaviour
{
    [Tooltip("Số thứ tự module tính từ đầu khu vực thi công.")]
    public int index;
    [Tooltip("Vị trí (m) điểm giữa module, tính từ đầu khu vực thi công.")]
    public float station;
    [Tooltip("0 = đường phải, 1 = đường trái.")]
    public int track;
    public Transform[] clips;
    public Transform[] bolts;
    public Transform[] pads;
}
