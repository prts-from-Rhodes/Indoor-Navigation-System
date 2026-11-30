using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 上课提醒：临近上课时间自动弹提醒卡（提前 15 分钟），可一键开始导航。
/// 演示用：ProfilePage →「上课提醒」行 可模拟一次（虚拟时钟 = 上课前 15 分钟）。
/// </summary>
public class ClassReminder : MonoBehaviour
{
    public static ClassReminder I;

    GameObject card;
    CanvasGroup group;
    Text tBadge, tLeft, tName, tMeta;

    CourseInfo cur;
    DateTime classStart;
    DateTime? demoClock;      // 非空 = 演示模式，用虚拟时钟
    int remindedKey = -1;

    float checkT, life;
    Coroutine fade;

    const float LeadMin = 15f;   // 提前多久提醒（分钟）
    const float LateMin = 10f;   // 已经上课多久之内还提醒
    const float CardH = 236f;

    void Awake() { I = this; }

    // ── 构建 ─────────────────────────────────────────────
    public void Build(RectTransform parent)
    {
        var rt = Kit.Node(parent, "ClassReminder");
        Kit.SetTC(rt, 340f, 1000f, CardH);
        card = rt.gameObject;
        group = card.AddComponent<CanvasGroup>();
        group.blocksRaycasts = true;

        var bg = Kit.Pnl(card.transform, "Bg", new Color32(150, 24, 39, 250), 24);
        Kit.Fill(bg, 0, 0, 0, 0);

        var bar = Kit.Img(card.transform, Theme.Gold, 999);
        Kit.Set(bar.rectTransform, 0, 26, 8, CardH - 52);

        var pill = Kit.Pnl(card.transform, "Pill", new Color(1f, 1f, 1f, 0.16f), 999);
        Kit.Set(pill, 28, 20, 168, 42);
        tBadge = Kit.Lbl(pill, "上课提醒", 21, new Color32(252, 232, 200, 255), TextAnchor.MiddleCenter);
        Kit.Fill(tBadge.rectTransform, 6, 0, 6, 0);

        tLeft = Kit.Lbl(card.transform, "还有 15 分钟", 22, new Color(1f, 1f, 1f, 0.78f), TextAnchor.MiddleRight);
        Kit.Set(tLeft.rectTransform, 540, 24, 356, 34);

        tName = Kit.Lbl(card.transform, "课程名", 30, Color.white, TextAnchor.MiddleLeft);
        Kit.Set(tName.rectTransform, 30, 70, 940, 42);

        tMeta = Kit.Lbl(card.transform, "", 21, new Color(1f, 1f, 1f, 0.82f), TextAnchor.MiddleLeft);
        Kit.Set(tMeta.rectTransform, 30, 112, 940, 30);

        var go = Kit.Btn(card.transform, "立即导航去教室", 24, Color.white, Theme.Red, 16);
        Kit.Set(go.GetComponent<RectTransform>(), 30, 156, 330, 62);
        go.onClick.AddListener(OnGo);

        var later = Kit.Btn(card.transform, "稍后提醒", 22, new Color(1f, 1f, 1f, 0.18f), Color.white, 16);
        Kit.Set(later.GetComponent<RectTransform>(), 374, 156, 200, 62);
        later.onClick.AddListener(delegate { Hide(); });

        var close = Kit.Btn(card.transform, "×", 30, new Color(1f, 1f, 1f, 0.12f), Color.white, 999);
        Kit.Set(close.GetComponent<RectTransform>(), 912, 20, 60, 60);
        close.onClick.AddListener(delegate { Hide(); });

        card.SetActive(false);
    }

    // ── 每帧 ─────────────────────────────────────────────
    public void Tick(float dt)
    {
        if (AppRoot.I == null || !AppRoot.I.Logged)
        {
            if (card != null && card.activeSelf) Hide();
            return;
        }
        if (card == null) return;

        checkT -= dt;
        if (checkT <= 0f) { checkT = 5f; Check(false); }

        if (card.activeSelf)
        {
            life -= dt;
            if (life <= 0f) Hide();
        }
    }

    // ── 检测 ─────────────────────────────────────────────
    void Check(bool force)
    {
        var now = demoClock ?? DateTime.Now;
        int day = GameData.TodayIndex();

        for (int i = 0; i < GameData.Courses.Count; i++)
        {
            var c = GameData.Courses[i];
            if (c.sem != GameData.Sem || c.day != day) continue;

            DateTime st = StartOf(c);
            double rem = (st - now).TotalMinutes;
            if (rem > LeadMin || rem < -LateMin) continue;

            int key = c.day * 10000 + c.start * 100 + c.end;
            if (!force && key == remindedKey) continue;
            remindedKey = key;

            Show(c, st, (float)rem);
            return;
        }
    }

