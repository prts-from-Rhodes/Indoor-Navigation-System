using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>应用外壳：登录 → 三个标签页（导航 / 课表 / 我的）→ 管理后台</summary>
public class AppRoot : MonoBehaviour
{
    public static AppRoot I;

    public Camera Cam;
    public OrbitCam Orbit;
    public Canvas Canvas;
    public RectTransform Root;
    public Transform WorldRoot;

    public GameObject LoginRoot, ShellRoot;
    public RectTransform PageHost;
    public GameObject TabBar;
    HomePage home;
    SchedulePage schedule;
    ProfilePage profile;
    AdminPage admin;
    ClassReminder reminder;

    public bool Logged, IsAdmin;
    public int Page;                 // 0 导航 1 课表 2 我的 3 后台
    public int Mode;                 // 0 = 2D 地图, 1 = 3D 白模
    public int Floor;                // 0 室外 / 4 / 5

    public Vector2 Player = new Vector2(331.5f, 11.5f);
    public List<Waypoint> RoutePts;
    public bool Navigating;
    int seg;
    float segT;
    public float SpeedMul = 1f;
    public LocResult Loc;
    public float TotalLen, RemainLen;
    public string NavTarget = "";
    DateTime navStart = DateTime.Now;
    // 本次导航经过的关键点（"02:15 到达双理楼南门"），用于导航记录的轨迹回放
    readonly List<string> navKeys = new List<string>();
    readonly HashSet<int> navLandmarks = new HashSet<int>();

    public float LocTimer;
    public Text ChipFloor, ChipLoc;
    public GameObject ToastGo;
    Text toastText;
    Coroutine toastCo;

    Text[] tabLabels;
    Image[] tabDots;
    int[] tabPage = { 0, 1, 2 };
    string[] tabNames = { "导航", "课表", "我的" };

    public const float TabH = 132f;

    void Awake()
    {
        I = this;
        Screen.orientation = ScreenOrientation.Portrait;
        Application.targetFrameRate = 60;
    }

    void Start()
    {
        Theme.Init();
        GameData.Load();

        // 3D 环境单独 try：任何一个网格/材质出错，也不能连累登录页和三页 UI
        try { BuildEnvironment(); }
        catch (System.Exception e) { Debug.LogError("[CampusNav] 3D 环境构建失败：" + e); }

        BuildUI();
        ShowLogin();
    }
    // ── 3D 环境 ──────────────────────────────────────────
    public static readonly Color Sky = new Color(0.76f, 0.82f, 0.86f);

    void BuildEnvironment()
    {
        var camGo = new GameObject("MainCamera");
        camGo.tag = "MainCamera";
        Cam = camGo.AddComponent<Camera>();
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.backgroundColor = Sky;
        Cam.fieldOfView = 42f;
        Cam.nearClipPlane = 0.5f;
        Cam.farClipPlane = 5000f;
        Cam.transform.position = new Vector3(280f, 320f, -260f);
        Cam.depth = 0;

        // 自由视角：拖动旋转 / 滚轮或双指缩放 / 右键或双指拖动平移
        Orbit = camGo.AddComponent<OrbitCam>();
        Orbit.Cam = Cam;
        Orbit.Yaw = 39f;
        Orbit.Pitch = 56f;
        Orbit.Dist = Orbit.WantDist = 1500f;

        var lightGo = new GameObject("Sun");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(1f, 0.97f, 0.92f);
        light.intensity = 1.15f;
        lightGo.transform.rotation = Quaternion.Euler(52f, 35f, 0f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.62f, 0.66f, 0.70f);
        RenderSettings.fog = false;

        var world = new GameObject("World");
        WorldRoot = world.transform;
        var cw = world.AddComponent<CampusWorld>();
        cw.Build();

        var indoorGo = new GameObject("Indoor");
        indoorGo.transform.SetParent(world.transform, false);
        var ind = indoorGo.AddComponent<IndoorFloor>();
        ind.Build();

        Router.Init();

        // 相机常开：关掉会触发 Unity "No cameras rendering"，而且 2D 模式下也要有底色
        Cam.enabled = true;
        Cam.backgroundColor = Theme.RedDark;
        world.SetActive(false);
    }

