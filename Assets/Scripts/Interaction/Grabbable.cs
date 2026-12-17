using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// 可以被玩家拿起來的東西（食材、盤子、醬油瓶…）。
// itemTag 給 SnapSlot 判斷「這個位置收不收這種東西」，例如 "rice"、"topping"、"plate"。
[RequireComponent(typeof(Rigidbody))]
public class Grabbable : MonoBehaviour
{
    [Tooltip("給 SnapSlot 篩選用，例如 rice / topping / wasabi / soy / plate")]
    public string itemTag = "";
    [Tooltip("準心提示顯示的名字，空白就用物件名稱")]
    public string displayName = "";

    [Tooltip("掉到這個高度以下（地板）就算弄丟：回到一開始的位置；食材補充的複製品直接消失")]
    public float lostBelowY = 0.4f;
    [Tooltip("勾起來：弄丟時直接刪掉（Dispenser 的複製品會自動勾）")]
    public bool destroyWhenLost = false;

    public UnityEvent onGrabbed = new UnityEvent();
    public UnityEvent onReleased = new UnityEvent();

    public Rigidbody Body { get; private set; }
    public bool IsHeld { get; private set; }
    public SnapSlot CurrentSlot { get; internal set; }
    public string Label => string.IsNullOrEmpty(displayName) ? name : displayName;

    readonly List<Collider> disabledWhileHeld = new List<Collider>();

    // 場景裡所有可以拿的東西（停用的不算），PlayerInteractor 用來找準心附近的東西
    public static readonly List<Grabbable> All = new List<Grabbable>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    // 關掉「重新載入 Domain」時 static 清單不會自己清空，會留著上一次 Play 的舊物件
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    Vector3 homePos;
    Quaternion homeRot;
    Transform homeParent;

    // 擺好時的「傾斜」（去掉左右轉向的部分）。拿著、放到 Slot 時都保持這個傾斜，
    // 例如組員切出來的魚片模型要轉 90 度才是平躺的，不能直接轉回 0 度
    [Tooltip("勾起來：拿著 / 放進 Slot 時保持一開始擺放的傾斜。預設不勾 = 一律平放（只轉左右）")]
    public bool keepRestTilt = false;
    public Quaternion RestTilt { get; private set; } = Quaternion.identity;

    void Awake()
    {
        Body = GetComponent<Rigidbody>();
        Body.maxDepenetrationVelocity = 1f;   // 卡進別的東西時慢慢推出來，不要整個彈飛（預設值幾乎無限大）
        homePos = transform.position;
        homeRot = transform.rotation;
        homeParent = transform.parent;
        if (keepRestTilt) RestTilt = Quaternion.Euler(0f, -homeRot.eulerAngles.y, 0f) * homeRot;
    }

    // 掉到地上就救回來，不要讓東西散在地板上拿不到
    void FixedUpdate()
    {
        if (IsHeld || CurrentSlot != null || Body.isKinematic) return;
        if (transform.position.y >= lostBelowY) return;
        if (destroyWhenLost) { Destroy(gameObject); return; }
        Body.linearVelocity = Vector3.zero;
        Body.angularVelocity = Vector3.zero;
        Body.isKinematic = true;
        transform.SetParent(homeParent, true);
        transform.SetPositionAndRotation(homePos, homeRot);
    }

    // 重新開始關卡時用：放回場景一開始的位置（LevelResetter 呼叫）
    public void ReturnHome()
    {
        if (IsHeld) return;
        if (CurrentSlot != null) CurrentSlot.Release(this);
        if (!Body.isKinematic)
        {
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
        }
        Body.isKinematic = true;
        transform.SetParent(homeParent, true);
        transform.SetPositionAndRotation(homePos, homeRot);
    }

    // 玩家拿起來：從 Slot 拿出、關掉物理和碰撞（連同放在它上面的東西，例如盤子上的食材）
    public void BeginHold()
    {
        if (IsHeld) return;
        if (CurrentSlot != null) CurrentSlot.Release(this);

        IsHeld = true;
        transform.SetParent(null, true);
        Body.isKinematic = true;

        disabledWhileHeld.Clear();
        foreach (var c in GetComponentsInChildren<Collider>())
        {
            if (!c.enabled) continue;
            c.enabled = false;
            disabledWhileHeld.Add(c);
        }
        onGrabbed.Invoke();
    }

    // 結束拿著的狀態，碰撞打開；物理要不要開由呼叫的人決定（放進 Slot 保持 kinematic）
    public void EndHold()
    {
        if (!IsHeld) return;
        IsHeld = false;
        foreach (var c in disabledWhileHeld)
            if (c != null) c.enabled = true;
        disabledWhileHeld.Clear();
        onReleased.Invoke();
    }

    // 直接放在某個位置，交給物理（會自己掉、會被推）
    public void DropFree(Vector3 position, Quaternion rotation)
    {
        EndHold();
        transform.SetPositionAndRotation(position, rotation);
        Body.isKinematic = false;
        Body.linearVelocity = Vector3.zero;
        Body.angularVelocity = Vector3.zero;
    }

    // 拿著時，物件中心相對於 pivot 的偏移和半高，用來放在桌面上不會陷進去
    public Bounds GetRenderBounds() => GetRenderBoundsExcept(null);

    // 不算 except 底下的東西（例如茶杯裡的茶）、關掉的 Renderer、茶水線這種 LineRenderer
    public Bounds GetRenderBoundsExcept(Transform except)
    {
        bool any = false;
        var b = new Bounds(transform.position, Vector3.one * 0.1f);
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is LineRenderer || r is TrailRenderer || r is ParticleSystemRenderer) continue;
            if (except != null && r.transform.IsChildOf(except)) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }
}
