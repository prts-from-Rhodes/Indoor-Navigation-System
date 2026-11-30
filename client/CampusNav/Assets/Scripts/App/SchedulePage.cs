using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>第二页：按学期查看课表</summary>
public class SchedulePage : MonoBehaviour
{
    public GameObject RootGo;

    RectTransform gridContent;
    ScrollRect scroll;
    Text semText, summaryText;
    RectTransform chipRow;
    int curSem = -1;

    const float CellH = 118f;
    const float ColW = 191f;
    const float LeftW = 96f;
    const float TopY = 380f;

    public void Build(Transform parent)
    {
        RootGo = Kit.Full(parent, "SchedulePage").gameObject;

        var bg = Kit.Pnl(RootGo.transform, "Bg", Theme.Bg, 0);
        Kit.Fill(bg, 0, 0, 0, 0);

        var hd = Kit.Pnl(RootGo.transform, "Header", Color.white, 0);
        Kit.Set(hd, 0, 0, 1080, 300);

        var title = Kit.Lbl(hd, "我的课表", 38, Theme.TextDark, TextAnchor.MiddleLeft);
        Kit.Set(title.rectTransform, 44, 44, 500, 52);

        var sub = Kit.Lbl(hd, "2024 级 · 计算机科学与技术 2401 班", 22, Theme.TextGray, TextAnchor.MiddleLeft);
        Kit.Set(sub.rectTransform, 46, 100, 800, 30);

        semText = Kit.Lbl(hd, "", 24, Theme.Red, TextAnchor.MiddleRight);
        Kit.Set(semText.rectTransform, 700, 52, 336, 40);

        chipRow = Kit.Node(hd, "Sems");
        Kit.Set(chipRow, 40, 156, 1000, 76);
        for (int i = 0; i < GameData.Semesters.Count; i++)
        {
            int idx = i;
            var b = Kit.Btn(chipRow, GameData.Semesters[i].name.Replace(" 学年 ", "·").Replace(" 第一学期", "上").Replace(" 第二学期", "下"),
                22, i == 0 ? Theme.Red : new Color(0.95f, 0.955f, 0.965f), i == 0 ? Color.white : Theme.TextMid, 999);
            Kit.Set(b.GetComponent<RectTransform>(), i * 336, 0, 324, 72);
            b.onClick.AddListener(delegate { SetSem(idx); });
        }

        summaryText = Kit.Lbl(RootGo.transform, "", 22, Theme.TextMid, TextAnchor.MiddleLeft);
        Kit.Set(summaryText.rectTransform, 44, 242, 960, 32);

        // 表头星期
        var head = Kit.Pnl(RootGo.transform, "DayHead", Color.white, 0);
        Kit.Set(head, 24, TopY - 68, 1032, 64);
        for (int d = 1; d <= 5; d++)
        {
            var t = Kit.Lbl(head, GameData.DayName[d], 22, Theme.TextMid, TextAnchor.MiddleCenter);
            Kit.Set(t.rectTransform, LeftW + (d - 1) * ColW, 12, ColW, 40);
        }
        var pad = Kit.Lbl(head, "节次", 20, Theme.TextGray, TextAnchor.MiddleCenter);
        Kit.Set(pad.rectTransform, 0, 14, LeftW, 36);

        scroll = Kit.Scroll(RootGo.transform, out gridContent);
        var srt = scroll.GetComponent<RectTransform>();
        // 顶边压在星期表头下方，底边贴标签栏：屏幕变高时表格区自动变长
        Kit.Stretch(srt, 24f, TopY, 24f, AppRoot.TabH);
        var sImg = scroll.gameObject.AddComponent<Image>();
        sImg.color = Color.white;
        scroll.scrollSensitivity = 24f;

        RootGo.SetActive(false);
    }

    public void OnShow()
    {
        SetSem(GameData.Sem);
    }

    void SetSem(int idx)
    {
        if (idx == curSem && gridContent != null && gridContent.childCount > 0) return;
        curSem = idx;
        GameData.Sem = idx;

        for (int i = 0; i < chipRow.childCount; i++)
        {
            var b = chipRow.GetChild(i).GetComponent<Button>();
            if (b == null) continue;
            var img = b.GetComponent<Image>();
            var txt = b.GetComponentInChildren<Text>();
            bool on = i == idx;
            img.color = on ? Theme.Red : new Color(0.95f, 0.955f, 0.965f);
            txt.color = on ? Color.white : Theme.TextMid;
        }

        semText.text = GameData.Semesters[idx].name;
        Rebuild();
    }

