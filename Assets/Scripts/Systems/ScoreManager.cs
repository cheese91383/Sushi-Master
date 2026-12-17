using System;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(CustomerManager))]
public sealed class ScoreManager : MonoBehaviour
{
    private CustomerManager customers;
    private GameManager businessClock;

    // 打烊時還沒招呼到的客人，每位用壽司基本價算進「最高可能收入」，
    // 不然時間到只服務 3 位、3 位都完美也會拿 3 顆星
    private const int UnservedCustomerValue = 150;

    public int Earned { get; private set; }
    public int MaxPossible { get; private set; }

    // 算星星用的分母：已離開客人的訂單總價 + 打烊時沒輪到的客人
    public int PossibleTotal =>
        MaxPossible + (businessClock != null && businessClock.State == GameManager.Phase.Closed
            ? customers.UnservedCount * UnservedCustomerValue
            : 0);

    public int Stars
    {
        get
        {
            int possible = PossibleTotal;
            float ratio = possible > 0 ? (float)Earned / possible : 0f;
            for (int stars = 3; stars >= 1; stars--)
                if (ratio >= RatioForStars(stars)) return stars;
            return 0;
        }
    }

    // 拿到幾顆星要達到最高可能收入的幾成（結算畫面的過關條件也用這個）
    public static float RatioForStars(int stars)
    {
        return stars >= 3 ? 0.9f : stars == 2 ? 0.6f : stars == 1 ? 0.3f : 0f;
    }

    public event Action ScoreChanged;

    private void Awake()
    {
        customers = GetComponent<CustomerManager>();
        businessClock = customers.BusinessClock;
    }

    private void OnEnable()
    {
        if (businessClock != null)
            businessClock.OnLevelStart += ResetScore;
        customers.CustomerLeftQueue += RecordDeparture;
    }

    private void OnDisable()
    {
        if (businessClock != null)
            businessClock.OnLevelStart -= ResetScore;
        customers.CustomerLeftQueue -= RecordDeparture;
    }

    private void ResetScore()
    {
        Earned = 0;
        MaxPossible = 0;
        ScoreChanged?.Invoke();
    }

    private void RecordDeparture(Customer customer, int payment)
    {
        if (customer.order == null)
            return;

        Earned += payment;
        MaxPossible += customer.order.TotalPrice;
        ScoreChanged?.Invoke();
    }

    internal static int CalculatePayment(Order order, Quality quality, bool teaDelivered)
    {
        if (!order.wantsTea)
            return CalculateDishPayment(order.price, quality);

        int total = order.TotalPrice;
        int sushiShare = Mathf.RoundToInt(total * 0.7f);
        int teaShare = total - sushiShare;
        return CalculateDishPayment(sushiShare, quality) + (teaDelivered ? teaShare : 0);
    }

    private static int CalculateDishPayment(int price, Quality quality)
    {
        return quality switch
        {
            Quality.Perfect => price,
            Quality.Normal => Mathf.RoundToInt(price * 0.5f),
            _ => 0
        };
    }
}
