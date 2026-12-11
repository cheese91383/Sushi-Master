using System;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(CustomerManager))]
public sealed class OrderManager : MonoBehaviour
{
    private CustomerManager customers;

    public Order CurrentOrder => customers != null ? customers.ActiveCustomer?.order : null;

    public event Action<Order, Quality> OrderCompleted;

    private void Awake()
    {
        customers = GetComponent<CustomerManager>();
    }

    private void OnEnable()
    {
        ServeCounter.Served += Submit;
    }

    private void OnDisable()
    {
        ServeCounter.Served -= Submit;
    }

    public void Submit(ServeResult result)
    {
        var customer = customers != null ? customers.ActiveCustomer : null;
        var order = customer != null ? customer.order : null;
        if (!isActiveAndEnabled || order == null)
            return;

        Quality quality = Matches(order, result) ? result.quality : Quality.Fail;
        customer.Serve(quality);
        OrderCompleted?.Invoke(order, quality);
    }

    private static bool Matches(Order order, ServeResult result)
    {
        return order.type == result.dish
            && string.Equals(order.topping ?? string.Empty, result.topping ?? string.Empty, StringComparison.Ordinal)
            && order.wantsWasabi == result.hasWasabi
            && order.wantsSoy == result.hasSoy;
    }
}
