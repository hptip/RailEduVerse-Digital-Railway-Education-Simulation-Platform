using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLopHoc.Features.Authentication.Views
{
    /// <summary>
    /// Đồng bộ màn hình Đăng nhập với bộ giao diện Liquid Glass (UttGlass) dùng chung toàn dự án, không dựng lại scene:
    /// khung kính mờ thay khung đen, ô nhập dạng viên thuốc, nút Đăng nhập màu cam chính, font tiếng Việt chung.
    /// Vai trò và chuyên ngành thành lựa chọn MỘT (trước đây tích được nhiều ô cùng lúc trên kính VR / Editor).
    /// Thêm gợi ý đăng nhập kính VR bằng mã 6 số.
    /// </summary>
    static class UttLoginStyle
    {
        public static void Apply(LoginView v)
        {
            if (v == null || v.loginButton == null) return;

            // 1. Khung: ảnh nền tối gần nhất bao quanh form
            for (var t = v.loginButton.transform.parent; t != null; t = t.parent)
            {
                var img = t.GetComponent<Image>();
                if (img == null) continue;
                var c = img.color;
                if (c.a > 0.5f && c.r + c.g + c.b < 0.45f && img.sprite == null || c.a > 0.5f && c.r + c.g + c.b < 0.2f)
                {
                    // kính mờ màu xanh UTT, giữ nguyên kích thước khung cũ (sprite viền của UttGlass.Panel làm khung hẹp lại)
                    img.sprite = null;
                    img.color = new Color(0.10f, 0.13f, 0.34f, 0.90f);
                    var outline = img.GetComponent<Outline>() ?? img.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(1f, 1f, 1f, 0.25f); outline.effectDistance = new Vector2(2f, -2f);
                    var rt = (RectTransform)img.transform;
                    var pad = new Vector2(70f, 0f); // ô "Quản trị viên" thêm sau nằm sát mép phải: nới khung sang phải
                    rt.sizeDelta += pad; rt.anchoredPosition += new Vector2(pad.x * (1f - rt.pivot.x) * 0.5f, 0f);
                    foreach (Transform ch in rt) if (ch is RectTransform crt) crt.anchoredPosition -= new Vector2(pad.x * 0.5f * (crt.anchorMin.x + crt.anchorMax.x == 1f ? 1f : 0f), 0f);
                    break;
                }
                if (t.GetComponent<Canvas>() != null) break;
            }

            // 2. Chữ: font chung, màu trắng (trừ chữ trong nút cam do UttGlass đặt)
            foreach (var tmp in v.GetComponentsInChildren<TMP_Text>(true))
            {
                if (UttGlass.Font != null) tmp.font = UttGlass.Font;
                if (tmp.GetComponentInParent<TMP_InputField>() == null) tmp.color = Color.white;
            }
            foreach (var txt in v.GetComponentsInChildren<Text>(true)) txt.color = Color.white;

            // 3. Ô nhập
            foreach (var f in new[] { v.nameInputField, v.passwordInputField })
            {
                if (f == null) continue;
                var img = f.GetComponent<Image>();
                if (img != null) { img.sprite = UttGlass.Pill; img.type = Image.Type.Sliced; img.color = new Color(1f, 1f, 1f, 0.14f); }
                if (f.textComponent != null) f.textComponent.color = Color.white;
                if (f.placeholder is TMP_Text ph) ph.color = new Color(1f, 1f, 1f, 0.45f);
                f.caretColor = Color.white; f.customCaretColor = true;
                f.selectionColor = new Color(1f, 0.6f, 0.15f, 0.45f);
            }

            // 4. Nút chính
            UttGlass.PrimaryButton(v.loginButton);

            // 5. Chọn một: vai trò, chuyên ngành
            OneOf(v.studentToggle, v.lecturerToggle, v.adminToggle);
            OneOf(v.toggleDuongSatTDC, v.toggleQuanLyDieuHanh, v.toggleCongNghePhuongTien, v.toggleXayDungQuanLy);
            foreach (var tg in v.GetComponentsInChildren<Toggle>(true))
            {
                var bg = tg.targetGraphic as Image;
                if (bg != null) { bg.color = new Color(1f, 1f, 1f, 0.22f); }
                if (tg.graphic != null) tg.graphic.color = new Color32(0xFF, 0xB3, 0x47, 0xFF);
            }

        }

        static void OneOf(params Toggle[] toggles)
        {
            Toggle first = null; ToggleGroup group = null;
            foreach (var t in toggles)
            {
                if (t == null) continue;
                if (group == null)
                {
                    group = t.group != null ? t.group : t.transform.parent.GetComponent<ToggleGroup>();
                    if (group == null) group = t.transform.parent.gameObject.AddComponent<ToggleGroup>();
                    group.allowSwitchOff = false;
                }
                if (first == null) first = t;
                t.group = group;
            }
            if (group == null) return;
            Toggle on = null;
            foreach (var t in toggles) if (t != null && t.isOn) { if (on == null) on = t; else t.SetIsOnWithoutNotify(false); }
            if (on == null && first != null) first.SetIsOnWithoutNotify(true);
            group.EnsureValidState();
        }
    }
}
