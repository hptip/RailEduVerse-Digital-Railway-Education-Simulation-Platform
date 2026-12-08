using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Bấm lên sơ đồ khu vực thực hành: trả về tọa độ cục bộ (gốc ở góc dưới trái).</summary>
public sealed class RailPracticeMapClick : MonoBehaviour, IPointerClickHandler
{
    public Action<Vector2> onClick;

    public void OnPointerClick(PointerEventData e)
    {
        var rt = (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out Vector2 local)) return;
        // localPoint tính theo pivot; đổi về gốc góc dưới trái
        local += Vector2.Scale(rt.pivot, rt.rect.size);
        onClick?.Invoke(local);
    }
}
