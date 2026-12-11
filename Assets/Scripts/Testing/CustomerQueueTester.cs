using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public sealed class CustomerQueueTester : MonoBehaviour
{
    [SerializeField] private OrderManager orders;
    [SerializeField] private ScoreManager score;

    private CustomerOrderBoard board;
    private Order lastOrder;

    private void Awake()
    {
        board = GetComponent<CustomerOrderBoard>();
    }

    private void OnEnable()
    {
        orders.OrderCompleted += LogResult;
    }

    private void OnDisable()
    {
        orders.OrderCompleted -= LogResult;
        if (board != null)
            board.SetTestFeedback("", "");
    }

    private void Update()
    {
        var order = orders.CurrentOrder;
        if (order != lastOrder)
        {
            lastOrder = order;
            RefreshFeedback(order);
            if (order != null)
                Debug.Log($"點餐：{order.type} {order.topping}，芥末 {order.wantsWasabi}，醬油 {order.wantsSoy}，茶 {(order.wantsTea ? "要" : "不要")}，{order.TotalPrice} 元", this);
        }

        var keyboard = Keyboard.current;
        if (order == null || keyboard == null)
            return;

        if (Pressed(keyboard.digit2Key, keyboard.numpad2Key))
            StageMain(order, Quality.Perfect, order.type);
        else if (Pressed(keyboard.digit3Key, keyboard.numpad3Key))
            StageMain(order, Quality.Normal, order.type);
        else if (Pressed(keyboard.digit4Key, keyboard.numpad4Key))
            StageMain(order, Quality.Perfect, order.type == OrderType.Sushi ? OrderType.Sashimi : OrderType.Sushi);
        else if (Pressed(keyboard.digit5Key, keyboard.numpad5Key))
            StageMain(order, Quality.Fail, order.type);
        else if (Pressed(keyboard.digit6Key, keyboard.numpad6Key))
        {
            if (orders.TryStageDish(new ServeResult { dish = OrderType.Tea }))
                RefreshFeedback(order);
        }
        else if (Pressed(keyboard.digit7Key, keyboard.numpad7Key))
        {
            if (orders.TryConfirm())
                RefreshFeedback(null);
        }
    }

    private static bool Pressed(KeyControl topRow, KeyControl numpad) =>
        topRow.wasPressedThisFrame || numpad.wasPressedThisFrame;

    private void StageMain(Order order, Quality quality, OrderType dish)
    {
        if (orders.TryStageDish(new ServeResult
        {
            dish = dish,
            topping = order.topping,
            hasWasabi = order.wantsWasabi,
            hasSoy = order.wantsSoy,
            quality = quality
        }))
        {
            RefreshFeedback(order);
        }
    }

    private void RefreshFeedback(Order order)
    {
        if (board == null)
            return;

        if (order == null)
        {
            board.SetTestFeedback("", "");
            return;
        }

        var main = orders.StagedMain;
        bool hasTea = orders.HasStagedTea;
        if (!main.HasValue)
        {
            if (hasTea)
                board.SetTestFeedback("茶已放  ｜  2–5 放壽司  ｜  7 交餐", "Tea staged  ·  2–5 Sushi  ·  7 Serve");
            else
                board.SetTestFeedback("2–5 放壽司  ｜  6 放茶  ｜  7 交餐", "2–5 Sushi  ·  6 Tea  ·  7 Serve");
            return;
        }

        var (chinese, english) = main.Value.dish != order.type
            ? ("錯餐", "Wrong dish")
            : main.Value.quality switch
            {
                Quality.Perfect => ("完美壽司", "Perfect sushi"),
                Quality.Normal => ("普通壽司", "Normal sushi"),
                _ => ("失敗壽司", "Failed sushi")
            };
        board.SetTestFeedback($"{chinese}{(hasTea ? "＋茶" : "")}已放  ｜  7 交餐",
            $"{english}{(hasTea ? " + tea" : "")} staged  ·  7 Serve");
    }

    private void LogResult(Order order, Quality quality)
    {
        Debug.Log($"壽司品質：{quality}，營業額 {score.Earned}/{score.MaxPossible} 元，{score.Stars} 星", this);
    }
}
