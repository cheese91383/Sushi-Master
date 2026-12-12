using System;
using UnityEngine;

// 掛在玩家的攝影機上（PlayerWalker 底下的攝影機、或 Main Camera + CameraRig，之後是 VR 頭盔的攝影機）。
// 從畫面正中央射一條線（沒有直接指到時，準心附近 aimAssistRadius 內的東西也算，比較好對）：
//   指到 Grabbable   → 亮起來，按 Grab 拿起
//   拿著東西時       → 對準 SnapSlot 放下會吸附；對準桌面就放在桌上
//   指到 Interactable → 按 Use 觸發（開門等）
// VR 加手把沒有手可以伸，用「頭看哪裡就抓哪裡」，所以這支程式到了 VR 也能直接用。
public class PlayerInteractor : MonoBehaviour
{
    [Header("參照")]
    public Camera viewCamera;                       // 空白 = 自己身上的 Camera，再沒有就用 Camera.main

    [Header("距離")]
    public float reach = 2.5f;                      // 手能碰到多遠
    public float snapRadius = 0.25f;                // 放下時，落點附近多少公尺內的 Slot 會自動吸過去
    public LayerMask layers = ~0;

    [Header("拿著的東西放在哪")]
    public float holdDistance = 0.6f;
    public Vector3 holdOffset = new Vector3(0f, -0.15f, 0f);   // 相對鏡頭：往下一點，不要擋住視線
    public float followSharpness = 20f;

    [Header("瞄準輔助")]
    [Tooltip("準心沒有正好指到時，跟準心夾角在這個角度內、最靠近準心的東西也算指到；0 = 關掉")]
    public float aimConeAngle = 8f;
    [Tooltip("可以按使用鍵的東西（門等），準心附近這個半徑（公尺）內也算指到")]
    public float aimAssistRadius = 0.08f;

    public Grabbable Held { get; private set; }
    public Grabbable HoverGrabbable { get; private set; }
    public Interactable HoverInteractable { get; private set; }
    public SnapSlot TargetSlot { get; private set; }             // 拿著東西時，放下會進去的 Slot
    public bool HasSurface { get; private set; }                 // 拿著東西時，準心是不是指著可以放的桌面
    public Vector3 AimPoint { get; private set; }
    public string AimDebug { get; private set; } = "";             // 除錯：準心指到什麼、誰擋住了（HUD 左下角）

    public event Action<Grabbable> Grabbed;
    public event Action<Grabbable, SnapSlot> Placed;             // slot 是 null 代表放在桌面 / 掉在地上
    public event Action<Interactable> Used;

    Collider playerBody;                                  // 玩家自己的碰撞（CharacterController），放下的東西不能跟它撞
    Component highlighted;
    Vector3 surfaceNormal;
    float aimDistance;
    readonly RaycastHit[] hits = new RaycastHit[32];
    readonly RaycastHit[] hits2 = new RaycastHit[32];   // RaycastWorld 用，不要跟 hits 搶

    void Awake()
    {
        if (viewCamera == null) viewCamera = GetComponent<Camera>();
        if (viewCamera == null) viewCamera = Camera.main;
        InteractionInput.Ensure(gameObject);
        playerBody = GetComponentInParent<CharacterController>();
    }

    void Update()
    {
        if (viewCamera == null) return;
        Scan();
        if (Held == null && HoverGrabbable == null && HoverInteractable == null) ConeScan();
        if (Held == null && HoverGrabbable == null && HoverInteractable == null) AssistScan();
        if (Held != null && HoverInteractable == null && Held.GetComponent<Condiment>() != null) UsableConeScan();
        if (HoverGrabbable != null) HoverGrabbable = WholeStack(HoverGrabbable);
        UpdateHighlight();

        var input = InteractionInput.Instance;
        if (input == null) return;
        if (input.Grab.WasPressedThisFrame())
        {
            var pot = Held != null ? Held.GetComponent<Teapot>() : null;
            if (Held == null) TryGrab();
            else if (pot != null && !pot.CanPutDown)
            {
                // 拿著茶壺：還沒倒完一杯不能放下（倒茶是按使用鍵）
            }
            else if (HoverInteractable != null && Held.GetComponent<Condiment>() != null && HoverInteractable.CanUse(this))
            {
                // 拿著芥末 / 醬油對準壽司：按拿取鍵也是加上去，不會把調味料放下
                HoverInteractable.Use(this);
                Used?.Invoke(HoverInteractable);
            }
            else Drop();
        }
        var heldPot = Held != null ? Held.GetComponent<Teapot>() : null;
        if (input.Use.WasPressedThisFrame() && heldPot != null && heldPot.TryPour())
        {
            // 拿著茶壺對著空茶杯按使用鍵 = 倒茶
        }
        else if (input.Use.WasPressedThisFrame() && HoverInteractable != null && HoverInteractable.CanUse(this))
        {
            HoverInteractable.Use(this);
            Used?.Invoke(HoverInteractable);
        }
    }

