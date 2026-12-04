using UnityEngine;

// 標記「這是哪一種食材」，給 SushiPiece 組出 ServeResult 用。
// id 用英文小寫，和 Order.topping 一樣：rice、salmon、tuna、tamago…
public class Ingredient : MonoBehaviour
{
    public string id = "";

    public bool IsRice => id == "rice";
}
