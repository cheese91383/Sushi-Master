using System;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(CustomerManager))]
public sealed class ScoreManager : MonoBehaviour
{
    private CustomerManager customers;
    private GameManager businessClock;

    public int Earned { get; private set; }
    public int MaxPossible { get; private set; }

    public int Stars
    {
        get
        {
            float ratio = MaxPossible > 0 ? (float)Earned / MaxPossible : 0f;
            return ratio >= 0.9f ? 3 : ratio >= 0.6f ? 2 : ratio >= 0.3f ? 1 : 0;
        }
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
