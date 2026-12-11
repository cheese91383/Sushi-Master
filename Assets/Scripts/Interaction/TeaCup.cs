using UnityEngine;

// 茶杯：倒茶小遊戲倒完後呼叫 Finish(分數)，杯子就可以放到上菜區送出 ServeResult（Tea）。
// 物件要有 Collider + Grabbable（itemTag = cup）。空杯（還沒倒完）放上菜區不會送出。
[RequireComponent(typeof(Grabbable))]
public class TeaCup : MonoBehaviour, IServable
{
    public Quality quality = Quality.Fail;
    public bool ready;

    float startedAt;
    void OnEnable() { startedAt = Time.time; }

    // 在 TeaPouringController 的 onCompleted 事件拖這個函式進去（分數 0~100）
    public void Finish(float score)
    {
        quality = score >= 90f ? Quality.Perfect : score >= 50f ? Quality.Normal : Quality.Fail;
        ready = true;
    }

    // 重新倒（T / 三角鍵）時呼叫
    public void ResetCup()
    {
        ready = false;
        quality = Quality.Fail;
        startedAt = Time.time;
    }

    public bool CanServe => ready;

    public ServeResult BuildResult() => new ServeResult
    {
        dish = OrderType.Tea,
        topping = "",
        quality = quality,
        timeSpent = Time.time - startedAt,
    };
}
