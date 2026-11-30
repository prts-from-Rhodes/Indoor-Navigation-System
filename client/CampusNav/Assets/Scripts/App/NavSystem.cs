using System.Collections.Generic;
using UnityEngine;

public struct Waypoint
{
    public Vector3 pos;
    public int floor;      // 0 = 室外
    public string hint;    // 到达该点时的提示
}

public struct LocResult
{
    public Vector2 pos;    // 世界 XZ
    public float err;      // 估计误差（米）
    public int floor;      // 0 室外
    public int used;       // 参与解算的信标数
    public string src;     // "蓝牙 4 台" / "GPS"
}

/// <summary>可通行栅格 + A*（绕开建筑，不穿墙）</summary>
public class WalkGrid
{
    float minX, minZ, span;
    const float Cell = 7f;
    int n;
    bool[] blocked;
    public bool Ready;

    public void Build(CampusJson d)
    {
        var m = d.map;
        minX = m.minX; minZ = m.minZ; span = m.span;
        n = Mathf.CeilToInt(span / Cell);
        blocked = new bool[n * n];

        if (d.buildings != null)
        {
            foreach (var b in d.buildings)
            {
                if (b == null || b.p == null || b.p.Length < 6) continue;
                int cnt = b.p.Length / 2;
                var pts = new Vector2[cnt];
                float bx0 = float.MaxValue, bx1 = float.MinValue, bz0 = float.MaxValue, bz1 = float.MinValue;
                for (int i = 0; i < cnt; i++)
                {
                    pts[i] = new Vector2(b.p[i * 2], b.p[i * 2 + 1]);
                    bx0 = Mathf.Min(bx0, pts[i].x); bx1 = Mathf.Max(bx1, pts[i].x);
                    bz0 = Mathf.Min(bz0, pts[i].y); bz1 = Mathf.Max(bz1, pts[i].y);
                }
                int i0 = Mathf.Max(0, Mathf.FloorToInt((bx0 - 4f - minX) / Cell));
                int i1 = Mathf.Min(n - 1, Mathf.CeilToInt((bx1 + 4f - minX) / Cell));
                int j0 = Mathf.Max(0, Mathf.FloorToInt((bz0 - 4f - minZ) / Cell));
                int j1 = Mathf.Min(n - 1, Mathf.CeilToInt((bz1 + 4f - minZ) / Cell));

                for (int ix = i0; ix <= i1; ix++)
                    for (int iz = j0; iz <= j1; iz++)
                    {
                        if (blocked[ix * n + iz]) continue;
                        Vector2 p = Center(ix, iz);
                        if (Inside(pts, p) || NearEdge(pts, p, 2.6f)) blocked[ix * n + iz] = true;
                    }
            }
        }
        Ready = true;
    }

    public Vector2 Center(int ix, int iz)
    {
        return new Vector2(minX + (ix + 0.5f) * Cell, minZ + (iz + 0.5f) * Cell);
    }

