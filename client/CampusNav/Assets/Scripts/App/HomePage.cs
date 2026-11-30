using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>主页：卫星底图 + 3D 白模切换 + 搜索 + 实时定位 + 导航</summary>
public class HomePage : MonoBehaviour
{
    public GameObject RootGo;
    public bool Want3D;

    const float MapSize = 1040f;
    const float MapX = 20f;
    const float MapY = 330f;

    RawImage mapImg;
    RectTransform mapRect, markerLayer, routeLayer;
    RectTransform mapViewport;
    MapView mapView;
    readonly List<RectTransform> pinRts = new List<RectTransform>();
    Text chipFloor, chipLoc, modeBtnLabel;
    GameObject resetGo, exitGo, camHintGo;
    GameObject floorSwitchGo;
    Button[] floorTabs;
    Text[] floorTabLabels;
    static readonly int[] FloorVals = { 0, 4, 5 };
    RectTransform bottomHost;
    InputField search;
    GameObject resultCard;
    RectTransform resultList;

    NamedPoi selPoi;
    RoomInfo selRoom;

    GameObject sheet;
    System.Action sheetBack;

    readonly List<GameObject> markers = new List<GameObject>();
    readonly List<GameObject> routeSegs = new List<GameObject>();

    // ── 构建 ─────────────────────────────────────────────
    public void Build(Transform parent)
    {
        RootGo = Kit.Full(parent, "HomePage").gameObject;

        // 不铺不透明底：2D 靠相机浅灰底，3D 要能透出白模
        BuildHeader();
        BuildMap();
        BuildFloorSwitch();
        BuildBottom();
        BuildSearchResults();

        RootGo.SetActive(false);
    }

