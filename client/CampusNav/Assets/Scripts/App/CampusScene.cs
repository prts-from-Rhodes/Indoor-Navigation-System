using System.Collections.Generic;
using UnityEngine;

/// <summary>让 TextMesh 始终朝向相机</summary>
public class Billboard : MonoBehaviour
{
    void LateUpdate()
    {
        var cam = AppRoot.I != null ? AppRoot.I.Cam : Camera.main;
        if (cam == null) return;
        Vector3 dir = transform.position - cam.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(dir);
    }
}

public class BuildingHit : MonoBehaviour
{
    public string buildingName;
    public Vector2 center;
}

/// <summary>室内教室里那个透明点击体：射线打中就知道点的是哪间教室</summary>
public class RoomHit : MonoBehaviour
{
    public string roomNo;
}

/// <summary>校园白模：地面（卫星底图）+ 建筑体块</summary>
public class CampusWorld : MonoBehaviour
{
    public static CampusWorld I;
    public Transform Root;
    public bool Built;
    public Transform Shuangli;
    public Transform PlayerMark;

    readonly List<GameObject> bldgs = new List<GameObject>();
    bool bldgsOn = true;

    /// <summary>进室内时把全部建筑收起来，只留地面 + 这一层，避免"楼层悬在一堆楼中间"</summary>
    public void SetBuildingsVisible(bool on)
    {
        if (bldgsOn == on) return;
        bldgsOn = on;
        for (int i = 0; i < bldgs.Count; i++)
            if (bldgs[i] != null && bldgs[i].activeSelf != on) bldgs[i].SetActive(on);
    }

    Material matRoof, matRoofKey, matBase;

    void Awake() { I = this; }

    public void Build()
    {
        if (Built) return;
        Built = true;
        Root = transform;

        var data = GameData.Campus;

        matRoof = MakeMat(new Color(0.86f, 0.87f, 0.89f));
        matBase = MakeMat(new Color(0.60f, 0.61f, 0.63f));
        matRoofKey = MakeMat(new Color(0.82f, 0.38f, 0.40f));

        try { BuildGround(data.map); }
        catch (System.Exception e) { Debug.LogError("[CampusNav] 地面构建失败：" + e); }

        if (data.buildings != null)
        {
            foreach (var b in data.buildings)
            {
                if (b == null || b.p == null || b.p.Length < 6) continue;
                bool key = b.n == "双理楼";
                var go = BuildPrism(b, key ? matRoofKey : matRoof, key ? matBase : null);
                if (go != null) bldgs.Add(go);
                if (key) Shuangli = go.transform;
            }
        }

        if (Shuangli != null)
        {
            // 楼体已高亮成深色，不再往楼顶放球——那会让人误以为是自己悬在楼顶
            var hit = Shuangli.GetComponent<BuildingHit>();
            if (hit != null)
            {
                var pin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pin.name = "Pin";
                pin.transform.SetParent(Shuangli, false);
                // 贴地放一个小圆盘当"楼栋标记"，高度 3cm，绝不会离开地面
                pin.transform.position = new Vector3(hit.center.x, 0.03f, hit.center.y);
                pin.transform.localScale = new Vector3(1.6f, 0.015f, 1.6f);
                pin.GetComponent<MeshRenderer>().sharedMaterial = MakeMat(Theme.Red);
                var col = pin.GetComponent<Collider>(); if (col) Destroy(col);
            }
        }

        BuildPlayerMark();
    }

    /// <summary>室外的"我的位置"：贴地圆盘 + 细柱 + 顶球，明确站在地面而不是悬空</summary>
    void BuildPlayerMark()
    {
        var root = new GameObject("PlayerMark").transform;
        root.SetParent(transform, false);
        PlayerMark = root;

        var matRed = MakeMat(Theme.Red);

        var halo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        halo.name = "Halo";
        halo.transform.SetParent(root, false);
        halo.transform.localPosition = new Vector3(0f, 0.035f, 0f);
        halo.transform.localScale = new Vector3(2.4f, 0.02f, 2.4f);
        var hc = halo.GetComponent<Collider>(); if (hc) Destroy(hc);
        halo.GetComponent<MeshRenderer>().sharedMaterial = MakeMat(new Color(0.72f, 0.16f, 0.22f));

        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "Pole";
        pole.transform.SetParent(root, false);
        pole.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        pole.transform.localScale = new Vector3(0.22f, 0.8f, 0.22f);
        var pc = pole.GetComponent<Collider>(); if (pc) Destroy(pc);
        pole.GetComponent<MeshRenderer>().sharedMaterial = matRed;

        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.SetParent(root, false);
        ball.transform.localPosition = new Vector3(0f, 1.78f, 0f);
        ball.transform.localScale = Vector3.one * 0.92f;
        var bc = ball.GetComponent<Collider>(); if (bc) Destroy(bc);
        ball.GetComponent<MeshRenderer>().sharedMaterial = matRed;

        root.gameObject.SetActive(false);
    }

