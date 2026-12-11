using UnityEngine;

public enum OrderType { Sashimi, Sushi, Tea }
public enum Quality { Fail, Normal, Perfect }

[System.Serializable]
public class Order
{
    public OrderType type;
    public string topping;
    public bool wantsWasabi;
    public bool wantsSoy;
    public int price = 100;

    static readonly string[] sashimiToppings = { "salmon", "tuna", "tamago" };
    static readonly string[] sushiToppings = { "salmon", "tuna", "tamago", "ebi", "unagi", "ika" };

    public static Order CreateRandom()
    {
        var o = new Order();
        o.type = (OrderType)Random.Range(0, 3);
        switch (o.type)
        {
            case OrderType.Sashimi:
                o.topping = Pick(sashimiToppings);
                o.price = 120;
                break;
            case OrderType.Sushi:
                o.topping = Pick(sushiToppings);
                o.wantsWasabi = Random.value < 0.5f;
                o.wantsSoy = Random.value < 0.5f;
                o.price = 150;
                break;
            case OrderType.Tea:
                o.topping = "";
                o.price = 60;
                break;
        }
        return o;
    }

    static string Pick(string[] a) { return a[Random.Range(0, a.Length)]; }
}
