using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 地图手势：拖动平移、滚轮 / 双指缩放（类似高德）。
/// 挂在"视口"上（带 RectMask2D），被缩放的是视口里的 Content。
/// 做法是整体缩放 Content，而不是重排标记，所以拖拽时零重排、不掉帧。
/// </summary>
public class MapView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
{
    public RectTransform Content;
    public float MinScale = 1f;
    public float MaxScale = 3.2f;

    /// <summary>缩放变化后回调（页面用来反向缩放标记，让 pin 保持原尺寸）</summary>
    public System.Action OnScaleChanged;

    float scale = 1f;
    Canvas canvas;
    float pinchPrev = -1f;

    public float Scale { get { return scale; } }

    public void Bind(RectTransform content, float min, float max)
    {
        Content = content;
        MinScale = min;
        MaxScale = max;
        canvas = GetComponentInParent<Canvas>();
        scale = 1f;
        if (Content != null) Content.anchoredPosition = Vector2.zero;
        Apply();
    }

    /// <summary>复位：回到 1 倍、居中</summary>
    public void ResetView()
    {
        scale = 1f;
        if (Content != null) Content.anchoredPosition = Vector2.zero;
        Apply();
    }

    /// <summary>把 Content 上的一点（左上角为原点、像素单位）移到视口中心</summary>
    public void Focus(Vector2 contentPoint, float zoom)
    {
        if (Content == null) return;
        scale = Mathf.Clamp(zoom, MinScale, MaxScale);
        var rt = Content.rect;
        Vector2 center = new Vector2(rt.width * 0.5f, rt.height * 0.5f);
        Vector2 d = contentPoint - center;                 // 以中心为原点（y 向下）
        Content.anchoredPosition = new Vector2(-d.x * scale, d.y * scale);
        Apply();
        ClampPosition();
    }

    public void Zoom(float factor)
    {
        SetScale(scale * factor);
    }

    void SetScale(float s)
    {
        s = Mathf.Clamp(s, MinScale, MaxScale);
        if (Mathf.Abs(s - scale) < 0.0005f) return;
        scale = s;
        Apply();
        ClampPosition();
    }

    void Apply()
    {
        if (Content != null) Content.localScale = new Vector3(scale, scale, 1f);
        if (OnScaleChanged != null) OnScaleChanged();
    }

    void ClampPosition()
    {
        if (Content == null) return;
        float w = Content.rect.width, h = Content.rect.height;
        float mx = Mathf.Max(0f, (w * scale - w) * 0.5f);
        float my = Mathf.Max(0f, (h * scale - h) * 0.5f);
        Vector2 p = Content.anchoredPosition;
        p.x = Mathf.Clamp(p.x, -mx, mx);
        p.y = Mathf.Clamp(p.y, -my, my);
        Content.anchoredPosition = p;
    }

    float Sf()
    {
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        float f = canvas != null ? canvas.scaleFactor : 1f;
        return f <= 0.001f ? 1f : f;
    }

    // ── 手势 ──────────────────────────────────────────────
    public void OnBeginDrag(PointerEventData e)
    {
        if (Input.touchCount >= 2) return;
    }

    public void OnDrag(PointerEventData e)
    {
        if (Input.touchCount >= 2) return;
        if (Content == null) return;
        Content.anchoredPosition += e.delta / Sf();
        ClampPosition();
    }

    public void OnEndDrag(PointerEventData e) { }

    public void OnScroll(PointerEventData e)
    {
        if (Mathf.Abs(e.scrollDelta.y) < 0.01f) return;
        SetScale(scale * Mathf.Pow(1.12f, e.scrollDelta.y));
    }

    void Update()
    {
        // 双指捏合
        if (Input.touchCount == 2)
        {
            Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
            float d = Vector2.Distance(a.position, b.position);
            if (pinchPrev > 0f && d > 1f)
            {
                float k = d / pinchPrev;
                if (Mathf.Abs(k - 1f) > 0.002f) SetScale(scale * k);
            }
            pinchPrev = d;
        }
        else pinchPrev = -1f;
    }
}
