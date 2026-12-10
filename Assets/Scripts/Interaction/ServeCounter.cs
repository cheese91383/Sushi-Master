using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// 掛在上菜區的 SnapSlot 上。東西放上來就組出 ServeResult 送出去，過一下就收走（刪掉）。
//   有實作 IServable 的東西（壽司 SushiPiece、小遊戲做好的茶 / 生魚片）→ 用它自己的 BuildResult()
//   單獨一片魚片（Ingredient，不是飯）→ Sashimi（小遊戲還沒做好前的暫時規則）
// 系統層的 OrderManager 做好之後，在 Served 事件裡呼叫 OrderManager.Instance.Submit(result) 就接起來了。
[RequireComponent(typeof(SnapSlot))]
public class ServeCounter : MonoBehaviour
{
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

        Debug.Log("上菜：" + result);
        Served?.Invoke(result);
        onServed.Invoke(result);

        g.enabled = false;                                        // 送出後不能再拿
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
