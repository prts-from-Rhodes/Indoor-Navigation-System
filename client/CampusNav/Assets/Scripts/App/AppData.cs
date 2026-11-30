using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// ── 与 campus.json 对应的数据结构 ─────────────────────────────
[Serializable] public class MapMeta
{
    public string file; public int px; public float ppm;
    public float minX; public float minZ; public float span;
    public float originLat; public float originLon;
}

[Serializable] public class Bldg
{
    public string n; public int l; public float h;
    public float[] p;      // [x0,z0,x1,z1,...]
    public float[] c;      // 形心
    public float a;        // 面积
}

[Serializable] public class NamedPoi
{
    public string name; public float x; public float z;
    public int levels; public float height; public float area;
    public string intro;
    public string cat;     // 运行时补
}

[Serializable] public class Roads
{
    public float[] nodes;  // [x,z,...]
    public int[] edges;    // [i,j,...]
}

[Serializable] public class CampusJson
{
    public MapMeta map;
    public Bldg[] buildings;
    public NamedPoi[] named;
    public Roads roads;
}

// ── 业务数据 ─────────────────────────────────────────────────
[Serializable] public class RoomInfo
{
    public int floor;
    public string no;       // 401
    public float u;         // 沿走廊位置
    public int side;        // +1 北侧 / -1 南侧
    public string type;     // 多媒体教室 / 实验室
    public int cap;
    public string note;
}

[Serializable] public class BeaconInfo
{
    public string code;     // SL-4-01
    public string mac;
    public int floor;
    public float u, v, h;
    public float volt;      // V
    public int status;      // 1 在网 / 0 停用
    public int major, minor;
}

[Serializable] public class CourseInfo
{
    public int sem;
    public int day;         // 1..7
    public int start;       // 起始节
    public int end;         // 结束节
    public string name;
    public string room;
    public string teacher;
    public string cls;
    public int color;
}

[Serializable] public class SemInfo
{
    public string name;
    public string weeks;
}

[Serializable] public class StudentInfo
{
    public string name = "明舟";
    public string sid = "202426710101";
    public string cls = "计算机科学与技术 2401 班";
    public string major = "计算机科学与技术";
    public string college = "计算机信息工程学院";
    public string grade = "2024 级";
    public string phone = "138****6621";
}

/// <summary>一次导航的记录（起始时间 + 路线 + 里程）</summary>
[Serializable] public class NavRecord
{
    public string target;        // 目的地
    public string startTime;     // 2026-11-30 01:20
    public string endTime;       // 01:26
    public int durSec;           // 用时（秒）
    public float dist;           // 里程（米）
    public bool done;            // true 到达 / false 中途结束
    public int floor;            // 终点楼层，0 = 室外
    public List<Vector2> pts = new List<Vector2>();   // 简化后的路线（世界 XZ）
    public List<string> keys = new List<string>();    // 途经关键点（"02:15 到达双理楼南门"）
}

/// <summary>全局数据仓库（含演示样例数据）</summary>
public static class GameData
{
    public static CampusJson Campus;
    public static Texture2D MapTex;
    public static readonly List<RoomInfo> Rooms = new List<RoomInfo>();
    public static readonly List<BeaconInfo> Beacons = new List<BeaconInfo>();
    public static readonly List<CourseInfo> Courses = new List<CourseInfo>();
    public static readonly List<SemInfo> Semesters = new List<SemInfo>();
    public static readonly List<NamedPoi> Pois = new List<NamedPoi>();
    public static readonly List<NavRecord> Records = new List<NavRecord>();
    public static StudentInfo Student = new StudentInfo();
    public static int Sem = 0;

    public const float FloorH = 4.15f;
    public const float UMax = 90f;
    public const float CorridorHalf = 1.5f;
    public const float P1m = -62f;
    public const float PathLossN = 2.3f;

    public static readonly string[] PeriodTime = {
        "08:00-08:45", "08:55-09:40", "10:00-10:45", "10:55-11:40", "11:50-12:35",
        "14:00-14:45", "14:55-15:40", "15:50-16:35", "16:45-17:30",
        "19:00-19:45", "19:55-20:40", "20:50-21:35"
    };

    public static readonly string[] DayName = { "", "周一", "周二", "周三", "周四", "周五", "周六", "周日" };

    public static bool Loaded;