    void Rebuild()
    {
        Kit.Clear(gridContent);

        var courses = GameData.CoursesOf(GameData.Sem);
        int totalPeriods = 0;
        var names = new HashSet<string>();
        foreach (var c in courses) { totalPeriods += (c.end - c.start + 1); names.Add(c.name); }

        int weekdayCount = 0;
        foreach (var c in courses) if (c.day <= 5) weekdayCount++;

        summaryText.text = "本学期 " + names.Count + " 门课程　|　" + weekdayCount + " 个课头　|　共 " + totalPeriods + " 学时";

        // 10 节
        for (int p = 1; p <= 10; p++)
        {
            float y = (p - 1) * CellH;

            var row = Kit.Pnl(gridContent, "Row", p % 2 == 1 ? Color.white : new Color(0.985f, 0.988f, 0.992f), 0);
            Kit.Set(row, 0, y, 1032, CellH);

            var num = Kit.Lbl(row, p.ToString(), 24, Theme.TextDark, TextAnchor.MiddleCenter);
            Kit.Set(num.rectTransform, 0, 22, LeftW, 32);
            var tm = Kit.Lbl(row, GameData.PeriodTime[Mathf.Min(p - 1, GameData.PeriodTime.Length - 1)], 14, Theme.TextGray, TextAnchor.MiddleCenter);
            Kit.Set(tm.rectTransform, 0, 58, LeftW, 24);

            for (int d = 1; d <= 5; d++)
            {
                var line = Kit.Img(row, new Color(0.94f, 0.945f, 0.95f), 0);
                Kit.Set(line.rectTransform, LeftW + (d - 1) * ColW, 0, 1f, CellH);
            }
        }

        // 课程块
        for (int d = 1; d <= 5; d++)
        {
            foreach (var c in courses)
            {
                if (c.day != d) continue;
                int start = Mathf.Clamp(c.start, 1, 10);
                int end = Mathf.Clamp(c.end, start, 10);
                float x = LeftW + (d - 1) * ColW + 4f;
                float w = ColW - 8f;
                float y = (start - 1) * CellH + 4f;
                float h = (end - start + 1) * CellH - 8f;

                var block = Kit.Pnl(gridContent, "Course", HomePage.CourseColor(c.color), 14);
                Kit.Set(block, x, y, w, h);

                var bar = Kit.Img(block, new Color(1f, 1f, 1f, 0.28f), 999);
                Kit.Set(bar.rectTransform, 0, 8, 5, h - 16);

                float inner = h - 26f;
                var nm = Kit.Lbl(block, c.name, h > 120 ? 20 : 18, Color.white, TextAnchor.UpperLeft);
                Kit.Set(nm.rectTransform, 14, 10, w - 22, Mathf.Min(inner * 0.55f, 66f));

                var rm = Kit.Lbl(block, c.room + " · " + (h > 120 ? c.teacher : ""), h > 120 ? 17 : 15,
                    new Color(1f, 1f, 1f, 0.86f), TextAnchor.LowerLeft);
                Kit.Set(rm.rectTransform, 14, h - 56, w - 22, 44);

                var b2 = block.gameObject.AddComponent<Button>();
                var i2 = block.gameObject.GetComponent<Image>();
                b2.targetGraphic = i2;
                var captured = c;
                b2.onClick.AddListener(delegate
                {
                    var room = GameData.FindRoom(captured.room);
                    if (room != null) AppRoot.I.Toast(captured.name + " · " + captured.room + " · " + GameData.PeriodRange(captured.start, captured.end));
                    else AppRoot.I.Toast(captured.name + " · " + captured.room + " · " + GameData.PeriodRange(captured.start, captured.end));
                });
            }
        }

        // 周末课程
        var weekend = new List<CourseInfo>();
        foreach (var c in courses) if (c.day >= 6) weekend.Add(c);
        if (weekend.Count > 0)
        {
            float y0 = 10 * CellH + 16f;
            var card = Kit.Pnl(gridContent, "Weekend", new Color(0.975f, 0.976f, 0.98f), 16);
            Kit.Set(card, 8, y0, 1016, 60f + weekend.Count * 96f);

            var h = Kit.Lbl(card, "周末课程", 24, Theme.TextDark, TextAnchor.MiddleLeft);
            Kit.Set(h.rectTransform, 20, 14, 400, 36);

            for (int i = 0; i < weekend.Count; i++)
            {
                var c = weekend[i];
                var t = Kit.Lbl(card, GameData.DayName[c.day] + "　第 " + c.start + "-" + c.end + " 节　" +
                    GameData.PeriodRange(c.start, c.end), 20, Theme.TextMid, TextAnchor.MiddleLeft);
                Kit.Set(t.rectTransform, 20, 54 + i * 96, 400, 44);
                var n = Kit.Lbl(card, c.name + "　" + c.room + "　" + c.teacher, 21, Theme.TextDark, TextAnchor.MiddleLeft);
                Kit.Set(n.rectTransform, 430, 54 + i * 96, 560, 44);
            }
            gridContent.sizeDelta = new Vector2(0f, y0 + 80f + weekend.Count * 96f);
        }
        else
        {
            gridContent.sizeDelta = new Vector2(0f, 10 * CellH + 20f);
        }
    }
}
