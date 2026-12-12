using UnityEngine;
using UnityEngine.Events;

public enum CustomerState { Arriving, InLine, Ordering, Leaving }

public class Customer : MonoBehaviour
{
    public Order order;
    public float patience = 45f;           // 在櫃檯前能等幾秒
    public float moveSpeed = 2f;
    public CustomerState state = CustomerState.Arriving;

    public UnityEvent<Customer, int> onPaid = new UnityEvent<Customer, int>();
    public UnityEvent<Customer> onLeftAngry = new UnityEvent<Customer>();

    float timer;
    float queuedPatienceRate = 0.5f;
    Transform target;

    public float PatienceRemaining => Mathf.Max(0f, patience - timer);

    public void SetPatience(float seconds, float queueRate)
    {
        patience = seconds;
        queuedPatienceRate = queueRate;
    }

    void Update()
    {
        if (target != null)    // 先用直線移動，之後再換成 NavMesh 走路
        {
            transform.position = Vector3.MoveTowards(transform.position, target.position, moveSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, target.rotation, 5f * Time.deltaTime);
        }

        float rate = state == CustomerState.Ordering ? 1f : state == CustomerState.InLine ? queuedPatienceRate : 0f;
        if (rate > 0f)
        {
            timer += Time.deltaTime * rate;
            if (timer >= patience) LeaveAngry();
        }
    }

    public void MoveTo(Transform t) { target = t; }

    // 排第 0 位的才是點餐中，其餘是排隊
    public void SetActiveOrder(bool active)
    {
        if (state == CustomerState.Leaving) return;
        state = active ? CustomerState.Ordering : CustomerState.InLine;
    }

    public void Serve(Quality quality) => Serve(quality, false);

    internal void Serve(Quality quality, bool teaDelivered)
    {
        if (state != CustomerState.Ordering) return;
        state = CustomerState.Leaving;
        onPaid.Invoke(this, ScoreManager.CalculatePayment(order, quality, teaDelivered));
    }

    void LeaveAngry()
    {
        if (state == CustomerState.Leaving) return;
        state = CustomerState.Leaving;
        onLeftAngry.Invoke(this);
    }
}