    public static void Load()
    {
        if (Loaded) return;
        Loaded = true;

        var ta = Resources.Load<TextAsset>("CampusNav/campus");
        if (ta != null)
        {
            try { Campus = JsonUtility.FromJson<CampusJson>(ta.text); }
            catch (Exception e) { Debug.LogError("campus.json 解析失败: " + e.Message); }
        }
        if (Campus == null) Campus = new CampusJson();
        if (Campus.map == null) Campus.map = new MapMeta { file = "map_campus", px = 2280, ppm = 3f, minX = -270f, minZ = -270f, span = 760f };

        MapTex = Resources.Load<Texture2D>("CampusNav/" + Campus.map.file);
        if (MapTex == null)
        {
            var sp = Resources.Load<Sprite>("CampusNav/" + Campus.map.file);
            if (sp != null) MapTex = sp.texture;
        }

        BuildSemesters();
        BuildStudent();
        BuildRooms();
        BuildBeacons();
        BuildCourses();
        BuildPois();
    }

    // ── 学期 ─────────────────────────────────────────────
    static void BuildSemesters()
    {
        Semesters.Clear();
        Semesters.Add(new SemInfo { name = "2026—2027 学年 第一学期", weeks = "第 1—18 周" });
        Semesters.Add(new SemInfo { name = "2025—2026 学年 第二学期", weeks = "第 1—18 周" });
        Semesters.Add(new SemInfo { name = "2025—2026 学年 第一学期", weeks = "第 1—17 周" });
    }

    static void BuildStudent() { Student = new StudentInfo(); }

    // ── 教室 ─────────────────────────────────────────────
    static void BuildRooms()
    {
        Rooms.Clear();
        float[] nu = { 10, 20, 30, 40, 50, 60, 70 };
        float[] su = { 15, 25, 35, 45, 55, 65 };
        string[] types = { "多媒体教室", "实验室", "多媒体教室", "研讨室", "机房", "多媒体教室", "实验室" };

        for (int i = 0; i < nu.Length; i++)
            Rooms.Add(new RoomInfo { floor = 4, no = (401 + i).ToString(), u = nu[i], side = 1, type = types[i % types.Length], cap = 40 + (i % 3) * 20, note = "东侧走廊北面" });
        for (int i = 0; i < su.Length; i++)
            Rooms.Add(new RoomInfo { floor = 4, no = (408 + i).ToString(), u = su[i], side = -1, type = types[(i + 2) % types.Length], cap = 30 + (i % 3) * 20, note = "东侧走廊南面" });

        for (int i = 0; i < nu.Length; i++)
            Rooms.Add(new RoomInfo { floor = 5, no = (501 + i).ToString(), u = nu[i], side = 1, type = types[(i + 1) % types.Length], cap = 40 + (i % 2) * 30, note = "东侧走廊北面" });
        for (int i = 0; i < su.Length; i++)
            Rooms.Add(new RoomInfo { floor = 5, no = (508 + i).ToString(), u = su[i], side = -1, type = types[(i + 3) % types.Length], cap = 30 + (i % 2) * 30, note = "东侧走廊南面" });
    }

    // ── 信标（现场实测 7 台）─────────────────────────────
    static void BuildBeacons()
    {
        Beacons.Clear();
        Beacons.Add(new BeaconInfo { code = "SL-4-01", mac = "48:87:2D:9E:6D:F7", floor = 4, u = 5, v = 0.93f, h = 2.21f, volt = 3.21f, status = 1, major = 4, minor = 1 });
        Beacons.Add(new BeaconInfo { code = "SL-4-02", mac = "48:87:2D:9E:6E:35", floor = 4, u = 15, v = 0.93f, h = 2.19f, volt = 3.18f, status = 1, major = 4, minor = 2 });
        Beacons.Add(new BeaconInfo { code = "SL-4-03", mac = "48:87:2D:9E:81:D7", floor = 4, u = 25, v = 0.93f, h = 1.95f, volt = 3.24f, status = 1, major = 4, minor = 3 });
        Beacons.Add(new BeaconInfo { code = "SL-5-01", mac = "48:87:2D:9E:6B:34", floor = 5, u = 5, v = 0.93f, h = 2.31f, volt = 3.19f, status = 1, major = 5, minor = 1 });
        Beacons.Add(new BeaconInfo { code = "SL-5-02", mac = "48:87:2D:9E:6B:35", floor = 5, u = 15, v = 0.93f, h = 2.20f, volt = 3.22f, status = 1, major = 5, minor = 2 });
        Beacons.Add(new BeaconInfo { code = "SL-5-03", mac = "48:87:2D:9E:4A:80", floor = 5, u = 25, v = 0.93f, h = 2.36f, volt = 3.16f, status = 1, major = 5, minor = 3 });
        Beacons.Add(new BeaconInfo { code = "SL-5-04", mac = "48:87:2D:9E:4A:91", floor = 5, u = 35, v = 0.93f, h = 2.74f, volt = 3.13f, status = 1, major = 5, minor = 4 });
    }

