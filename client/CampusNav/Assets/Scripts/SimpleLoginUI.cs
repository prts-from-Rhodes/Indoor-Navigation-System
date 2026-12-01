using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// 演示用 UI：伪登录 → 主界面 → 导航面板。全部代码生成，不需要手动拼界面。
/// 演示模式：任意账号密码（非空）即可进入。
/// </summary>
public class SimpleLoginUI : MonoBehaviour
{
    Font F;
    Transform root;

    GameObject loginPanel, hudPanel, navPanel;
    Text statusText, resultText, hintText;
    InputField userInput, passInput;
    bool logged;

    void Start()
    {
        EnsureEventSystem();
        MakeFont();
        BuildCanvas();
        BuildLogin();
        BuildHud();
        BuildNav();
        ShowLogin();
    }

    void Update()
    {
        if (logged && Input.GetKeyDown(KeyCode.Escape) && navPanel != null)
            navPanel.SetActive(false);
    }

    // ── 基础设施 ─────────────────────────────────────────
    void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    void MakeFont()
    {
        try { F = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "微软雅黑", "SimHei", "Arial" }, 24); }
        catch { F = null; }
        if (F == null) F = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (F == null) F = Resources.GetBuiltinResource<Font>("Arial.ttf");
    }

    void BuildCanvas()
    {
        var go = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;
        root = go.transform;
    }

    static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    RectTransform MakeEmpty(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    RectTransform MakePanel(Transform parent, Color color, bool full)
    {
        var go = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        var rt = go.GetComponent<RectTransform>();
        if (full)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
        return rt;
    }

    Text MakeText(Transform parent, string txt, int size, Color color, TextAnchor anchor)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = F;
        t.text = txt;
        t.fontSize = size;
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    Text AddLabel(Transform parent, string txt, int size, Color color, TextAnchor anchor, Vector2 pos, Vector2 box)
    {
        var t = MakeText(parent, txt, size, color, anchor);
        Place(t.rectTransform, pos, box);
        return t;
    }

    Button AddButton(Transform parent, string label, Vector2 pos, Vector2 size, Color bg, System.Action onClick)
    {
        var go = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = bg;
        var b = go.GetComponent<Button>();
        b.targetGraphic = img;
        Place(go.GetComponent<RectTransform>(), pos, size);

        var t = MakeText(go.transform, label, 22, Color.white, TextAnchor.MiddleCenter);
        var trt = t.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        if (onClick != null) b.onClick.AddListener(() => onClick());
        return b;
    }

    InputField AddInput(Transform parent, string ph, bool password, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(InputField));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = new Color(0.07f, 0.10f, 0.14f, 1f);
        Place(go.GetComponent<RectTransform>(), pos, size);

        var input = go.GetComponent<InputField>();
        input.targetGraphic = img;
        input.lineType = InputField.LineType.SingleLine;
        if (password) input.contentType = InputField.ContentType.Password;

        var txt = MakeText(go.transform, "", 22, Color.white, TextAnchor.MiddleLeft);
        txt.rectTransform.anchorMin = Vector2.zero;
        txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = new Vector2(16f, 4f);
        txt.rectTransform.offsetMax = new Vector2(-16f, -4f);
        input.textComponent = txt;

        var ph2 = MakeText(go.transform, ph, 22, new Color(1f, 1f, 1f, 0.32f), TextAnchor.MiddleLeft);
        ph2.rectTransform.anchorMin = Vector2.zero;
        ph2.rectTransform.anchorMax = Vector2.one;
        ph2.rectTransform.offsetMin = new Vector2(16f, 4f);
        ph2.rectTransform.offsetMax = new Vector2(-16f, -4f);
        input.placeholder = ph2;

        return input;
    }

    // ── 登录页 ───────────────────────────────────────────
    void BuildLogin()
    {
        var bg = MakePanel(root, new Color(0.04f, 0.07f, 0.11f, 0.94f), true);
        loginPanel = bg.gameObject;

        var card = MakePanel(loginPanel.transform, new Color(0.12f, 0.16f, 0.22f, 0.99f), false);
        Place(card, Vector2.zero, new Vector2(500f, 440f));

        AddLabel(card, "CampusNav 室内导航", 34, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0f, 158f), new Vector2(440f, 48f));
        AddLabel(card, "江西师范大学 · 双理楼 4F / 5F", 18, new Color(0.65f, 0.75f, 0.88f), TextAnchor.MiddleCenter,
            new Vector2(0f, 118f), new Vector2(440f, 30f));

        userInput = AddInput(card, "账号", false, new Vector2(0f, 52f), new Vector2(380f, 56f));
        passInput = AddInput(card, "密码", true, new Vector2(0f, -16f), new Vector2(380f, 56f));

        AddButton(card, "登 录", new Vector2(0f, -96f), new Vector2(380f, 58f),
            new Color(0.16f, 0.50f, 0.92f), OnLogin);

        hintText = AddLabel(card, "演示模式：任意账号密码均可进入", 16, new Color(0.55f, 0.62f, 0.70f), TextAnchor.MiddleCenter,
            new Vector2(0f, -168f), new Vector2(440f, 28f));
    }

    void OnLogin()
    {
        string u = userInput != null ? userInput.text.Trim() : "";
        string p = passInput != null ? passInput.text : "";
        if (u.Length == 0 || p.Length == 0)
        {
            if (hintText != null)
                hintText.text = "账号和密码都要填（演示模式，随便填）";
            return;
        }
        logged = true;
        ShowHud();
        if (CorridorNav.I != null) CorridorNav.I.GoCampus();
        RefreshStatus("校园全景");
    }

    void ShowLogin()
    {
        logged = false;
        if (loginPanel != null) loginPanel.SetActive(true);
        if (hudPanel != null) hudPanel.SetActive(false);
        if (navPanel != null) navPanel.SetActive(false);
    }

    void ShowHud()
    {
        if (loginPanel != null) loginPanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(true);
    }

    // ── 主界面 ───────────────────────────────────────────
    void BuildHud()
    {
        var root_rt = MakeEmpty(root, "HUD");
        root_rt.anchorMin = Vector2.zero;
        root_rt.anchorMax = Vector2.one;
        root_rt.offsetMin = Vector2.zero;
        root_rt.offsetMax = Vector2.zero;
        hudPanel = root_rt.gameObject;

        // 左上状态
        var statusHolder = MakeEmpty(hudPanel.transform, "StatusBar");
        statusHolder.anchorMin = new Vector2(0f, 1f);
        statusHolder.anchorMax = new Vector2(0f, 1f);
        statusHolder.pivot = new Vector2(0f, 1f);
        statusHolder.anchoredPosition = new Vector2(32f, -26f);
        statusHolder.sizeDelta = new Vector2(760f, 34f);

        var bg = MakePanel(statusHolder, new Color(0.05f, 0.09f, 0.14f, 0.72f), false);
        bg.anchorMin = Vector2.zero;
        bg.anchorMax = Vector2.one;
        bg.offsetMin = Vector2.zero;
        bg.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().raycastTarget = false;

        statusText = AddLabel(statusHolder, "CampusNav · 校园全景", 20, new Color(0.88f, 0.94f, 1f), TextAnchor.MiddleLeft,
            Vector2.zero, new Vector2(740f, 34f));
        statusText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        statusText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        statusText.rectTransform.anchoredPosition = new Vector2(18f, 0f);
        statusText.rectTransform.sizeDelta = new Vector2(-36f, 30f);

        // 底部按钮栏
        var bar = MakeEmpty(hudPanel.transform, "BottomBar");
        bar.anchorMin = new Vector2(0.5f, 0f);
        bar.anchorMax = new Vector2(0.5f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.anchoredPosition = new Vector2(0f, 30f);
        bar.sizeDelta = new Vector2(860f, 64f);

        AddButton(bar, "校园全景", new Vector2(-300f, 0f), new Vector2(190f, 60f),
            new Color(0.13f, 0.17f, 0.24f), () =>
            {
                if (CorridorNav.I != null) CorridorNav.I.GoCampus();
                RefreshStatus("校园全景");
            });
        AddButton(bar, "双理楼 4F", new Vector2(-100f, 0f), new Vector2(190f, 60f),
            new Color(0.13f, 0.17f, 0.24f), () =>
            {
                if (CorridorNav.I != null) CorridorNav.I.GoFloor(4);
                RefreshStatus("双理楼 4F 走廊");
            });
        AddButton(bar, "双理楼 5F", new Vector2(100f, 0f), new Vector2(190f, 60f),
            new Color(0.13f, 0.17f, 0.24f), () =>
            {
                if (CorridorNav.I != null) CorridorNav.I.GoFloor(5);
                RefreshStatus("双理楼 5F 走廊");
            });
        AddButton(bar, "开 始 导 航", new Vector2(300f, 0f), new Vector2(190f, 60f),
            new Color(0.16f, 0.50f, 0.92f), () =>
            {
                if (navPanel != null) navPanel.SetActive(!navPanel.activeSelf);
            });

        // 左下操作提示
        var tip = MakeText(hudPanel.transform, "右键拖动环视　WASD 平移　QE 升降　Shift 加速　滚轮调速", 16,
            new Color(0.72f, 0.80f, 0.90f), TextAnchor.LowerLeft);
        var tipRt = tip.rectTransform;
        tipRt.anchorMin = new Vector2(0f, 0f);
        tipRt.anchorMax = new Vector2(0f, 0f);
        tipRt.pivot = new Vector2(0f, 0f);
        tipRt.anchoredPosition = new Vector2(32f, 24f);
        tipRt.sizeDelta = new Vector2(780f, 28f);
    }

    void RefreshStatus(string scene)
    {
        if (statusText != null)
            statusText.text = "CampusNav · " + scene + "　|　信标 7 台（4F×3 / 5F×4）";
        if (resultText != null) resultText.text = "";
        if (CorridorNav.I != null) CorridorNav.I.ClearPath();
    }

    // ── 导航面板 ─────────────────────────────────────────
    void BuildNav()
    {
        var holder = MakeEmpty(root, "NavPanel");
        holder.anchorMin = new Vector2(1f, 0.5f);
        holder.anchorMax = new Vector2(1f, 0.5f);
        holder.pivot = new Vector2(1f, 0.5f);
        holder.anchoredPosition = new Vector2(-36f, 30f);
        holder.sizeDelta = new Vector2(420f, 560f);
        navPanel = holder.gameObject;

        var bg = MakePanel(holder, new Color(0.09f, 0.13f, 0.19f, 0.96f), false);
        bg.anchorMin = Vector2.zero;
        bg.anchorMax = Vector2.one;
        bg.offsetMin = Vector2.zero;
        bg.offsetMax = Vector2.zero;

        AddLabel(holder, "选择目的地", 26, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 232f), new Vector2(380f, 40f));
        AddLabel(holder, "起点固定为楼梯口", 16, new Color(0.6f, 0.68f, 0.78f), TextAnchor.MiddleCenter, new Vector2(0f, 200f), new Vector2(380f, 26f));

        AddLabel(holder, "— 4F —", 20, new Color(0.55f, 0.72f, 0.95f), TextAnchor.MiddleCenter, new Vector2(0f, 158f), new Vector2(380f, 28f));
        AddButton(holder, "去 404 教室", new Vector2(0f, 108f), new Vector2(360f, 56f),
            new Color(0.15f, 0.35f, 0.58f), () => DoNav(4, 20f, "404 教室"));
        AddButton(holder, "去走廊东端", new Vector2(0f, 44f), new Vector2(360f, 56f),
            new Color(0.15f, 0.35f, 0.58f), () => DoNav(4, 87f, "走廊东端"));

        AddLabel(holder, "— 5F —", 20, new Color(0.55f, 0.95f, 0.72f), TextAnchor.MiddleCenter, new Vector2(0f, -6f), new Vector2(380f, 28f));
        AddButton(holder, "去 504 教室", new Vector2(0f, -56f), new Vector2(360f, 56f),
            new Color(0.13f, 0.42f, 0.32f), () => DoNav(5, 20f, "504 教室"));
        AddButton(holder, "去走廊东端", new Vector2(0f, -120f), new Vector2(360f, 56f),
            new Color(0.13f, 0.42f, 0.32f), () => DoNav(5, 87f, "走廊东端"));

        resultText = AddLabel(holder, "", 18, new Color(0.95f, 0.86f, 0.55f), TextAnchor.MiddleCenter,
            new Vector2(0f, -186f), new Vector2(380f, 70f));

        AddButton(holder, "关 闭", new Vector2(0f, -246f), new Vector2(360f, 48f),
            new Color(0.18f, 0.20f, 0.24f), () => { if (navPanel != null) navPanel.SetActive(false); });

        navPanel.SetActive(false);
    }

    void DoNav(int floor, float toU, string targetName)
    {
        if (CorridorNav.I == null) return;
        RefreshStatus(string.Format("双理楼 {0}F 走廊　→　{1}", floor, targetName));
        CorridorNav.I.StartNav(floor, 0f, toU, s =>
        {
            if (resultText != null) resultText.text = s;
        });
    }
}
