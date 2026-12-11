using UnityEngine;
using UnityEngine.InputSystem;

public sealed class CustomerQueueTester : MonoBehaviour
{
    [SerializeField] private OrderManager orders;
    [SerializeField] private ScoreManager score;

    private Order lastOrder;

    private void OnEnable()
    {
        orders.OrderCompleted += LogResult;
    }

    private void OnDisable()
    {
        orders.OrderCompleted -= LogResult;
    }

    private void Update()
    {
        var order = orders.CurrentOrder;
        if (order != lastOrder)
        {
            lastOrder = order;
            if (order != null)
                Debug.Log($"點餐：{order.type} {order.topping}，芥末 {order.wantsWasabi}，醬油 {order.wantsSoy}，{order.price} 元", this);
        }

        var keyboard = Keyboard.current;
        if (order == null || keyboard == null)
            return;

        if (keyboard.digit2Key.wasPressedThisFrame)
            Submit(order, Quality.Perfect, order.type);
        else if (keyboard.digit3Key.wasPressedThisFrame)
            Submit(order, Quality.Normal, order.type);
        else if (keyboard.digit4Key.wasPressedThisFrame)
            Submit(order, Quality.Perfect, order.type == OrderType.Tea ? OrderType.Sushi : OrderType.Tea);
        else if (keyboard.digit5Key.wasPressedThisFrame)
            Submit(order, Quality.Fail, order.type);
    }

    private void Submit(Order order, Quality quality, OrderType dish)
    {
        orders.Submit(new ServeResult
        {
            dish = dish,
            topping = order.topping,
            hasWasabi = order.wantsWasabi,
            hasSoy = order.wantsSoy,
            quality = quality
        });
    }

    private void LogResult(Order order, Quality quality)
    {
        Debug.Log($"訂單結果：{quality}，營業額 {score.Earned}/{score.MaxPossible} 元，{score.Stars} 星", this);
    }
}
