using UnityEngine;
using UnityEngine.InputSystem;

// 玩家的輸入層：走路、轉頭、抓取、使用，同時綁鍵盤滑鼠、PS4 手把、VR 控制器。
// 其他程式只讀 Instance 上的動作，不直接碰 Keyboard.current，手把到了不用改任何程式。
//
//              鍵盤滑鼠        PS4 手把      VR 控制器
//   Move       WASD            左搖桿        —
//   LookStick  —               右搖桿        —
//   LookMouse  滑鼠移動        —             —
//   Grab       左鍵 或 F       ✕ (South)     握把 Grip
//   Use        右鍵 或 R       □ (West)      扳機 Trigger
//
// 注意：Q / E / 方向鍵 / Tab 已經給 CameraRig 換站位用，Space / 1 2 3 給 LevelTester，所以這裡避開。
[DefaultExecutionOrder(-100)]
public class InteractionInput : MonoBehaviour
{
    public static InteractionInput Instance { get; private set; }

    public InputAction Move { get; private set; }
    public InputAction LookStick { get; private set; }
    public InputAction LookMouse { get; private set; }
    public InputAction Grab { get; private set; }
    public InputAction Use { get; private set; }

    // 暫時不讓玩家走路 / 轉頭（按鍵還是讀得到）。新手按鍵提示（TutorialPrompts）出現時用。
    public bool MoveLocked { get; set; }
    public bool LookLocked { get; set; }

    InputAction[] all;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        Move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
        Move.AddBinding("<Gamepad>/leftStick");
        Move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");

        LookStick = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick", expectedControlType: "Vector2");
        LookMouse = new InputAction("LookMouse", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");

        Grab = new InputAction("Grab", InputActionType.Button);
        Grab.AddBinding("<Mouse>/leftButton");
        Grab.AddBinding("<Keyboard>/f");
        Grab.AddBinding("<Gamepad>/buttonSouth");
        Grab.AddBinding("<XRController>/{GripButton}");

        Use = new InputAction("Use", InputActionType.Button);
        Use.AddBinding("<Mouse>/rightButton");
        Use.AddBinding("<Keyboard>/r");
        Use.AddBinding("<Gamepad>/buttonWest");
        Use.AddBinding("<XRController>/{TriggerButton}");

        all = new[] { Move, LookStick, LookMouse, Grab, Use };
    }

    void OnEnable()
    {
        if (all != null) foreach (var a in all) a.Enable();
    }

    void OnDisable()
    {
        if (all != null) foreach (var a in all) a.Disable();
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        if (all != null) foreach (var a in all) a.Dispose();
        Instance = null;
    }

    // 確保場景裡有一個；PlayerInteractor / PlayerWalker 啟動時會呼叫
    public static InteractionInput Ensure(GameObject host)
    {
        if (Instance != null) return Instance;
        return host.AddComponent<InteractionInput>();
    }
}
