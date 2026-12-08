using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TrainInfoPopupUI : MonoBehaviour
{
    public static TrainInfoPopupUI Instance;

    [Header("Giao diện Popup")]
    public GameObject popupPanel;
    public TMP_Text titleText;
    public TMP_Text detailsText;
    public Button closeButton;

    [Header("Thanh cuộn")]
    public ScrollRect scrollRect;

    private void Awake()
    {
        Instance = this;

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(ClosePopup);
        }

        ClosePopup();
        ApplyStyle();
    }

    public static bool IsOpen => Instance != null && Instance.popupPanel != null && Instance.popupPanel.activeSelf;

    /// <summary>Đồng bộ với giao diện Liquid Glass dùng chung (UttGlass): khung kính mờ, chữ trắng font tiếng Việt, nút Đóng dạng kính.</summary>
    void ApplyStyle()
    {
        if (popupPanel == null) return;
        var bg = popupPanel.GetComponent<Image>();
        if (bg != null) UttGlass.Panel(bg);
        foreach (var t in popupPanel.GetComponentsInChildren<TMP_Text>(true))
        {
            if (UttGlass.Font != null) t.font = UttGlass.Font;
            t.color = Color.white;
        }
        if (titleText != null) { titleText.fontStyle = FontStyles.Bold; titleText.color = new Color32(0xFF, 0xD5, 0x4F, 0xFF); }
        if (closeButton != null) UttGlass.GlassButton(closeButton);
        if (scrollRect != null)
        {
            var vbg = scrollRect.GetComponent<Image>();
            if (vbg != null) vbg.color = new Color(0f, 0f, 0f, 0.22f);
            if (scrollRect.verticalScrollbar != null)
            {
                var sb = scrollRect.verticalScrollbar;
                var track = sb.GetComponent<Image>(); if (track != null) track.color = new Color(1f, 1f, 1f, 0.10f);
                if (sb.handleRect != null) { var h = sb.handleRect.GetComponent<Image>(); if (h != null) h.color = new Color(1f, 1f, 1f, 0.45f); }
            }
            scrollRect.scrollSensitivity = Mathf.Max(scrollRect.scrollSensitivity, 30f); // cuộn bằng cần tay cầm / bánh xe nhanh hơn
        }
    }

    public void OpenPopup(string trainName, string specs)
    {
        if (popupPanel == null) return;

        if (titleText != null) titleText.text = trainName;
        if (detailsText != null) detailsText.text = specs;

        popupPanel.SetActive(true);

        // Mở khóa chuột để tương tác với thanh cuộn
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Reset vị trí cuộn về dòng đầu tiên
        if (scrollRect != null)
        {
            scrollRect.StopMovement();
            Canvas.ForceUpdateCanvases();
            if (scrollRect.content != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    // Esc (Web) / nút B (VR, qua bàn phím ảo dùng chung) đóng bảng thông tin – giống mọi bảng khác
    void Update()
    {
        if (popupPanel != null && popupPanel.activeSelf && UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) ClosePopup();
    }

    public void ClosePopup()
    {
        if (popupPanel != null) popupPanel.SetActive(false);

        // Khóa chuột lại để tiếp tục điều khiển góc nhìn
        Cursor.lockState = UttWebPresentation.Active ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = UttWebPresentation.Active;
    }
}
