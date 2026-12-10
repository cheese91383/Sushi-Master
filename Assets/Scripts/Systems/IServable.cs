// 「可以上菜」的東西：放到上菜區時，ServeCounter 會找這個介面，呼叫 BuildResult() 拿到 ServeResult。
// 壽司（SushiPiece）已經實作；小遊戲做好的東西（倒好的茶、切好的生魚片）也實作它就能直接上菜。
public interface IServable
{
    // 現在能不能上菜（例如茶還沒倒滿就回 false，放上去不會送出）
    bool CanServe { get; }
    ServeResult BuildResult();
}