    void BuildHeader()
    {
        var hd = Kit.Pnl(RootGo.transform, "Header", Theme.Red, 0);
        Kit.Set(hd, 0, 0, 1080, 316);

        var title = Kit.Lbl(hd, "校园导航", 38, Color.white, TextAnchor.MiddleLeft);
        Kit.Set(title.rectTransform, 44, 46, 500, 52);

        var sub = Kit.Lbl(hd, "江西师范大学 · 青山湖校区", 22, new Color(1f, 1f, 1f, 0.72f), TextAnchor.MiddleLeft);
        Kit.Set(sub.rectTransform, 46, 102, 600, 30);

        var role = Kit.Lbl(hd, AppRoot.I != null && AppRoot.I.IsAdmin ? "管理员" : "学生端", 22,
            new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleCenter);
        var rp = Kit.Pnl(hd, "RolePill", new Color(1f, 1f, 1f, 0.18f), 999);
        Kit.Set(rp, 890, 52, 146, 48);
        Kit.Fill(role.rectTransform, 0, 0, 0, 0);

        // 搜索框
        var sb = Kit.Pnl(hd, "SearchBox", Color.white, 22);
        Kit.Set(sb, 40, 150, 1000, 92);
        search = sb.gameObject.AddComponent<InputField>();
        search.targetGraphic = sb.GetComponent<Image>();
        search.lineType = InputField.LineType.SingleLine;
        var st = Kit.Lbl(sb, "", 28, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Fill(st.rectTransform, 92, 2, 150, 2);
        search.textComponent = st;
        var ph = Kit.Lbl(sb, "搜索楼栋、教室、地点，例如「双理楼」或「401」", 26, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Fill(ph.rectTransform, 92, 2, 24, 2);
        search.placeholder = ph;
        search.onValueChanged.AddListener(delegate (string v) { OnSearchChanged(v); });
        search.onEndEdit.AddListener(delegate (string v) { });

        var icon = Kit.Lbl(sb, "搜索", 24, Theme.Red, TextAnchor.MiddleLeft);
        Kit.Set(icon.rectTransform, 26, 28, 70, 36);

        // 状态胶囊
        var c1 = Kit.Pnl(hd, "FloorChip", new Color(1f, 1f, 1f, 0.16f), 999);
        Kit.Set(c1, 40, 258, 230, 50);
        chipFloor = Kit.Lbl(c1, "室外", 22, Color.white, TextAnchor.MiddleCenter);
        Kit.Fill(chipFloor.rectTransform, 8, 0, 8, 0);

        var c2 = Kit.Pnl(hd, "LocChip", new Color(1f, 1f, 1f, 0.16f), 999);
        Kit.Set(c2, 286, 258, 520, 50);
        chipLoc = Kit.Lbl(c2, "定位中…", 22, Color.white, TextAnchor.MiddleCenter);
        Kit.Fill(chipLoc.rectTransform, 8, 0, 8, 0);

        var c3 = Kit.Pnl(hd, "BeaconChip", new Color(1f, 1f, 1f, 0.16f), 999);
        Kit.Set(c3, 822, 258, 214, 50);
        var bt = Kit.Lbl(c3, "信标 7 台在线", 20, Color.white, TextAnchor.MiddleCenter);
        Kit.Fill(bt.rectTransform, 6, 0, 6, 0);
    }

    void BuildMap()
    {
        // 视口：裁剪 + 承接手势（拖动 / 缩放），内容在 Content 里整体缩放
        mapViewport = Kit.Node(RootGo.transform, "MapViewport");
        Kit.Set(mapViewport, MapX, MapY, MapSize, MapSize);
        var vpImg = mapViewport.gameObject.AddComponent<Image>();
        vpImg.color = new Color(1f, 1f, 1f, 0f);
        mapViewport.gameObject.AddComponent<RectMask2D>();
        mapView = mapViewport.gameObject.AddComponent<MapView>();

        mapRect = Kit.Node(mapViewport, "MapContent");
        Kit.SetC(mapRect, 0f, 0f, MapSize, MapSize);

        var rawGo = new GameObject("MapImg", typeof(RectTransform), typeof(RawImage));
        rawGo.transform.SetParent(mapRect, false);
        mapImg = rawGo.GetComponent<RawImage>();
        mapImg.texture = GameData.MapTex;
        mapImg.color = Color.white;
        Kit.Fill(mapImg.rectTransform, 0, 0, 0, 0);

        routeLayer = Kit.Node(mapRect, "Routes");
        Kit.Fill(routeLayer, 0, 0, 0, 0);

        markerLayer = Kit.Node(mapRect, "Markers");
        Kit.Fill(markerLayer, 0, 0, 0, 0);

        mapView.Bind(mapRect, 1f, 3.4f);
        mapView.OnScaleChanged = ApplyMarkerScale;

        // 悬浮按钮：2D/3D
        var modeBtn = Kit.Btn(RootGo.transform, "3D 白模", 24, Theme.Red, Color.white, 22);
        var mrt = modeBtn.GetComponent<RectTransform>();
        Kit.Set(mrt, 862, 1250, 184, 76);
        modeBtnLabel = modeBtn.GetComponentInChildren<Text>();
        modeBtn.onClick.AddListener(delegate
        {
            Want3D = !Want3D;
            AppRoot.I.Set3D(Want3D);
            if (Want3D) AppRoot.I.Toast("拖动旋转 · 滚轮/双指缩放 · 点建筑看详情");
        });

        var locBtn = Kit.Btn(RootGo.transform, "回到我的位置", 22, Color.white, Theme.Red, 22);
        var lrt = locBtn.GetComponent<RectTransform>();
        Kit.Set(lrt, 40, 1250, 236, 76);
        locBtn.onClick.AddListener(delegate
        {
            if (Want3D) { AppRoot.I.Toast("当前位置：" + AppRoot.I.FloorText()); AppRoot.I.Set3D(true); }
            else
            {
                var me = WorldToMap(AppRoot.I.Player.x, AppRoot.I.Player.y);
                mapView.Focus(me, Mathf.Max(1.8f, mapView.Scale));
                AppRoot.I.Toast("已定位到当前位置");
            }
        });

        // 3D 专门的视角工具（2D 时隐藏）
        var resetBtn = Kit.Btn(RootGo.transform, "重置视角", 21, new Color(1f, 1f, 1f, 0.94f), Theme.TextMid, 16);
        Kit.Set(resetBtn.GetComponent<RectTransform>(), 862, 1162, 184, 68);
        resetBtn.onClick.AddListener(delegate { AppRoot.I.ResetCam(); });
        resetGo = resetBtn.gameObject;

        var exitBtn = Kit.Btn(RootGo.transform, "退出室内", 21, Theme.Red, Color.white, 16);
        Kit.Set(exitBtn.GetComponent<RectTransform>(), 862, 1074, 184, 68);
        exitBtn.onClick.AddListener(delegate { AppRoot.I.ExitFloor(); });
        exitGo = exitBtn.gameObject;
    }

    /// <summary>室内 / 室外显式切换：室外 → 4F → 5F</summary>
    void BuildFloorSwitch()
    {
        var host = Kit.Node(RootGo.transform, "FloorSwitch");
        Kit.Set(host, 40f, 1162f, 586f, 64f);
        floorSwitchGo = host.gameObject;

        string[] names = { "室外地图", "4F 室内", "5F 室内" };
        floorTabs = new Button[3];
        floorTabLabels = new Text[3];

        for (int i = 0; i < 3; i++)
        {
            int f = FloorVals[i];
            var b = Kit.Btn(host, names[i], 21, new Color(1f, 1f, 1f, 0.94f), Theme.TextMid, 18);
            Kit.Set(b.GetComponent<RectTransform>(), i * 198f, 0f, 190f, 64f);
            floorTabs[i] = b;
            floorTabLabels[i] = b.GetComponentInChildren<Text>();
            b.onClick.AddListener(delegate { OnFloorTab(f); });
        }
        RefreshFloorTabs();
    }

    void OnFloorTab(int f)
    {
        if (AppRoot.I == null) return;

        if (f == 0)
        {
            if (AppRoot.I.Floor != 0) AppRoot.I.ExitFloor();
            Want3D = true;
            AppRoot.I.Set3D(true);
        }
        else AppRoot.I.EnterFloor(f);

        RefreshFloorTabs();
    }

    public void RefreshFloorTabs()
    {
        if (floorTabs == null) return;
        int cur = AppRoot.I != null ? AppRoot.I.Floor : 0;
        for (int i = 0; i < floorTabs.Length; i++)
        {
            if (floorTabs[i] == null) continue;
            bool on = FloorVals[i] == cur;
            var img = floorTabs[i].GetComponent<Image>();
            if (img != null) img.color = on ? Theme.Red : new Color(1f, 1f, 1f, 0.94f);
            if (floorTabLabels[i] != null) floorTabLabels[i].color = on ? Color.white : Theme.TextMid;
        }
    }

    /// <summary>标记反向缩放：地图放大后 pin 还是原来的大小，不会变成大色块</summary>
    void ApplyMarkerScale()
    {
        if (mapView == null) return;
        float inv = 1f / Mathf.Max(0.01f, mapView.Scale);
        for (int i = 0; i < pinRts.Count; i++)
            if (pinRts[i] != null) pinRts[i].localScale = new Vector3(inv, inv, 1f);
        if (markerLayer != null)
        {
            var me = markerLayer.Find("Me") as RectTransform;
            if (me != null) me.localScale = new Vector3(inv, inv, 1f);
        }
    }

    void AddCorner(Transform parent, float x, float y, float w, float h, Color c)
    {
        var img = Kit.Img(parent, c, 0);
        Kit.Set(img.rectTransform, x, y, w, h);
        img.raycastTarget = false;
    }

    void BuildBottom()
    {
        bottomHost = Kit.Node(RootGo.transform, "Bottom");
        // 顶边锁定在设计稿的 1390，底边贴着标签栏上沿：
        // 屏幕比 1920 高时卡片自动变高，不会在底部留一块空白
        Kit.Stretch(bottomHost, 0f, 1390f, 0f, AppRoot.TabH + 18f);
    }

    /// <summary>底部卡片高度：跟随可用空间，最小 300（设计稿尺寸）</summary>
    float CardH()
    {
        float h = bottomHost != null ? bottomHost.rect.height : 0f;
        if (h < 40f) h = 300f;
        return Mathf.Max(300f, h);
    }

    void BuildSearchResults()
    {
        resultCard = Kit.Pnl(RootGo.transform, "SearchResults", Color.white, 24).gameObject;
        Kit.Set(resultCard.GetComponent<RectTransform>(), 40, 250, 1000, 640);
        resultList = Kit.Node(resultCard.transform, "List");
        Kit.Fill(resultList, 24, 16, 24, 16);
        resultCard.SetActive(false);
    }

    // ── 页面事件 ─────────────────────────────────────────
    public void OnShow()
    {
        // 先把布局刷新一遍，底部卡片才能拿到正确的可用高度
        UnityEngine.Canvas.ForceUpdateCanvases();
        Refresh();
        RefreshLoc();
        if (!hintShown && !Want3D)
        {
            hintShown = true;
            AppRoot.I.Toast("地图支持双指缩放 / 滚轮缩放，放大后可拖动");
        }
    }

    bool hintShown;

    public void OnModeChanged()
    {
        // 2D：整块地图（含手势层）显示；3D：整块隐藏，让相机后面的白模露出来
        if (mapViewport != null) mapViewport.gameObject.SetActive(!Want3D);
        if (mapImg != null) mapImg.gameObject.SetActive(!Want3D);
        if (markerLayer != null) markerLayer.gameObject.SetActive(!Want3D);
        if (routeLayer != null) routeLayer.gameObject.SetActive(!Want3D);
        if (modeBtnLabel != null) modeBtnLabel.text = Want3D ? "2D 地图" : "3D 白模";
        if (resetGo != null) resetGo.SetActive(Want3D);
        if (camHintGo != null) camHintGo.SetActive(Want3D);
        if (exitGo != null) exitGo.SetActive(Want3D && AppRoot.I.Floor != 0);
        RefreshFloorTabs();
        RefreshBottom();
    }

    public void Tick(float dt)
    {
        if (!Want3D || AppRoot.I == null || AppRoot.I.Cam == null) return;
        if (!Input.GetMouseButtonUp(0)) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        // 刚拖过视角就不当成点击，避免转完相机顺手弹出一栋楼
        var orbit = AppRoot.I.Orbit;
        bool dragged = orbit != null && orbit.Dragged;
        if (orbit != null) orbit.Dragged = false;
        if (dragged) return;

        Ray ray = AppRoot.I.Cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, 4000f))
        {
            // 室内：点到哪间教室就弹哪间
            var rh = hit.collider.GetComponent<RoomHit>();
            if (rh != null)
            {
                var room = GameData.FindRoom(rh.roomNo);
                if (room != null) ShowRoom(room);
                return;
            }

            var bh = hit.collider.GetComponent<BuildingHit>();
            if (bh != null && !string.IsNullOrEmpty(bh.buildingName))
            {
                var poi = FindPoi(bh.buildingName);
                if (poi == null)
                {
                    poi = new NamedPoi
                    {
                        name = bh.buildingName, x = bh.center.x, z = bh.center.y,
                        levels = 3, height = 12f, area = 0, cat = "教学楼",
                        intro = bh.buildingName + "（暂无详细简介）。"
                    };
                }
                ShowBuilding(poi);
            }
        }
    }

