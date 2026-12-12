using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// 放置點：砧板、盤子上的格子、上菜區…。拿著東西對準它（或對準它附近）放下就會吸附過去。
// 需要一個 isTrigger 的 Collider 在同一個物件上，準心才指得到。
public class SnapSlot : MonoBehaviour
{
    [Tooltip("準心提示顯示的名字")]
    public string slotName = "放置點";
    [Tooltip("只收這些 itemTag；空白 = 什麼都收")]
    public string[] acceptTags = new string[0];
    [Tooltip("東西吸附的位置和方向（東西的底部會貼在這個點上）；空白就用自己")]
    public Transform attachPoint;
    [Tooltip("勾起來：對準放在這裡的東西時，會連同下面那個東西一起拿（例如飯上的魚片 → 拿整個壽司）")]
    public bool grabWholeStack = false;

    public UnityEvent<Grabbable> onPlaced = new UnityEvent<Grabbable>();
    public UnityEvent<Grabbable> onRemoved = new UnityEvent<Grabbable>();

    public Grabbable Occupant { get; private set; }
    public bool IsEmpty => Occupant == null;
    public Transform AttachPoint => attachPoint != null ? attachPoint : transform;

    // 場景裡所有啟用中的 Slot，PlayerInteractor 用來找落點附近的 Slot
    public static readonly List<SnapSlot> All = new List<SnapSlot>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void Reset()
    {
        var c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    public bool CanAccept(Grabbable g)
    {
        if (g == null || Occupant != null || !isActiveAndEnabled) return false;
        if (transform.IsChildOf(g.transform)) return false;       // 不能把盤子放進它自己的格子
        if (acceptTags == null || acceptTags.Length == 0) return true;
        foreach (var t in acceptTags)
            if (t == g.itemTag) return true;
        return false;
    }

    public bool TryPlace(Grabbable g)
    {
        if (!CanAccept(g)) return false;

        g.EndHold();
        g.Body.isKinematic = true;
        var p = AttachPoint;
        g.transform.SetParent(p, true);                            // 跟著盤子一起移動
        g.transform.SetPositionAndRotation(p.position, p.rotation * g.RestTilt);
        // 外觀的中心對準吸附點（模型中心不一定在根物件上），底部貼在吸附點上，不要一半陷進去
        var b = g.GetRenderBounds();
        g.transform.position += new Vector3(p.position.x - b.center.x, p.position.y - b.min.y, p.position.z - b.center.z);

        Occupant = g;
        g.CurrentSlot = this;
        onPlaced.Invoke(g);
        return true;
    }

    // Grabbable 被拿起時會呼叫這個
    public void Release(Grabbable g)
    {
        if (g == null || Occupant != g) return;
        Occupant = null;
        g.CurrentSlot = null;
        g.transform.SetParent(null, true);
        onRemoved.Invoke(g);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Occupant != null ? new Color(0.3f, 1f, 0.3f, 0.6f) : new Color(0.3f, 0.7f, 1f, 0.6f);
        var p = AttachPoint;
        Gizmos.DrawWireSphere(p.position, 0.04f);
        Gizmos.DrawLine(p.position, p.position + p.up * 0.1f);
    }
}