    // ── UI 外壳 ──────────────────────────────────────────
    void BuildUI()
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas = canvasGo.GetComponent<Canvas>();
        Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        // Expand：保证 1080×1920 的设计区域永远完整可见（宽屏/长屏自动留边，不会横向裁掉）
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        scaler.matchWidthOrHeight = 0f;

        if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            new GameObject("EventSystem",
                typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.EventSystems.StandaloneInputModule));

        // 不铺整屏底色：Canvas 是 Screen Space Overlay，任何不透明全屏图都会盖住相机渲染的 3D 白模。
        // 留白处（编辑器宽屏 / 长屏）由相机 clearColor 兜底：登录深红、2D 浅灰、3D 天空色。

        // 设计画布：宽度锁定 1080（所有坐标按 1080 宽设计），高度跟随屏幕拉伸
        Root = Kit.Node(canvasGo.transform, "Frame");
        Root.anchorMin = new Vector2(0.5f, 0f);
        Root.anchorMax = new Vector2(0.5f, 1f);
        Root.pivot = new Vector2(0.5f, 0.5f);
        Root.sizeDelta = new Vector2(1080f, 0f);
        Root.anchoredPosition = Vector2.zero;

        // 提示条
        ToastGo = Kit.Pnl(Root, "Toast", new Color(0.10f, 0.11f, 0.13f, 0.92f), 999).gameObject;
        var trt = ToastGo.GetComponent<RectTransform>();
        Kit.SetTC(trt, 1222f, 640f, 76f);
        toastText = Kit.Lbl(ToastGo.transform, "", 26, Color.white, TextAnchor.MiddleCenter);
        Kit.Fill(toastText.rectTransform, 20, 0, 20, 0);
        ToastGo.SetActive(false);

        BuildLogin();

        ShellRoot = Kit.Full(Root, "Shell").gameObject;
        PageHost = Kit.Full(ShellRoot.transform, "Pages");

        home = PageHost.gameObject.AddComponent<HomePage>();
        home.Build(PageHost);

        schedule = PageHost.gameObject.AddComponent<SchedulePage>();
        schedule.Build(PageHost);

        profile = PageHost.gameObject.AddComponent<ProfilePage>();
        profile.Build(PageHost);

        admin = PageHost.gameObject.AddComponent<AdminPage>();
        admin.Build(PageHost);

        BuildTabBar();

        // 上课提醒（浮在最上层，任何页面都会弹）
        reminder = gameObject.AddComponent<ClassReminder>();
        reminder.Build(Root);

        ShellRoot.SetActive(false);
    }

    // ── 登录 ─────────────────────────────────────────────
    InputField loginId, loginPwd;
    bool loginAsAdmin;
    GameObject loginStudentBtn, loginAdminBtn;
    RectTransform loginLogo, loginCard;
    Text loginT1, loginT2;

    void BuildLogin()
    {
        LoginRoot = Kit.Full(Root, "Login").gameObject;
        var bg = Kit.Pnl(LoginRoot.transform, "Bg", Theme.Red, 0);
        Kit.Fill(bg, 0, 0, 0, 0);

        // 顶部深红区块装饰
        var deco = Kit.Pnl(LoginRoot.transform, "Deco", Theme.RedDark, 0);
        Kit.Set(deco, 0, 0, 1080, 900);
        deco.GetComponent<Image>().raycastTarget = false;

        var logo = Kit.Pnl(LoginRoot.transform, "Logo", Color.white, 20);
        logo.GetComponent<Image>().sprite = Kit.Circle;
        logo.GetComponent<Image>().type = Image.Type.Simple;
        Kit.SetTC(logo.GetComponent<RectTransform>(), 322f, 156f, 156f);
        loginLogo = logo.GetComponent<RectTransform>();
        var lt = Kit.Lbl(logo, "JXNU", 40, Theme.Red, TextAnchor.MiddleCenter);
        Kit.Fill(lt.rectTransform, 0, 0, 0, 0);

        var t1 = Kit.Lbl(LoginRoot.transform, "江西师范大学 · 校园导航", 46, Color.white, TextAnchor.MiddleCenter);
        Kit.SetTC(t1.rectTransform, 526f, 900f, 64f);
        loginT1 = t1;
        var t2 = Kit.Lbl(LoginRoot.transform, "CampusNav   室内外一体化导航系统", 24, new Color(1f, 1f, 1f, 0.72f), TextAnchor.MiddleCenter);
        Kit.SetTC(t2.rectTransform, 598f, 900f, 44f);
        loginT2 = t2;

        var card = Kit.Pnl(LoginRoot.transform, "Card", Color.white, 36);
        Kit.Set(card, 70f, 700f, 940f, 700f);
        loginCard = card;

        var ct = Kit.Lbl(card, "账号登录", 34, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(ct.rectTransform, 60f, 44f, 600f, 48f);

        var sub = Kit.Lbl(card, "演示环境：任意非空账号密码均可登录", 22, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(sub.rectTransform, 60f, 96f, 800f, 32f);

        loginId = Kit.Inp(card, "学号 / 工号", false, new Color(0.96f, 0.965f, 0.975f), Theme.TextDark);
        Kit.Set(loginId.GetComponent<RectTransform>(), 60f, 156f, 820f, 92f);
        loginId.text = "202426710101";

        loginPwd = Kit.Inp(card, "密码（演示可随意）", true, new Color(0.96f, 0.965f, 0.975f), Theme.TextDark);
        Kit.Set(loginPwd.GetComponent<RectTransform>(), 60f, 268f, 820f, 92f);
        loginPwd.text = "123456";

        // 身份切换
        var roleLbl = Kit.Lbl(card, "登录身份", 22, Theme.TextMid, TextAnchor.MiddleLeft);
        Kit.Set(roleLbl.rectTransform, 60f, 386f, 200f, 32f);

        var stu = Kit.Btn(card, "学生", 24, Theme.Red, Color.white, 999);
        Kit.Set(stu.GetComponent<RectTransform>(), 60f, 428f, 180f, 64f);
        loginStudentBtn = stu.gameObject;
        stu.onClick.AddListener(delegate { SetLoginRole(false); });

        var adm = Kit.Btn(card, "管理员", 24, new Color(0.94f, 0.945f, 0.955f), Theme.TextMid, 999);
        Kit.Set(adm.GetComponent<RectTransform>(), 256f, 428f, 180f, 64f);
        loginAdminBtn = adm.gameObject;
        adm.onClick.AddListener(delegate { SetLoginRole(true); });

        var loginBtn = Kit.Btn(card, "登  录", 30, Theme.Red, Color.white, 22);
        Kit.Set(loginBtn.GetComponent<RectTransform>(), 60f, 528f, 820f, 96f);
        loginBtn.onClick.AddListener(DoLogin);

        var quick = Kit.Btn(card, "免登录体验（学生视角）", 22, new Color(1f, 1f, 1f, 0f), Theme.Red, 0);
        Kit.Set(quick.GetComponent<RectTransform>(), 60f, 636f, 820f, 46f);
        quick.onClick.AddListener(delegate { DoLoginGuest(); });

        var foot = Kit.Lbl(LoginRoot.transform, "计算机信息工程学院 · 2026 届毕业设计", 22,
            new Color(1f, 1f, 1f, 0.62f), TextAnchor.MiddleCenter);
        Kit.SetBC(foot.rectTransform, 110f, 900f, 40f);

        SetLoginRole(false);
        LoginRoot.SetActive(false);
    }

    void SetLoginRole(bool admin)
    {
        loginAsAdmin = admin;
        var sImg = loginStudentBtn.GetComponent<Image>();
        var aImg = loginAdminBtn.GetComponent<Image>();
        sImg.color = admin ? new Color(0.94f, 0.945f, 0.955f) : Theme.Red;
        aImg.color = admin ? Theme.Red : new Color(0.94f, 0.945f, 0.955f);
        loginStudentBtn.GetComponentInChildren<Text>().color = admin ? Theme.TextMid : Color.white;
        loginAdminBtn.GetComponentInChildren<Text>().color = admin ? Color.white : Theme.TextMid;
    }

    void DoLogin()
    {
        string id = loginId != null ? loginId.text.Trim() : "";
        if (string.IsNullOrEmpty(id)) { Toast("请填写账号"); return; }
        Enter(loginAsAdmin);
    }

    void DoLoginGuest() { Enter(false); }

    void Enter(bool admin)
    {
        Logged = true;
        IsAdmin = admin;
        LoginRoot.SetActive(false);
        ShellRoot.SetActive(true);
        GameData.LoadAdmin();
        GameData.LoadRecords();

        if (admin) { GoPage(3); }
        else { GoPage(0); }
    }

    void ShowLogin()
    {
        Logged = false;
        LoginRoot.SetActive(true);
        ShellRoot.SetActive(false);
        Cam.enabled = true;
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.backgroundColor = Theme.RedDark;
        if (WorldRoot != null) WorldRoot.gameObject.SetActive(false);
        LayoutLogin();
    }

    /// <summary>屏幕比 1920 高时，把登录内容整体下移居中，避免全挤在顶部</summary>
    void LayoutLogin()
    {
        if (Root == null) return;
        UnityEngine.Canvas.ForceUpdateCanvases();
        float h = Root.rect.height;
        if (h < 100f) h = 1920f;
        float d = Mathf.Max(0f, (h - 1920f) * 0.5f);
        if (loginLogo != null) Kit.SetTC(loginLogo, 322f + d, 156f, 156f);
        if (loginT1 != null) Kit.SetTC(loginT1.rectTransform, 526f + d, 900f, 64f);
        if (loginT2 != null) Kit.SetTC(loginT2.rectTransform, 598f + d, 900f, 44f);
        if (loginCard != null) Kit.Set(loginCard, 70f, 700f + d, 940f, 700f);
    }

    public void Logout()
    {
        StopNav();
        ShowLogin();
    }

    // ── 底部标签 ─────────────────────────────────────────
    void BuildTabBar()
    {
        TabBar = Kit.Pnl(ShellRoot.transform, "TabBar", Color.white, 0).gameObject;
        var rt = TabBar.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, TabH);

        var top = Kit.Img(TabBar.transform, Theme.Line, 0);
        var trt = top.rectTransform;
        trt.anchorMin = new Vector2(0f, 1f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.offsetMin = new Vector2(0f, -1.5f);
        trt.offsetMax = Vector2.zero;

        tabLabels = new Text[3];
        tabDots = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            float w = 1080f / 3f;
            var b = Kit.Btn(TabBar.transform, "", 24, new Color(1f, 1f, 1f, 0f), Theme.TextMid, 0);
            var brt = b.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(0f, 1f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = new Vector2(i * w, 0f);
            brt.sizeDelta = new Vector2(w, 0f);
            b.onClick.AddListener(delegate { GoPage(idx); });

            var lbl = Kit.Lbl(b.transform, tabNames[i], 24, Theme.TextMid, TextAnchor.MiddleCenter);
            Kit.SetC(lbl.rectTransform, 0f, -14f, w, 34f);
            tabLabels[i] = lbl;

            var dot = Kit.Img(b.transform, Theme.Red, 4);
            Kit.SetC(dot.rectTransform, 0f, 36f, 22f, 8f);
            dot.gameObject.SetActive(i == 0);
            tabDots[i] = dot;
        }
    }

    public void GoPage(int p)
    {
        if (!Logged) return;
        Page = p;
        home.RootGo.SetActive(p == 0);
        schedule.RootGo.SetActive(p == 1);
        profile.RootGo.SetActive(p == 2);
        admin.RootGo.SetActive(p == 3);
        TabBar.SetActive(p != 3);

        for (int i = 0; i < 3; i++)
        {
            bool on = i == p;
            tabLabels[i].color = on ? Theme.Red : Theme.TextMid;
            tabDots[i].gameObject.SetActive(on);
        }

        if (p == 0) { home.OnShow(); Set3D(home.Want3D); }
        else if (p == 1) { schedule.OnShow(); Set3D(false); }
        else if (p == 2) { profile.OnShow(); Set3D(false); }
        else if (p == 3) { admin.OnShow(); Set3D(false); }
    }

    public void OpenAdmin() { GoPage(3); }

    // ── 2D / 3D 切换 ─────────────────────────────────────
    public void Set3D(bool on)
    {
        if (!on && Floor != 0)
        {
            Toast("室内定位请保持 3D 视图");
            on = true;
        }
        Mode = on ? 1 : 0;
        if (WorldRoot != null) WorldRoot.gameObject.SetActive(on);
        if (Orbit != null) Orbit.AcceptInput = on;
        // 相机不关，只切底色：2D 模式给浅灰，3D 模式给天空色
        Cam.enabled = true;
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.backgroundColor = on ? Sky : Theme.Bg;
        if (on)
        {
            CropGround();
            if (Floor != 0) IndoorFloor.I.ShowOnly(Floor);
            else IndoorFloor.I.HideAll();
            SnapCamera();
        }
        else
        {
            IndoorFloor.I.SetTrue(Floor, 0f, 0f, false);
        }
        home.OnModeChanged();
    }

    void CropGround()
    {
        // 3D 模式下只显示校园周边，避免看到地图边缘
    }

    // ── 导航 ─────────────────────────────────────────────
    public void StartNavRoom(RoomInfo room)
    {
        if (room == null) return;
        NavTarget = "双理楼 " + room.no;
        RoutePts = Router.ToRoom(Player, room, NavTarget);
        BeginNav();
        Toast("开始导航：" + NavTarget);
    }

    public void StartNavPoi(NamedPoi poi)
    {
        if (poi == null) return;
        NavTarget = poi.name;
        Vector2 dest = new Vector2(poi.x, poi.z);
        if (poi.name != null && poi.name.StartsWith("双理楼")) dest = new Vector2(331.5f, 12.5f);
        RoutePts = Router.Outdoor(Player, dest, poi.name);
        BeginNav();
        Toast("开始导航：" + NavTarget);
    }

    public void NavigateToShuangli()
    {
        var p = FindPoi("双理楼");
        if (p != null) StartNavPoi(p);
    }

    public NamedPoi FindPoi(string name)
    {
        foreach (var p in GameData.Pois) if (p.name == name) return p;
        return null;
    }

    void BeginNav()
    {
        // 从课表/我的页触发导航（例如上课提醒）时，先切回导航页，否则看不到 3D 路线
        if (Logged && !IsAdmin && Page != 0) GoPage(0);

        seg = 0; segT = 0f; Navigating = true;
        TotalLen = 0f; RemainLen = 0f;
        for (int i = 0; i < RoutePts.Count - 1; i++) TotalLen += Vector3.Distance(RoutePts[i].pos, RoutePts[i + 1].pos);
        RemainLen = TotalLen;
        navStart = DateTime.Now;

        // 关键点时间轴：起点 + 途中的楼栋/节点 + 到达
        navKeys.Clear();
        navLandmarks.Clear();
        navKeys.Add("00:00 出发 · " + StartPlaceName());
        int nearStart = NearestPoi(Player, 45f, true);
        if (nearStart >= 0) navLandmarks.Add(nearStart);

        home.Want3D = true;
        Set3D(true);
        var pts = new List<Vector3>();
        foreach (var w in RoutePts) pts.Add(w.pos);
        IndoorFloor.I.DrawRoute(pts);
        home.Refresh();
    }

    public void StopNav()
    {
        if (Navigating) SaveNavRecord(false);
        Navigating = false;
        RoutePts = null;
        NavTarget = "";
        if (IndoorFloor.I != null) IndoorFloor.I.ClearRoute();
        if (home != null) home.Refresh();
    }

    /// <summary>把本次导航（起始时间 + 路线 + 里程）存一条记录</summary>
    void SaveNavRecord(bool done)
    {
        if (RoutePts == null || RoutePts.Count < 2) return;
        var now = DateTime.Now;
        int dur = Mathf.Max(1, Mathf.RoundToInt((float)(now - navStart).TotalSeconds));

        var r = new NavRecord
        {
            target = string.IsNullOrEmpty(NavTarget) ? "未命名目的地" : NavTarget,
            startTime = navStart.ToString("yyyy-MM-dd HH:mm"),
            endTime = now.ToString("HH:mm"),
            durSec = dur,
            dist = TotalLen,
            done = done,
            floor = RoutePts[RoutePts.Count - 1].floor
        };

        // 路线抽稀：最多 40 个点，控制存档大小
        int step = Mathf.Max(1, Mathf.CeilToInt(RoutePts.Count / 40f));
        for (int i = 0; i < RoutePts.Count; i += step)
        {
            var p = RoutePts[i].pos;
            r.pts.Add(new Vector2(p.x, p.z));
        }
        var last = RoutePts[RoutePts.Count - 1].pos;
        r.pts.Add(new Vector2(last.x, last.z));

        // 关键点时间轴
        r.keys.AddRange(navKeys);
        if (r.keys.Count == 0)
            r.keys.Add("00:00 出发 · " + StartPlaceName());

        GameData.AddRecord(r);
    }

    void TickNav(float dt)
    {
        if (!Navigating || RoutePts == null || RoutePts.Count < 2) return;

        float speed = 1.35f * SpeedMul;
        float remain = speed * dt;

        while (remain > 0f && seg < RoutePts.Count - 1)
        {
            Vector3 a = RoutePts[seg].pos;
            Vector3 b = RoutePts[seg + 1].pos;
            float d = Vector3.Distance(a, b);
            if (d < 0.05f) { seg++; segT = 0f; continue; }
            if (segT + remain >= d)
            {
                remain -= (d - segT);
                seg++; segT = 0f;
                OnWaypoint(seg);
            }
            else { segT += remain; remain = 0f; }
        }

        if (seg >= RoutePts.Count - 1)
        {
            Floor = RoutePts[RoutePts.Count - 1].floor;
            Player = new Vector2(RoutePts[RoutePts.Count - 1].pos.x, RoutePts[RoutePts.Count - 1].pos.z);
            RemainLen = 0f;
            StopNavAndArrive();
            return;
        }

        Vector3 wa = RoutePts[seg].pos;
        Vector3 wb = RoutePts[seg + 1].pos;
        float dd = Vector3.Distance(wa, wb);
        Vector3 p = Vector3.Lerp(wa, wb, dd < 0.001f ? 0f : segT / dd);
        Player = new Vector2(p.x, p.z);

        int newFloor = RoutePts[seg].floor;
        if (newFloor != Floor)
        {
            Floor = newFloor;
            home.Refresh();
        }

        RemainLen = (dd - segT) + RestDistance(seg + 1);
        ProbeLandmarks();
    }

    float RestDistance(int from)
    {
        float s = 0f;
        for (int i = from; i < RoutePts.Count - 1; i++) s += Vector3.Distance(RoutePts[i].pos, RoutePts[i + 1].pos);
        return s;
    }

    void OnWaypoint(int i)
    {
        if (i < RoutePts.Count && !string.IsNullOrEmpty(RoutePts[i].hint))
        {
            navKeys.Add(Elapsed() + " " + RoutePts[i].hint);
            Toast(RoutePts[i].hint);
        }
    }

    /// <summary>经过的最近楼栋自动记一个关键点（每栋只记一次）</summary>
    void ProbeLandmarks()
    {
        if (Floor != 0) return;
        int idx = NearestPoi(Player, 45f, true);
        if (idx < 0) return;
        if (!navLandmarks.Add(idx)) return;
        navKeys.Add(Elapsed() + " 途经 " + GameData.Pois[idx].name);
    }

    /// <summary>距离 pos 最近的命名地点；skipShuangli = 双理楼由楼梯间节点单独记录</summary>
    int NearestPoi(Vector2 pos, float maxDist, bool skipShuangli)
    {
        int best = -1; float bd = maxDist;
        for (int i = 0; i < GameData.Pois.Count; i++)
        {
            var p = GameData.Pois[i];
            if (p == null || string.IsNullOrEmpty(p.name)) continue;
            if (skipShuangli && p.name.StartsWith("双理楼")) continue;
            float d = Vector2.Distance(pos, new Vector2(p.x, p.z));
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    string StartPlaceName()
    {
        if (Floor != 0) return "双理楼 " + Floor + "F 走廊";
        int i = NearestPoi(Player, 60f, false);
        return i >= 0 ? GameData.Pois[i].name + "附近" : "当前位置";
    }

    string Elapsed()
    {
        int s = Mathf.Max(0, Mathf.RoundToInt((float)(DateTime.Now - navStart).TotalSeconds));
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    void StopNavAndArrive()
    {
        SaveNavRecord(true);
        Navigating = false;
        Toast("已到达 " + NavTarget + "，已记录本次导航");
        IndoorFloor.I.ClearRoute();
        home.Refresh();
    }

    // ── 每帧 ─────────────────────────────────────────────
    void Update()
    {
        float rawDt = Mathf.Min(0.05f, Time.deltaTime);
        if (reminder != null) reminder.Tick(rawDt);

        if (!Logged || !ShellRoot.activeSelf) return;
        float dt = rawDt;

        TickNav(dt);

        LocTimer -= dt;
        if (LocTimer <= 0f)
        {
            LocTimer = 0.3f;
            SampleLoc();
        }

        UpdatePerson();
        UpdateIndoorVisibility();
        UpdateCamera(dt);
        home.Tick(dt);

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (Page == 3) GoPage(IsAdmin ? 3 : 0);
        }
    }

    void SampleLoc()
    {
        Vector3 tp;
        if (Floor == 0)
        {
            tp = new Vector3(Player.x, 1.2f, Player.y);
            Loc = LocSim.Outdoor(tp, 3.2f);
        }
        else
        {
            var uv = IndoorFloor.ToUV(new Vector3(Player.x, 0f, Player.y));
            tp = IndoorFloor.ToWorld(Floor, uv.x, uv.y) + new Vector3(0f, 1.15f, 0f);
            Loc = LocSim.Indoor(Floor, tp, 1.9f);
        }
        if (home != null) home.RefreshLoc();
    }

    void UpdateIndoorVisibility()
    {
        bool indoor = Floor != 0;

        // 进室内：把全部建筑收起来，只留地面 + 这一层娃娃屋
        // （否则一层楼悬在几十栋楼中间，看着像浮空平台）
        if (CampusWorld.I != null) CampusWorld.I.SetBuildingsVisible(!indoor);

        // 楼层切换（导航上楼）时同步娃娃屋楼层的显隐
        if (IndoorFloor.I != null)
        {
            if (indoor) IndoorFloor.I.ShowOnly(Floor);
            else { IndoorFloor.I.HideAll(); IndoorFloor.I.HidePerson(); }
        }

        // 室外的"我的位置"标记：贴地，只在 3D 室外显示
        if (CampusWorld.I != null)
            CampusWorld.I.SetPlayerMark(Player, Mode == 1 && !indoor);
    }

    void UpdatePerson()
    {
        if (Floor == 0) { IndoorFloor.I.SetTrue(0, 0, 0, false); IndoorFloor.I.SetEstimate(0, 0, 0, false); return; }

        var uvT = IndoorFloor.ToUV(new Vector3(Player.x, 0f, Player.y));
        IndoorFloor.I.SetTrue(Floor, uvT.x, uvT.y, true);

        var uvE = IndoorFloor.ToUV(new Vector3(Loc.pos.x, 0f, Loc.pos.y));
        IndoorFloor.I.SetEstimate(Floor, uvE.x, uvE.y, true);
    }

    // ── 相机（自由视角：可拖动 / 缩放 / 平移）───────────────
    string camKey = "";

    void UpdateCamera(float dt)
    {
        if (Cam == null || Orbit == null) return;

        string key;
        Vector3 focus;
        float dist;
        bool follow = false;

        if (Navigating)
        {
            // 导航中：焦点跟着人走，但角度和缩放仍由用户控制
            focus = new Vector3(Player.x, Floor != 0 ? 0.9f : 1.2f, Player.y);
            dist = Floor != 0 ? 46f : 170f;
            key = "nav" + Floor;
            follow = true;
        }
        else if (Floor != 0)
        {
            // 只是进楼层看模型：取整层中线，用户想怎么转就怎么转
            focus = IndoorFloor.ToWorld(Floor, 44f, 0f) + new Vector3(0f, 1.2f, 0f);
            dist = 108f;
            key = "floor" + Floor;
        }
        else
        {
            Vector3 p, l;
            Overview(out p, out l);
            focus = l;
            dist = Vector3.Distance(p, l);
            key = "over";
        }

        if (key != camKey)
        {
            camKey = key;
            Orbit.Frame(focus, dist);
            if (Floor != 0)
                Orbit.SetAngles(IndoorFloor.Beta * Mathf.Rad2Deg, 44f);
            else
                Orbit.SetAngles(39f, 56f);
        }
        else if (follow)
        {
            Orbit.Follow(focus);
        }
    }

    /// <summary>外部（按钮 / 楼层选择）要求重新取景</summary>
    public void ResetCam()
    {
        camKey = "";
        if (Orbit != null) Orbit.ClearAuto();
        UpdateCamera(0f);
        Toast("视角已重置（拖动旋转 · 滚轮/双指缩放）");
    }

    /// <summary>直接进入某一层的室内模型（不需要先导航）</summary>
    public void EnterFloor(int floor)
    {
        if (floor != 4 && floor != 5) return;
        Navigating = false;
        RoutePts = null;
        NavTarget = "";
        if (IndoorFloor.I != null) IndoorFloor.I.ClearRoute();

        Floor = floor;
        // 站到该层楼梯口（u = 2），红色真实位置就落在走廊上
        var w = IndoorFloor.ToWorld(floor, 2f, 0f);
        Player = new Vector2(w.x, w.z);

        if (home != null) home.Want3D = true;
        if (Page != 0) GoPage(0);
        Set3D(true);
        if (Orbit != null) Orbit.ClearAuto();
        camKey = "";
        Toast("双理楼 " + floor + "F 室内模型：单指拖动旋转 · 双指缩放");
    }

    /// <summary>退出室内，回到室外俯瞰</summary>
    public void ExitFloor()
    {
        Floor = 0;
        Player = new Vector2(331.5f, 11.5f);
        if (Orbit != null) Orbit.ClearAuto();
        camKey = "";
        if (home != null) home.Refresh();
        Toast("已回到室外视角");
    }

    /// <summary>室外俯瞰：按屏幕宽高比反算相机距离，保证整个校区都在画面里</summary>
    void Overview(out Vector3 pos, out Vector3 look)
    {
        var m = GameData.Campus.map;
        float cx = m.minX + m.span * 0.5f;
        float cz = m.minZ + m.span * 0.5f;
        look = new Vector3(cx, 0f, cz);

        // 3D 只在「顶部栏(316) ~ 底部卡片(1390)」这条 1074px 高的带子里可见，
        // 必须按这条带子的宽高比反算距离；用整屏比例会让竖屏手机把校区上下裁掉一半
        float aspect = 1080f / 1074f;
        float halfTan = Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float dist = m.span * 1.08f / (2f * halfTan * aspect);
        dist = Mathf.Clamp(dist, 600f, 3600f);

        Vector3 dir = new Vector3(0.34f, 0.86f, 0.42f).normalized;
        pos = look + dir * dist;
    }

    void SnapCamera()
    {
        // 只补一次取景，不重置用户已经调好的角度 / 缩放
        UpdateCamera(0f);
    }

    // ── 提示条 ───────────────────────────────────────────
    public void Toast(string msg)
    {
        if (ToastGo == null) return;
        toastText.text = msg;
        ToastGo.SetActive(true);
        ToastGo.transform.SetAsLastSibling();
        if (toastCo != null) StopCoroutine(toastCo);
        toastCo = StartCoroutine(HideToast());
    }

    IEnumerator HideToast()
    {
        yield return new WaitForSeconds(1.9f);
        ToastGo.SetActive(false);
    }

    // ── 定位状态文案（顶部胶囊用）───────────────────────
    public string FloorText()
    {
        return Floor == 0 ? "室外" : ("双理楼 " + Floor + "F");
    }

    public string LocText()
    {
        if (Loc.err <= 0.01f) return "定位中…";
        string src = Loc.src ?? "";
        return src + " · 误差 ±" + Loc.err.ToString("0.0") + " m";
    }

    public float EtaMinutes()
    {
        return RemainLen / 1.35f / 60f;
    }
}
