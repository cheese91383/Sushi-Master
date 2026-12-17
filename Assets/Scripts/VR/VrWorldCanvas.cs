using UnityEngine;
using UnityEngine.UI;

// 把 Screen Space Overlay 畫布（標題、開場提示、選天數…）在 VR 時改成浮在前方的 World Space 面板。
// VrRuntime 在 VR 時自動掛上，電腦版不會出現，原本的畫布設定也不用改。
//
// 擺法：出現時擺在臉的正前方；之後不跟著頭轉（比較不暈），
//       轉頭超過 followAngle 度才慢慢轉回眼前；玩家走路時跟著走。
[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public class VrWorldCanvas : MonoBehaviour
{
    [Tooltip("離眼睛多遠（公尺）")]
    public float distance = 1.6f;
    [Tooltip("整張畫布（1920 寬）在 VR 裡多寬（公尺）。1.8m 在 1.6m 遠 ≈ 視野 60°")]
    public float width = 1.8f;
    [Tooltip("中心比眼睛高多少（公尺，負的 = 往下）")]
    public float heightOffset = -0.05f;
    [Tooltip("轉頭超過幾度，面板才跟過來")]
    public float followAngle = 30f;
    public float followSpeed = 3f;

    Canvas canvas;
    bool wasVisible;
    float yaw;
    float targetYaw;
    bool following;

    void Awake()
    {
        canvas = GetComponent<Canvas>();
        Convert();
    }

    void Convert()
    {
        var rect = (RectTransform)transform;
        var scaler = GetComponent<CanvasScaler>();
        Vector2 size = new Vector2(1920f, 1080f);
        if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            size = scaler.referenceResolution;

        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        if (scaler != null) scaler.dynamicPixelsPerUnit = 2f;   // 字比較清楚

        float parentScale = rect.parent == null ? 1f : rect.parent.lossyScale.x;
        rect.localScale = Vector3.one * (width / size.x / parentScale);

        VrUi.DrawOnTop(gameObject);
        Place(true);
    }

    void LateUpdate()
    {
        bool visible = canvas.enabled && gameObject.activeInHierarchy;
        if (visible) Place(!wasVisible);
        wasVisible = visible;
    }

    void Place(bool snap)
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (canvas.worldCamera != cam) canvas.worldCamera = cam;
        var head = cam.transform;
        float facing = head.eulerAngles.y;

        if (snap)
        {
            yaw = targetYaw = facing;
            following = false;
        }
        else
        {
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, facing)) > followAngle) following = true;
            if (following)
            {
                targetYaw = facing;
                yaw = Mathf.LerpAngle(yaw, targetYaw, 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime));
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) < 1f) following = false;
            }
        }

        var rot = Quaternion.Euler(0f, yaw, 0f);
        transform.SetPositionAndRotation(head.position + rot * Vector3.forward * distance + Vector3.up * heightOffset, rot);
    }
}
