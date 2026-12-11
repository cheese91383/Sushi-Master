using UnityEngine;

// 掛在茶盤的放置點（SnapSlot）上。倒茶小遊戲的結果交給「現在放在茶盤上的杯子」。
// 茶杯會自動補新的（複製品），所以小遊戲不要直接指定某一個杯子，改接這裡：
//   TeaPouringController.onCompleted → TeaTray.Finish
//   ResetTea() 時                    → TeaTray.ResetCup
[RequireComponent(typeof(SnapSlot))]
public class TeaTray : MonoBehaviour
{
    SnapSlot slot;
    void Awake() { slot = GetComponent<SnapSlot>(); }

    public TeaCup Cup => slot != null && slot.Occupant != null ? slot.Occupant.GetComponent<TeaCup>() : null;
    public bool HasCup => Cup != null;                     // 小遊戲可以用這個判斷：沒放杯子就不能倒

    public void Finish(float score)
    {
        var cup = Cup;
        if (cup != null) cup.Finish(score);
        else Debug.LogWarning("倒茶完成，但茶盤上沒有杯子");
    }

    public void ResetCup()
    {
        var cup = Cup;
        if (cup != null) cup.ResetCup();
    }
}
