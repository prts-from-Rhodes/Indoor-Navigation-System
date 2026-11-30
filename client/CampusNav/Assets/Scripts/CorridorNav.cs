using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 双理楼 4F/5F 走廊导航核心：坐标换算、A*、路径渲染、相机运镜。
/// 所有常量与 assets/beacon-ledger.xlsx 台账完全一致。
/// </summary>
public class CorridorNav : MonoBehaviour
{
    public static CorridorNav I;

    // ── 建系常量（与台账同一套）────────────────────────────
    public const float X0 = 326.5f;        // 走廊西端 0 点的校园 X
    public const float Z0 = 20.0f;         // 走廊西端 0 点的校园 Z
    public const float DirX = 0.995f;      // sin 95.7°，走廊向东
    public const float DirZ = -0.099f;     // cos 95.7°，每米向南
    public const float HalfW = 1.3f;       // 走廊半宽
    public const float FloorH = 4.15f;     // 层高
    public const float RoomH = 3.2f;       // 走廊净高
    public const float UMax = 90f;         // 走廊总长（东端贴楼东墙 X=417.0）
    public const float Lateral = 0.93f;    // 信标离中线偏北

    /// <summary>走廊上的世界坐标。floor=4/5，u=沿走廊米数，lat=横向（正=北侧）。</summary>
    public static Vector3 P(int floor, float u, float lat = 0f)
    {
        float x = X0 + u * DirX - lat * DirZ;
        float z = Z0 + u * DirZ + lat * DirX;
        return new Vector3(x, (floor - 1) * FloorH, z);
    }

    public static Vector3 PWall(int floor, float u, float lat, float h)
    {
        Vector3 p = P(floor, u, lat);
        p.y = (floor - 1) * FloorH + h;
        return p;
    }

    // ── 信标（台账 7 台，y 为绝对标高）──────────────────────
    public struct B
    {
        public string code; public int floor; public float u; public float y;
        public B(string c, int f, float uu, float yy) { code = c; floor = f; u = uu; y = yy; }
    }

    public static readonly B[] Beacons = new B[]
    {
        new B("SL-4-01", 4,  5f, 14.66f),
        new B("SL-4-02", 4, 15f, 14.64f),
        new B("SL-4-03", 4, 25f, 14.40f),
        new B("SL-5-01", 5,  5f, 18.91f),
        new B("SL-5-02", 5, 15f, 18.80f),
        new B("SL-5-03", 5, 25f, 18.96f),
        new B("SL-5-04", 5, 35f, 19.34f),
    };

    // ── POI（起点终点候选）────────────────────────────────
    public struct Poi
    {
        public string name; public int floor; public float u; public float lat;
        public Poi(string n, int f, float uu, float lat2) { name = n; floor = f; u = uu; lat = lat2; }
    }

    public static readonly Poi[] Pois = new Poi[]
    {
        new Poi("4F 楼梯口",   4,  0f,  3.03f),
        new Poi("4F 404教室",  4, 20f, -1.3f),
        new Poi("4F 走廊东端", 4, 87f,  0f),
        new Poi("5F 楼梯口",   5,  0f,  3.03f),
        new Poi("5F 504教室",  5, 20f, -1.3f),
        new Poi("5F 走廊东端", 5, 87f,  0f),
    };

    // ── 运行时 ───────────────────────────────────────────
    Camera cam;
    FreeFlyCamera fly;
    LineRenderer line;
    Coroutine camJob;
    float totalDist;

    void Awake()
    {
        I = this;
        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        fly = cam.GetComponent<FreeFlyCamera>();
        line = BuildLine();
    }

