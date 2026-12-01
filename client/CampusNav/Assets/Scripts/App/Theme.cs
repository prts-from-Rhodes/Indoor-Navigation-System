using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>江西师大官网风格配色 + 字体</summary>
public static class Theme
{
    public static readonly Color Red = new Color32(166, 27, 43, 255);      // 师大红
    public static readonly Color RedDark = new Color32(122, 16, 29, 255);
    public static readonly Color RedDeep = new Color32(92, 12, 22, 255);
    public static readonly Color RedSoft = new Color32(250, 236, 236, 255);
    public static readonly Color Gold = new Color32(198, 162, 106, 255);
    public static readonly Color Bg = new Color32(244, 245, 247, 255);
    public static readonly Color Card = new Color32(255, 255, 255, 255);
    public static readonly Color TextDark = new Color32(28, 30, 35, 255);
    public static readonly Color TextMid = new Color32(92, 97, 106, 255);
    public static readonly Color TextGray = new Color32(142, 147, 156, 255);
    public static readonly Color Line = new Color32(231, 233, 237, 255);
    public static readonly Color Green = new Color32(38, 148, 92, 255);
    public static readonly Color Amber = new Color32(219, 146, 42, 255);
    public static readonly Color Blue = new Color32(46, 106, 190, 255);

    public static Font Font;
    static bool inited;

    public static void Init()
    {
        if (inited && Font != null) return;
        inited = true;

        // 1) 工程里自带的中文字体（可选）：Assets/Resources/CampusNav/cnfont.ttf
        Font f = Resources.Load<Font>("CampusNav/cnfont");
        if (Ok(f)) { Font = f; return; }

        // 2) 安卓：直接用系统默认字族，交给系统做中文 fallback（Noto Sans CJK），
        //    比逐个试字体名稳，避免汉字变方块
        if (Application.platform == RuntimePlatform.Android)
        {
            try
            {
                Font a = UnityEngine.Font.CreateDynamicFontFromOSFont(
                    new string[] { "sans-serif", "Noto Sans CJK SC", "Noto Sans SC", "Droid Sans Fallback" }, 40);
                if (a != null) { Font = a; return; }
            }
            catch { }
        }

        // 3) 系统字体，优先挑真正含汉字的那一款
        string[] names = {
            "Microsoft YaHei", "微软雅黑", "Microsoft YaHei UI",
            "Noto Sans CJK SC", "Noto Sans SC", "Source Han Sans SC",
            "Droid Sans Fallback", "PingFang SC", "Heiti SC",
            "SimHei", "Arial Unicode MS", "sans-serif"
        };
        foreach (var n in names)
        {
            Font c = null;
            try { c = UnityEngine.Font.CreateDynamicFontFromOSFont(new string[] { n }, 40); }
            catch { c = null; }
            if (Ok(c)) { Font = c; return; }
        }

        // 3) 兜底：内置字体（安卓上一般会走系统中文字体回退）
        Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (Font == null) Font = Resources.GetBuiltinResource<Font>("Arial.ttf");
    }

    static bool Ok(Font f)
    {
        if (f == null) return false;
        try { return f.HasCharacter('\u4e2d'); } catch { return true; }
    }
}

/// <summary>极简 UI 工厂：全部代码创建，不依赖预制体</summary>
public static class Kit
{
    static readonly Dictionary<int, Sprite> roundCache = new Dictionary<int, Sprite>();
    static Sprite circle;

