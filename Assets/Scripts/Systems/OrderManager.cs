using System;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(CustomerManager))]
public sealed class OrderManager : MonoBehaviour
{
    private CustomerManager customers;
    private Customer stagedCustomer;
    private ServeResult? stagedMain;
    private bool stagedTea;

    private Customer ActiveCustomer => isActiveAndEnabled && customers != null ? customers.ActiveCustomer : null;
    public Order CurrentOrder => ActiveCustomer?.order;
    public bool CanConfirm => stagedCustomer != null && stagedCustomer == ActiveCustomer;
    public bool IsTeaMissing => CanConfirm && stagedCustomer.order.wantsTea && !stagedTea;
    internal ServeResult? StagedMain => CanConfirm ? stagedMain : null;
    internal bool HasStagedTea => CanConfirm && stagedTea;

    public event Action<Order, Quality> OrderCompleted;

    private void Awake()
    {
        customers = GetComponent<CustomerManager>();
    }

    private void OnEnable()
    {
        customers.CustomerLeftQueue += HandleDeparture;
        if (customers.BusinessClock != null)
            customers.BusinessClock.OnLevelEnd += ClearStagedDishes;
    }

    private void OnDisable()
    {
        customers.CustomerLeftQueue -= HandleDeparture;
        if (customers.BusinessClock != null)
            customers.BusinessClock.OnLevelEnd -= ClearStagedDishes;
        ClearStagedDishes();
    }

    // Adds a dish to the active order. Confirming the whole order settles it once.
    public void Submit(ServeResult result)
    {
        TryStageDish(result);
    }

    public bool TryStageDish(ServeResult result)
    {
        var customer = ActiveCustomer;
        if (customer == null || customer.order == null)
            return false;

        if (stagedCustomer != customer)
        {
            ClearStagedDishes();
            stagedCustomer = customer;
        }

        if (customer.order.type == OrderType.Sushi && result.dish == OrderType.Tea)
            stagedTea = true;
        else
            stagedMain = result;

        return true;
    }

    public bool TryConfirm()
    {
        if (!CanConfirm)
            return false;

        var customer = stagedCustomer;
        var order = customer.order;
        var quality = stagedMain.HasValue && Matches(order, stagedMain.Value)
            ? stagedMain.Value.quality
            : Quality.Fail;
        bool teaDelivered = stagedTea;
        ClearStagedDishes();

        customer.Serve(quality, teaDelivered);
        OrderCompleted?.Invoke(order, quality);
        return true;
    }

    private void HandleDeparture(Customer customer, int payment)
    {
        if (customer == stagedCustomer)
            ClearStagedDishes();
    }

    private void ClearStagedDishes()
    {
        stagedCustomer = null;
        stagedMain = null;
        stagedTea = false;
    }

    private static bool Matches(Order order, ServeResult result)
    {
        return order.type == result.dish
            && string.Equals(order.topping ?? string.Empty, result.topping ?? string.Empty, StringComparison.Ordinal)
            && order.wantsWasabi == result.hasWasabi
            && order.wantsSoy == result.hasSoy;
    }
}
