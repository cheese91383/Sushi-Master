using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// 掛在上菜區的 SnapSlot 上。東西放上來就組出 ServeResult 送出去，過一下就收走（刪掉）。
//   有實作 IServable 的東西（壽司 SushiPiece、小遊戲做好的茶）→ 用它自己的 BuildResult()
//   沒有生魚片訂單：單獨一片魚放上來不會送出
// 有 OrderManager 時，這裡先暫存餐點：
//   餐點到齊（壽司＋有點茶的話也要有茶）就自動交餐
//   有點茶但茶還沒好 → 壽司先放著等茶
//   想不等茶直接交 → 對著上菜區按使用鍵（右鍵 / R / □）
[RequireComponent(typeof(SnapSlot))]
public class ServeCounter : Interactable
{
    [SerializeField] private OrderManager orders;

    [Tooltip("送出後幾秒把東西收走")]
    public float clearDelay = 1.0f;

    [Tooltip("餐點到齊就自動交餐")]
    public bool autoConfirm = true;

    [Tooltip("到齊後等幾秒才交（讓玩家看到東西放上去）")]
    public float autoConfirmDelay = 0.4f;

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
        orders != null && orders.IsTeaMissing ? "不等茶，直接交餐" : "確認交餐";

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
            return;                                               // 不能上菜的東西（例如單獨一片魚）放上來就只是放著
        }

        if (orders != null && !orders.TryStageDish(result))
            return;

        Debug.Log((orders != null ? "待交餐：" : "上菜：") + result);
        Served?.Invoke(result);
        onServed.Invoke(result);

        g.enabled = false;                                        // 暫存後收走餐點，空出上菜區
        StartCoroutine(ClearLater(g));

        if (autoConfirm && orders != null)
            StartCoroutine(AutoConfirm());
    }

    IEnumerator AutoConfirm()
    {
        yield return new WaitForSeconds(autoConfirmDelay);
        if (orders != null && orders.CanConfirm && orders.StagedMain.HasValue && !orders.IsTeaMissing)
            orders.TryConfirm();
    }

    IEnumerator ClearLater(Grabbable g)
    {
        yield return new WaitForSeconds(clearDelay);
        if (g == null) yield break;
        if (g.CurrentSlot != null) g.CurrentSlot.Release(g);
        Destroy(g.gameObject);
    }
}