    public bool PlayerMarkVisible
    {
        get { return PlayerMark != null && PlayerMark.gameObject.activeSelf; }
    }

    /// <summary>把室外定位标记放到地面指定位置</summary>
    public void SetPlayerMark(Vector2 xz, bool visible)
    {
        if (PlayerMark == null) return;
        if (PlayerMark.gameObject.activeSelf != visible) PlayerMark.gameObject.SetActive(visible);
        if (visible) PlayerMark.position = new Vector3(xz.x, 0f, xz.y);
    }

    void BuildGround(MapMeta m)
    {
        var go = new GameObject("Ground");
        go.transform.SetParent(transform, false);
        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();

        float x0 = m.minX, x1 = m.minX + m.span;
        float z0 = m.minZ, z1 = m.minZ + m.span;
        var mesh = new Mesh();
        mesh.vertices = new Vector3[] {
            new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0),
            new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1)
        };
        mesh.uv = new Vector2[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        mesh.triangles = new int[] { 0, 3, 2, 0, 2, 1 };
        mesh.normals = new Vector3[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;

        var mat = new Material(TextureShader());
        if (GameData.MapTex != null) mat.mainTexture = GameData.MapTex;
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.84f, 0.86f, 0.82f));
        mr.sharedMaterial = mat;
    }

    GameObject BuildPrism(Bldg b, Material roofMat, Material sideMat)
    {
        int n = b.p.Length / 2;
        var pts = new Vector2[n];
        for (int i = 0; i < n; i++) pts[i] = new Vector2(b.p[i * 2], b.p[i * 2 + 1]);

        float h = b.h > 0.5f ? b.h : 12f;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var trisTop = new List<int>();
        var trisSide = new List<int>();

        Vector2 c = Vector2.zero;
        for (int i = 0; i < n; i++) c += pts[i];
        c /= n;

        verts.Add(new Vector3(c.x, h, c.y));
        uvs.Add(new Vector2(c.x * 0.05f, c.y * 0.05f));
        for (int i = 0; i < n; i++)
        {
            verts.Add(new Vector3(pts[i].x, h, pts[i].y));
            uvs.Add(new Vector2(pts[i].x * 0.05f, pts[i].y * 0.05f));
        }
        for (int i = 0; i < n; i++)
        {
            trisTop.Add(0);
            trisTop.Add(1 + i);
            trisTop.Add(1 + (i + 1) % n);
        }

        for (int i = 0; i < n; i++)
        {
            var p0 = pts[i]; var p1 = pts[(i + 1) % n];
            int idx = verts.Count;
            verts.Add(new Vector3(p0.x, 0f, p0.y));
            verts.Add(new Vector3(p1.x, 0f, p1.y));
            verts.Add(new Vector3(p1.x, h, p1.y));
            verts.Add(new Vector3(p0.x, h, p0.y));
            uvs.Add(new Vector2(p0.x * 0.1f, 0f));
            uvs.Add(new Vector2(p1.x * 0.1f, 0f));
            uvs.Add(new Vector2(p1.x * 0.1f, h * 0.1f));
            uvs.Add(new Vector2(p0.x * 0.1f, h * 0.1f));
            trisSide.Add(idx); trisSide.Add(idx + 1); trisSide.Add(idx + 2);
            trisSide.Add(idx); trisSide.Add(idx + 2); trisSide.Add(idx + 3);
        }

        var go = new GameObject(string.IsNullOrEmpty(b.n) ? "Bldg" : b.n);
        go.transform.SetParent(transform, false);
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(trisTop, 0);
        mesh.SetTriangles(trisSide, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new Material[] { roofMat, sideMat != null ? sideMat : roofMat };

        var col = go.AddComponent<MeshCollider>();
        col.sharedMesh = mesh;

        var hit = go.AddComponent<BuildingHit>();
        hit.buildingName = b.n;
        hit.center = c;
        return go;
    }

    // ── shader 兜底 ───────────────────────────────────────
    // 打包时未被引用的 shader 会被 strip，真机上 Shader.Find 直接返回 null，
    // 于是 new Material(null) 抛 ArgumentNullException，Build() 整个中断（地面变洋红、UI 全没了）。
    // 这里改成"多级回退 + Resources 兜底"，保证任何情况下都拿得到 shader。
    static Shader _flat;

    /// <summary>Resources 里的自带 shader，打包必含，作为最后一道保险</summary>
    public static Shader FlatShader()
    {
        if (_flat == null) _flat = Resources.Load<Shader>("Shaders/CampusFlat");
        if (_flat == null) _flat = Shader.Find("Sprites/Default");
        if (_flat == null) _flat = Shader.Find("Standard");
        return _flat;
    }

    /// <summary>找第一个真机上确实存在的 shader</summary>
    public static Shader Pick(params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            var s = Shader.Find(names[i]);
            if (s != null) return s;
        }
        return FlatShader();
    }

    static Shader TextureShader()
    {
        // 地面要的就是"纯贴图、不受光"，自带 shader 在法线朝上时 shade=1，等同 Unlit/Texture
        return FlatShader();
    }

    public static Material MakeMat(Color c)
    {
        // 楼体也走自带 shader：Resources 里的一定会打进包，编辑器里看到什么手机上就是什么
        var sh = FlatShader();
        var m = new Material(sh);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        return m;
    }

    public void SetVisible(bool on)
    {
        if (Root != null) Root.gameObject.SetActive(on);
    }
}