    DateTime StartOf(CourseInfo c)
    {
        int idx = Mathf.Clamp(c.start - 1, 0, GameData.PeriodTime.Length - 1);
        string s = GameData.PeriodTime[idx];
        int hh = int.Parse(s.Substring(0, 2));
        int mm = int.Parse(s.Substring(3, 2));
        return DateTime.Today.AddHours(hh).AddMinutes(mm);
    }

    // ── 显示 / 隐藏 ───────────────────────────────────────
    void Show(CourseInfo c, DateTime st, float remMin)
    {
        cur = c; classStart = st;

        tBadge.text = demoClock == null ? "上课提醒" : "上课提醒 · 演示";
        tName.text = c.name;
        tMeta.text = GameData.PeriodRange(c.start, c.end) + "　·　" + RoomLabel(c) + "　·　" + c.teacher + "　·　" + c.cls;

        int m = Mathf.RoundToInt(Mathf.Abs(remMin));
        if (remMin > 0.5f) tLeft.text = "还有 " + m + " 分钟";
        else if (remMin > -0.5f) tLeft.text = "马上开始";
        else tLeft.text = "已上课 " + m + " 分钟";

        card.SetActive(true);
        life = 32f;
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(FadeIn());
    }

    IEnumerator FadeIn()
    {
        var rt = card.GetComponent<RectTransform>();
        float baseY = 340f;
        group.alpha = 0f;
        rt.anchoredPosition = new Vector2(0f, -baseY + 24f);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime * 4.5f;
            float k = Mathf.Clamp01(t);
            group.alpha = k;
            rt.anchoredPosition = new Vector2(0f, -(baseY - 24f * (1f - k)));
            yield return null;
        }
        group.alpha = 1f;
        rt.anchoredPosition = new Vector2(0f, -baseY);
        fade = null;
    }

    void Hide()
    {
        if (fade != null) { StopCoroutine(fade); fade = null; }
        if (card != null) card.SetActive(false);
        demoClock = null;
        remindedKey = -1;
    }

    // ── 一键导航 ──────────────────────────────────────────
    void OnGo()
    {
        if (cur == null) { Hide(); return; }
        var c = cur;
        Hide();

        var room = GameData.FindRoom(c.room);
        if (room != null) { AppRoot.I.StartNavRoom(room); return; }

        var poi = AppRoot.I.FindPoi(c.room);
        if (poi != null) { AppRoot.I.StartNavPoi(poi); return; }

        AppRoot.I.Toast("「" + c.room + "」暂不支持室内导航，请在主页搜索地点");
    }

    string RoomLabel(CourseInfo c)
    {
        var room = GameData.FindRoom(c.room);
        return room != null ? ("双理楼 " + room.no) : c.room;
    }

    // ── 演示入口 ──────────────────────────────────────────
    /// <summary>模拟一次：把虚拟时钟拨到「今天第一节课开始前 15 分钟」</summary>
    public void Simulate()
    {
        if (AppRoot.I == null || !AppRoot.I.Logged) return;

        int day = GameData.TodayIndex();
        CourseInfo pick = null;
        for (int i = 0; i < GameData.Courses.Count; i++)
        {
            var c = GameData.Courses[i];
            if (c.sem != GameData.Sem || c.day != day) continue;
            if (pick == null || c.start < pick.start) pick = c;
        }
        if (pick == null) { AppRoot.I.Toast("今天没有课，没有可演示的提醒"); return; }

        var st = StartOf(pick);
        demoClock = st.AddMinutes(-15);
        Check(true);
        AppRoot.I.Toast("已模拟：距离《" + pick.name + "》上课还有 15 分钟");
    }

    /// <summary>下一次课的信息（主页铃铛/角标用）</summary>
    public string NextClassText()
    {
        int day = GameData.TodayIndex();
        var now = DateTime.Now;
        CourseInfo best = null; DateTime bestSt = DateTime.MaxValue;
        for (int i = 0; i < GameData.Courses.Count; i++)
        {
            var c = GameData.Courses[i];
            if (c.sem != GameData.Sem || c.day != day) continue;
            var st = StartOf(c);
            if (st < now) continue;
            if (best == null || st < bestSt) { best = c; bestSt = st; }
        }
        if (best == null) return "今天没有后续课程";
        return bestSt.ToString("HH:mm") + "《" + best.name + "》" + RoomLabel(best);
    }
}