    NamedPoi FindPoi(string name)
    {
        foreach (var p in GameData.Pois) if (p.name == name) return p;
        return null;
    }

    // ── 刷新 ─────────────────────────────────────────────
    public void Refresh()
    {
        if (chipFloor != null) chipFloor.text = AppRoot.I.FloorText();
        BuildMarkers();
        BuildRoute();
        RefreshFloorTabs();
        RefreshBottom();
    }

    public void RefreshLoc()
    {
        if (AppRoot.I == null) return;
        if (chipLoc != null) chipLoc.text = AppRoot.I.LocText();
        if (chipFloor != null) chipFloor.text = AppRoot.I.FloorText();
        if (exitGo != null) exitGo.SetActive(Want3D && AppRoot.I.Floor != 0);

        // 玩家点
        var go = markerLayer != null ? markerLayer.Find("Me") : null;
        if (go == null) return;
        var rt = go.GetComponent<RectTransform>();
        var p = WorldToMap(AppRoot.I.Player.x, AppRoot.I.Player.y);
        Kit.SetC(rt, p.x - MapSize * 0.5f, MapSize * 0.5f - p.y, 0, 0);
        rt.sizeDelta = Vector2.zero;

        // 误差圈
        var acc = go.Find("Acc");
        if (acc != null)
        {
            float ppm = MapSize / GameData.Campus.map.span;
            float d = Mathf.Clamp(AppRoot.I.Loc.err * ppm * 2f, 30f, 260f);
            var art = acc.GetComponent<RectTransform>();
            art.sizeDelta = new Vector2(d, d);
            art.anchoredPosition = Vector2.zero;
        }
    }

    Vector2 WorldToMap(float x, float z)
    {
        var m = GameData.Campus.map;
        float u = (x - m.minX) / m.span;
        float v = (z - m.minZ) / m.span;
        return new Vector2(Mathf.Clamp01(u) * MapSize, (1f - Mathf.Clamp01(v)) * MapSize);
    }