/// <summary>双理楼 4F/5F 娃娃屋楼层：矮墙、可直接看到走廊内部</summary>
public class IndoorFloor : MonoBehaviour
{
    public static IndoorFloor I;

    public Transform Root;
    Transform root4, root5;
    public Transform Person, Estimate, EstRing;
    public LineRenderer Route;
    public bool Built;

    // 双理楼长轴方位：OSM 轮廓实测 8.7°（自 +X 向东逆时针），
    // 本工程的 u 轴 = (sinβ, cosβ)，故 β = 90° - 8.7° = 81.3°
    public static readonly float Beta = 81.3f * Mathf.Deg2Rad;
    // 楼梯口（u = 0 基准点）：楼体西端、走廊中线上
    public static readonly Vector2 P0 = new Vector2(327.0f, 42.0f);

    void Awake() { I = this; }

    public static Vector3 ToWorld(int floor, float u, float v)
    {
        float sx = Mathf.Sin(Beta), sz = Mathf.Cos(Beta);
        float nx = -Mathf.Cos(Beta), nz = Mathf.Sin(Beta);
        float x = P0.x + sx * u + nx * v;
        float z = P0.y + sz * u + nz * v;
        float y = (floor - 1) * GameData.FloorH;
        return new Vector3(x, y, z);
    }

    public static Vector2 ToUV(Vector3 w)
    {
        float sx = Mathf.Sin(Beta), sz = Mathf.Cos(Beta);
        float nx = -Mathf.Cos(Beta), nz = Mathf.Sin(Beta);
        float dx = w.x - P0.x, dz = w.z - P0.y;
        return new Vector2(dx * sx + dz * sz, dx * nx + dz * nz);
    }

    public void Build()
    {
        if (Built) return;
        Built = true;
        Root = transform;

        root4 = new GameObject("Floor4").transform;
        root4.SetParent(transform, false);
        root5 = new GameObject("Floor5").transform;
        root5.SetParent(transform, false);

        BuildFloor(root4, 4);
        BuildFloor(root5, 5);

        Person = MakeMarker("Person", Theme.Red, 0.55f);
        Estimate = MakeMarker("Estimate", Theme.Amber, 0.42f);
        EstRing = MakeDisc("EstRing", new Color(0.92f, 0.68f, 0.20f, 1f), 1.4f);

        var lineGo = new GameObject("RouteLine");
        lineGo.transform.SetParent(transform, false);
        Route = lineGo.AddComponent<LineRenderer>();
        Route.positionCount = 0;
        Route.startWidth = 0.18f;
        Route.endWidth = 0.18f;
        Route.useWorldSpace = true;
        Route.numCapVertices = 4;
        Route.numCornerVertices = 6;
        var sh = CampusWorld.Pick("Sprites/Default", "Unlit/Color", "Particles/Standard Unlit");
        Route.material = new Material(sh);
        Color lc = new Color(0.15f, 0.55f, 0.92f, 1f);
        Route.startColor = lc;
        Route.endColor = lc;
        Route.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Route.receiveShadows = false;

        SetFloorVisible(4, false);
        SetFloorVisible(5, false);
        Person.gameObject.SetActive(false);
        Estimate.gameObject.SetActive(false);
        EstRing.gameObject.SetActive(false);
    }

