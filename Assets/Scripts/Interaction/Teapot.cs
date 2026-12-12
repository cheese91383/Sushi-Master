using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// 茶壺：拿起來靠近一個還沒倒茶的茶杯，按使用鍵（右鍵 / R / □）就播倒茶動畫，倒完茶杯變成可以上菜。
// 拿起茶壺後要先倒完一杯才能放下（PlayerInteractor 會問 CanPutDown）。
// 不評分：倒好的茶一律 Perfect（倒茶不做小遊戲，2026/12/12 決定）。
// 動畫只轉子物件 Visual（茶壺傾斜），根物件的位置還是由 PlayerInteractor 控制。
[RequireComponent(typeof(Grabbable))]
public class Teapot : MonoBehaviour
{
    [Tooltip("茶壺和茶杯水平距離多近算碰到（公尺）")]
    public float pourRange = 0.3f;
    [Tooltip("茶壺最多可以比杯子高多少還算碰到（公尺）")]
    public float maxHeightAbove = 0.7f;
    [Tooltip("準心對著杯子：夾角幾度內算對到")]
    public float aimAngle = 30f;
    [Tooltip("準心對著杯子：多遠以內")]
    public float reach = 1.2f;

    [Header("動畫")]
    public float tiltAngle = 55f;
    public float tiltTime = 0.35f;
    public float pourTime = 1.0f;
    public Color teaColor = new Color(0.42f, 0.6f, 0.18f);

    [Header("提示字")]
    [Tooltip("提示用的中文字型（Noto Sans TC）；空白就用系統字型")]
    public Font popupFont;
    public float doneShowSeconds = 1.5f;

    public bool IsPouring { get; private set; }
    public TeaCup NearCup { get; private set; }           // 現在按下去會倒的杯子
    public bool PouredSinceGrab { get; private set; }     // 這次拿起來之後倒過了沒
    // 倒過一杯才能放下；但場上已經沒有空杯可倒的話（例如茶都倒好了又拿起茶壺）就直接放下，不會卡住
    public bool CanPutDown => !IsPouring && (PouredSinceGrab || !AnyEmptyCup());

    static bool AnyEmptyCup()
    {
        foreach (var cup in TeaCup.All)
            if (cup != null && !cup.ready && !cup.IsHeld) return true;
        return false;
    }

    Grabbable grab;
    bool everPoured;
    Transform visual;
    Quaternion visualBase;
    LineRenderer stream;
    TeaPopup popup;

    void Awake()
    {
        grab = GetComponent<Grabbable>();
        if (string.IsNullOrEmpty(grab.itemTag)) grab.itemTag = "teapot";
        if (string.IsNullOrEmpty(grab.displayName)) grab.displayName = "茶壺";
        // 放下時不要倒下：鎖住旋轉（掉在茶盤邊緣也是站著）；一開始乖乖待在原位
        var body = GetComponent<Rigidbody>();
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.isKinematic = true;
        visual = transform.Find("Visual");
        if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
        if (visual != null) visualBase = visual.localRotation;
        grab.onGrabbed.AddListener(() => PouredSinceGrab = everPoured);   // 第一次拿起來要先倒；倒過之後再拿就不用重倒才能放下
    }

    void Update()
    {
        NearCup = null;
        if (IsPouring || !grab.IsHeld) return;
        NearCup = FindCup();
    }

    // 拿著茶壺按使用鍵：旁邊有空茶杯就開始倒。回傳 true = 這次按鍵用掉了（倒茶中也算）
    public bool TryPour()
    {
        if (IsPouring) return true;
        if (!grab.IsHeld) return false;
        var cup = FindCup();
        if (cup == null) return false;
        StartCoroutine(Pour(cup));
        return true;
    }

    // 要倒哪一杯：準心對著的空茶杯（夾角 aimAngle 內、手搆得到），或茶壺旁邊的空茶杯
    TeaCup FindCup()
    {
        var cam = Camera.main != null ? Camera.main.transform : null;
        Vector3 p = transform.position;
        TeaCup best = null;
        float bestScore = float.MaxValue;
        foreach (var cup in TeaCup.All)
        {
            if (cup == null || cup.ready || cup.IsHeld) continue;
            Vector3 c = cup.transform.position;
            float score = float.MaxValue;

            float near = new Vector2(p.x - c.x, p.z - c.z).magnitude;
            float up = p.y - c.y;
            if (near < pourRange && up > -0.05f && up < maxHeightAbove) score = near;          // 茶壺就在杯子旁邊

            if (cam != null)
            {
                Vector3 to = c - cam.position;
                float angle = Vector3.Angle(cam.forward, to);
                if (to.magnitude < reach && angle < aimAngle) score = Mathf.Min(score, angle * 0.01f);   // 準心對著杯子
            }
            if (score < bestScore) { bestScore = score; best = cup; }
        }
        return best;
    }

