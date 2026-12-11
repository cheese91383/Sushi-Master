using UnityEngine;

// 掛在切魚小遊戲切出來的每一片魚上，記住這片魚切得好不好。
// 組壽司上菜時，SushiPiece 會讀它當作壽司的品質。沒有掛這個的魚片（例如現成的蝦子）算 Perfect。
public class CutQuality : MonoBehaviour
{
    public Quality quality = Quality.Perfect;

    // 切魚分數（0~100）換成品質：90 以上 Perfect、50 以上 Normal，其他 Fail
    public static Quality FromScore(float score)
        => score >= 90f ? Quality.Perfect : score >= 50f ? Quality.Normal : Quality.Fail;

    // 讀某片魚的品質；沒有 CutQuality 就算 Perfect
    public static Quality Of(Component slice)
    {
        var c = slice != null ? slice.GetComponent<CutQuality>() : null;
        return c != null ? c.quality : Quality.Perfect;
    }
}
