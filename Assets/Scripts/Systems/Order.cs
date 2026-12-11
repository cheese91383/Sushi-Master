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
    public bool wantsTea;
    public int price = 100;

    private const int TeaPrice = 60;

    public int TotalPrice => price + (wantsTea ? TeaPrice : 0);

    private static readonly string[] sushiToppings = { "salmon", "tuna", "tamago", "ebi", "unagi", "ika" };

    public static Order CreateRandom()
    {
        return new Order
        {
            type = OrderType.Sushi,
            topping = sushiToppings[Random.Range(0, sushiToppings.Length)],
            wantsWasabi = Random.value < 0.5f,
            wantsSoy = Random.value < 0.5f,
            wantsTea = Random.value < 0.5f,
            price = 150
        };
    }
}
