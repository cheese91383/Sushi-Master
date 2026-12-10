// 小遊戲 / 壽司組裝做好一道菜時，交給系統層的唯一資料。
// 暫定草稿：欄位照系統層交接文件，之後和小遊戲組員對好再改。
// OrderType、Quality 定義在 Customer.cs。
[System.Serializable]
public struct ServeResult
{
    public OrderType dish;      // 做出來的是什麼：Sashimi / Sushi / Tea
    public string topping;      // salmon、tuna…；茶是空字串
    public bool hasWasabi;      // 只有壽司會用到
    public bool hasSoy;         // 只有壽司會用到
    public Quality quality;     // 手藝：Fail / Normal / Perfect
    public float timeSpent;     // 從開始做到送出花了幾秒

    public override string ToString()
    {
        return $"{dish} {(string.IsNullOrEmpty(topping) ? "（沒有配料）" : topping)}，芥末：{(hasWasabi ? "有" : "無")}，醬油：{(hasSoy ? "有" : "無")}，品質：{quality}，花了 {timeSpent:0.0} 秒";
    }
}
