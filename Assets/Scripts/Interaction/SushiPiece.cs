using UnityEngine;

// 掛在飯（Shari）上：飯 + 上面的魚片 = 一貫壽司，整個拿起來直接放到上菜區。
//   魚片放到飯上的格子（toppingSlot）
//   拿著芥末 / 醬油對準壽司，按拿取鍵或使用鍵 → 加上去（芥末抹在飯上、醬油刷在最上面）
// 放到上菜區時，ServeCounter 會呼叫 BuildResult() 組出 ServeResult。
[RequireComponent(typeof(Grabbable))]
public class SushiPiece : Interactable, IServable
{
    [Tooltip("飯上面放魚片的格子；空白就找子物件裡的第一個 SnapSlot")]
    public SnapSlot toppingSlot;
    [Tooltip("加了芥末後顯示的小物件（可以空白）")]
    public GameObject wasabiMarker;
    [Tooltip("加了醬油後顯示的小物件（可以空白）")]
    public GameObject soyMarker;

    public bool HasWasabi { get; private set; }
    public bool HasSoy { get; private set; }

    float startedAt = -1f;

    void Awake()
    {
        if (toppingSlot == null) toppingSlot = GetComponentInChildren<SnapSlot>(true);
        GetComponent<Grabbable>().onGrabbed.AddListener(() => { if (startedAt < 0f) startedAt = Time.time; });
        UpdateMarkers();
    }

    public Ingredient Topping
    {
        get
        {
            if (toppingSlot == null || toppingSlot.Occupant == null) return null;
            return toppingSlot.Occupant.GetComponent<Ingredient>();
        }
    }

    // ── 加芥末 / 醬油 ──
    public override bool CanUse(PlayerInteractor who)
    {
        if (!isActiveAndEnabled || who == null || who.Held == null) return false;
        var c = who.Held.GetComponent<Condiment>();
        if (c == null) return false;
        return c.type == CondimentType.Wasabi ? !HasWasabi : !HasSoy;
    }

    public override string PromptFor(PlayerInteractor who)
    {
        var c = who != null && who.Held != null ? who.Held.GetComponent<Condiment>() : null;
        return c != null ? "加" + c.Label : prompt;
    }

    public override void Use(PlayerInteractor who)
    {
        if (!CanUse(who)) return;
        var c = who.Held.GetComponent<Condiment>();
        if (c.type == CondimentType.Wasabi) HasWasabi = true;
        else
        {
            HasSoy = true;
            // 醬油刷在整貫壽司的最上面（有魚片就在魚片上）
            if (soyMarker != null)
            {
                var b = GetComponent<Grabbable>().GetRenderBounds();
                soyMarker.transform.position = new Vector3(b.center.x, b.max.y + 0.001f, b.center.z);
            }
        }
        UpdateMarkers();
    }

    // ── 上菜 ──
    public bool CanServe => true;      // 只有飯也能送（會是 Fail）
    public ServeResult BuildResult()
    {
        var top = Topping;
        return new ServeResult
        {
            dish = OrderType.Sushi,
            topping = top != null ? top.id : "",
            hasWasabi = HasWasabi,
            hasSoy = HasSoy,
            // 只有飯沒有魚 = 失敗；有魚 = 魚片的切魚品質（現成的蝦子沒有切魚品質，算 Perfect）
            quality = top == null ? Quality.Fail : CutQuality.Of(top),
            timeSpent = startedAt >= 0f ? Time.time - startedAt : 0f,
        };
    }

    void UpdateMarkers()
    {
        if (wasabiMarker != null) wasabiMarker.SetActive(HasWasabi);
        if (soyMarker != null) soyMarker.SetActive(HasSoy);
    }
}