    IEnumerator Pour(TeaCup cup)
    {
        IsPouring = true;
        cup.SetFill(0f);
        ShowPopup(cup, "倒茶中…", 0f, false);

        // 1. 傾斜
        for (float t = 0f; t < tiltTime; t += Time.deltaTime)
        {
            if (!Still(cup)) { yield return Abort(cup); yield break; }
            Tilt(cup, Mathf.SmoothStep(0f, 1f, t / tiltTime));
            yield return null;
        }

        // 2. 倒：茶水線 + 杯子裡的茶慢慢變多
        ShowStream(true);
        for (float t = 0f; t < pourTime; t += Time.deltaTime)
        {
            if (!Still(cup)) { yield return Abort(cup); yield break; }
            Tilt(cup, 1f);
            UpdateStream(cup);
            cup.SetFill(t / pourTime);
            yield return null;
        }
        ShowStream(false);
        cup.SetFill(1f);
        cup.Finish(100f);
        PouredSinceGrab = true;
        everPoured = true;
        ShowPopup(cup, "<color=#FFD23F><size=64>！</size></color> 倒完了！", doneShowSeconds, true);

        // 3. 扶正
        for (float t = 0f; t < tiltTime; t += Time.deltaTime)
        {
            Tilt(cup, 1f - Mathf.SmoothStep(0f, 1f, t / tiltTime));
            yield return null;
        }
        ResetTilt();
        IsPouring = false;
    }

    // 倒到一半：放下茶壺、或杯子被拿走 → 不算完成
    bool Still(TeaCup cup) => cup != null && grab.IsHeld && !cup.IsHeld;

    IEnumerator Abort(TeaCup cup)
    {
        if (popup != null) popup.Hide();
        ShowStream(false);
        if (cup != null && !cup.ready) cup.SetFill(0f);
        ResetTilt();
        IsPouring = false;
        yield break;
    }

    // 往杯子的方向傾斜（壺嘴朝杯子），k = 0..1
    void Tilt(TeaCup cup, float k)
    {
        if (visual == null) return;
        Vector3 dir = cup.transform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-6f) dir = transform.forward;
        Vector3 axis = Vector3.Cross(Vector3.up, dir.normalized);
        Quaternion world = Quaternion.AngleAxis(tiltAngle * k, axis) * (transform.rotation * visualBase);
        visual.rotation = world;
    }

    void ResetTilt()
    {
        if (visual != null) visual.localRotation = visualBase;
    }

    void ShowStream(bool on)
    {
        if (stream == null)
        {
            if (!on) return;
            var go = new GameObject("TeaStream");
            go.transform.SetParent(transform, false);
            stream = go.AddComponent<LineRenderer>();
            stream.positionCount = 2;
            stream.useWorldSpace = true;
            stream.startWidth = 0.014f;
            stream.endWidth = 0.009f;
            stream.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stream.receiveShadows = false;
            stream.sharedMaterial = TeaCup.TeaMaterial(teaColor);
        }
        stream.enabled = on;
    }

    void UpdateStream(TeaCup cup)
    {
        if (stream == null) return;
        Bounds pot = grab.GetRenderBounds();
        Vector3 dir = cup.transform.position - pot.center;
        dir.y = 0f;
        dir = dir.sqrMagnitude < 1e-6f ? transform.forward : dir.normalized;
        // 壺嘴：壺靠杯子那一側、偏上
        Vector3 spout = pot.center + dir * pot.extents.x * 0.9f + Vector3.up * pot.extents.y * 0.2f;
        stream.SetPosition(0, spout);
        stream.SetPosition(1, cup.TeaSurface);
    }

    void ShowPopup(TeaCup cup, string text, float life, bool popIn)
    {
        if (popup == null) popup = TeaPopup.Create(popupFont);
        popup.Show(cup.transform, cup.PopupHeight, text, life, popIn);
    }

    void OnDestroy()
    {
        if (popup != null) Destroy(popup.gameObject);
    }

    void OnDisable()
    {
        StopAllCoroutines();
        ShowStream(false);
        ResetTilt();
        IsPouring = false;
    }
}