    // ── 课程（按课表截图造的样例）─────────────────────────
    static void AddC(int sem, int day, int s, int e, string name, string room, string teacher, string cls, int color)
    {
        Courses.Add(new CourseInfo { sem = sem, day = day, start = s, end = e, name = name, room = room, teacher = teacher, cls = cls, color = color });
    }

    static void BuildCourses()
    {
        Courses.Clear();

        // 当前学期
        AddC(0, 1, 1, 4, "软件工程综合设计与实践", "401", "王渊", "24级软件工程 1 班", 0);
        AddC(0, 2, 1, 4, "Web 后端开发技术", "402", "王渊", "24级软件工程 1 班", 1);
        AddC(0, 3, 1, 4, "前端开发实践", "401", "王渊", "24级软件工程 1 班", 2);
        AddC(0, 4, 1, 4, "需求工程综合实践", "404", "敖工 · 王渊", "24级软件工程 1 班", 3);
        AddC(0, 5, 1, 2, "分布式数据库原理与应用", "501", "谢更生", "24级软件工程 2 班", 4);
        AddC(0, 1, 6, 8, "面向对象的分析与设计", "403", "王渊", "24级软件工程 2 班", 5);
        AddC(0, 3, 6, 7, "工程伦理学", "405", "敖工", "24级软件工程 1 班", 6);
        AddC(0, 4, 6, 8, "软件项目管理", "502", "谢更生", "24级软件工程 1 班", 7);
        AddC(0, 5, 6, 8, "JavaScript 程序设计", "503", "王渊", "24级软件工程 2 班", 0);
        AddC(0, 7, 6, 8, "高等数学（工学类）I", "504", "白燕阳", "24级软件工程 1 班", 1);
        AddC(0, 2, 10, 11, "高等数学（工学类）I", "504", "白燕阳", "24级软件工程 1 班", 1);
        AddC(0, 6, 3, 4, "大学体育（三）", "田径场", "刘伟", "24级软件工程 1 班", 2);

        // 上一学期
        AddC(1, 1, 1, 2, "计算机网络", "402", "李海涛", "23级软件工程 1 班", 0);
        AddC(1, 2, 3, 4, "操作系统", "403", "周敏", "23级软件工程 1 班", 1);
        AddC(1, 3, 1, 2, "数据库原理", "501", "谢更生", "23级软件工程 1 班", 2);
        AddC(1, 4, 3, 4, "大学英语（二）", "508", "陈静", "23级软件工程 1 班", 3);
        AddC(1, 5, 1, 2, "概率论与数理统计", "504", "白燕阳", "23级软件工程 1 班", 4);
        AddC(1, 3, 6, 8, "软件工程导论", "401", "王渊", "23级软件工程 1 班", 5);
        AddC(1, 6, 3, 4, "大学体育（二）", "田径场", "刘伟", "23级软件工程 1 班", 6);

        // 更早一学期
        AddC(2, 1, 3, 4, "数据结构", "401", "王渊", "22级软件工程 1 班", 0);
        AddC(2, 2, 1, 2, "离散数学", "405", "白燕阳", "22级软件工程 1 班", 2);
        AddC(2, 3, 3, 4, "线性代数", "504", "张建国", "22级软件工程 1 班", 4);
        AddC(2, 4, 1, 2, "大学英语（一）", "508", "陈静", "22级软件工程 1 班", 3);
        AddC(2, 5, 3, 4, "计算机导论", "402", "李海涛", "22级软件工程 1 班", 1);
        AddC(2, 6, 6, 7, "思想道德与法治", "405", "赵明", "22级软件工程 1 班", 6);
    }

    // ── POI ──────────────────────────────────────────────
    static void BuildPois()
    {
        Pois.Clear();
        if (Campus.named != null)
        {
            foreach (var p in Campus.named)
            {
                if (p == null || string.IsNullOrEmpty(p.name)) continue;
                p.cat = GuessCat(p.name);
                Pois.Add(p);
            }
        }
        // 手工补充的功能性 POI
        Pois.Add(new NamedPoi
        {
            name = "双理楼·南门", x = 331.5f, z = 11.5f, levels = 1, height = 4.15f, area = 0,
            cat = "出入口", intro = "双理楼南侧出入口，室内导航起点。进入后左手边即楼梯间，可上 4F / 5F。"
        });
        Pois.Add(new NamedPoi
        {
            name = "双理楼·楼梯间", x = 327.0f, z = 42.0f, levels = 1, height = 4.15f, area = 0,
            cat = "出入口", intro = "双理楼西侧楼梯间，4F 与 5F 东侧走廊的起点（u=0 基准点）。"
        });
    }

