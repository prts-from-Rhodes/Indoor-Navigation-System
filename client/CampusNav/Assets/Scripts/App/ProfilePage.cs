using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>第三页：个人主页（信息 / 学习 / 账户 / 导航记录）</summary>
public class ProfilePage : MonoBehaviour
{
    public GameObject RootGo;
    GameObject modal;
    Text recordSub;

    public void Build(Transform parent)
    {
        RootGo = Kit.Full(parent, "ProfilePage").gameObject;

        var bg = Kit.Pnl(RootGo.transform, "Bg", Theme.Bg, 0);
        Kit.Fill(bg, 0, 0, 0, 0);

        BuildHeader();

        // 内容区：滚动（1920 的模拟器上也能翻到最后一张卡）
        RectTransform content;
        var sc = Kit.Scroll(RootGo.transform, out content);
        Kit.Stretch(sc.GetComponent<RectTransform>(), 0f, 490f, 0f, AppRoot.TabH);
        content.sizeDelta = new Vector2(0f, 1460f);

        BuildInfoCard(content);
        BuildStudyCard(content);
        BuildAccountCard(content);

        RootGo.SetActive(false);
    }

    void BuildHeader()
    {
        var hd = Kit.Pnl(RootGo.transform, "Header", Theme.Red, 0);
        Kit.Set(hd, 0, 0, 1080, 470);

        var avatar = Kit.Pnl(hd, "Avatar", Color.white, 20);
        avatar.GetComponent<Image>().sprite = Kit.Circle;
        avatar.GetComponent<Image>().type = Image.Type.Simple;
        Kit.SetC(avatar.GetComponent<RectTransform>(), -380f, 20f, 152f, 152f);
        var init = Kit.Lbl(avatar, GameData.Student.name.Substring(0, 1), 64, Theme.Red, TextAnchor.MiddleCenter);
        Kit.Fill(init.rectTransform, 0, 0, 0, 0);

        var nm = Kit.Lbl(hd, GameData.Student.name, 44, Color.white, TextAnchor.MiddleLeft);
        Kit.Set(nm.rectTransform, 268, 96, 500, 56);

        var sid = Kit.Lbl(hd, "学号 " + GameData.Student.sid, 24, new Color(1f, 1f, 1f, 0.82f), TextAnchor.MiddleLeft);
        Kit.Set(sid.rectTransform, 270, 156, 600, 32);

        var cls = Kit.Lbl(hd, GameData.Student.cls, 24, new Color(1f, 1f, 1f, 0.82f), TextAnchor.MiddleLeft);
        Kit.Set(cls.rectTransform, 270, 198, 700, 32);

        var p1 = Kit.Pnl(hd, "P1", new Color(1f, 1f, 1f, 0.18f), 999);
        Kit.Set(p1, 270, 252, 132, 46);
        var t1 = Kit.Lbl(p1, "学生", 20, Color.white, TextAnchor.MiddleCenter);
        Kit.Fill(t1.rectTransform, 0, 0, 0, 0);

        var p2 = Kit.Pnl(hd, "P2", new Color(1f, 1f, 1f, 0.18f), 999);
        Kit.Set(p2, 416, 252, 320, 46);
        var t2 = Kit.Lbl(p2, GameData.Student.college, 20, Color.white, TextAnchor.MiddleCenter);
        Kit.Fill(t2.rectTransform, 0, 0, 0, 0);

        var hint = Kit.Lbl(hd, "本学期已导入课表 · " + GameData.Semesters[GameData.Sem].name, 22,
            new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft);
        Kit.Set(hint.rectTransform, 44, 360, 940, 32);
    }