    static bool Inside(Vector2[] poly, Vector2 p)
    {
        bool ins = false;
        int n = poly.Length;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                ins = !ins;
        }
        return ins;
    }

    static bool NearEdge(Vector2[] poly, Vector2 p, float d)
    {
        float d2 = d * d;
        int n = poly.Length;
        for (int i = 0, j = n - 1; i < n; j = i++)
            if (SegDist2(poly[j], poly[i], p) < d2) return true;
        return false;
    }

    static float SegDist2(Vector2 a, Vector2 b, Vector2 p)
    {
        Vector2 ab = b - a, ap = p - a;
        float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
        Vector2 q = a + ab * t;
        return (p - q).sqrMagnitude;
    }

    int Idx(float x, float z)
    {
        int ix = Mathf.Clamp(Mathf.FloorToInt((x - minX) / Cell), 0, n - 1);
        int iz = Mathf.Clamp(Mathf.FloorToInt((z - minZ) / Cell), 0, n - 1);
        return ix * n + iz;
    }

    int NearestFree(float x, float z)
    {
        int start = Idx(x, z);
        if (!blocked[start]) return start;
        int sx = start / n, sz = start % n;
        for (int r = 1; r < 12; r++)
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;
                    int ix = sx + dx, iz = sz + dz;
                    if (ix < 0 || iz < 0 || ix >= n || iz >= n) continue;
                    if (!blocked[ix * n + iz]) return ix * n + iz;
                }
        return start;
    }

    public bool LineClear(Vector2 a, Vector2 b)
    {
        float len = Vector2.Distance(a, b);
        int steps = Mathf.CeilToInt(len / (Cell * 0.5f));
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, i / (float)Mathf.Max(1, steps));
            if (blocked[Idx(p.x, p.y)]) return false;
        }
        return true;
    }

    static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

    public List<Vector2> Find(Vector2 from, Vector2 to)
    {
        var result = new List<Vector2>();
        if (!Ready) { result.Add(from); result.Add(to); return result; }

        int s = NearestFree(from.x, from.y);
        int g = NearestFree(to.x, to.y);
        int total = n * n;
        var gScore = new float[total];
        var fScore = new float[total];
        var came = new int[total];
        var closed = new bool[total];
        for (int i = 0; i < total; i++) { gScore[i] = float.MaxValue; fScore[i] = float.MaxValue; came[i] = -1; }

        var open = new List<int>();
        gScore[s] = 0f;
        fScore[s] = Vector2.Distance(Center(s / n, s % n), to);
        open.Add(s);

        int guard = 0;
        while (open.Count > 0 && guard++ < 20000)
        {
            int bi = 0;
            for (int i = 1; i < open.Count; i++) if (fScore[open[i]] < fScore[open[bi]]) bi = i;
            int cur = open[bi];
            open.RemoveAt(bi);
            if (cur == g) break;
            if (closed[cur]) continue;
            closed[cur] = true;

            int cx = cur / n, cz = cur % n;
            for (int k = 0; k < 8; k++)
            {
                int ix = cx + DX[k], iz = cz + DZ[k];
                if (ix < 0 || iz < 0 || ix >= n || iz >= n) continue;
                int ni = ix * n + iz;
                if (closed[ni] || blocked[ni]) continue;
                if (k >= 4)
                {
                    // 斜向需要两个正交格都通，避免贴角穿墙
                    if (blocked[cx * n + iz] || blocked[ix * n + cz]) continue;
                }
                float step = (k >= 4) ? Cell * 1.4142f : Cell;
                float ng = gScore[cur] + step;
                if (ng < gScore[ni])
                {
                    gScore[ni] = ng;
                    fScore[ni] = ng + Vector2.Distance(Center(ix, iz), to);
                    came[ni] = cur;
                    open.Add(ni);
                }
            }
        }

        var cells = new List<Vector2>();
        int c = g;
        while (c != -1 && c != s)
        {
            cells.Add(Center(c / n, c % n));
            c = came[c];
        }
        cells.Reverse();
        if (cells.Count == 0) { result.Add(from); result.Add(to); return result; }

        var raw = new List<Vector2>();
        raw.Add(from);
        raw.AddRange(cells);
        return Smooth(raw, from, to);
    }

    List<Vector2> Smooth(List<Vector2> raw, Vector2 from, Vector2 to)
    {
        var outp = new List<Vector2>();
        outp.Add(from);
        int i = 1;
        while (i < raw.Count)
        {
            int j = i;
            while (j + 1 < raw.Count && LineClear(outp[outp.Count - 1], raw[j + 1])) j++;
            outp.Add(raw[j]);
            i = j + 1;
        }
        if (Vector2.Distance(outp[outp.Count - 1], to) > 0.5f) outp.Add(to);
        return outp;
    }
}

/// <summary>室内定位：RSSI 模拟 + 三边解算</summary>
public static class LocSim
{
    public static float RssiOf(BeaconInfo b, Vector3 truePos)
    {
        var bp = IndoorFloor.ToWorld(b.floor, b.u, b.v) + new Vector3(0f, b.h, 0f);
        float d = Mathf.Max(0.5f, Vector3.Distance(bp, truePos));
        float rssi = GameData.P1m - 10f * GameData.PathLossN * Mathf.Log10(d);
        if (Mathf.Abs(bp.y - truePos.y) > 2.6f) rssi -= 15f;   // 隔层楼板衰减
        return rssi;
    }

    public static LocResult Indoor(int floor, Vector3 truePos, float sigma)
    {
        var pts = new List<Vector3>();
        var rss = new List<float>();
        var bus = new List<float>();
        var bhs = new List<float>();

        foreach (var b in GameData.Beacons)
        {
            if (b.status != 1 || b.floor != floor) continue;
            float r = RssiOf(b, truePos) + Random.Range(-sigma, sigma);
            if (r < -96f) continue;
            pts.Add(IndoorFloor.ToWorld(b.floor, b.u, b.v));
            rss.Add(r);
            bus.Add(b.u);
            bhs.Add(b.h);
        }

        var res = new LocResult { floor = floor, used = pts.Count, src = "蓝牙 " + pts.Count + " 台" };
        if (pts.Count < 2)
        {
            res.pos = new Vector2(truePos.x, truePos.z);
            res.err = 9.5f;
            return res;
        }

        var dist = new List<float>();
        for (int i = 0; i < pts.Count; i++)
            dist.Add(Mathf.Pow(10f, (GameData.P1m - rss[i]) / (10f * GameData.PathLossN)));

        // ① 先试 2D 三边最小二乘
        double a11 = 0, a12 = 0, a22 = 0, b1 = 0, b2 = 0;
        double x0 = pts[0].x, z0 = pts[0].z, d0 = dist[0];
        for (int i = 1; i < pts.Count; i++)
        {
            double xi = pts[i].x, zi = pts[i].z, di = dist[i];
            double ax = 2 * (xi - x0), az = 2 * (zi - z0);
            double bb = (d0 * d0 - di * di) + (xi * xi - x0 * x0) + (zi * zi - z0 * z0);
            a11 += ax * ax; a12 += ax * az; a22 += az * az;
            b1 += ax * bb; b2 += az * bb;
        }
        double det = a11 * a22 - a12 * a12;

        Vector2 uv;
        if (Mathf.Abs((float)det) > 1e-2)
        {
            double ex = (b1 * a22 - b2 * a12) / det;
            double ez = (a11 * b2 - a12 * b1) / det;
            uv = IndoorFloor.ToUV(new Vector3((float)ex, 0f, (float)ez));
            uv.y = Mathf.Clamp(uv.y, -8.5f, 8.5f);
        }
        else
        {
            // ② 信标共线（本工程 7 台贴同一面墙）→ 退化为沿走廊 1D 解算
            float bestU = 0f, bestCost = float.MaxValue;
            for (float u = -4f; u <= 92f; u += 0.2f)
            {
                float cost = 0f;
                for (int i = 0; i < bus.Count; i++)
                {
                    float du = u - bus[i];
                    float lat = 0.93f;                                  // 信标离中线 0.93 m，人走中线
                    float dy = bhs[i] - 1.15f;
                    float model = Mathf.Sqrt(du * du + lat * lat + dy * dy);
                    float e = model - dist[i];
                    cost += e * e;
                }
                if (cost < bestCost) { bestCost = cost; bestU = u; }
            }
            uv = new Vector2(bestU, 0f);
        }

        uv.x = Mathf.Clamp(uv.x, -4f, 92f);
        var wp = IndoorFloor.ToWorld(floor, uv.x, uv.y);

        res.pos = new Vector2(wp.x, wp.z);
        res.err = Vector2.Distance(new Vector2(truePos.x, truePos.z), res.pos);
        return res;
    }

