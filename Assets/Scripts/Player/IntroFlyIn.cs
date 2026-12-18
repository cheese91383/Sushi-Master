using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class IntroFlyIn : MonoBehaviour
{
    public Transform[] path;           // 照順序放：起點 → ... → 終點
    public float duration = 6f;        // 整段滑行幾秒
    public UnityEvent onArrived;

    bool started;

    void Awake()
    {
        var rig = GetComponent<CameraRig>();
        if (rig != null) rig.enabled = false;
    }

    void Start()
    {
        if (!Ready()) return;
        transform.SetPositionAndRotation(path[0].position, path[0].rotation);
    }

    void Update()
    {
        // 標題畫面：Enter、手把的 × / ○ / OPTIONS（有些 Android 手機會把 × 認成 ○），或點一下手機螢幕（Cardboard 紙盒的按鈕）
        if (started) return;
        var kb = Keyboard.current;
        bool pressed = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
        foreach (var pad in Gamepad.all)
            if (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)
                pressed = true;
        var touch = Touchscreen.current;
        if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) pressed = true;
        if (pressed) StartFly();
    }

    public void StartFly()
    {
        if (started || !Ready()) return;
        started = true;
        StartCoroutine(VrRuntime.Active ? VrArrive() : Fly());
    }

    // VR：鏡頭不動（自己移動的鏡頭在 VR 裡很容易暈）。
    // 畫面淡成黑色 → 玩家直接站到終點 → 場景在周圍亮起來。電腦版照舊播 Fly()。
    IEnumerator VrArrive()
    {
        yield return VrFade.To(1f, 0.45f);
        var end = path[path.Length - 1];
        transform.SetPositionAndRotation(end.position, end.rotation);
        yield return null;
        if (VrHead.Instance != null) VrHead.Instance.Recenter();   // 玩家現在臉朝的方向 = 終點的正前方
        yield return new WaitForSecondsRealtime(0.2f);
        onArrived.Invoke();
        yield return VrFade.To(0f, 1.1f);
    }

    bool Ready()
    {
        if (path == null || path.Length < 2) { Debug.LogError("IntroFlyIn：Path 至少要放 2 個點"); return false; }
        foreach (var p in path)
            if (p == null) { Debug.LogError("IntroFlyIn：Path 裡有空格 (None)"); return false; }
        return true;
    }

    IEnumerator Fly()
    {
        const int STEP = 80;                       // 每一段切成幾小份
        int segments = path.Length - 1;
        int n = segments * STEP;

        var points = new Vector3[n + 1];
        var length = new float[n + 1];
        for (int i = 0; i <= n; i++)
        {
            points[i] = PathPoint((float)i / STEP);
            if (i > 0) length[i] = length[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }
        float total = length[n];

        float time = 0f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float s = Mathf.SmoothStep(0f, 1f, time / duration);
            float target = s * total;

            int k = 1;
            while (k < n && length[k] < target) k++;
            float f = Mathf.InverseLerp(length[k - 1], length[k], target);
            transform.position = Vector3.Lerp(points[k - 1], points[k], f);

            // 鏡頭角度：看現在走在哪兩個點之間
            int seg = Mathf.Min((k - 1) / STEP, segments - 1);
            float r = Mathf.InverseLerp(length[seg * STEP], length[(seg + 1) * STEP], target);
            transform.rotation = Quaternion.Slerp(path[seg].rotation, path[seg + 1].rotation, r);

            yield return null;
        }

        var end = path[segments];
        transform.SetPositionAndRotation(end.position, end.rotation);
        onArrived.Invoke();
    }

    // u = 0 是第一個點，1 是第二個點，依此類推
    Vector3 PathPoint(float u)
    {
        int last = path.Length - 1;
        int i = Mathf.Min((int)u, last - 1);
        float t = u - i;
        Vector3 p0 = path[Mathf.Max(i - 1, 0)].position;
        Vector3 p1 = path[i].position;
        Vector3 p2 = path[i + 1].position;
        Vector3 p3 = path[Mathf.Min(i + 2, last)].position;
        return 0.5f * (2f * p1 + (p2 - p0) * t
            + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t
            + (3f * p1 - p0 - 3f * p2 + p3) * t * t * t);
    }
}