    void BuildMarkers()
    {
        if (markerLayer == null) return;
        for (int i = 0; i < markers.Count; i++) if (markers[i] != null) Destroy(markers[i]);
        markers.Clear();
        pinRts.Clear();

        // 我的位置
        var me = Kit.Node(markerLayer, "Me");
        me.anchorMin = me.anchorMax = new Vector2(0.5f, 0.5f);
        me.pivot = new Vector2(0.5f, 0.5f);
        me.sizeDelta = Vector2.zero;
        markers.Add(me.gameObject);

        var acc = Kit.Img(me, new Color(0.65f, 0.10f, 0.16f, 0.16f), 999);
        acc.sprite = Kit.Circle;
        acc.type = Image.Type.Simple;
        var art = acc.rectTransform;
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
        art.pivot = new Vector2(0.5f, 0.5f);
        art.name = "Acc";
        Kit.SetC(art, 0, 0, 80, 80);
        acc.raycastTarget = false;

        var ring = Kit.Img(me, Color.white, 999);
        ring.sprite = Kit.Circle;
        ring.type = Image.Type.Simple;
        Kit.SetC(ring.rectTransform, 0, 0, 38, 38);
        ring.raycastTarget = false;

        var dot = Kit.Img(me, Theme.Red, 999);
        dot.sprite = Kit.Circle;
        dot.type = Image.Type.Simple;
        Kit.SetC(dot.rectTransform, 0, 0, 26, 26);
        dot.raycastTarget = false;

        // 重要楼栋
        int shown = 0;
        foreach (var poi in GameData.Pois)
        {
            bool important = poi.name == "双理楼" || poi.name.StartsWith("双理楼");
            if (!important)
            {
                if (poi.cat != "教学楼" && poi.cat != "图书馆") continue;
                if (poi.area < 1200f) continue;
            }
            if (!important && shown > 5) continue;
            shown++;

            var pin = Kit.Node(markerLayer, "Pin_" + poi.name);
            pin.anchorMin = pin.anchorMax = new Vector2(0f, 1f);
            pin.pivot = new Vector2(0.5f, 1f);
            var p2 = WorldToMap(poi.x, poi.z);
            pin.anchoredPosition = new Vector2(p2.x, -p2.y);
            pinRts.Add(pin);
            markers.Add(pin.gameObject);

            var b = Kit.Btn(pin, "", 20, new Color(1f, 1f, 1f, 0f), Color.white, 0);
            var brt = b.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = Vector2.zero;
            brt.sizeDelta = new Vector2(important ? 180 : 150, 84);
            var captured = poi;
            b.onClick.AddListener(delegate { ShowBuilding(captured); });

            var head = Kit.Img(pin, important ? Theme.Red : new Color(0.18f, 0.22f, 0.28f, 0.92f), 999);
            head.sprite = Kit.Round(14);
            head.type = Image.Type.Sliced;
            Kit.SetC(head.rectTransform, 0, -20, important ? 156 : 128, 38);
            head.raycastTarget = false;

            var lbl = Kit.Lbl(head.transform, poi.name, important ? 19 : 17, Color.white, TextAnchor.MiddleCenter);
            Kit.Fill(lbl.rectTransform, 4, 0, 4, 0);

            // 小三角
            var tri = Kit.Lbl(pin, "▼", 14, important ? Theme.Red : new Color(0.18f, 0.22f, 0.28f, 0.92f), TextAnchor.MiddleCenter);
            Kit.SetC(tri.rectTransform, 0, -43, 26, 18);
        }

        // 新 pin 建成后按当前缩放比例反向缩一次
        ApplyMarkerScale();
    }