    // 拿著的東西跟著鏡頭走；放在 LateUpdate，等走路 / 轉頭算完再跟上
    void LateUpdate()
    {
        if (Held == null || viewCamera == null) return;
        var cam = viewCamera.transform;
        Vector3 targetPos = cam.position + cam.forward * holdDistance + cam.rotation * holdOffset;
        Quaternion targetRot = Quaternion.Euler(0f, cam.eulerAngles.y, 0f) * Held.RestTilt;
        float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
        Held.transform.SetPositionAndRotation(
            Vector3.Lerp(Held.transform.position, targetPos, t),
            Quaternion.Slerp(Held.transform.rotation, targetRot, t));
    }

    void Scan()
    {
        HoverGrabbable = null;
        HoverInteractable = null;
        TargetSlot = null;
        HasSurface = false;

        var cam = viewCamera.transform;
        var ray = new Ray(cam.position, cam.forward);
        AimPoint = ray.GetPoint(reach);
        aimDistance = reach;

        int n = Physics.RaycastNonAlloc(ray, hits, reach, layers, QueryTriggerInteraction.Collide);
        Array.Sort(hits, 0, n, HitComparer.Instance);
        AimDebug = "準心：沒有指到東西";

        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (Held != null && h.transform.IsChildOf(Held.transform)) continue;   // 忽略手上的東西（含盤子上的食材）
            if (IsSelf(h.collider)) continue;                                      // 忽略玩家自己的身體

            if (h.collider.isTrigger)
            {
                var slot = h.collider.GetComponent<SnapSlot>();
                if (Held != null && slot != null && slot.CanAccept(Held))
                {
                    TargetSlot = slot;
                    AimPoint = h.point;
                    return;
                }

                if (Held == null && slot != null && UsableAt(h.collider) is ServeCounter counter)
                {
                    HoverInteractable = counter;
                    AimPoint = h.point;
                    return;
                }

                continue;
            }

            // 第一個實體碰撞：就是準心指到的東西
            AimPoint = h.point;
            aimDistance = h.distance;
            surfaceNormal = h.normal;
            AimDebug = $"準心：{h.collider.name}  {h.distance:0.00}m";

            if (Held == null)
            {
                HoverGrabbable = h.collider.GetComponentInParent<Grabbable>();
                if (HoverGrabbable != null && !HoverGrabbable.enabled) HoverGrabbable = null;   // 暫時不能拿（例如剛上菜的盤子）
                if (HoverGrabbable == null) HoverInteractable = UsableAt(h.collider);
            }
            else
            {
                // 朝上的面才能放；地板不算（放了也會被收回去）
                HasSurface = h.normal.y > 0.5f && h.point.y >= Held.lostBelowY;
                if (!HasSurface && FindSurfaceNear(h.point, out var top))
                {
                    HasSurface = true;                           // 指到檯面邊緣、櫃子側面：放到旁邊的檯面上
                    AimPoint = top;
                }
                TargetSlot = FindNearbySlot(AimPoint);
                if (TargetSlot == null) HoverInteractable = UsableAt(h.collider);
            }
            return;
        }
    }

    // 落點附近有沒有空的、收這種東西的 Slot（不用瞄得很準）
    SnapSlot FindNearbySlot(Vector3 point)
    {
        SnapSlot best = null;
        float bestDist = snapRadius;
        foreach (var slot in SnapSlot.All)
        {
            if (!slot.CanAccept(Held)) continue;
            float d = Vector3.Distance(point, slot.AttachPoint.position);
            if (d < bestDist) { bestDist = d; best = slot; }
        }
        return best;
    }

    // 準心指到檯面的側面 / 邊緣時，在前後 10 公分內找朝上的桌面（比腳邊高才算）
    bool FindSurfaceNear(Vector3 point, out Vector3 top)
    {
        top = point;
        var cam = viewCamera.transform;
        Vector3 flat = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.001f) return false;
        flat.Normalize();
        foreach (float step in new[] { 0.1f, -0.1f, 0.2f })
        {
            Vector3 p = point + flat * step;
            var from = new Vector3(p.x, point.y + 0.3f, p.z);
            if (!RaycastWorld(from, Vector3.down, 0.6f, out var h)) continue;
            if (h.normal.y < 0.5f || h.point.y < Held.lostBelowY) continue;
            if (Held != null && h.transform.IsChildOf(Held.transform)) continue;
            top = h.point;
            return true;
        }
        return false;
    }

    // 瞄準輔助：準心沒直接指到東西時，挑「跟準心夾角最小」的可拿東西。
    // 東西很小（魚片只有幾公分）或被檯面邊緣擋一點點時也拿得到。
    void ConeScan()
    {
        if (aimConeAngle <= 0f) return;
        var cam = viewCamera.transform;
        Grabbable best = null;
        float bestAngle = aimConeAngle;
        string blocked = null;
        foreach (var g in Grabbable.All)
        {
            if (g == null || !g.enabled || g.IsHeld) continue;
            var b = g.GetRenderBounds();
            Vector3 to = b.center - cam.position;
            float dist = to.magnitude;
            if (dist > reach + 0.3f || dist < 0.01f) continue;     // 量到中心，稍微放寬一點
            float angle = Vector3.Angle(cam.forward, to);
            if (angle >= bestAngle) continue;
            // 中心或頂面中央看得到一個就好（扁扁的魚片中心常常剛好被托盤邊擋住）
            if (!CanSee(g, b, cam.position, b.center, out var blocker) &&
                !CanSee(g, b, cam.position, b.center + Vector3.up * b.extents.y * 0.9f, out blocker))
            {
                blocked = $"（{g.Label} 被 {blocker} 擋住）";
                continue;
            }
            best = g;
            bestAngle = angle;
        }
        HoverGrabbable = best;
        if (best == null && blocked != null) AimDebug += "  " + blocked;
    }

    // 中間有沒有被擋住；擋住的點在目標旁邊 15 公分內（托盤邊、檯面邊）不算
    bool CanSee(Grabbable g, Bounds b, Vector3 from, Vector3 to, out string blocker)
    {
        blocker = null;
        Vector3 d = to - from;
        float dist = d.magnitude;
        if (!RaycastWorld(from, d / dist, dist, out var hit)) return true;
        if (hit.transform.IsChildOf(g.transform)) return true;
        b.Expand(0.3f);
        if (b.Contains(hit.point)) return true;
        blocker = hit.collider.name;
        return false;
    }

    // 拿著調味料時：準心附近（夾角 aimConeAngle 內）可以用的東西（例如壽司）也算指到，不用對準那一小塊飯
    void UsableConeScan()
    {
        if (aimConeAngle <= 0f) return;
        var cam = viewCamera.transform;
        Interactable best = null;
        float bestAngle = aimConeAngle;
        foreach (var it in Interactable.All)
        {
            if (it == null || !it.CanUse(this)) continue;
            var rs = it.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            Vector3 to = b.center - cam.position;
            float dist = to.magnitude;
            if (dist > reach + 0.3f || dist < 0.01f) continue;
            float angle = Vector3.Angle(cam.forward, to);
            if (angle >= bestAngle) continue;
            if (RaycastWorld(cam.position, to / dist, dist, out var hit) && !hit.transform.IsChildOf(it.transform))
            {
                var near = b; near.Expand(0.3f);
                if (!near.Contains(hit.point)) continue;
            }
            best = it;
            bestAngle = angle;
        }
        if (best == null) return;
        HoverInteractable = best;
        TargetSlot = null;
    }

    // 指到「飯上的魚片」這種疊在別人身上的東西時，改成拿下面整個（整貫壽司）
    static Grabbable WholeStack(Grabbable g)
    {
        for (int i = 0; i < 8 && g.CurrentSlot != null && g.CurrentSlot.grabWholeStack; i++)
        {
            var below = g.CurrentSlot.GetComponentInParent<Grabbable>();
            if (below == null || below == g) break;
            g = below;
        }
        return g;
    }

    // 瞄準輔助：用一顆小球沿著準心掃過去，找最近的可拿 / 可用的東西。
    // 只收在準心實際指到的表面前面（或差不多距離）的東西，避免隔著牆拿到。
    void AssistScan()
    {
        if (aimAssistRadius <= 0f) return;
        var cam = viewCamera.transform;
        var ray = new Ray(cam.position, cam.forward);
        int n = Physics.SphereCastNonAlloc(ray, aimAssistRadius, hits, reach, layers, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, 0, n, HitComparer.Instance);

        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (h.distance > aimDistance + 0.15f) break;
            if (IsSelf(h.collider)) continue;
            var g = h.collider.GetComponentInParent<Grabbable>();
            if (g != null && g.enabled) { HoverGrabbable = g; return; }
            var it = UsableAt(h.collider);
            if (it != null) { HoverInteractable = it; return; }
        }
    }

    // 碰到的東西（或它的父物件）是不是現在可以按使用鍵的 Interactable
    Interactable UsableAt(Collider c)
    {
        var it = c.GetComponentInParent<Interactable>();
        return it != null && it.CanUse(this) ? it : null;
    }

    void TryGrab()
    {
        if (HoverGrabbable == null) return;
        Held = HoverGrabbable;
        HoverGrabbable = null;
        Held.BeginHold();
        Grabbed?.Invoke(Held);
    }

    void Drop()
    {
        var g = Held;
        Held = null;

        if (TargetSlot != null && TargetSlot.TryPlace(g))
        {
            Placed?.Invoke(g, TargetSlot);
            return;
        }

        if (HasSurface)
        {
            // 放在桌面上：從上往下用物件的大小掃一次，找到真正的「頂面」再放，
            // 不然盤子邊緣卡進旁邊的東西，物理會把它彈飛
            var b = g.GetRenderBounds();
            Vector3 pivotOffset = g.transform.position - b.center;
            float bottom = AimPoint.y;
            var half = new Vector3(b.extents.x * 0.95f, 0.005f, b.extents.z * 0.95f);
            var from = new Vector3(AimPoint.x, AimPoint.y + b.size.y + 0.3f, AimPoint.z);
            int n = Physics.BoxCastNonAlloc(from, half, Vector3.down, hits, Quaternion.identity, b.size.y + 0.6f, layers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, 0, n, HitComparer.Instance);
            for (int i = 0; i < n; i++)
            {
                if (IsSelf(hits[i].collider) || hits[i].transform.IsChildOf(g.transform)) continue;
                bottom = Mathf.Max(bottom, hits[i].point.y);
                break;
            }
            Vector3 center = new Vector3(AimPoint.x, bottom + b.extents.y + 0.005f, AimPoint.z);
            g.DropFree(center + pivotOffset, g.transform.rotation);
        }
        else
        {
            // 沒指到桌面：從手上放開讓它掉下去。低頭時手上的東西會很靠近身體，先往前推到身體外面
            var cam = viewCamera.transform;
            Vector3 flat = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            flat = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.ProjectOnPlane(cam.up, Vector3.up).normalized;
            Vector3 pos = g.transform.position;
            float ahead = Vector3.Dot(pos - cam.position, flat);
            if (ahead < 0.5f) pos += flat * (0.5f - ahead);
            g.DropFree(pos, g.transform.rotation);
        }
        IgnorePlayer(g);
        Placed?.Invoke(g, null);
    }

    // 玩家自己的身體（CharacterController 和底下的東西）不算擋住、也不算指到
    bool IsSelf(Collider c)
    {
        return playerBody != null && c.transform.IsChildOf(playerBody.transform);
    }

    // 只打場景（忽略 Trigger、玩家自己）的射線，回傳最近的那個
    bool RaycastWorld(Vector3 from, Vector3 dir, float dist, out RaycastHit hit)
    {
        hit = default;
        int n = Physics.RaycastNonAlloc(from, dir, hits2, dist, layers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            if (IsSelf(hits2[i].collider) || hits2[i].distance >= best) continue;
            best = hits2[i].distance;
            hit = hits2[i];
        }
        return n > 0 && best < float.MaxValue;
    }

    // 放下的東西不跟玩家身體碰撞，避免卡在身上被物理彈飛
    void IgnorePlayer(Grabbable g)
    {
        if (playerBody == null) return;
        foreach (var c in g.GetComponentsInChildren<Collider>())
            Physics.IgnoreCollision(playerBody, c, true);
    }

    // 外部強制放掉（例如關卡結束）
    public void ForceRelease()
    {
        if (Held == null) return;
        var g = Held;
        Held = null;
        g.DropFree(g.transform.position, g.transform.rotation);
        IgnorePlayer(g);
        Placed?.Invoke(g, null);
    }

    void UpdateHighlight()
    {
        Component next;
        if (Held == null && HoverGrabbable != null) next = HoverGrabbable;
        else next = HoverInteractable;

        if (next == highlighted) return;
        Highlight.Set(highlighted, false);
        Highlight.Set(next, true);
        highlighted = next;
    }

    void OnDisable()
    {
        Highlight.Set(highlighted, false);
        highlighted = null;
    }

    class HitComparer : System.Collections.Generic.IComparer<RaycastHit>
    {
        public static readonly HitComparer Instance = new HitComparer();
        public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
    }
}
