using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// 掛在上菜區的 SnapSlot 上。東西放上來就組出 ServeResult 送出去，過一下就收走（刪掉）。
//   有實作 IServable 的東西（壽司 SushiPiece、小遊戲做好的茶 / 生魚片）→ 用它自己的 BuildResult()
//   單獨一片魚片（Ingredient，不是飯）→ Sashimi（小遊戲還沒做好前的暫時規則）
// 有 OrderManager 時，這裡先暫存餐點，玩家確認後才結單。
[RequireComponent(typeof(SnapSlot))]
public class ServeCounter : Interactable
{
    [SerializeField] private OrderManager orders;

    [Tooltip("送出後幾秒把東西收走")]
    public float clearDelay = 1.0f;

    public static event Action<ServeResult> Served;              // 給系統層聽
    public UnityEvent<ServeResult> onServed = new UnityEvent<ServeResult>();

    SnapSlot slot;

    void Awake()
    {
        slot = GetComponent<SnapSlot>();
        slot.onPlaced.AddListener(OnPlaced);
    }

    private void Start()
    {
        if (orders == null)
            orders = FindAnyObjectByType<OrderManager>();
    }

    public override bool CanUse(PlayerInteractor who) =>
        base.CanUse(who) && who != null && who.Held == null && orders != null && orders.CanConfirm;

    public override string PromptFor(PlayerInteractor who) =>
        orders != null && orders.IsTeaMissing ? "確認交餐（未交茶）" : "確認交餐";

    public override void Use(PlayerInteractor who)
    {
        if (CanUse(who))
            orders.TryConfirm();
    }

    void OnPlaced(Grabbable g)
    {
        ServeResult result;
        var servable = g.GetComponent<IServable>();
        if (servable != null)
        {
            if (!servable.CanServe) return;
            result = servable.BuildResult();
        }
        else
        {
            var ing = g.GetComponent<Ingredient>();
            if (ing == null || ing.IsRice) return;
            result = new ServeResult { dish = OrderType.Sashimi, topping = ing.id, quality = Quality.Perfect };
        }

        if (orders != null && !orders.TryStageDish(result))
            return;

        Debug.Log((orders != null ? "待交餐：" : "上菜：") + result);
        Served?.Invoke(result);
        onServed.Invoke(result);

        g.enabled = false;                                        // 暫存後收走餐點，空出上菜區
        StartCoroutine(ClearLater(g));
    }

    IEnumerator ClearLater(Grabbable g)
    {
        yield return new WaitForSeconds(clearDelay);
        if (g == null) yield break;
        if (g.CurrentSlot != null) g.CurrentSlot.Release(g);
        Destroy(g.gameObject);
    }
}