    static string GuessCat(string name)
    {
        if (name.Contains("宿舍")) return "学生公寓";
        if (name.Contains("图书馆")) return "图书馆";
        if (name.Contains("食堂") || name.Contains("餐厅")) return "餐饮";
        if (name.Contains("体育馆") || name.Contains("球场") || name.Contains("田径")) return "体育场馆";
        if (name.Contains("门")) return "出入口";
        if (name.Contains("楼") || name.Contains("书院") || name.Contains("馆")) return "教学楼";
        return "其他";
    }

    // ── 查询辅助 ──────────────────────────────────────────
    public static RoomInfo FindRoom(string no)
    {
        foreach (var r in Rooms) if (r.no == no) return r;
        return null;
    }

    public static List<CourseInfo> CoursesOf(string room, int day, int sem)
    {
        var list = new List<CourseInfo>();
        foreach (var c in Courses)
            if (c.sem == sem && c.day == day && c.room == room) list.Add(c);
        list.Sort(delegate (CourseInfo a, CourseInfo b) { return a.start.CompareTo(b.start); });
        return list;
    }

    public static List<CourseInfo> CoursesOf(int sem)
    {
        var list = new List<CourseInfo>();
        foreach (var c in Courses) if (c.sem == sem) list.Add(c);
        return list;
    }

    public static int TodayIndex()
    {
        // 演示固定为周一，便于答辩时展示满课表
        return 1;
    }

    public static string PeriodRange(int s, int e)
    {
        int a = Mathf.Clamp(s - 1, 0, PeriodTime.Length - 1);
        int b = Mathf.Clamp(e - 1, 0, PeriodTime.Length - 1);
        string t1 = PeriodTime[a].Substring(0, 5);
        string t2 = PeriodTime[b].Substring(6);
        return t1 + " - " + t2;
    }

    public static string SectionName(int s)
    {
        if (s <= 5) return "上午";
        if (s <= 9) return "下午";
        return "晚上";
    }

    // ── 管理端：持久化（POI / 信标状态）───────────────────
    [Serializable] class AdminBlob
    {
        public List<NamedPoi> pois = new List<NamedPoi>();
        public List<BeaconInfo> beacons = new List<BeaconInfo>();
    }

    public static void SaveAdmin()
    {
        var b = new AdminBlob { pois = new List<NamedPoi>(Pois), beacons = new List<BeaconInfo>(Beacons) };
        PlayerPrefs.SetString("campusnav_admin", JsonUtility.ToJson(b));
        PlayerPrefs.Save();
    }

    public static void LoadAdmin()
    {
        string s = PlayerPrefs.GetString("campusnav_admin", "");
        if (string.IsNullOrEmpty(s)) return;
        try
        {
            var b = JsonUtility.FromJson<AdminBlob>(s);
            if (b != null && b.pois != null && b.pois.Count > 0) { Pois.Clear(); Pois.AddRange(b.pois); }
            if (b != null && b.beacons != null && b.beacons.Count > 0) { Beacons.Clear(); Beacons.AddRange(b.beacons); }
        }
        catch { }
    }

    // ── 导航记录：持久化（本地 PlayerPrefs，最多留 20 条）───────
    [Serializable] class RecordBlob
    {
        public List<NavRecord> list = new List<NavRecord>();
    }

    public static void AddRecord(NavRecord r)
    {
        if (r == null) return;
        Records.Insert(0, r);
        while (Records.Count > 20) Records.RemoveAt(Records.Count - 1);
        SaveRecords();
    }

    public static void ClearRecords()
    {
        Records.Clear();
        SaveRecords();
    }

    public static void SaveRecords()
    {
        try
        {
            PlayerPrefs.SetString("campusnav_records", JsonUtility.ToJson(new RecordBlob { list = Records }));
            PlayerPrefs.Save();
        }
        catch { }
    }

    public static void LoadRecords()
    {
        string s = PlayerPrefs.GetString("campusnav_records", "");
        if (string.IsNullOrEmpty(s)) return;
        try
        {
            var b = JsonUtility.FromJson<RecordBlob>(s);
            if (b != null && b.list != null)
            {
                Records.Clear();
                Records.AddRange(b.list);
            }
        }
        catch { }
    }
}