    // ── 个人信息卡 ───────────────────────────────────────
    void BuildInfoCard(RectTransform parent)
    {
        var c1 = Kit.Card(parent, 40, 0, 1000, 600);
        var h1 = Kit.Lbl(c1, "个人信息", 28, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(h1.rectTransform, 36, 26, 400, 40);

        string[,] rows = {
            { "学号", GameData.Student.sid },
            { "姓名", GameData.Student.name },
            { "班级", GameData.Student.cls },
            { "学院", GameData.Student.college },
            { "专业", GameData.Student.major },
            { "年级", GameData.Student.grade },
        };
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            float y = 90 + i * 82;
            var k = Kit.Lbl(c1, rows[i, 0], 23, Theme.TextGray, TextAnchor.MiddleLeft);
            Kit.Set(k.rectTransform, 36, y, 160, 34);
            var v = Kit.Lbl(c1, rows[i, 1], 23, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(v.rectTransform, 210, y, 740, 34);
            if (i < rows.GetLength(0) - 1) Kit.HLine(c1, 36, y + 58, 928, new Color(0.94f, 0.945f, 0.95f));
        }
    }

    // ── 学习卡 ───────────────────────────────────────────
    void BuildStudyCard(RectTransform parent)
    {
        var c2 = Kit.Card(parent, 40, 630, 1000, 240);
        var h2 = Kit.Lbl(c2, "学习", 28, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(h2.rectTransform, 36, 22, 300, 40);

        var imp = Kit.Btn(c2, "导入我的课表", 26, Theme.Red, Color.white, 20);
        Kit.Set(imp.GetComponent<RectTransform>(), 36, 84, 456, 120);
        imp.onClick.AddListener(ShowImport);

        var goSch = Kit.Btn(c2, "查 看 课 表", 26, new Color(0.95f, 0.955f, 0.965f), Theme.TextDark, 20);
        Kit.Set(goSch.GetComponent<RectTransform>(), 508, 84, 456, 120);
        goSch.onClick.AddListener(delegate { AppRoot.I.GoPage(1); });
    }

    // ── 账户卡（含导航记录）──────────────────────────────
    void BuildAccountCard(RectTransform parent)
    {
        var c3 = Kit.Card(parent, 40, 900, 1000, 508);

        recordSub = AddRow(c3, 18, "导航记录", RecordSubText(), ShowRecords);

        AddRow(c3, 106, "上课提醒", "提前 15 分钟提醒去上课 · 点此模拟一次", delegate
        {
            if (ClassReminder.I != null) ClassReminder.I.Simulate();
            else AppRoot.I.Toast("提醒组件未就绪");
        });

        AddRow(c3, 194, "管理后台", "POI · 信标 · 地图资源（需管理员身份）", delegate
        {
            if (AppRoot.I.IsAdmin) AppRoot.I.OpenAdmin();
            else AppRoot.I.Toast("当前为学生身份，退出后用「管理员」登录");
        });

        AddRow(c3, 282, "关于系统", "CampusNav v1.0 · 室内外一体化导航", delegate
        {
            AppRoot.I.Toast("CampusNav v1.0 · 江西师范大学计算机信息工程学院");
        });

        var outBtn = Kit.Btn(c3, "退 出 登 录", 26, new Color(1f, 0.95f, 0.95f), Theme.Red, 18);
        Kit.Set(outBtn.GetComponent<RectTransform>(), 36, 394, 928, 84);
        outBtn.onClick.AddListener(delegate { AppRoot.I.Logout(); });
    }

    Text AddRow(RectTransform card, float y, string title, string sub, System.Action onClick)
    {
        var row = Kit.Pnl(card, "Row", new Color(1f, 1f, 1f, 0f), 0);
        Kit.Set(row, 24, y, 952, 86);
        var b = row.gameObject.AddComponent<Button>();
        var img = row.GetComponent<Image>();
        img.raycastTarget = true;
        b.targetGraphic = img;
        b.onClick.AddListener(delegate { onClick(); });

        var t = Kit.Lbl(row, title, 26, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(t.rectTransform, 16, 12, 400, 34);
        var s = Kit.Lbl(row, sub, 20, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(s.rectTransform, 16, 48, 800, 28);
        var a = Kit.Lbl(row, ">", 24, Theme.TextGray, TextAnchor.MiddleRight);
        Kit.Set(a.rectTransform, 880, 28, 40, 32);
        Kit.HLine(row, 16, 85, 920, new Color(0.95f, 0.955f, 0.96f));
        return s;
    }

    string RecordSubText()
    {
        int n = GameData.Records.Count;
        if (n == 0) return "还没有记录，导航一次后自动生成";
        var r = GameData.Records[0];
        return "共 " + n + " 条 · 最近：" + r.target + "（" + r.startTime + "）";
    }

    public void OnShow()
    {
        if (recordSub != null) recordSub.text = RecordSubText();
    }

    void CloseModal()
    {
        if (modal != null) Destroy(modal);
        modal = null;
    }

    // ── 导航记录弹窗 ─────────────────────────────────────
    void ShowRecords()
    {
        if (modal != null) Destroy(modal);
        modal = Kit.Full(AppRoot.I.Root, "Modal").gameObject;

        var scrim = Kit.Pnl(modal.transform, "Scrim", new Color(0f, 0f, 0f, 0.5f), 0);
        Kit.Fill(scrim, 0, 0, 0, 0);
        var sb = scrim.gameObject.AddComponent<Button>();
        sb.targetGraphic = scrim.GetComponent<Image>();
        sb.onClick.AddListener(CloseModal);

        var dlg = Kit.Pnl(modal.transform, "Dialog", Color.white, 28);
        var drt = dlg.GetComponent<RectTransform>();
        Kit.SetC(drt, 0f, 0f, 980f, 1240f);

        var t = Kit.Lbl(dlg, "导航记录", 32, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(t.rectTransform, 40, 34, 500, 44);
        var cnt = Kit.Lbl(dlg, "共 " + GameData.Records.Count + " 条 · 记录每次室内外导航的起始时间与路线", 20, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(cnt.rectTransform, 40, 84, 760, 30);

        var close = Kit.Btn(dlg, "关闭", 22, new Color(0.95f, 0.955f, 0.965f), Theme.TextMid, 999);
        Kit.Set(close.GetComponent<RectTransform>(), 830, 40, 110, 56);
        close.onClick.AddListener(CloseModal);

        if (GameData.Records.Count == 0)
        {
            var empty = Kit.Lbl(dlg, "还没有导航记录\n\n在「导航」页选一个教室或地点，\n点「导航到这里」走完后会自动记一条",
                24, Theme.TextGray, TextAnchor.UpperCenter);
            Kit.Set(empty.rectTransform, 60, 300, 860, 300);
            return;
        }

        RectTransform list;
        var sc = Kit.Scroll(dlg.transform, out list);
        Kit.Stretch(sc.GetComponent<RectTransform>(), 32f, 140f, 32f, 132f);
        list.sizeDelta = new Vector2(0f, GameData.Records.Count * 220f + 8f);

        for (int i = 0; i < GameData.Records.Count; i++)
        {
            var r = GameData.Records[i];
            var row = Kit.Pnl(list, "Rec", new Color(0.975f, 0.978f, 0.982f), 18);
            Kit.Set(row, 0, i * 220f, 916f, 208f);

            // 整行可点：查看关键点轨迹
            var rowBtn = row.gameObject.AddComponent<Button>();
            var rowImg = row.GetComponent<Image>();
            rowImg.raycastTarget = true;
            rowBtn.targetGraphic = rowImg;
            var cap = r;
            rowBtn.onClick.AddListener(delegate { OpenDetail(dlg.transform, cap); });

            // 左侧色条：完成=绿，中断=橙
            var bar = Kit.Img(row, r.done ? Theme.Green : Theme.Amber, 999);
            Kit.Set(bar.rectTransform, 0, 20, 6, 168);

            var nm = Kit.Lbl(row, r.target, 27, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(nm.rectTransform, 26, 16, 560, 36);

            var badge = Kit.Pnl(row, "Badge", r.done ? new Color(0.90f, 0.97f, 0.93f) : new Color(1f, 0.96f, 0.88f), 999);
            Kit.Set(badge, 760, 14, 120, 44);
            var bt = Kit.Lbl(badge, r.done ? "已完成" : "中途结束", 19,
                r.done ? Theme.Green : Theme.Amber, TextAnchor.MiddleCenter);
            Kit.Fill(bt.rectTransform, 0, 0, 0, 0);

            var tm = Kit.Lbl(row, "开始 " + r.startTime + "　结束 " + r.endTime, 21, Theme.TextMid, TextAnchor.MiddleLeft);
            Kit.Set(tm.rectTransform, 26, 58, 820, 30);

            string way = r.floor > 0 ? ("上楼至 " + r.floor + "F") : "室外";
            float km = r.dist;
            string distTxt = km >= 1000f ? (km / 1000f).ToString("0.00") + " km" : Mathf.RoundToInt(km) + " m";
            // 演示时点了"加速"，平均速度明显偏高，标一下免得老师以为算错
            string note = (r.durSec > 0 && r.dist / r.durSec > 3f) ? "（加速演示）" : "";
            var info = Kit.Lbl(row, "用时 " + DurText(r.durSec) + note + "　·　里程 " + distTxt + "　·　" + way +
                "　·　途经 " + (r.keys != null ? r.keys.Count : 0) + " 个关键点", 21, Theme.TextGray, TextAnchor.MiddleLeft);
            Kit.Set(info.rectTransform, 26, 96, 860, 30);

            // 关键点摘要（去掉时间戳，只留地点）
            var sum = Kit.Lbl(row, "关键点：" + KeySummary(r, 3) + "　·　点此展开", 20, Theme.TextMid, TextAnchor.MiddleLeft);
            Kit.Set(sum.rectTransform, 26, 132, 860, 30);

            var arrow = Kit.Lbl(row, ">", 22, Theme.TextGray, TextAnchor.MiddleRight);
            Kit.Set(arrow.rectTransform, 860, 132, 30, 30);
        }

        var clear = Kit.Btn(dlg, "清空记录", 24, new Color(1f, 0.95f, 0.95f), Theme.Red, 16);
        Kit.Set(clear.GetComponent<RectTransform>(), 40, 1136, 900, 76);
        clear.onClick.AddListener(delegate
        {
            GameData.ClearRecords();
            CloseModal();
            if (recordSub != null) recordSub.text = RecordSubText();
            AppRoot.I.Toast("导航记录已清空");
        });
    }

    // ── 关键点摘要 / 详情 ────────────────────────────────
    static string StripTime(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        int i = s.IndexOf(' ');
        return (i > 0 && i <= 7) ? s.Substring(i + 1) : s;
    }

    static string KeySummary(NavRecord r, int n)
    {
        if (r.keys == null || r.keys.Count == 0) return "未记录";
        var sb = new System.Text.StringBuilder();
        int c = Mathf.Min(n, r.keys.Count);
        for (int i = 0; i < c; i++)
        {
            if (i > 0) sb.Append(" → ");
            sb.Append(StripTime(r.keys[i]));
        }
        if (r.keys.Count > c) sb.Append(" …（共 " + r.keys.Count + " 个）");
        return sb.ToString();
    }

    /// <summary>轨迹详情：把关键点按时间轴画出来</summary>
    void OpenDetail(Transform host, NavRecord r)
    {
        var ov = Kit.Full(host, "RecordDetail").gameObject;

        var scrim = Kit.Pnl(ov.transform, "Scrim", new Color(0f, 0f, 0f, 0.45f), 0);
        Kit.Fill(scrim, 0, 0, 0, 0);
        var sb = scrim.gameObject.AddComponent<Button>();
        sb.targetGraphic = scrim.GetComponent<Image>();
        sb.onClick.AddListener(delegate { Destroy(ov); });

        var dlg = Kit.Pnl(ov.transform, "Dialog", Color.white, 26);
        Kit.SetC(dlg, 0f, 0f, 900f, 1000f);

        var t = Kit.Lbl(dlg, "导航详情", 32, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(t.rectTransform, 40, 28, 400, 44);

        var badge = Kit.Pnl(dlg, "Badge", r.done ? new Color(0.90f, 0.97f, 0.93f) : new Color(1f, 0.96f, 0.88f), 999);
        Kit.Set(badge, 716, 30, 144, 46);
        var bt = Kit.Lbl(badge, r.done ? "已完成" : "中途结束", 20,
            r.done ? Theme.Green : Theme.Amber, TextAnchor.MiddleCenter);
        Kit.Fill(bt.rectTransform, 0, 0, 0, 0);

        var sub = Kit.Lbl(dlg, r.target, 24, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(sub.rectTransform, 40, 80, 820, 34);
        var tm = Kit.Lbl(dlg, r.startTime + " 出发　→　" + r.endTime + " 结束", 21, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(tm.rectTransform, 40, 116, 820, 30);

        // 三格统计
        Stat(dlg, 40, "用时", DurText(r.durSec));
        Stat(dlg, 316, "里程", r.dist >= 1000f ? (r.dist / 1000f).ToString("0.00") + " km" : Mathf.RoundToInt(r.dist) + " m");
        Stat(dlg, 592, "关键点", (r.keys != null ? r.keys.Count : 0) + " 个");

        var h = Kit.Lbl(dlg, "关键点轨迹", 24, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(h.rectTransform, 40, 292, 400, 34);
        var tip = Kit.Lbl(dlg, "按时间顺序记录经过的楼栋与楼层节点", 19, Theme.TextGray, TextAnchor.MiddleRight);
        Kit.Set(tip.rectTransform, 460, 296, 400, 30);

        RectTransform list;
        var sc = Kit.Scroll(dlg.transform, out list);
        Kit.Stretch(sc.GetComponent<RectTransform>(), 36f, 342f, 36f, 116f);

        int n = r.keys != null ? r.keys.Count : 0;
        list.sizeDelta = new Vector2(0f, Mathf.Max(1, n) * 78f + 8f);

        if (n == 0)
        {
            var e = Kit.Lbl(list, "本次导航没有记录到关键点", 22, Theme.TextGray, TextAnchor.UpperCenter);
            Kit.Set(e.rectTransform, 20, 20, 790, 60);
        }

        for (int i = 0; i < n; i++)
        {
            string raw = r.keys[i] ?? "";
            string time = raw.Length >= 5 ? raw.Substring(0, 5) : "";
            string txt = StripTime(raw);

            var row = Kit.Pnl(list, "Key", new Color(0.975f, 0.978f, 0.982f), 14);
            Kit.Set(row, 0, i * 78f, 828f, 66f);

            // 竖线 + 圆点（时间轴）
            if (i < n - 1)
            {
                var line = Kit.Img(row, new Color(0.87f, 0.88f, 0.90f), 0);
                Kit.Set(line.rectTransform, 31, 0, 2, 66);
            }
            var dot = Kit.Img(row, i == 0 ? Theme.Red : (i == n - 1 ? Theme.Green : Theme.TextGray), 0);
            dot.sprite = Kit.Circle;
            dot.type = Image.Type.Simple;
            Kit.Set(dot.rectTransform, 25, 26, 14, 14);

            var tl = Kit.Lbl(row, time, 20, Theme.TextMid, TextAnchor.MiddleCenter);
            Kit.Set(tl.rectTransform, 60, 18, 76, 30);

            var l = Kit.Lbl(row, txt, 22, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(l.rectTransform, 150, 16, 660, 34);
        }

        var close = Kit.Btn(dlg, "关 闭", 25, new Color(0.95f, 0.955f, 0.965f), Theme.TextDark, 16);
        Kit.Set(close.GetComponent<RectTransform>(), 40, 890, 820, 78);
        close.onClick.AddListener(delegate { Destroy(ov); });
    }

    void Stat(RectTransform parent, float x, string k, string v)
    {
        var box = Kit.Pnl(parent, "Stat", new Color(0.975f, 0.978f, 0.982f), 16);
        Kit.Set(box, x, 166, 260, 108);
        var kv = Kit.Lbl(box, v, 28, Theme.TextDark, TextAnchor.MiddleCenter);
        Kit.Set(kv.rectTransform, 0, 18, 260, 40);
        var kl = Kit.Lbl(box, k, 19, Theme.TextGray, TextAnchor.MiddleCenter);
        Kit.Set(kl.rectTransform, 0, 62, 260, 28);
    }

    public static string DurText(int sec)
    {
        if (sec < 60) return sec + " 秒";
        int m = sec / 60, s = sec % 60;
        if (m < 60) return s > 0 ? (m + " 分 " + s + " 秒") : (m + " 分钟");
        return (m / 60) + " 小时 " + (m % 60) + " 分";
    }

    // ── 导入课表弹窗 ─────────────────────────────────────
    void ShowImport()
    {
        if (modal != null) Destroy(modal);
        modal = Kit.Full(AppRoot.I.Root, "Modal").gameObject;

        var scrim = Kit.Pnl(modal.transform, "Scrim", new Color(0f, 0f, 0f, 0.5f), 0);
        Kit.Fill(scrim, 0, 0, 0, 0);
        var sb = scrim.gameObject.AddComponent<Button>();
        sb.targetGraphic = scrim.GetComponent<Image>();
        sb.onClick.AddListener(CloseModal);

        var dlg = Kit.Pnl(modal.transform, "Dialog", Color.white, 28);
        Kit.SetC(dlg.GetComponent<RectTransform>(), 0f, 40f, 920f, 780f);

        var t = Kit.Lbl(dlg, "导入课表", 32, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(t.rectTransform, 44, 36, 600, 44);
        var s = Kit.Lbl(dlg, "支持从教务系统导出的 .xls / .csv 文件，或选择手机中的文件", 21, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(s.rectTransform, 44, 86, 820, 30);

        string[] files = { "2026-2027-1_课表.xls", "2026-2027-1_课表.csv" };
        for (int i = 0; i < files.Length; i++)
        {
            int idx = i;
            var row = Kit.Pnl(dlg, "File", new Color(0.97f, 0.975f, 0.98f), 16);
            Kit.Set(row, 44, 150 + i * 116, 832, 100);
            var b = row.gameObject.AddComponent<Button>();
            var img = row.GetComponent<Image>();
            img.raycastTarget = true;
            b.targetGraphic = img;
            b.onClick.AddListener(delegate
            {
                CloseModal();
                GameData.Sem = 0;
                AppRoot.I.Toast("已导入「" + files[idx] + "」，共 " + GameData.CoursesOf(0).Count + " 条课程");
            });

            var icon = Kit.Pnl(row, "Icon", Theme.RedSoft, 12);
            Kit.Set(icon, 18, 22, 56, 56);
            var it = Kit.Lbl(icon, "表", 24, Theme.Red, TextAnchor.MiddleCenter);
            Kit.Fill(it.rectTransform, 0, 0, 0, 0);

            var fn = Kit.Lbl(row, files[i], 24, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(fn.rectTransform, 92, 24, 620, 34);
            var fs = Kit.Lbl(row, "教务系统导出 · 点击导入", 19, Theme.TextGray, TextAnchor.MiddleLeft);
            Kit.Set(fs.rectTransform, 92, 58, 620, 28);
        }

        var tip = Kit.Lbl(dlg, "导入后将覆盖当前学期的课表显示", 20, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(tip.rectTransform, 44, 400, 832, 30);

        var cancel = Kit.Btn(dlg, "取 消", 26, new Color(0.95f, 0.955f, 0.965f), Theme.TextDark, 18);
        Kit.Set(cancel.GetComponent<RectTransform>(), 44, 640, 832, 96);
        cancel.onClick.AddListener(CloseModal);
    }
}
