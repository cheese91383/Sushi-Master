using UnityEngine;

// 第一人稱走路 + 轉頭（電腦和手把測試用）。
// 掛在玩家根物件上（需要 CharacterController），攝影機放在它底下當子物件，高度約 1.6m。
//   左搖桿 / WASD   = 走路（往鏡頭朝向的方向）
//   右搖桿 / 滑鼠   = 轉頭（左右轉身體，上下轉攝影機）
// 滑鼠只有在游標鎖住時才會轉頭（InteractionDebugHUD 的 Esc 可以放開滑鼠）。
//
// 之後到 VR：頭盔自己會轉頭，右搖桿通常改成每次轉 30 度（snap turn），比較不會暈。
[RequireComponent(typeof(CharacterController))]
public class PlayerWalker : MonoBehaviour
{
    [Tooltip("攝影機；空白就找子物件裡的 Camera")]
    public Transform head;

    [Header("走路")]
    public float moveSpeed = 1.6f;          // 每秒幾公尺，店裡走路不用太快
    public float gravity = -9.81f;

    [Header("轉頭")]
    public float stickTurnSpeed = 140f;     // 右搖桿推到底，每秒轉幾度
    public float mouseSensitivity = 0.1f;   // 滑鼠每移動 1 像素轉幾度
    public float maxPitch = 80f;            // 上下最多看幾度

    CharacterController cc;
    float pitch;
    float verticalSpeed;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (head == null)
        {
            var cam = GetComponentInChildren<Camera>();
            if (cam != null) head = cam.transform;
        }
        if (head != null)
        {
            pitch = head.localEulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
        }
        InteractionInput.Ensure(gameObject);
    }

    void Update()
    {
        var input = InteractionInput.Instance;
        if (input == null) return;

        // 轉頭
        Vector2 look = input.LookStick.ReadValue<Vector2>() * stickTurnSpeed * Time.deltaTime;
        if (Cursor.lockState == CursorLockMode.Locked)
            look += input.LookMouse.ReadValue<Vector2>() * mouseSensitivity;
        if (input.LookLocked) look = Vector2.zero;   // 教學提示出現時先停住

        transform.Rotate(0f, look.x, 0f);
        pitch = Mathf.Clamp(pitch - look.y, -maxPitch, maxPitch);
        if (head != null) head.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        // 走路
        Vector2 m = input.MoveLocked ? Vector2.zero : Vector2.ClampMagnitude(input.Move.ReadValue<Vector2>(), 1f);
        Vector3 velocity = (transform.right * m.x + transform.forward * m.y) * moveSpeed;

        if (cc.isGrounded && verticalSpeed < 0f) verticalSpeed = -1f;   // 貼地
        verticalSpeed += gravity * Time.deltaTime;
        velocity.y = verticalSpeed;

        cc.Move(velocity * Time.deltaTime);
    }
}
