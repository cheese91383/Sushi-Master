using UnityEngine;

// 切魚 ↔ 訂單：櫃檯前的客人（CustomerManager.ActiveCustomer）換人時，
//   1. 前一張單 → FishCuttingController.EndOrder()（取消沒切完的、清掉托盤上沒拿的魚片）
//   2. 新的單是壽司、而且配料要切（不是蝦子）→ StartCutting(配料)
// 同一時間只會有一位客人在櫃檯點餐，所以切魚一次只處理一張單。
// 砧板上還沒切的整塊魚（FishData.fishBlock）不能拿：試玩時大家會直接拿整塊魚，所以把上面的 Grabbable 關掉。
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
        LockFishBlocks();
        HideModelKnife();
    }

    // 餐廳模型（Sushi restaurant_v13.fbx）裡砧板上本來就擺了一把刀（物件名 Knife），
    // 跟切魚用的刀（CuttingKnife）疊在一起很亂，所以遊戲開始時藏起來。模型檔本身不動。
    void HideModelKnife()
    {
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.name != "Knife") continue;
            if (cutting != null && cutting.knife != null && (t == cutting.knife || t.IsChildOf(cutting.knife) || cutting.knife.IsChildOf(t)))
                continue;
            t.gameObject.SetActive(false);
        }
    }

    // 整塊魚只能切、不能拿（準心也不會出現「拿起 鮭魚肉塊」）
    void LockFishBlocks()
    {
        if (cutting == null || cutting.fishTypes == null) return;
        foreach (var fish in cutting.fishTypes)
        {
            if (fish == null || fish.fishBlock == null) continue;
            foreach (var g in fish.fishBlock.GetComponentsInChildren<Grabbable>(true))
                if (g.enabled) g.enabled = false;
        }
    }

    void Update()
    {
        if (cutting == null || customers == null) return;
        LockFishBlocks();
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
