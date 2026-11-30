using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>管理后台：POI / 信标 / 地图资源</summary>
public class AdminPage : MonoBehaviour
{
    public GameObject RootGo;
    int tab;
    RectTransform body;
    Text[] tabLabels;
    GameObject modal;

    public void Build(Transform parent)
    {
        RootGo = Kit.Full(parent, "AdminPage").gameObject;

        var bg = Kit.Pnl(RootGo.transform, "Bg", Theme.Bg, 0);
        Kit.Fill(bg, 0, 0, 0, 0);

        var hd = Kit.Pnl(RootGo.transform, "Header", Color.white, 0);
        Kit.Set(hd, 0, 0, 1080, 230);

        var back = Kit.Btn(hd, "‹ 返回", 24, new Color(0.95f, 0.955f, 0.965f), Theme.TextMid, 14);
        Kit.Set(back.GetComponent<RectTransform>(), 32, 36, 132, 64);
        back.onClick.AddListener(delegate { AppRoot.I.GoPage(2); });

        var t = Kit.Lbl(hd, "管理后台", 36, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(t.rectTransform, 190, 36, 500, 52);

        var sub = Kit.Lbl(hd, "维护 POI、信标与地图资源（本地演示数据，修改即时生效）", 20, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(sub.rectTransform, 192, 88, 860, 30);

        // 分段标签
        var seg = Kit.Node(hd, "Seg");
        Kit.Set(seg, 40, 140, 1000, 76);
        tabLabels = new Text[3];
        string[] names = { "POI 管理", "信标管理", "地图资源" };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            var b = Kit.Btn(seg, names[i], 24, new Color(0.95f, 0.955f, 0.965f), Theme.TextMid, 999);
            Kit.Set(b.GetComponent<RectTransform>(), i * 336, 0, 324, 72);
            b.onClick.AddListener(delegate { tab = idx; Rebuild(); });
            tabLabels[i] = b.GetComponentInChildren<Text>();
        }

        body = Kit.Node(RootGo.transform, "Body");
        Kit.Stretch(body, 0f, 244f, 0f, AppRoot.TabH);

        RootGo.SetActive(false);
    }

    public void OnShow()
    {
        Rebuild();
    }

    void Rebuild()
    {
        for (int i = 0; i < tabLabels.Length; i++)
            tabLabels[i].color = i == tab ? Theme.Red : Theme.TextMid;

        Kit.Clear(body);
        if (tab == 0) BuildPoi();
        else if (tab == 1) BuildBeacon();
        else BuildMap();
    }

    RectTransform MakeScroll(float y, float h, out RectTransform content)
    {
        var scroll = Kit.Scroll(body, out content);
        var srt = scroll.GetComponent<RectTransform>();
        // 只固定顶边，高度跟着 body 走（屏幕变高时列表跟着变长）
        Kit.Stretch(srt, 24f, y, 24f, 8f);
        var img = scroll.gameObject.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0f);
        return srt;
    }

