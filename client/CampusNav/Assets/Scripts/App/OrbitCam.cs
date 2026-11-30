using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 3D 自由视角相机：单指/左键拖动旋转，双指捏合/滚轮缩放，
/// 双指拖动/右键拖动平移。AppRoot 只在"场景上下文变化"时下发一次取景，
/// 之后视角完全交给用户，不会被自动跟随抢回去。
/// </summary>
public class OrbitCam : MonoBehaviour
{
    public Camera Cam;

    public Vector3 Focus = new Vector3(300f, 0f, 40f);
    public Vector3 WantFocus = new Vector3(300f, 0f, 40f);
    public float Yaw = 39f;
    public float Pitch = 56f;
    public float Dist = 1500f;
    public float WantDist = 1500f;

    public float MinDist = 12f;
    public float MaxDist = 3200f;
    public float MinPitch = 6f;
    public float MaxPitch = 88f;

    /// <summary>2D 模式下必须关掉，否则拖地图会把相机也转跑</summary>
    public bool AcceptInput = true;

    /// <summary>本次指针按下期间是否发生过拖动（用来抑制"拖完误点建筑"）</summary>
    public bool Dragged;

    float lastAuto = -1f;
    bool rotDrag, panDrag;
    Vector3 lastMouse;
    float pinchPrev;
    Vector2 pinchPrevMid;

    void Awake()
    {
        if (Cam == null) Cam = GetComponent<Camera>();
    }

    /// <summary>取景：只有在自动距离明显变化（换场景）时才覆盖用户缩放，否则保留用户视角</summary>
    public void Frame(Vector3 focus, float dist)
    {
        WantFocus = focus;
        bool changed = lastAuto < 0f || Mathf.Abs(dist - lastAuto) > Mathf.Max(6f, lastAuto * 0.04f);
        if (changed)
        {
            lastAuto = dist;
            WantDist = Mathf.Clamp(dist, MinDist, MaxDist);
        }
    }

    /// <summary>立即跳到位（切页 / 第一次进 3D）</summary>
    public void Snap(Vector3 focus, float dist)
    {
        lastAuto = dist;
        Focus = WantFocus = focus;
        Dist = WantDist = Mathf.Clamp(dist, MinDist, MaxDist);
        Apply(0f);
    }

    /// <summary>跟随玩家（只跟焦点，不动用户的角度和缩放）</summary>
    public void Follow(Vector3 focus)
    {
        WantFocus = focus;
    }

    public void SetAngles(float yaw, float pitch)
    {
        Yaw = yaw;
        Pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
    }

    /// <summary>外部改变自动距离（例如"回到我的位置"想拉近）</summary>
    public void SetDistance(float dist)
    {
        lastAuto = -1f;
        WantDist = Mathf.Clamp(dist, MinDist, MaxDist);
    }

    /// <summary>下次 Frame 无条件重新取景（换场景 / 重置视角）</summary>
    public void ClearAuto()
    {
        lastAuto = -1f;
    }

    public void ZoomBy(float factor)
    {
        WantDist = Mathf.Clamp(WantDist * factor, MinDist, MaxDist);
    }

    void Update()
    {
        if (Cam == null || !Cam.enabled || !AcceptInput) return;

        // ── 触屏 ──
        if (Input.touchCount > 0)
        {
            // 手指落在按钮 / 卡片上时不要转相机
            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId))
            {
                pinchPrev = 0f;
                return;
            }
            if (Input.touchCount == 1)
            {
                var t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began) Dragged = false;
                else if (t.phase == TouchPhase.Moved) Rotate(t.deltaPosition * 0.28f);
            }
            else
            {
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                float d = Vector2.Distance(a.position, b.position);
                Vector2 mid = (a.position + b.position) * 0.5f;
                if (a.phase == TouchPhase.Began || b.phase == TouchPhase.Began)
                {
                    pinchPrev = d;
                    pinchPrevMid = mid;
                    Dragged = true;
                }
                else
                {
                    if (pinchPrev > 1f && Mathf.Abs(d - pinchPrev) > 0.6f)
                        ZoomBy(Mathf.Clamp(pinchPrev / Mathf.Max(1f, d), 0.82f, 1.22f));
                    Vector2 dm = mid - pinchPrevMid;
                    if (dm.sqrMagnitude > 0.5f) Pan(dm);
                    pinchPrev = d;
                    pinchPrevMid = mid;
                    Dragged = true;
                }
            }
            return;
        }

        // ── 鼠标 ──
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        if (Input.GetMouseButtonDown(0))
        {
            Dragged = false;
            if (!overUI) { rotDrag = true; lastMouse = Input.mousePosition; }
        }
        if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
        {
            panDrag = true;
            lastMouse = Input.mousePosition;
        }
        if (Input.GetMouseButtonUp(0)) rotDrag = false;
        if (Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2)) panDrag = false;

        if (rotDrag)
        {
            Vector3 d = Input.mousePosition - lastMouse;
            if (d.sqrMagnitude > 0.01f)
            {
                Rotate(new Vector2(d.x, d.y) * 1.15f);
                lastMouse = Input.mousePosition;
            }
        }
        if (panDrag)
        {
            Vector3 d = Input.mousePosition - lastMouse;
            if (d.sqrMagnitude > 0.01f) { Pan(new Vector2(d.x, d.y)); lastMouse = Input.mousePosition; }
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f && !overUI) ZoomBy(Mathf.Pow(0.86f, scroll));
    }

    void Rotate(Vector2 delta)
    {
        if (delta.sqrMagnitude < 0.0001f) return;
        Yaw += delta.x;
        Pitch = Mathf.Clamp(Pitch - delta.y, MinPitch, MaxPitch);
        if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) > 3f) Dragged = true;
    }

    void Pan(Vector2 delta)
    {
        float k = Dist * 0.0016f;
        Vector3 right = transform.right; right.y = 0f;
        Vector3 fwd = transform.forward; fwd.y = 0f;
        if (right.sqrMagnitude < 0.001f) right = Vector3.right;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        right.Normalize();
        fwd.Normalize();
        WantFocus -= (right * delta.x + fwd * delta.y) * k;
        ClampFocus();
    }

    void ClampFocus()
    {
        var m = GameData.Campus != null ? GameData.Campus.map : null;
        if (m == null) return;
        WantFocus.x = Mathf.Clamp(WantFocus.x, m.minX - 260f, m.minX + m.span + 260f);
        WantFocus.z = Mathf.Clamp(WantFocus.z, m.minZ - 260f, m.minZ + m.span + 260f);
    }

    void LateUpdate()
    {
        Apply(Time.deltaTime);
    }

    void Apply(float dt)
    {
        if (Cam == null) return;
        float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-9f * dt);
        Focus = Vector3.Lerp(Focus, WantFocus, k);
        Dist = Mathf.Lerp(Dist, WantDist, k);
        Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
        Vector3 pos = Focus - rot * Vector3.forward * Dist;
        transform.position = pos;
        transform.rotation = rot;
    }

    /// <summary>焦点是否还停在某个位置附近（用于判断用户有没有手动挪走）</summary>
    public bool FocusNear(Vector3 p, float tol)
    {
        return (WantFocus - p).sqrMagnitude <= tol * tol;
    }
}