    LineRenderer BuildLine()
    {
        var go = new GameObject("NavPath");
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 0;
        lr.startWidth = 0.22f;
        lr.endWidth = 0.22f;
        lr.numCapVertices = 4;
        lr.useWorldSpace = true;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        Shader s = Shader.Find("Sprites/Default");
        if (s == null) s = Shader.Find("Unlit/Color");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s != null)
        {
            var m = new Material(s);
            m.SetColor("_Color", new Color(0.10f, 0.55f, 1f));
            m.SetColor("_BaseColor", new Color(0.10f, 0.55f, 1f));
            lr.material = m;
        }
        lr.startColor = new Color(0.10f, 0.55f, 1f);
        lr.endColor = new Color(0.10f, 0.55f, 1f);
        return lr;
    }

    // ── 相机运镜 ─────────────────────────────────────────
    public void GoCampus()
    {
        ClearPath();
        FlyTo(new Vector3(370f, 95f, 205f), new Vector3(370f, 0f, 45f), 1.6f);
    }

    public void GoFloor(int floor)
    {
        ClearPath();
        Vector3 eye = PWall(floor, -9f, 0f, 1.7f);
        Vector3 look = PWall(floor, 40f, 0f, 1.4f);
        FlyTo(eye, look, 1.4f);
    }

    public void StartNav(int floor, float fromU, float toU, System.Action<string> onDone)
    {
        var us = AStar(fromU, toU);
        DrawPath(floor, us);
        Vector3 eye = PWall(floor, Mathf.Min(fromU, toU) - 6f, 0f, 5.5f);
        Vector3 look = PWall(floor, (fromU + toU) * 0.5f, 0f, 0f);
        FlyTo(eye, look, 1.3f);
        if (onDone != null)
            onDone(string.Format("路径 {0} 个节点 · 全程 {1:0.0} 米 · 约 {2} 步",
                us.Count, totalDist, Mathf.RoundToInt(totalDist / 0.7f)));
    }

    void FlyTo(Vector3 pos, Vector3 look, float dur)
    {
        if (camJob != null) StopCoroutine(camJob);
        camJob = StartCoroutine(FlyJob(pos, look, dur));
    }

    IEnumerator FlyJob(Vector3 pos, Vector3 look, float dur)
    {
        if (fly != null) fly.enabled = false;
        Vector3 p0 = cam.transform.position;
        Quaternion q0 = cam.transform.rotation;
        Quaternion q1 = Quaternion.LookRotation((look - pos).normalized);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, dur);
            float e = Mathf.SmoothStep(0f, 1f, t);
            cam.transform.position = Vector3.Lerp(p0, pos, e);
            cam.transform.rotation = Quaternion.Slerp(q0, q1, e);
            yield return null;
        }
        cam.transform.position = pos;
        cam.transform.rotation = q1;
        if (fly != null) fly.enabled = true;
        camJob = null;
    }

    // ── A*（走廊一维图：每 5 米一个节点，可跨 1~2 格）───────
    const float STEP = 5f;

    List<float> AStar(float fromU, float toU)
    {
        int n = Mathf.RoundToInt(UMax / STEP) + 1;
        int a = Mathf.Clamp(Mathf.RoundToInt(fromU / STEP), 0, n - 1);
        int b = Mathf.Clamp(Mathf.RoundToInt(toU / STEP), 0, n - 1);

        var g = new float[n];
        var f = new float[n];
        var prev = new int[n];
        var open = new List<int>();
        var closed = new bool[n];
        for (int i = 0; i < n; i++) { g[i] = float.MaxValue; f[i] = float.MaxValue; prev[i] = -1; }

        g[a] = 0f; f[a] = Mathf.Abs(a - b) * STEP; open.Add(a);

        while (open.Count > 0)
        {
            int cur = open[0];
            for (int i = 1; i < open.Count; i++) if (f[open[i]] < f[cur]) cur = open[i];
            if (cur == b) break;
            open.Remove(cur);
            closed[cur] = true;

            for (int d = -2; d <= 2; d++)
            {
                if (d == 0) continue;
                int nb = cur + d;
                if (nb < 0 || nb >= n || closed[nb]) continue;
                float ng = g[cur] + Mathf.Abs(d) * STEP;
                if (ng < g[nb])
                {
                    g[nb] = ng;
                    f[nb] = ng + Mathf.Abs(nb - b) * STEP;
                    prev[nb] = cur;
                    if (!open.Contains(nb)) open.Add(nb);
                }
            }
        }

        var path = new List<float>();
        int c = b;
        while (c != -1) { path.Add(c * STEP); if (c == a) break; c = prev[c]; }
        path.Reverse();
        if (path.Count == 0 || path[0] != a * STEP) path.Insert(0, a * STEP);

        totalDist = 0f;
        for (int i = 1; i < path.Count; i++) totalDist += Mathf.Abs(path[i] - path[i - 1]);
        return path;
    }

    void DrawPath(int floor, List<float> us)
    {
        line.positionCount = us.Count;
        for (int i = 0; i < us.Count; i++)
            line.SetPosition(i, PWall(floor, us[i], 0f, 0.06f));
        line.enabled = true;
    }

    public void ClearPath()
    {
        if (line == null) return;
        line.positionCount = 0;
        line.enabled = false;
    }
}
