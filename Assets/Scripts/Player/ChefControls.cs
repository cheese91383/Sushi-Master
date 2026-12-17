using UnityEngine;
using UnityEngine.InputSystem;

// 主場景用：飛入動畫結束、按 F8 到師傅視角之後，讓玩家可以走路和轉頭。
// 掛在 Main Camera 上（跟 IntroFlyIn、BusinessFirstPersonPreview 同一個物件）。
//   左搖桿 / WASD = 走路；右搖桿 / 滑鼠 = 轉頭（滑鼠要在游標鎖住時才轉，Esc 可以放開）
//   VR（Cardboard）：頭部追蹤負責看（VrHead），右搖桿只做左右 30° 快轉，左搖桿往臉朝的方向走
// IntroFlyIn 會把 CameraRig 關掉，所以師傅視角原本是固定的；這個元件接手控制。
// 再按 F8 回到飛入終點時會停下來，交還給 BusinessFirstPersonPreview。
[RequireComponent(typeof(CharacterController))]
public class ChefControls : MonoBehaviour
{
    [Tooltip("空白就找同物件上的 IntroFlyIn")]
    public IntroFlyIn intro;

    [Header("走路")]
    public float moveSpeed = 1.6f;
    public float gravity = -9.81f;
    [Tooltip("眼睛離地多高（CharacterController 的高度）")]
    public float eyeHeight = 1.6f;
    [Tooltip("身體半徑：離牆 / 櫃台至少這麼遠")]
    public float bodyRadius = 0.3f;
    [Tooltip("鏡頭近裁切面：太大的話靠近櫃台會看穿（穿模）")]
    public float nearClip = 0.03f;

    [Header("轉頭")]
    public float stickTurnSpeed = 140f;
    public float mouseSensitivity = 0.1f;
    public float maxPitch = 80f;

    [Header("VR（Cardboard，只有 VR 時才用）")]
    [Tooltip("右搖桿往左 / 右推一下轉幾度。VR 時不能用搖桿上下看，頭自己會看")]
    public float vrSnapAngle = 30f;

    CharacterController cc;
    bool hasPreview;        // 有 BusinessFirstPersonPreview：F8 進師傅視角才開始；沒有：飛到就開始
    bool introFinished;
    bool atChefView;
    bool active;
    bool needInit;
    float yaw, pitch, verticalSpeed;
    bool snapReady = true;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        cc.height = eyeHeight;
        cc.radius = bodyRadius;
        cc.center = new Vector3(0f, -eyeHeight * 0.5f, 0f);   // 攝影機在膠囊頂端
        cc.enabled = false;                                    // 飛入時不要撞東西
        var cam = GetComponent<Camera>();
        if (cam != null && cam.nearClipPlane > nearClip) cam.nearClipPlane = nearClip;
        if (intro == null) intro = GetComponent<IntroFlyIn>();
        var preview = GetComponent<BusinessFirstPersonPreview>();
        hasPreview = preview != null && preview.enabled;   // 關掉的（例如有開場轉場時）當作沒有：飛到就能走
        InteractionInput.Ensure(gameObject);
    }

    void OnEnable()  { if (intro != null) intro.onArrived.AddListener(OnArrived); }
    void OnDisable() { if (intro != null) intro.onArrived.RemoveListener(OnArrived); SetActive(false); }

    void OnArrived()
    {
        introFinished = true;
        if (!hasPreview) SetActive(true);
    }

    void SetActive(bool on)
    {
        active = on;
        needInit = on;
        if (cc != null) cc.enabled = on;
        verticalSpeed = 0f;
    }

    void Update()
    {
        // 跟 BusinessFirstPersonPreview 一樣數 F8：進師傅視角 → 開始控制；回飛入終點 → 停
        var kb = Keyboard.current;
        if (hasPreview && introFinished && kb != null && kb.f8Key.wasPressedThisFrame)
        {
            atChefView = !atChefView;
            SetActive(atChefView);
            return;   // 這一幀 BusinessFirstPersonPreview 會搬攝影機，下一幀再接手
        }
        if (!active) return;

        if (needInit)
        {
            Vector3 e = transform.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
            needInit = false;
        }

        var input = InteractionInput.Instance;
        if (input == null) return;

        float moveYaw;
        if (VrRuntime.Active && VrHead.Instance != null)
        {
            // VR：頭部追蹤負責看，右搖桿只做左右快轉（推一下轉 30°，回中間才能再轉）
            float x = input.LookLocked ? 0f : input.LookStick.ReadValue<Vector2>().x;
            if (Mathf.Abs(x) < 0.3f) snapReady = true;
            else if (snapReady && Mathf.Abs(x) > 0.7f)
            {
                snapReady = false;
                VrHead.Instance.BodyYaw += Mathf.Sign(x) * vrSnapAngle;
            }
            moveYaw = VrHead.Instance.FacingYaw;   // 往臉朝的方向走
        }
        else
        {
            Look(input);
            moveYaw = yaw;
        }

        // 走路（只看水平朝向）
        Vector2 m = input.MoveLocked ? Vector2.zero : Vector2.ClampMagnitude(input.Move.ReadValue<Vector2>(), 1f);
        Quaternion flat = Quaternion.Euler(0f, moveYaw, 0f);
        Vector3 velocity = (flat * Vector3.right * m.x + flat * Vector3.forward * m.y) * moveSpeed;

        if (cc.isGrounded && verticalSpeed < 0f) verticalSpeed = -1f;
        verticalSpeed += gravity * Time.deltaTime;
        velocity.y = verticalSpeed;

        cc.Move(velocity * Time.deltaTime);
    }

    // 電腦版：右搖桿 / 滑鼠自由轉頭
    void Look(InteractionInput input)
    {
        Vector2 look = input.LookStick.ReadValue<Vector2>() * stickTurnSpeed * Time.deltaTime;
        if (Cursor.lockState == CursorLockMode.Locked)
            look += input.LookMouse.ReadValue<Vector2>() * mouseSensitivity;
        if (input.LookLocked) look = Vector2.zero;   // 教學提示出現時先停住
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, -maxPitch, maxPitch);
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }
}