    void BuildRoute()
    {
        for (int i = 0; i < routeSegs.Count; i++) if (routeSegs[i] != null) Destroy(routeSegs[i]);
        routeSegs.Clear();
        if (AppRoot.I == null || AppRoot.I.RoutePts == null || AppRoot.I.RoutePts.Count < 2) return;

        var pts = new List<Vector2>();
        foreach (var w in AppRoot.I.RoutePts)
        {
            if (w.floor != 0) continue;
            pts.Add(WorldToMap(w.pos.x, w.pos.z));
        }
        if (pts.Count < 2) return;

        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector2 a = pts[i], b = pts[i + 1];
            float len = Vector2.Distance(a, b);
            if (len < 1f) continue;
            float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;

            var seg = Kit.Img(routeLayer, new Color(0.96f, 0.98f, 1f, 0.95f), 0);
            var rt = seg.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(a.x, MapSize - a.y);
            rt.sizeDelta = new Vector2(len, 14);
            rt.localRotation = Quaternion.Euler(0, 0, -ang);
            seg.raycastTarget = false;
            routeSegs.Add(seg.gameObject);

            var core = Kit.Img(routeLayer, new Color(0.13f, 0.47f, 0.85f, 1f), 0);
            var crt = core.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0f, 0f);
            crt.pivot = new Vector2(0f, 0.5f);
            crt.anchoredPosition = new Vector2(a.x, MapSize - a.y);
            crt.sizeDelta = new Vector2(len, 8);
            crt.localRotation = Quaternion.Euler(0, 0, -ang);
            core.raycastTarget = false;
            routeSegs.Add(core.gameObject);
        }
    }

    void RefreshBottom()
    {
        if (bottomHost == null) return;
        Kit.Clear(bottomHost);
        var app = AppRoot.I;
        if (app == null) return;

        if (app.Navigating)
        {
            var card = Kit.Card(bottomHost, 40, 0, 1000, CardH());
            var t1 = Kit.Lbl(card, "正在导航 · " + app.NavTarget, 26, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(t1.rectTransform, 36, 28, 700, 36);

            var t2 = Kit.Lbl(card, "剩余 " + app.RemainLen.ToString("0") + " 米　约 " +
                Mathf.Max(1, Mathf.RoundToInt(app.RemainLen / 1.35f / 60f)) + " 分钟　|　" + app.FloorText(),
                24, Theme.TextMid, TextAnchor.MiddleLeft);
            Kit.Set(t2.rectTransform, 36, 78, 930, 34);

            var bar = Kit.Img(card, new Color(0.92f, 0.93f, 0.95f), 6);
            Kit.Set(bar.rectTransform, 36, 132, 928, 12);
            var pct = app.TotalLen > 0.1f ? Mathf.Clamp01(1f - app.RemainLen / app.TotalLen) : 0f;
            var fill = Kit.Img(card, Theme.Red, 6);
            Kit.Set(fill.rectTransform, 36, 132, Mathf.Max(12f, 928 * pct), 12);

            var stop = Kit.Btn(card, "结束导航", 26, new Color(0.94f, 0.945f, 0.955f), Theme.TextDark, 20);
            Kit.Set(stop.GetComponent<RectTransform>(), 36, 172, 440, 88);
            stop.onClick.AddListener(delegate { app.StopNav(); });

            var fast = Kit.Btn(card, "加速 ×" + app.SpeedMul.ToString("0"), 26, Theme.Red, Color.white, 20);
            Kit.Set(fast.GetComponent<RectTransform>(), 500, 172, 464, 88);
            fast.onClick.AddListener(delegate
            {
                app.SpeedMul = app.SpeedMul >= 16f ? 1f : app.SpeedMul * 4f;
                RefreshBottom();
            });
            return;
        }

        if (selRoom != null)
        {
            var card = Kit.Card(bottomHost, 40, 0, 1000, CardH());
            var t1 = Kit.Lbl(card, "双理楼 " + selRoom.no + "　" + selRoom.type, 27, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(t1.rectTransform, 36, 28, 900, 38);
            var t2 = Kit.Lbl(card, selRoom.floor + " 层 · " + (selRoom.side > 0 ? "北侧" : "南侧") +
                " · 可容纳 " + selRoom.cap + " 人 · 距起点 " + selRoom.u.ToString("0") + " m", 23, Theme.TextMid, TextAnchor.MiddleLeft);
            Kit.Set(t2.rectTransform, 36, 78, 930, 34);
            AddGoButtons(card, delegate { app.StartNavRoom(selRoom); });
            return;
        }

        if (selPoi != null)
        {
            var card = Kit.Card(bottomHost, 40, 0, 1000, CardH());
            var cat = Kit.Pnl(card, "Cat", Theme.RedSoft, 999);
            Kit.Set(cat, 36, 30, 130, 42);
            var ct = Kit.Lbl(cat, selPoi.cat, 20, Theme.Red, TextAnchor.MiddleCenter);
            Kit.Fill(ct.rectTransform, 0, 0, 0, 0);

            var t1 = Kit.Lbl(card, selPoi.name, 30, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(t1.rectTransform, 184, 26, 700, 46);
            var t2 = Kit.Lbl(card, "共 " + selPoi.levels + " 层 · 占地约 " + selPoi.area.ToString("0") + " ㎡", 22, Theme.TextMid, TextAnchor.MiddleLeft);
            Kit.Set(t2.rectTransform, 36, 90, 900, 32);
            var t3 = Kit.Lbl(card, ShortText(selPoi.intro, 46), 22, Theme.TextGray, TextAnchor.UpperLeft);
            Kit.Set(t3.rectTransform, 36, 128, 928, 66);

            AddGoButtons(card, delegate { app.StartNavPoi(selPoi); });
            return;
        }

        // 空闲：快捷入口
        var idleCard = Kit.Card(bottomHost, 40, 0, 1000, CardH());
        var h = Kit.Lbl(idleCard, "常用地点", 26, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(h.rectTransform, 36, 24, 400, 36);
        var more = Kit.Lbl(idleCard, "点击地图上的红色标记可查看楼栋详情", 20, Theme.TextGray, TextAnchor.MiddleRight);
        Kit.Set(more.rectTransform, 380, 28, 584, 30);

        string[] names = { "双理楼", "重韶图书馆", "第一教学大楼", "第二教学大楼" };
        for (int i = 0; i < names.Length; i++)
        {
            string label = names[i];
            var b = Kit.Btn(idleCard, label, 22, new Color(0.96f, 0.965f, 0.975f), Theme.TextDark, 18);
            Kit.Set(b.GetComponent<RectTransform>(), 36 + (i % 2) * 468, 76 + (i / 2) * 96, 448, 80);
            b.onClick.AddListener(delegate
            {
                var p = FindPoi(label);
                if (p != null) { selPoi = p; selRoom = null; ShowBuilding(p); }
            });
        }
    }

    void AddGoButtons(RectTransform card, System.Action go)
    {
        var goBtn = Kit.Btn(card, "导航到这里", 26, Theme.Red, Color.white, 20);
        Kit.Set(goBtn.GetComponent<RectTransform>(), 36, 196, 600, 84);
        goBtn.onClick.AddListener(delegate { CloseSheet(); if (go != null) go(); });

        var info = Kit.Btn(card, "查看详情", 26, new Color(0.94f, 0.945f, 0.955f), Theme.TextDark, 20);
        Kit.Set(info.GetComponent<RectTransform>(), 656, 196, 308, 84);
        info.onClick.AddListener(delegate
        {
            if (selRoom != null) ShowRoom(selRoom);
            else if (selPoi != null) ShowBuilding(selPoi);
        });
    }

    static string ShortText(string s, int n)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Length <= n ? s : s.Substring(0, n) + "…";
    }

    // ── 搜索 ─────────────────────────────────────────────
    void OnSearchChanged(string v)
    {
        if (resultCard == null) return;
        v = (v ?? "").Trim();
        if (v.Length == 0) { resultCard.SetActive(false); return; }

        Kit.Clear(resultList);
        resultCard.SetActive(true);

        int count = 0;
        float y = 0f;

        foreach (var r in GameData.Rooms)
        {
            if (!(r.no.Contains(v) || ("双理楼" + r.no).Contains(v))) continue;
            AddResultRow(y, "双理楼 " + r.no, r.floor + "F · " + r.type + " · " + r.cap + " 人", Theme.Red,
                delegate { resultCard.SetActive(false); search.text = ""; ShowRoom(r); });
            y -= 96f; count++;
            if (count >= 6) break;
        }

        foreach (var p in GameData.Pois)
        {
            if (count >= 8) break;
            if (!p.name.Contains(v) && !(p.cat != null && p.cat.Contains(v))) continue;
            AddResultRow(y, p.name, p.cat + " · " + p.levels + " 层", Theme.TextMid,
                delegate { resultCard.SetActive(false); search.text = ""; ShowBuilding(p); });
            y -= 96f; count++;
        }

        if (count == 0)
        {
            var t = Kit.Lbl(resultList, "没有找到「" + v + "」", 24, Theme.TextGray, TextAnchor.MiddleCenter);
            Kit.Set(t.rectTransform, 0, 20, 952, 60);
        }

        Kit.Set(resultCard.GetComponent<RectTransform>(), 40, 250, 1000, Mathf.Min(640f, 34f + count * 96f));
    }

    void AddResultRow(float y, string title, string sub, Color barColor, System.Action onClick)
    {
        var row = Kit.Pnl(resultList, "Row", new Color(1f, 1f, 1f, 0f), 0);
        Kit.Set(row, 0, -y, 952, 92);
        var b = row.gameObject.AddComponent<Button>();
        var img = row.GetComponent<Image>();
        img.raycastTarget = true;
        b.targetGraphic = img;
        b.onClick.AddListener(delegate { onClick(); });

        var bar = Kit.Img(row, barColor, 999);
        Kit.Set(bar.rectTransform, 4, 24, 6, 46);

        var t1 = Kit.Lbl(row, title, 26, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(t1.rectTransform, 26, 14, 700, 36);
        var t2 = Kit.Lbl(row, sub, 20, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(t2.rectTransform, 26, 52, 700, 28);
        var arrow = Kit.Lbl(row, ">", 24, Theme.TextGray, TextAnchor.MiddleRight);
        Kit.Set(arrow.rectTransform, 880, 30, 50, 32);
    }

    // ── 弹层：楼栋 / 教室 ───────────────────────────────
    void OpenSheet(string title, string subtitle, float height)
    {
        CloseSheet();
        sheet = Kit.Full(AppRoot.I.Root, "Sheet").gameObject;
        var scrim = Kit.Pnl(sheet.transform, "Scrim", new Color(0f, 0f, 0f, 0.45f), 0);
        Kit.Fill(scrim, 0, 0, 0, 0);
        var sb = scrim.gameObject.AddComponent<Button>();
        sb.targetGraphic = scrim.GetComponent<Image>();
        sb.onClick.AddListener(delegate { if (sheetBack != null) { var a = sheetBack; sheetBack = null; a(); } else CloseSheet(); });

        var bg = Kit.Pnl(sheet.transform, "Body", Color.white, 36);
        var rt = bg.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, height);

        var handle = Kit.Img(bg, new Color(0.85f, 0.86f, 0.88f), 999);
        Kit.SetC(handle.rectTransform, 0f, -22f, 110f, 8f);

        var t1 = Kit.Lbl(bg, title, 32, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(t1.rectTransform, 44, 40, 760, 44);
        if (!string.IsNullOrEmpty(subtitle))
        {
            var t2 = Kit.Lbl(bg, subtitle, 22, Theme.TextGray, TextAnchor.MiddleLeft);
            Kit.Set(t2.rectTransform, 44, 86, 900, 30);
        }

        var close = Kit.Btn(bg, "关闭", 22, new Color(0.94f, 0.945f, 0.955f), Theme.TextMid, 999);
        Kit.Set(close.GetComponent<RectTransform>(), 900, 40, 130, 56);
        close.onClick.AddListener(CloseSheet);
    }

    public void CloseSheet()
    {
        if (sheet != null) Destroy(sheet);
        sheet = null;
        sheetBack = null;
    }

    void ShowBuilding(NamedPoi poi)
    {
        selPoi = poi;
        selRoom = null;
        ShowBuildingInfo(poi);
        RefreshBottom();
    }

    void ShowBuildingInfo(NamedPoi poi)
    {
        OpenSheet(poi.name, poi.cat + " · " + poi.levels + " 层 · 占地 " + poi.area.ToString("0") + " ㎡", 1180f);
        var body = sheet.transform.Find("Body");

        var intro = Kit.Lbl(body, poi.intro, 24, Theme.TextMid, TextAnchor.UpperLeft);
        Kit.Set(intro.rectTransform, 44, 136, 992, 220);

        Kit.HLine(body, 44, 372, 992, Theme.Line);

        var sh = Kit.Lbl(body, "楼栋信息", 26, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(sh.rectTransform, 44, 392, 400, 36);

        string[,] rows = {
            { "建筑层数", poi.levels + " 层" },
            { "建筑高度", poi.height.ToString("0.0") + " 米" },
            { "占地面积", poi.area.ToString("0") + " 平方米" },
            { "经纬度", "WGS84 · " + CampusPos(poi) },
        };
        float y = 440f;
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            var k = Kit.Lbl(body, rows[i, 0], 22, Theme.TextGray, TextAnchor.MiddleLeft);
            Kit.Set(k.rectTransform, 44, y, 220, 32);
            var v = Kit.Lbl(body, rows[i, 1], 22, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(v.rectTransform, 280, y, 740, 32);
            y += 52f;
        }

        Kit.HLine(body, 44, y + 8, 992, Theme.Line);

        var fh = Kit.Lbl(body, "选择楼层", 26, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(fh.rectTransform, 44, y + 28, 400, 36);

        bool hasIndoor = poi.name.StartsWith("双理楼");
        var note = Kit.Lbl(body, hasIndoor ? "本项目在 4F、5F 部署了 7 台蓝牙信标，可选择楼层查看教室"
            : "该楼暂未部署室内定位，可导航到楼下", 20, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(note.rectTransform, 44, y + 66, 992, 30);

        int floors = Mathf.Clamp(poi.levels, 1, 9);
        float bx = 44f, by = y + 110f;
        for (int f = 1; f <= floors; f++)
        {
            int ff = f;
            bool enabled = hasIndoor && (f == 4 || f == 5);
            var col = enabled ? Theme.Red : new Color(0.93f, 0.94f, 0.95f);
            var fg = enabled ? Color.white : Theme.TextGray;
            var b = Kit.Btn(body, f + "F", 24, col, fg, 16);
            Kit.Set(b.GetComponent<RectTransform>(), bx, by, 108, 76);
            if (enabled) b.onClick.AddListener(delegate { ShowFloorRooms(poi, ff); });
            else b.onClick.AddListener(delegate { AppRoot.I.Toast("该层未部署信标，暂不提供室内导航"); });
            bx += 120f;
            if (bx > 900f) { bx = 44f; by += 92f; }
        }

        var nav = Kit.Btn(body, "从当前位置导航到这里", 28, Theme.Red, Color.white, 20);
        Kit.Set(nav.GetComponent<RectTransform>(), 44, 960, 992, 96);
        nav.onClick.AddListener(delegate { CloseSheet(); AppRoot.I.StartNavPoi(poi); });

        if (hasIndoor)
        {
            var enter = Kit.Btn(body, "查看双理楼 4F 室内 3D 模型", 26, Theme.RedSoft, Theme.Red, 20);
            Kit.Set(enter.GetComponent<RectTransform>(), 44, 1066, 992, 84);
            enter.onClick.AddListener(delegate
            {
                CloseSheet();
                AppRoot.I.EnterFloor(4);
            });
        }
    }

    string CampusPos(NamedPoi poi)
    {
        var m = GameData.Campus.map;
        // 局部米制 -> 经纬度（等距圆柱反算）
        double lat = m.originLat + poi.z / 111320.0;
        double lon = m.originLon + poi.x / (111320.0 * System.Math.Cos(m.originLat * System.Math.PI / 180.0));
        return lat.ToString("0.000000") + ", " + lon.ToString("0.000000");
    }

    void ShowFloorRooms(NamedPoi poi, int floor)
    {
        var rooms = new List<RoomInfo>();
        foreach (var r in GameData.Rooms) if (r.floor == floor) rooms.Add(r);
        rooms.Sort(delegate (RoomInfo a, RoomInfo b) { return string.Compare(a.no, b.no); });

        OpenSheet("双理楼 " + floor + "F 教室", "共 " + rooms.Count + " 间 · 东侧走廊", 1300f);
        sheetBack = delegate { ShowBuildingInfo(poi); };
        var body = sheet.transform.Find("Body");

        var back = Kit.Btn(body, "‹ 返回楼栋", 22, new Color(0.94f, 0.945f, 0.955f), Theme.TextMid, 14);
        Kit.Set(back.GetComponent<RectTransform>(), 44, 126, 200, 56);
        back.onClick.AddListener(delegate { ShowBuildingInfo(poi); });

        // 直接进这一层的 3D 室内模型（走廊 / 教室 / 信标都是实体）
        var enter = Kit.Btn(body, "查看 " + floor + "F 室内 3D 模型", 22, Theme.Red, Color.white, 14);
        Kit.Set(enter.GetComponent<RectTransform>(), 262, 126, 400, 56);
        enter.onClick.AddListener(delegate
        {
            CloseSheet();
            AppRoot.I.EnterFloor(floor);
        });

        var scroll = Kit.Scroll(body, out var content);
        var srt = scroll.GetComponent<RectTransform>();
        Kit.Set(srt, 32, 196, 1016, 940);
        content.sizeDelta = new Vector2(0f, rooms.Count * 132f + 20f);

        for (int i = 0; i < rooms.Count; i++)
        {
            var r = rooms[i];
            var row = Kit.Pnl(content, "Room", i % 2 == 0 ? Color.white : new Color(0.975f, 0.978f, 0.982f), 0);
            Kit.Set(row, 0, i * 132f, 992, 126);
            var b = row.gameObject.AddComponent<Button>();
            var img = row.GetComponent<Image>();
            img.raycastTarget = true;
            b.targetGraphic = img;
            var captured = r;
            b.onClick.AddListener(delegate { ShowRoom(captured); });

            var no = Kit.Lbl(row, r.no, 30, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(no.rectTransform, 24, 22, 140, 40);
            var ty = Kit.Lbl(row, r.type + " · " + r.cap + " 人", 22, Theme.TextMid, TextAnchor.MiddleLeft);
            Kit.Set(ty.rectTransform, 24, 68, 500, 30);
            var pos = Kit.Lbl(row, r.side > 0 ? "北侧 · u=" + r.u.ToString("0") : "南侧 · u=" + r.u.ToString("0"), 20, Theme.TextGray, TextAnchor.MiddleLeft);
            Kit.Set(pos.rectTransform, 520, 68, 320, 30);

            bool busy = GameData.CoursesOf(r.no, GameData.TodayIndex(), GameData.Sem).Count > 0;
            var tag = Kit.Pnl(row, "Tag", busy ? new Color(1f, 0.94f, 0.90f) : new Color(0.91f, 0.96f, 0.92f), 999);
            Kit.Set(tag, 780, 46, 168, 44);
            var tt = Kit.Lbl(tag, busy ? "今日有课" : "今日空闲", 20, busy ? Theme.Amber : Theme.Green, TextAnchor.MiddleCenter);
            Kit.Fill(tt.rectTransform, 0, 0, 0, 0);

            var arrow = Kit.Lbl(row, ">", 22, Theme.TextGray, TextAnchor.MiddleRight);
            Kit.Set(arrow.rectTransform, 950, 48, 30, 30);
        }
    }

    void ShowRoom(RoomInfo room)
    {
        selRoom = room;
        selPoi = null;

        OpenSheet("双理楼 " + room.no, room.type + " · " + room.floor + "F · 可容纳 " + room.cap + " 人", 1240f);
        var body = sheet.transform.Find("Body");

        var back = Kit.Btn(body, "‹ 返回教室列表", 22, new Color(0.94f, 0.945f, 0.955f), Theme.TextMid, 14);
        Kit.Set(back.GetComponent<RectTransform>(), 44, 126, 240, 56);
        back.onClick.AddListener(delegate
        {
            var poi = FindPoi("双理楼");
            if (poi != null) ShowFloorRooms(poi, room.floor);
        });

        string[,] info = {
            { "教室位置", "东侧走廊 " + (room.side > 0 ? "北面" : "南面") + "，距楼梯口 " + room.u.ToString("0") + " 米" },
            { "坐标（校园）", "X " + RoomX(room).ToString("0.00") + "　Z " + RoomZ(room).ToString("0.00") + "　Y " + ((room.floor - 1) * GameData.FloorH).ToString("0.00") },
            { "设备", room.note + " · 多媒体 / 空调" },
        };
        float y = 200f;
        for (int i = 0; i < info.GetLength(0); i++)
        {
            var k = Kit.Lbl(body, info[i, 0], 22, Theme.TextGray, TextAnchor.UpperLeft);
            Kit.Set(k.rectTransform, 44, y, 200, 32);
            var v = Kit.Lbl(body, info[i, 1], 22, Theme.TextDark, TextAnchor.UpperLeft);
            Kit.Set(v.rectTransform, 250, y, 780, 60);
            y += 68f;
        }

        Kit.HLine(body, 44, y + 6, 992, Theme.Line);

        var th = Kit.Lbl(body, "今日课表 · " + GameData.DayName[GameData.TodayIndex()], 26, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(th.rectTransform, 44, y + 30, 600, 36);

        var courses = GameData.CoursesOf(room.no, GameData.TodayIndex(), GameData.Sem);
        float cy = y + 86f;
        if (courses.Count == 0)
        {
            var empty = Kit.Pnl(body, "Empty", new Color(0.96f, 0.97f, 0.98f), 18);
            Kit.Set(empty, 44, cy, 992, 120);
            var et = Kit.Lbl(empty, "今天这间教室没有排课，可自由使用", 24, Theme.TextGray, TextAnchor.MiddleCenter);
            Kit.Fill(et.rectTransform, 0, 0, 0, 0);
            cy += 140f;
        }
        else
        {
            foreach (var c in courses)
            {
                var row = Kit.Pnl(body, "Course", new Color(0.98f, 0.98f, 0.99f), 18);
                Kit.Set(row, 44, cy, 992, 132);
                var bar = Kit.Img(row, CourseColor(c.color), 999);
                Kit.Set(bar.rectTransform, 0, 16, 8, 100);

                var time = Kit.Lbl(row, "第 " + c.start + "-" + c.end + " 节\n" + GameData.PeriodRange(c.start, c.end),
                    20, Theme.TextMid, TextAnchor.MiddleLeft);
                Kit.Set(time.rectTransform, 26, 22, 210, 90);

                var nm = Kit.Lbl(row, c.name, 26, Theme.TextDark, TextAnchor.MiddleLeft);
                Kit.Set(nm.rectTransform, 250, 20, 700, 40);
                var sub = Kit.Lbl(row, c.teacher + " · " + c.cls, 21, Theme.TextGray, TextAnchor.MiddleLeft);
                Kit.Set(sub.rectTransform, 250, 64, 700, 32);

                cy += 144f;
            }
        }

        var nav = Kit.Btn(body, "导航到 " + room.no, 28, Theme.Red, Color.white, 20);
        Kit.Set(nav.GetComponent<RectTransform>(), 44, cy + 12, 992, 96);
        nav.onClick.AddListener(delegate
        {
            CloseSheet();
            Want3D = true;
            AppRoot.I.StartNavRoom(room);
        });

        RefreshBottom();
    }

    float RoomX(RoomInfo r)
    {
        var w = IndoorFloor.ToWorld(r.floor, r.u, r.side * 1.15f);
        return w.x;
    }
    float RoomZ(RoomInfo r)
    {
        var w = IndoorFloor.ToWorld(r.floor, r.u, r.side * 1.15f);
        return w.z;
    }

    public static Color CourseColor(int i)
    {
        Color[] c = {
            new Color(0.78f, 0.29f, 0.33f), new Color(0.20f, 0.45f, 0.68f),
            new Color(0.22f, 0.56f, 0.46f), new Color(0.72f, 0.48f, 0.20f),
            new Color(0.44f, 0.36f, 0.66f), new Color(0.24f, 0.52f, 0.60f),
            new Color(0.64f, 0.36f, 0.52f), new Color(0.35f, 0.50f, 0.28f)
        };
        return c[Mathf.Abs(i) % c.Length];
    }
}