    // ── 圆角 / 圆形贴图 ────────────────────────────────────
    public static Sprite Round(int radius)
    {
        if (radius <= 0) return null;
        if (radius > 20) radius = 20;   // 九宫格边框不宜超过 20，否则薄控件会花
        Sprite sp;
        if (roundCache.TryGetValue(radius, out sp)) return sp;

        int size = radius * 2 + 4;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        float c = size * 0.5f, half = size * 0.5f - 1f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - c) - (half - radius), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - c) - (half - radius), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                float a = Mathf.Clamp01(0.5f - d);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        roundCache[radius] = sp;
        return sp;
    }

    public static Sprite Circle
    {
        get
        {
            if (circle != null) return circle;
            int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                    float a = Mathf.Clamp01(c - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return circle;
        }
    }

    // ── 布局 ──────────────────────────────────────────────
    public static RectTransform Node(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    /// <summary>左上角定位（y 向下为正），坐标为父节点局部像素</summary>
    public static RectTransform Set(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    /// <summary>相对父节点中心定位</summary>
    public static RectTransform SetC(RectTransform rt, float cx, float cy, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cx, cy);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    /// <summary>顶部居中定位（y 为距顶部像素，横向居中）</summary>
    public static RectTransform SetTC(RectTransform rt, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    /// <summary>底部居中定位（bottom 为距底部像素）</summary>
    public static RectTransform SetBC(RectTransform rt, float bottom, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, bottom);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    /// <summary>左右撑满、上下贴边定位</summary>
    public static RectTransform Stretch(RectTransform rt, float left, float top, float right, float bottom)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    /// <summary>相对父节点底部定位（bottom 为距底部像素）</summary>
    public static RectTransform SetB(RectTransform rt, float x, float bottom, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(x, bottom);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    public static RectTransform Fill(RectTransform rt, float l, float t, float r, float b)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
        return rt;
    }

    public static RectTransform Full(Transform parent, string name)
    {
        var rt = Node(parent, name);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    // ── 控件 ──────────────────────────────────────────────
    public static Image Img(Transform parent, Color c, float radius)
    {
        var rt = Node(parent, "Img");
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        if (radius > 0)
        {
            img.sprite = Round((int)radius);
            img.type = Image.Type.Sliced;
        }
        return img;
    }

    public static RectTransform Pnl(Transform parent, string name, Color c, float radius)
    {
        var rt = Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        if (radius > 0)
        {
            img.sprite = Round((int)radius);
            img.type = Image.Type.Sliced;
        }
        return rt;
    }

    public static Text Lbl(Transform parent, string txt, int size, Color c, TextAnchor anchor)
    {
        var rt = Node(parent, "Lbl");
        var t = rt.gameObject.AddComponent<Text>();
        t.font = Theme.Font;
        t.text = txt;
        t.fontSize = size;
        t.color = c;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.lineSpacing = 1.12f;
        t.supportRichText = true;
        t.raycastTarget = false;
        return t;
    }

    public static Text LblAt(Transform parent, string txt, int size, Color c, TextAnchor anchor,
        float x, float y, float w, float h)
    {
        var t = Lbl(parent, txt, size, c, anchor);
        Set(t.rectTransform, x, y, w, h);
        return t;
    }

    public static Button Btn(Transform parent, string label, int size, Color bg, Color fg, float radius)
    {
        var rt = Node(parent, "Btn");
        var img = rt.gameObject.AddComponent<Image>();
        img.color = bg;
        if (radius > 0)
        {
            img.sprite = Round((int)radius);
            img.type = Image.Type.Sliced;
        }
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.95f, 0.95f, 0.95f);
        cb.pressedColor = new Color(0.86f, 0.86f, 0.86f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        b.colors = cb;

        var t = Lbl(rt, label, size, fg, TextAnchor.MiddleCenter);
        Fill(t.rectTransform, 8, 0, 8, 0);
        return b;
    }

    public static Button BtnAt(Transform parent, string label, int size, Color bg, Color fg, float radius,
        float x, float y, float w, float h)
    {
        var b = Btn(parent, label, size, bg, fg, radius);
        Set(b.GetComponent<RectTransform>(), x, y, w, h);
        return b;
    }

    public static InputField Inp(Transform parent, string placeholder, bool pwd, Color bg, Color fg)
    {
        var rt = Node(parent, "Inp");
        var img = rt.gameObject.AddComponent<Image>();
        img.color = bg;
        img.sprite = Round(18);
        img.type = Image.Type.Sliced;

        var input = rt.gameObject.AddComponent<InputField>();
        input.targetGraphic = img;
        input.lineType = InputField.LineType.SingleLine;
        input.characterLimit = 40;
        if (pwd) input.contentType = InputField.ContentType.Password;

        var txt = Lbl(rt, "", 28, fg, TextAnchor.MiddleLeft);
        Fill(txt.rectTransform, 22, 2, 22, 2);
        input.textComponent = txt;
        input.text = "";

        var ph = Lbl(rt, placeholder, 28, new Color(fg.r, fg.g, fg.b, 0.38f), TextAnchor.MiddleLeft);
        Fill(ph.rectTransform, 22, 2, 22, 2);
        input.placeholder = ph;
        input.caretWidth = 2;
        input.caretColor = fg;
        return input;
    }

    /// <summary>竖向滚动列表，返回 viewport；content 已设置顶部锚点</summary>
    public static ScrollRect Scroll(Transform parent, out RectTransform content)
    {
        var rt = Node(parent, "Scroll");
        var scroll = rt.gameObject.AddComponent<ScrollRect>();
        var vp = Node(rt, "Viewport");
        Fill(vp, 0, 0, 0, 0);
        var vpImg = vp.gameObject.AddComponent<Image>();
        vpImg.color = new Color(1f, 1f, 1f, 0f);
        vp.gameObject.AddComponent<RectMask2D>();

        content = Node(vp, "Content");
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, 0f);

        scroll.viewport = vp;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.elasticity = 0.08f;
        scroll.inertia = true;
        scroll.decelerationRate = 0.12f;
        scroll.scrollSensitivity = 26f;
        return scroll;
    }

    public static void Clear(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--)
            Object.Destroy(t.GetChild(i).gameObject);
    }

    // ── 常用小部件 ────────────────────────────────────────
    /// <summary>白卡片：阴影 + 圆角</summary>
    public static RectTransform Card(Transform parent, float x, float y, float w, float h)
    {
        var shadow = Pnl(parent, "Shadow", new Color(0.09f, 0.10f, 0.12f, 0.07f), 20);
        Set(shadow, x + 2, y + 3, w, h);
        shadow.GetComponent<Image>().raycastTarget = false;
        var card = Pnl(parent, "Card", Theme.Card, 20);
        Set(card, x, y, w, h);
        return card;
    }

    public static RectTransform Pill(Transform parent, string text, Color bg, Color fg, int size)
    {
        int w = Mathf.Max(64, text.Length * (size / 2) + 36);
        var p = Pnl(parent, "Pill", bg, 999);
        p.GetComponent<RectTransform>();
        var t = Lbl(p, text, size, fg, TextAnchor.MiddleCenter);
        Fill(t.rectTransform, 10, 0, 10, 0);
        Set(p, 0, 0, w, size + 22);
        return p;
    }

    public static void HLine(Transform parent, float x, float y, float w, Color c)
    {
        var l = Img(parent, c, 0);
        Set(l.rectTransform, x, y, w, 1.5f);
    }
}