    Transform MakeMarker(string name, Color c, float r)
    {
        var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        cap.name = name;
        cap.transform.SetParent(transform, false);
        cap.transform.localScale = new Vector3(r * 0.9f, r, r * 0.9f);
        var col = cap.GetComponent<Collider>(); if (col) Destroy(col);
        cap.GetComponent<MeshRenderer>().sharedMaterial = CampusWorld.MakeMat(c);
        return cap.transform;
    }

    Transform MakeDisc(string name, Color c, float r)
    {
        var cy = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cy.name = name;
        cy.transform.SetParent(transform, false);
        cy.transform.localScale = new Vector3(r, 0.01f, r);
        var col = cy.GetComponent<Collider>(); if (col) Destroy(col);
        cy.GetComponent<MeshRenderer>().sharedMaterial = CampusWorld.MakeMat(c);
        return cy.transform;
    }

    /// <summary>沿走廊方向的扁长方体（自动跟随 5.7° 楼向）</summary>
    GameObject Slab(Transform root, string name, int floor, float u, float v, float lenU, float widthV,
        float yOff, float thick, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.position = ToWorld(floor, u, v) + new Vector3(0f, yOff, 0f);
        go.transform.rotation = Quaternion.Euler(0f, Beta * Mathf.Rad2Deg - 90f, 0f);
        go.transform.localScale = new Vector3(lenU, thick, widthV);
        var col = go.GetComponent<Collider>(); if (col) Destroy(col);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    void BuildFloor(Transform root, int floor)
    {
        Material matSlab = CampusWorld.MakeMat(new Color(0.90f, 0.91f, 0.94f));
        Material matWall = CampusWorld.MakeMat(new Color(0.80f, 0.81f, 0.84f));
        Material matRoom = CampusWorld.MakeMat(new Color(0.86f, 0.84f, 0.80f));
        Material matDesk = CampusWorld.MakeMat(new Color(0.69f, 0.65f, 0.58f));
        Material matBoard = CampusWorld.MakeMat(new Color(0.16f, 0.24f, 0.21f));
        Material matDoor = CampusWorld.MakeMat(new Color(0.58f, 0.62f, 0.68f));

        // 楼层板：走廊 + 两侧房间
        Slab(root, "CorridorSlab", floor, 44f, 0f, 96f, 3.2f, -0.09f, 0.18f, matSlab);
        Slab(root, "RoomsN", floor, 46f, 5.4f, 88f, 7.8f, -0.09f, 0.18f, matRoom);
        Slab(root, "RoomsS", floor, 46f, -5.4f, 88f, 7.8f, -0.09f, 0.18f, matRoom);

        // 走廊两侧矮墙（门洞自动留空）
        BuildWallRun(root, floor, 1.55f, matWall);
        BuildWallRun(root, floor, -1.55f, matWall);

        foreach (var r in GameData.Rooms)
        {
            if (r.floor != floor) continue;

            float v0 = r.side > 0 ? 1.6f : -1.6f;
            float v1 = r.side > 0 ? 9.2f : -9.2f;
            float sw = r.side > 0 ? 1f : -1f;

            // 房间隔墙
            AddWall(root, floor, r.u - 3.7f, v0, r.u - 3.7f, v1, matWall);
            AddWall(root, floor, r.u + 3.7f, v0, r.u + 3.7f, v1, matWall);

            // 黑板（贴在最外侧墙）+ 讲台
            Slab(root, "Board", floor, r.u, sw * 8.85f, 6.2f, 0.1f, 1.55f, 1.2f, matBoard);
            Slab(root, "Podium", floor, r.u - 2.4f, sw * 7.2f, 1.4f, 0.9f, 0.45f, 0.9f, matDesk);

            // 课桌 3 列 × 4 排
            for (int c = 0; c < 3; c++)
            {
                for (int row = 0; row < 4; row++)
                {
                    Slab(root, "Desk", floor, r.u + (c - 1) * 2.15f, sw * (3.0f + row * 1.45f),
                        1.25f, 0.6f, 0.36f, 0.72f, matDesk);
                }
            }

            // 门口地垫：一眼看出门开在哪
            Slab(root, "Doormat", floor, r.u, sw * 1.95f, 1.85f, 0.65f, 0.012f, 0.024f, matDoor);

            // 这间教室的点击体（透明，只用来接住射线 → 弹教室详情）
            var hitGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hitGo.name = "RoomHit_" + r.no;
            hitGo.transform.SetParent(root, false);
            hitGo.transform.position = ToWorld(floor, r.u, sw * 5.4f) + new Vector3(0f, 1.1f, 0f);
            hitGo.transform.rotation = Quaternion.Euler(0f, Beta * Mathf.Rad2Deg - 90f, 0f);
            hitGo.transform.localScale = new Vector3(7.4f, 2.2f, 7.4f);
            var hitMr = hitGo.GetComponent<MeshRenderer>();
            if (hitMr != null) hitMr.enabled = false;
            hitGo.AddComponent<RoomHit>().roomNo = r.no;

            MakeLabel(root, r.no, ToWorld(floor, r.u, sw * 5.6f) + new Vector3(0f, 1.15f, 0f), 0.2f,
                new Color(0.18f, 0.19f, 0.22f));
        }

        // 楼梯间：西端三面围合 + 上行楼梯
        AddWall(root, floor, -4.3f, -1.95f, -4.3f, 1.95f, matWall);
        AddWall(root, floor, -4.3f, 1.95f, -0.9f, 1.95f, matWall);
        AddWall(root, floor, -4.3f, -1.95f, -0.9f, -1.95f, matWall);
        BuildStairs(root, floor);
        MakeLabel(root, "楼梯间", ToWorld(floor, -2.7f, 0f) + new Vector3(0f, 2.2f, 0f), 0.17f, Theme.Red);

        MakeLabel(root, floor + "F", ToWorld(floor, 88f, 0f) + new Vector3(0f, 1.5f, 0f), 0.36f, Theme.Red);

        foreach (var b in GameData.Beacons)
        {
            if (b.floor != floor || b.status != 1) continue;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Beacon_" + b.code;
            go.transform.SetParent(root, false);
            go.transform.position = ToWorld(floor, b.u, b.v) + new Vector3(0f, b.h, 0f);
            go.transform.rotation = Quaternion.Euler(0f, Beta * Mathf.Rad2Deg - 90f, 0f);
            go.transform.localScale = new Vector3(0.26f, 0.16f, 0.16f);
            var col = go.GetComponent<Collider>(); if (col) Destroy(col);
            go.GetComponent<MeshRenderer>().sharedMaterial = CampusWorld.MakeMat(new Color(0.86f, 0.16f, 0.19f));

            MakeLabel(root, b.code.Substring(3), ToWorld(floor, b.u, b.v) + new Vector3(0f, b.h + 0.6f, 0f),
                0.12f, Theme.Red);
        }
    }

    void BuildWallRun(Transform root, int floor, float v, Material mat)
    {
        var doors = new List<float>();
        foreach (var r in GameData.Rooms)
            if (r.floor == floor && Mathf.Sign(v) == r.side) doors.Add(r.u);
        doors.Sort();

        float start = -4f;
        foreach (var d in doors)
        {
            float d0 = d - 0.9f, d1 = d + 0.9f;
            if (d0 > start) AddWall(root, floor, start, v, d0, v, mat);
            start = d1;
        }
        if (start < 92f) AddWall(root, floor, start, v, 92f, v, mat);
    }

    void AddWall(Transform root, int floor, float u0, float v0, float u1, float v1, Material mat)
    {
        var a = ToWorld(floor, u0, v0);
        var b = ToWorld(floor, u1, v1);
        float len = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        if (len < 0.05f) return;

        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Wall";
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3((a.x + b.x) * 0.5f, a.y + 0.58f, (a.z + b.z) * 0.5f);
        float ang = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
        go.transform.rotation = Quaternion.Euler(0f, ang, 0f);
        go.transform.localScale = new Vector3(0.12f, 1.16f, len);
        var col = go.GetComponent<Collider>(); if (col) Destroy(col);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    TextMesh MakeLabel(Transform root, string s, Vector3 pos, float size, Color c)
    {
        var go = new GameObject("Lbl_" + s);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        var tm = go.AddComponent<TextMesh>();
        tm.text = s;
        tm.font = Theme.Font;
        tm.fontSize = 64;
        tm.characterSize = size;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = c;
        var mr = go.GetComponent<MeshRenderer>();
        if (Theme.Font != null) mr.sharedMaterial = Theme.Font.material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        go.AddComponent<Billboard>();
        return tm;
    }

    /// <summary>楼梯间：沿 v 方向上行的单跑楼梯 + 休息平台 + 两侧扶手</summary>
    void BuildStairs(Transform root, int floor)
    {
        var matStep = CampusWorld.MakeMat(new Color(0.72f, 0.73f, 0.76f));
        var matRail = CampusWorld.MakeMat(new Color(0.44f, 0.46f, 0.50f));

        // 楼梯间范围：u ∈ [-4.3, -0.9]、v ∈ [-1.95, 1.95]
        const int steps = 14;
        const float v0 = -1.85f, v1 = 1.15f;
        const float cu = -2.6f;      // 梯段中心（u）
        const float wU = 1.95f;      // 梯段宽度（沿 u）
        float depth = (v1 - v0) / steps;
        float rise = GameData.FloorH / steps;

        for (int i = 0; i < steps; i++)
        {
            float v = v0 + depth * (i + 0.5f);
            float h = rise * (i + 1);
            // 每一级做成"从地面实心长上来"的方块，侧面看就是实心楼梯
            Slab(root, "Step" + i, floor, cu, v, wU, depth + 0.015f, h * 0.5f, h, matStep);
        }

        // 顶端休息平台
        Slab(root, "Landing", floor, cu, 1.5f, wU, 0.7f, GameData.FloorH * 0.5f, GameData.FloorH, matStep);

        // 两侧扶手：沿梯段倾斜放置
        float yaw = Beta * Mathf.Rad2Deg - 90f;
        float run = v1 - v0;
        float slope = Mathf.Atan2(GameData.FloorH, run) * Mathf.Rad2Deg;
        float railLen = Mathf.Sqrt(run * run + GameData.FloorH * GameData.FloorH) + 0.4f;

        for (int s = -1; s <= 1; s += 2)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Rail";
            go.transform.SetParent(root, false);
            var mid = ToWorld(floor, cu + s * (wU * 0.5f + 0.05f), (v0 + v1) * 0.5f);
            go.transform.position = mid + new Vector3(0f, GameData.FloorH * 0.5f + 0.95f, 0f);
            // 先绕本地 X 抬起坡度，再整体按楼向偏航
            go.transform.rotation = Quaternion.Euler(-slope, yaw, 0f);
            go.transform.localScale = new Vector3(0.06f, 0.06f, railLen);
            var col = go.GetComponent<Collider>(); if (col) Destroy(col);
            go.GetComponent<MeshRenderer>().sharedMaterial = matRail;
        }
    }

    public void SetFloorVisible(int floor, bool on)
    {
        if (!Built) return;
        if (floor == 4 && root4 != null) root4.gameObject.SetActive(on);
        if (floor == 5 && root5 != null) root5.gameObject.SetActive(on);
    }

    public void ShowOnly(int floor)
    {
        SetFloorVisible(4, floor == 4);
        SetFloorVisible(5, floor == 5);
    }

    public void HideAll() { SetFloorVisible(4, false); SetFloorVisible(5, false); }

    public void SetTrue(int floor, float u, float v, bool visible)
    {
        if (Person == null) return;
        Person.gameObject.SetActive(visible);
        if (!visible) return;
        Person.position = ToWorld(floor, u, v) + new Vector3(0f, 0.62f, 0f);
    }

    public void SetEstimate(int floor, float u, float v, bool visible)
    {
        if (Estimate == null) return;
        Estimate.gameObject.SetActive(visible);
        EstRing.gameObject.SetActive(visible);
        if (!visible) return;
        var w = ToWorld(floor, u, v);
        Estimate.position = w + new Vector3(0f, 0.45f, 0f);
        EstRing.position = w + new Vector3(0f, 0.06f, 0f);
    }

    /// <summary>回到室外时把室内的人和估算点一起收起来，否则会残留在 4F 半空</summary>
    public void HidePerson()
    {
        if (Person != null) Person.gameObject.SetActive(false);
        if (Estimate != null) Estimate.gameObject.SetActive(false);
        if (EstRing != null) EstRing.gameObject.SetActive(false);
    }

    public void DrawRoute(List<Vector3> pts)
    {
        if (Route == null) return;
        if (pts == null || pts.Count < 2) { Route.positionCount = 0; return; }
        Route.positionCount = pts.Count;
        for (int i = 0; i < pts.Count; i++) Route.SetPosition(i, pts[i] + new Vector3(0f, 0.07f, 0f));
    }

    public void ClearRoute() { if (Route != null) Route.positionCount = 0; }
}