    // ── POI ──────────────────────────────────────────────
    void BuildPoi()
    {
        RectTransform content;
        MakeScroll(96, 1440, out content);

        var add = Kit.Btn(body, "＋ 新增 POI", 24, Theme.Red, Color.white, 16);
        Kit.Set(add.GetComponent<RectTransform>(), 24, 20, 260, 64);
        add.onClick.AddListener(delegate { EditPoi(null); });

        var cnt = Kit.Lbl(body, "共 " + GameData.Pois.Count + " 个兴趣点", 22, Theme.TextGray, TextAnchor.MiddleRight);
        Kit.Set(cnt.rectTransform, 700, 36, 330, 32);

        content.sizeDelta = new Vector2(0f, GameData.Pois.Count * 132f + 20f);

        for (int i = 0; i < GameData.Pois.Count; i++)
        {
            var p = GameData.Pois[i];
            var row = Kit.Pnl(content, "PoiRow", Color.white, 16);
            Kit.Set(row, 8, i * 132f + 4f, 1016, 124);

            var cat = Kit.Pnl(row, "Cat", Theme.RedSoft, 999);
            Kit.Set(cat, 20, 22, 104, 40);
            var ct = Kit.Lbl(cat, string.IsNullOrEmpty(p.cat) ? "其他" : p.cat, 18, Theme.Red, TextAnchor.MiddleCenter);
            Kit.Fill(ct.rectTransform, 0, 0, 0, 0);

            var nm = Kit.Lbl(row, p.name, 26, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(nm.rectTransform, 136, 20, 560, 38);

            var pos = Kit.Lbl(row, "X " + p.x.ToString("0.0") + "　Z " + p.z.ToString("0.0") + "　" + p.levels + " 层", 20, Theme.TextGray, TextAnchor.MiddleLeft);
            Kit.Set(pos.rectTransform, 136, 62, 620, 32);

            var edit = Kit.Btn(row, "编辑", 22, new Color(0.95f, 0.955f, 0.965f), Theme.TextDark, 14);
            Kit.Set(edit.GetComponent<RectTransform>(), 860, 40, 132, 60);
            var captured = p;
            edit.onClick.AddListener(delegate { EditPoi(captured); });
        }
    }

    void EditPoi(NamedPoi p)
    {
        bool isNew = p == null;
        if (isNew) p = new NamedPoi { name = "", cat = "其他", x = 300f, z = 30f, levels = 3, height = 12f, area = 0, intro = "" };

        OpenModal(isNew ? "新增 POI" : "编辑 POI", 900f);
        var dlg = modal.transform.Find("Dialog");

        var f1 = AddField(dlg, "名称", p.name, 130f);
        var f2 = AddField(dlg, "类别", p.cat, 250f);
        var f3 = AddField(dlg, "X（东向，米）", p.x.ToString("0.0"), 370f);
        var f4 = AddField(dlg, "Z（北向，米）", p.z.ToString("0.0"), 490f);

        var save = Kit.Btn(dlg, "保 存", 26, Theme.Red, Color.white, 18);
        Kit.Set(save.GetComponent<RectTransform>(), 44, 620, 400, 92);
        var captured = p;
        save.onClick.AddListener(delegate
        {
            captured.name = string.IsNullOrEmpty(f1.text) ? "未命名 POI" : f1.text;
            captured.cat = string.IsNullOrEmpty(f2.text) ? "其他" : f2.text;
            float xx, zz;
            if (float.TryParse(f3.text, out xx)) captured.x = xx;
            if (float.TryParse(f4.text, out zz)) captured.z = zz;
            if (isNew) GameData.Pois.Add(captured);
            GameData.SaveAdmin();
            CloseModal();
            Rebuild();
            AppRoot.I.Toast(isNew ? "已新增 POI：" + captured.name : "已保存：" + captured.name);
        });

        var del = Kit.Btn(dlg, "删 除", 26, new Color(1f, 0.95f, 0.95f), Theme.Red, 18);
        Kit.Set(del.GetComponent<RectTransform>(), 468, 620, 400, 92);
        del.onClick.AddListener(delegate
        {
            if (isNew) { CloseModal(); return; }
            GameData.Pois.Remove(captured);
            GameData.SaveAdmin();
            CloseModal();
            Rebuild();
            AppRoot.I.Toast("已删除 POI：" + captured.name);
        });
    }

    InputField AddField(Transform dlg, string label, string value, float y)
    {
        var l = Kit.Lbl(dlg, label, 22, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(l.rectTransform, 44, y, 300, 32);
        var inp = Kit.Inp(dlg, label, false, new Color(0.96f, 0.965f, 0.975f), Theme.TextDark);
        Kit.Set(inp.GetComponent<RectTransform>(), 44, y + 36, 824, 84);
        inp.text = value;
        return inp;
    }

    // ── 信标 ─────────────────────────────────────────────
    void BuildBeacon()
    {
        RectTransform content;
        MakeScroll(100, 1440, out content);

        var cnt = Kit.Lbl(body, "共 " + GameData.Beacons.Count + " 台 · 点击状态可切换在网/停用", 22, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(cnt.rectTransform, 32, 32, 900, 32);

        content.sizeDelta = new Vector2(0f, GameData.Beacons.Count * 168f + 20f);

        for (int i = 0; i < GameData.Beacons.Count; i++)
        {
            var b = GameData.Beacons[i];
            var row = Kit.Pnl(content, "BeaconRow", Color.white, 16);
            Kit.Set(row, 8, i * 168f + 6f, 1016, 156);

            var dot = Kit.Img(row, b.status == 1 ? Theme.Green : new Color(0.72f, 0.74f, 0.77f), 6);
            Kit.Set(dot.rectTransform, 22, 30, 12, 12);

            var code = Kit.Lbl(row, b.code, 27, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(code.rectTransform, 46, 18, 300, 40);

            var mac = Kit.Lbl(row, b.mac, 20, Theme.TextGray, TextAnchor.MiddleLeft);
            Kit.Set(mac.rectTransform, 46, 62, 420, 30);

            var loc = Kit.Lbl(row, b.floor + "F · u=" + b.u.ToString("0") + " v=" + b.v.ToString("0.00") +
                " h=" + b.h.ToString("0.00") + " m · " + b.volt.ToString("0.00") + " V", 19, Theme.TextMid, TextAnchor.MiddleLeft);
            Kit.Set(loc.rectTransform, 46, 98, 620, 30);

            var st = Kit.Btn(row, b.status == 1 ? "在网" : "停用", 21,
                b.status == 1 ? new Color(0.90f, 0.96f, 0.92f) : new Color(0.95f, 0.95f, 0.96f),
                b.status == 1 ? Theme.Green : Theme.TextGray, 999);
            Kit.Set(st.GetComponent<RectTransform>(), 690, 40, 140, 62);
            var captured = b;
            st.onClick.AddListener(delegate
            {
                captured.status = captured.status == 1 ? 0 : 1;
                GameData.SaveAdmin();
                Rebuild();
                AppRoot.I.Toast(captured.code + " 已切换为" + (captured.status == 1 ? "在网" : "停用"));
            });

            var ed = Kit.Btn(row, "编辑", 22, new Color(0.95f, 0.955f, 0.965f), Theme.TextDark, 14);
            Kit.Set(ed.GetComponent<RectTransform>(), 848, 40, 140, 62);
            ed.onClick.AddListener(delegate { EditBeacon(captured); });
        }
    }

    void EditBeacon(BeaconInfo b)
    {
        OpenModal("编辑信标 · " + b.code, 820f);
        var dlg = modal.transform.Find("Dialog");

        var f1 = AddField(dlg, "电量（V）", b.volt.ToString("0.00"), 120f);
        var f2 = AddField(dlg, "安装高度 h（m）", b.h.ToString("0.00"), 240f);
        var f3 = AddField(dlg, "沿走廊位置 u（m）", b.u.ToString("0.0"), 360f);

        var info = Kit.Lbl(dlg, "Major " + b.major + " / Minor " + b.minor + "　MAC " + b.mac, 20, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(info.rectTransform, 44, 490, 824, 30);

        var save = Kit.Btn(dlg, "保 存", 26, Theme.Red, Color.white, 18);
        Kit.Set(save.GetComponent<RectTransform>(), 44, 560, 824, 92);
        var captured = b;
        save.onClick.AddListener(delegate
        {
            float v;
            if (float.TryParse(f1.text, out v)) captured.volt = v;
            if (float.TryParse(f2.text, out v)) captured.h = v;
            if (float.TryParse(f3.text, out v)) captured.u = v;
            GameData.SaveAdmin();
            CloseModal();
            Rebuild();
            AppRoot.I.Toast("已保存信标：" + captured.code);
        });
    }

    // ── 地图资源 ──────────────────────────────────────────
    void BuildMap()
    {
        RectTransform content;
        MakeScroll(30, 1500, out content);
        content.sizeDelta = new Vector2(0f, 3 * 200f + 40f);

        string[][] res = {
            new[] { "卫星底图", "map_campus.png · 2280 × 2280 · 1.2 MB", "已加载", "2D 地图与 3D 地面纹理共用此贴图" },
            new[] { "白模数据", "campus.json · 129 栋建筑 · 26 KB", "已加载", "含轮廓、层数、高度，坐标系与台账一致" },
            new[] { "室内楼层", "双理楼 4F / 5F · 走廊 90 m · 信标 7 台", "已加载", "楼层尺寸、教室分布、信标位置" },
        };

        for (int i = 0; i < res.Length; i++)
        {
            var row = Kit.Pnl(content, "ResRow", Color.white, 16);
            Kit.Set(row, 8, i * 200f + 8f, 1016, 184);

            var icon = Kit.Pnl(row, "Icon", Theme.RedSoft, 16);
            Kit.Set(icon, 24, 28, 96, 96);
            var it = Kit.Lbl(icon, "图", 34, Theme.Red, TextAnchor.MiddleCenter);
            Kit.Fill(it.rectTransform, 0, 0, 0, 0);

            var nm = Kit.Lbl(row, res[i][0], 27, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(nm.rectTransform, 144, 26, 400, 40);

            var sz = Kit.Lbl(row, res[i][1], 19, Theme.TextMid, TextAnchor.MiddleLeft);
            Kit.Set(sz.rectTransform, 144, 68, 520, 28);

            var ds = Kit.Lbl(row, res[i][3], 19, Theme.TextGray, TextAnchor.MiddleLeft);
            Kit.Set(ds.rectTransform, 144, 104, 620, 28);

            var tag = Kit.Pnl(row, "Tag", new Color(0.90f, 0.96f, 0.92f), 999);
            Kit.Set(tag, 760, 26, 124, 42);
            var tt = Kit.Lbl(tag, res[i][2], 19, Theme.Green, TextAnchor.MiddleCenter);
            Kit.Fill(tt.rectTransform, 0, 0, 0, 0);

            var btn = Kit.Btn(row, "重新加载", 20, new Color(0.95f, 0.955f, 0.965f), Theme.TextDark, 14);
            Kit.Set(btn.GetComponent<RectTransform>(), 700, 100, 184, 56);
            string name = res[i][0];
            btn.onClick.AddListener(delegate { AppRoot.I.Toast(name + " 已重新加载（本地资源）"); });
        }
    }

    void OpenModal(string title, float h)
    {
        CloseModal();
        modal = Kit.Full(AppRoot.I.Root, "Modal").gameObject;
        var scrim = Kit.Pnl(modal.transform, "Scrim", new Color(0f, 0f, 0f, 0.5f), 0);
        Kit.Fill(scrim, 0, 0, 0, 0);
        var sb = scrim.gameObject.AddComponent<Button>();
        sb.targetGraphic = scrim.GetComponent<Image>();
        sb.onClick.AddListener(CloseModal);

        var dlg = Kit.Pnl(modal.transform, "Dialog", Color.white, 28);
        Kit.SetC(dlg.GetComponent<RectTransform>(), 0f, 30f, 920f, h);

        var t = Kit.Lbl(dlg, title, 32, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(t.rectTransform, 44, 36, 800, 46);

        var close = Kit.Btn(dlg, "取消", 22, new Color(0.95f, 0.955f, 0.965f), Theme.TextMid, 14);
        Kit.Set(close.GetComponent<RectTransform>(), 740, 36, 136, 56);
        close.onClick.AddListener(CloseModal);
    }

    void CloseModal()
    {
        if (modal != null) Destroy(modal);
        modal = null;
    }
}
