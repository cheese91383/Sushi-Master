using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

// VR 頭部追蹤（Cardboard 只有轉動，沒有位置）。VrRuntime 在 VR 時自動掛到 Main Camera，電腦版不會出現。
//
// 攝影機朝向 = 身體朝向（BodyYaw，只有左右）× 頭的轉動。
//   ・走路、30° 快轉（ChefControls）改的是 BodyYaw，頭怎麼轉都不會跟它打架
//   ・其他程式直接設定攝影機朝向（例如開場、重新開始）時，自動把那個方向當成新的身體朝向
//   ・按右搖桿（R3）= 重新置中：現在臉朝的方向變成正前方
//
// 不用 XR Origin / Tracked Pose Driver：所有玩家程式（ChefControls、PlayerInteractor…）都在 Main Camera 上，
// 改成父子結構要動到場景和很多程式，這樣做電腦版完全不受影響。
[DefaultExecutionOrder(10000)]
public class VrHead : MonoBehaviour
{
    public static VrHead Instance { get; private set; }

    // 身體朝向（世界座標的 Y 角度）
    public float BodyYaw { get; set; }

    // 現在臉朝的方向（含頭的轉動），走路方向用這個
    public float FacingYaw => transform.eulerAngles.y;

    float recenterYaw;
    Quaternion lastWritten;
    bool hasWritten;
    bool recenterOnFirstPose = true;

    void OnEnable()
    {
        Instance = this;
        BodyYaw = transform.eulerAngles.y;
        hasWritten = false;
        Application.onBeforeRender += Apply;
    }

    void OnDisable()
    {
        Application.onBeforeRender -= Apply;
        if (Instance == this) Instance = null;
    }

    void LateUpdate()
    {
        var pad = Gamepad.current;
        if (pad != null && pad.rightStickButton.wasPressedThisFrame) Recenter();
        Apply();
    }

    // 現在臉朝的方向當作正前方
    public void Recenter()
    {
        if (TryHead(out var q)) recenterYaw = q.eulerAngles.y;
    }

    void Apply()
    {
        if (!VrRuntime.Active) return;

        // 別的程式這一幀直接轉了攝影機：把那個方向當成新的身體朝向
        if (hasWritten && Quaternion.Angle(transform.rotation, lastWritten) > 1f)
            BodyYaw = transform.eulerAngles.y;

        if (!TryHead(out var head)) head = Quaternion.identity;
        else if (recenterOnFirstPose)
        {
            recenterOnFirstPose = false;
            recenterYaw = head.eulerAngles.y;   // 一開始臉朝的方向 = 正前方
        }

        lastWritten = Quaternion.Euler(0f, BodyYaw - recenterYaw, 0f) * head;
        transform.rotation = lastWritten;
        hasWritten = true;
    }

    static bool TryHead(out Quaternion rotation)
    {
        var device = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
        if (device.isValid && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation, out rotation)) return true;
        device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (device.isValid && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out rotation)) return true;
        rotation = Quaternion.identity;
        return false;
    }
}
