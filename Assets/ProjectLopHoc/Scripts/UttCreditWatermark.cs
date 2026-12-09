using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A single credit overlay shared by all runtime scenes, including additive loads.</summary>
public sealed class UttCreditWatermark : MonoBehaviour
{
    const string Credit = "Phần mềm phát triển bởi\nTrung tâm công nghệ BIM&AI, Viện CNĐS & GTVT";
    static readonly Vector2 BadgeSize = new Vector2(410f, 52f);
    Canvas canvas;
    RectTransform badge;
    Camera view;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var root = new GameObject("UTT Credit Watermark", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(UttCreditWatermark));
        DontDestroyOnLoad(root);
    }

    void Awake()
    {
        canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;

        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = .5f;

        var background = new GameObject("Credit badge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        badge = background.rectTransform;
        badge.SetParent(transform, false);
        background.sprite = UttGlass.Round14;
        background.type = Image.Type.Sliced;
        background.color = new Color(.06f, .09f, .15f, .76f);
        background.raycastTarget = false;
        badge.sizeDelta = BadgeSize;
        PlaceScreenBadge();

        var text = new GameObject("Credit text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(badge, false);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(12f, 4f);
        text.rectTransform.offsetMax = new Vector2(-12f, -4f);
        text.font = UttGlass.Font;
        text.text = Credit;
        text.fontSize = 17f;
        text.alignment = TextAlignmentOptions.Center;
        text.richText = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
    }

    void OnEnable() => Application.onBeforeRender += FollowView;
    void OnDisable() => Application.onBeforeRender -= FollowView;

    void LateUpdate()
    {
        bool vr = UttVrRig.Active;
        if (!vr) view = null;
        else if (view == null || !view.isActiveAndEnabled)
        {
            var main = Camera.main;
            view = main != null && (main.stereoEnabled || !UnityEngine.XR.XRSettings.isDeviceActive)
                ? main : FindFirstObjectByType<XROrigin>()?.Camera;
        }

        bool world = view != null && view.isActiveAndEnabled;
        var mode = world ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
        if (canvas.renderMode != mode)
        {
            canvas.renderMode = mode;
            var rect = (RectTransform)transform;
            if (world)
            {
                rect.sizeDelta = BadgeSize;
                rect.localScale = Vector3.one * .00105f;
                badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(.5f, .5f);
                badge.anchoredPosition = Vector2.zero;
            }
            else
            {
                rect.localScale = Vector3.one;
                PlaceScreenBadge();
            }
        }
        if (canvas.worldCamera != view) canvas.worldCamera = view;
        FollowView();
    }

    void PlaceScreenBadge()
    {
        badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 0f);
        badge.anchoredPosition = new Vector2(-18f, 16f);
    }

    void FollowView()
    {
        if (view == null || canvas.renderMode != RenderMode.WorldSpace) return;
        var head = view.transform;
        transform.SetPositionAndRotation(head.TransformPoint(new Vector3(.40f, -.38f, 1.45f)), head.rotation);
    }
}