    public static LocResult Outdoor(Vector3 truePos, float sigma)
    {
        var res = new LocResult { floor = 0, used = 0, src = "GPS · 北斗" };
        float dx = Random.Range(-sigma, sigma);
        float dz = Random.Range(-sigma, sigma);
        res.pos = new Vector2(truePos.x + dx, truePos.z + dz);
        res.err = Vector2.Distance(new Vector2(truePos.x, truePos.z), res.pos);
        return res;
    }
}

/// <summary>路径规划：室外栅格 + 室内走廊 + 跨层</summary>
public static class Router
{
    public static WalkGrid Grid;

    public static void Init()
    {
        Grid = new WalkGrid();
        Grid.Build(GameData.Campus);
    }

    public static List<Waypoint> Outdoor(Vector2 from, Vector2 to, string destName)
    {
        var list = new List<Waypoint>();
        var path = Grid != null ? Grid.Find(from, to) : null;
        if (path == null || path.Count == 0) { path = new List<Vector2> { from, to }; }
        for (int i = 0; i < path.Count; i++)
        {
            string hint = "";
            if (i == path.Count - 1) hint = "到达 " + destName;
            else if (i == 0) hint = "从当前位置出发";
            list.Add(new Waypoint
            {
                pos = new Vector3(path[i].x, 0f, path[i].y),
                floor = 0,
                hint = hint
            });
        }
        return list;
    }

    public static List<Waypoint> ToRoom(Vector2 from, RoomInfo room, string destName)
    {
        var list = new List<Waypoint>();

        // 1) 室外走到双理楼南门
        Vector2 gate = new Vector2(331.5f, 12.5f);
        var outdoor = Grid != null ? Grid.Find(from, gate) : new List<Vector2> { from, gate };
        for (int i = 0; i < outdoor.Count; i++)
        {
            string hint = "";
            if (i == 0) hint = "从当前位置出发";
            else if (i == outdoor.Count - 1) hint = "到达双理楼南门";
            list.Add(new Waypoint { pos = new Vector3(outdoor[i].x, 0f, outdoor[i].y), floor = 0, hint = hint });
        }

        // 2) 进楼梯间（4F）
        var stairs4 = IndoorFloor.ToWorld(4, 0f, 0f);
        list.Add(new Waypoint { pos = stairs4, floor = 4, hint = "进入楼梯间，走楼梯上 " + room.floor + "F" });

        // 3) 若目标在 5 层，先上楼
        if (room.floor >= 5)
        {
            var up4 = IndoorFloor.ToWorld(4, -2.4f, 0f);
            list.Add(new Waypoint { pos = up4, floor = 4, hint = "沿楼梯上行" });
            var up5 = IndoorFloor.ToWorld(5, -2.4f, 0f);
            list.Add(new Waypoint { pos = up5, floor = 5, hint = "已到 5F，进入东侧走廊" });
        }

        // 4) 走廊走到门口
        var door = IndoorFloor.ToWorld(room.floor, room.u, room.side * 1.15f);
        list.Add(new Waypoint { pos = IndoorFloor.ToWorld(room.floor, 0f, 0f), floor = room.floor, hint = room.floor + "F 走廊起点（信标 SL-" + room.floor + "-01）" });
        list.Add(new Waypoint { pos = door, floor = room.floor, hint = "到达 " + destName + " 门口" });
        list.Add(new Waypoint { pos = IndoorFloor.ToWorld(room.floor, room.u, room.side * 3.6f), floor = room.floor, hint = "进入教室，导航结束" });

        return list;
    }
}
