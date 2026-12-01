using UnityEngine;

/// <summary>自由漫游相机：右键拖动转向，WASD 平移，QE 升降，Shift 加速，滚轮调速。</summary>
public class FreeFlyCamera : MonoBehaviour
{
    public float speed = 22f;
    public float boost = 4f;
    public float lookSpeed = 3.2f;

    float yaw, pitch;

    void OnEnable()
    {
        Vector3 e = transform.eulerAngles;
        yaw = e.y;
        pitch = e.x > 180f ? e.x - 360f : e.x;
    }

    void Update()
    {
        // 右键拖动环视
        if (Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * lookSpeed;
            pitch -= Input.GetAxis("Mouse Y") * lookSpeed;
            pitch = Mathf.Clamp(pitch, -85f, 85f);
        }

        // 滚轮调速
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.001f)
            speed = Mathf.Clamp(speed * (1f + scroll * 0.8f), 4f, 160f);

        float sp = speed * (Input.GetKey(KeyCode.LeftShift) ? boost : 1f);
        Vector3 dir = Vector3.zero;
        if (Input.GetKey(KeyCode.W)) dir += Vector3.forward;
        if (Input.GetKey(KeyCode.S)) dir += Vector3.back;
        if (Input.GetKey(KeyCode.A)) dir += Vector3.left;
        if (Input.GetKey(KeyCode.D)) dir += Vector3.right;
        if (Input.GetKey(KeyCode.E)) dir += Vector3.up;
        if (Input.GetKey(KeyCode.Q)) dir += Vector3.down;

        if (dir != Vector3.zero)
        {
            Quaternion flat = Quaternion.Euler(0f, yaw, 0f);
            Vector3 move = flat * dir;
            if (dir.y != 0f) move = new Vector3(move.x, dir.y, move.z);
            transform.position += move.normalized * sp * Time.deltaTime;
        }

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }
}
