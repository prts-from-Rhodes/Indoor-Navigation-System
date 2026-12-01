using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 一键生成 CampusNav 演示场景：地面 + 208 栋建筑白模 + 双理楼 4F/5F 走廊 + 7 台信标 + 相机 + UI。
/// 菜单：CampusNav / ① 一键生成演示场景
/// </summary>
public class CampusSceneBuilder
{
    const string DATA_PATH = "/Resources/CampusNav/campus_buildings.json";
    const string SCENE_PATH = "Assets/Scenes/Demo.unity";

    const float FloorH = CorridorNav.FloorH;
    const float RoomH = CorridorNav.RoomH;
    const float HalfW = CorridorNav.HalfW;

    [Serializable] class Bd { public string n; public int l; public float h; public float[] p; }
    [Serializable] class Campus { public Bd[] buildings; }

    [MenuItem("CampusNav/旧版 Demo/生成旧版演示场景（Demo.unity）", false, 20)]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        SetupEnvironment();
        BuildGround();
        int count = BuildBuildings();
        BuildCorridor(4);
        BuildCorridor(5);
        BuildBeacons();
        BuildCameraAndApp();

        if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, SCENE_PATH);
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("完成",
            string.Format("场景已生成：{0}\n建筑 {1} 栋 + 4F/5F 走廊 + 7 台信标。\n\n直接点 Play 即可。", SCENE_PATH, count),
            "好");
    }

    // ── 环境 ─────────────────────────────────────────────
    static void SetupEnvironment()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.58f, 0.63f, 0.70f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.72f, 0.80f, 0.90f);
        RenderSettings.fogStartDistance = 260f;
        RenderSettings.fogEndDistance = 1100f;

        var go = new GameObject("Directional Light");
        var l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 1.15f;
        l.color = new Color(1f, 0.97f, 0.92f);
        l.shadows = LightShadows.Soft;
        l.shadowStrength = 0.55f;
        go.transform.rotation = Quaternion.Euler(48f, -34f, 0f);
    }

    static void BuildGround()
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = "Ground";
        g.transform.position = new Vector3(330f, -0.15f, 250f);
        g.transform.localScale = new Vector3(1100f, 0.3f, 1100f);
        g.GetComponent<Renderer>().sharedMaterial = Mat(new Color(0.46f, 0.53f, 0.44f));
        g.isStatic = true;
    }

    // ── 建筑 ─────────────────────────────────────────────
    static int BuildBuildings()
    {
        string path = Application.dataPath + DATA_PATH;
        if (!File.Exists(path))
        {
            EditorUtility.DisplayDialog("缺数据",
                "找不到 " + path + "\n请先把 Resources/CampusNav/campus_buildings.json 复制进 Assets。", "好");
            return 0;
        }

        var data = JsonUtility.FromJson<Campus>(File.ReadAllText(path));
        if (data == null || data.buildings == null) return 0;

        var normal = Mat(new Color(0.82f, 0.83f, 0.85f));
        var special = Mat(new Color(0.93f, 0.62f, 0.35f));

        var holder = new GameObject("Buildings").transform;
        int n = 0;

        foreach (var b in data.buildings)
        {
            if (b.p == null || b.p.Length < 6) continue;
            var poly = new List<Vector2>();
            for (int i = 0; i + 1 < b.p.Length; i += 2)
                poly.Add(new Vector2(b.p[i], b.p[i + 1]));

            var mesh = Extrude(poly, Mathf.Max(2f, b.h));
            if (mesh == null) continue;

            var go = new GameObject(string.IsNullOrEmpty(b.n) ? "bldg" : b.n);
            go.transform.SetParent(holder, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = (b.n == "双理楼") ? special : normal;
            mr.shadowCastingMode = ShadowCastingMode.On;
            n++;
        }
        return n;
    }

    static Vector3 V(Vector2 p, float y) { return new Vector3(p.x, y, p.y); }

    static void AddTri(List<Vector3> vs, List<int> ts, Vector3 a, Vector3 b, Vector3 c)
    {
        int i = vs.Count;
        vs.Add(a); vs.Add(b); vs.Add(c);
        ts.Add(i); ts.Add(i + 1); ts.Add(i + 2);
        int j = vs.Count;
        vs.Add(a); vs.Add(c); vs.Add(b);
        ts.Add(j); ts.Add(j + 1); ts.Add(j + 2);
    }

    static Mesh Extrude(List<Vector2> poly, float h)
    {
        if (poly.Count < 3) return null;

        var vs = new List<Vector3>();
        var ts = new List<int>();

        // 侧墙
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 a = poly[i];
            Vector2 b = poly[(i + 1) % poly.Count];
            AddTri(vs, ts, V(a, 0f), V(b, 0f), V(b, h));
            AddTri(vs, ts, V(a, 0f), V(b, h), V(a, h));
        }

        // 顶面
        var tri = EarClip(poly);
        for (int i = 0; i + 2 < tri.Count; i += 3)
        {
            AddTri(vs, ts,
                V(poly[tri[i]], h), V(poly[tri[i + 1]], h), V(poly[tri[i + 2]], h));
        }

        var mesh = new Mesh();
        mesh.name = "bldg";
        if (vs.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(vs);
        mesh.SetTriangles(ts, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
        float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
        float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
        bool neg = (d1 < 0) || (d2 < 0) || (d3 < 0);
        bool pos = (d1 > 0) || (d2 > 0) || (d3 > 0);
        return !(neg && pos);
    }

    static List<int> EarClip(List<Vector2> v)
    {
        int n = v.Count;
        var idx = new List<int>();
        for (int i = 0; i < n; i++) idx.Add(i);

        float area = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = v[i], b = v[(i + 1) % n];
            area += a.x * b.y - b.x * a.y;
        }
        if (area < 0f) idx.Reverse();

        var tris = new List<int>();
        int guard = 0;
        while (idx.Count > 3 && guard++ < n * 6)
        {
            bool cut = false;
            for (int i = 0; i < idx.Count; i++)
            {
                int i0 = idx[(i - 1 + idx.Count) % idx.Count];
                int i1 = idx[i];
                int i2 = idx[(i + 1) % idx.Count];
                Vector2 A = v[i0], B = v[i1], C = v[i2];

                float cross = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x);
                if (cross <= 1e-5f) continue;

                bool inside = false;
                for (int j = 0; j < idx.Count; j++)
                {
                    int ij = idx[j];
                    if (ij == i0 || ij == i1 || ij == i2) continue;
                    if (PointInTri(v[ij], A, B, C)) { inside = true; break; }
                }
                if (inside) continue;

                tris.Add(i0); tris.Add(i1); tris.Add(i2);
                idx.RemoveAt(i);
                cut = true;
                break;
            }
            if (!cut) break;
        }
        if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
        return tris;
    }

    // ── 走廊 ─────────────────────────────────────────────
    static Vector3 Q(int floor, float u, float lat, float yOff)
    {
        Vector3 p = CorridorNav.P(floor, u, lat);
        p.y = (floor - 1) * FloorH + yOff;
        return p;
    }

    static void BuildCorridor(int floor)
    {
        var holder = new GameObject("Corridor_" + floor + "F").transform;
        var mat = Mat(new Color(0.90f, 0.90f, 0.88f));
        var matFloor = Mat(new Color(0.55f, 0.58f, 0.62f));

        float u0 = 0f, u1 = 91f;
        float by = (floor - 1) * FloorH;

        // 地板
        AddQuadMesh(holder, "Floor", matFloor, Color.white,
            Q(floor, u0, -HalfW, 0.02f), Q(floor, u1, -HalfW, 0.02f),
            Q(floor, u1, HalfW, 0.02f), Q(floor, u0, HalfW, 0.02f));

        // 天花板
        AddQuadMesh(holder, "Ceiling", mat, Color.white,
            Q(floor, u0, -HalfW, RoomH), Q(floor, u1, -HalfW, RoomH),
            Q(floor, u1, HalfW, RoomH), Q(floor, u0, HalfW, RoomH));

        // 两侧墙
        AddQuadMesh(holder, "WallN", mat, Color.white,
            Q(floor, u0, HalfW, 0f), Q(floor, u1, HalfW, 0f),
            Q(floor, u1, HalfW, RoomH), Q(floor, u0, HalfW, RoomH));
        AddQuadMesh(holder, "WallS", mat, Color.white,
            Q(floor, u0, -HalfW, 0f), Q(floor, u1, -HalfW, 0f),
            Q(floor, u1, -HalfW, RoomH), Q(floor, u0, -HalfW, RoomH));

        // 两端封口
        AddQuadMesh(holder, "EndW", mat, Color.white,
            Q(floor, u0, -HalfW, 0f), Q(floor, u0, HalfW, 0f),
            Q(floor, u0, HalfW, RoomH), Q(floor, u0, -HalfW, RoomH));

        Debug.Log(string.Format("4F/5F 走廊 {0}F 已生成，标高 {1:0.00} m", floor, by));
    }

    static void AddQuadMesh(Transform parent, string name, Material mat, Color unused,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var vs = new List<Vector3>();
        var ts = new List<int>();
        AddTri(vs, ts, a, b, c);
        AddTri(vs, ts, a, c, d);

        var mesh = new Mesh();
        mesh.SetVertices(vs);
        mesh.SetTriangles(ts, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // ── 信标 ─────────────────────────────────────────────
    static void BuildBeacons()
    {
        var holder = new GameObject("Beacons").transform;
        var blue = Mat(new Color(0.15f, 0.45f, 0.95f));
        var green = Mat(new Color(0.15f, 0.80f, 0.45f));

        foreach (var b in CorridorNav.Beacons)
        {
            Vector3 p = CorridorNav.P(b.floor, b.u, CorridorNav.Lateral);
            p.y = b.y;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = b.code;
            go.transform.SetParent(holder, false);
            go.transform.position = p;
            go.transform.localScale = new Vector3(0.38f, 0.24f, 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, 95.7f, 0f);
            go.GetComponent<Renderer>().sharedMaterial = (b.floor == 4) ? blue : green;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<BoxCollider>());

            // 竖直光柱，便于从远处找到
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.name = b.code + "_beam";
            beam.transform.SetParent(holder, false);
            beam.transform.position = new Vector3(p.x, (b.floor - 1) * FloorH + 1.5f, p.z);
            beam.transform.localScale = new Vector3(0.06f, 3f, 0.06f);
            var m = Mat((b.floor == 4) ? new Color(0.2f, 0.5f, 1f, 0.55f) : new Color(0.2f, 0.9f, 0.5f, 0.55f));
            beam.GetComponent<Renderer>().sharedMaterial = m;
            UnityEngine.Object.DestroyImmediate(beam.GetComponent<BoxCollider>());
        }
    }

    // ── 相机与 App ────────────────────────────────────────
    static void BuildCameraAndApp()
    {
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        camGo.AddComponent<AudioListener>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.74f, 0.88f);
        cam.farClipPlane = 2400f;
        cam.nearClipPlane = 0.1f;
        camGo.transform.position = new Vector3(370f, 95f, 205f);
        camGo.transform.LookAt(new Vector3(370f, 0f, 45f));
        camGo.AddComponent<FreeFlyCamera>();

        var app = new GameObject("App");
        app.AddComponent<CorridorNav>();
        app.AddComponent<SimpleLoginUI>();
    }

    static Material Mat(Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        if (s == null) s = Shader.Find("Diffuse");
        var m = new Material(s);
        m.SetColor("_BaseColor", c);
        m.SetColor("_Color", c);
        return m;
    }
}
