using UnityEngine;

// 切魚 ↔ 訂單：櫃檯前的客人（CustomerManager.ActiveCustomer）換人時，
//   1. 前一張單 → FishCuttingController.EndOrder()（取消沒切完的、清掉托盤上沒拿的魚片）
//   2. 新的單是壽司、而且配料要切（不是蝦子）→ StartCutting(配料)
// 同一時間只會有一位客人在櫃檯點餐，所以切魚一次只處理一張單。
// 掛在 FishCuttingController 同一個物件上（「把互動加到目前場景」會自動加）。
public class CuttingOrderBridge : MonoBehaviour
{
    public FishCuttingController cutting;
    public CustomerManager customers;
    [Tooltip("不用切、直接從托盤拿的配料")]
    public string[] readyMade = { "ebi" };

    Customer current;

    void Awake()
    {
        if (cutting == null) cutting = GetComponent<FishCuttingController>();
        if (cutting == null) cutting = FindAnyObjectByType<FishCuttingController>();
        if (customers == null) customers = FindAnyObjectByType<CustomerManager>();
        if (cutting != null) cutting.testMode = false;      // 正式場景：照訂單切，不要自己開始測試魚
    }

    void Update()
    {
        if (cutting == null || customers == null) return;
        var active = customers.ActiveCustomer;
        if (active == current) return;

        if (current != null) cutting.EndOrder();
        current = active;
        if (current == null || current.order == null) return;

        var order = current.order;
        if (order.type != OrderType.Sushi || string.IsNullOrEmpty(order.topping)) return;
        if (System.Array.IndexOf(readyMade, order.topping) >= 0) return;

        if (!cutting.StartCutting(order.topping))
            Debug.LogWarning("切魚：沒辦法開始切 " + order.topping + "（FishCuttingController 的 Fish Types 有沒有設定？）", this);
    }

    void OnDisable()
    {
        if (current != null && cutting != null) cutting.EndOrder();
        current = null;
    }
}
