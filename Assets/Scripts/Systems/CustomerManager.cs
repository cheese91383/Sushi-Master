using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[DisallowMultipleComponent]
public sealed class CustomerManager : MonoBehaviour
{
    [SerializeField] private GameManager businessClock;
    [SerializeField] private Customer[] customerPrefabs;
    [SerializeField] private Transform entrance;
    [SerializeField] private Transform entryWaypoint;
    [SerializeField] private Transform exitLane;
    [SerializeField] private Transform exit;
    [SerializeField, Tooltip("Slot zero is the counter. List the remaining slots in queue order.")]
    private Transform[] lineSpots;
    [SerializeField, Min(1)] private int customersPerRound = 10;
    [SerializeField, Min(0.1f)] private float secondsBetweenCustomers = 0.75f;
    [SerializeField, Tooltip("這一天的客人都走了（付錢或生氣離開）就提早打烊，不用等時間到")]
    private bool endWhenAllCustomersDone = true;
    [SerializeField, Min(0f), Tooltip("最後一位客人離開櫃檯後，再等幾秒才打烊（讓玩家看到結帳）")]
    private float endDelayAfterLastCustomer = 1.5f;

    private readonly List<Customer> queue = new();
    private readonly List<Customer> leaving = new();
    private readonly List<Customer> prefabBag = new();
    private float nextArrivalTime;
    private float allDoneSince = -1f;

    public int Spawned { get; private set; }
    // 這一輪：付錢離開（包含做錯 0 元）的人數、等太久生氣離開的人數
    public int ServedCount { get; private set; }
    public int LostCount { get; private set; }
    // 還沒招呼到的客人（時間到時還在排隊或還沒進門）
    public int UnservedCount => Mathf.Max(0, customersPerRound - ServedCount - LostCount);
    public int SelectedDayIndex { get; set; } = -1;

    // 這一天來幾位客人。選天數選單在開店前會改這個。
    public int CustomersPerRound
    {
        get => customersPerRound;
        set => customersPerRound = Mathf.Max(1, value);
    }
    public int WaitingCount => queue.Count;
    public Customer FrontCustomer => queue.Count > 0 ? queue[0] : null;
    internal GameManager BusinessClock => businessClock;

    public Customer ActiveCustomer
    {
        get
        {
            if (!isActiveAndEnabled || businessClock == null || businessClock.State != GameManager.Phase.Open)
                return null;

            var front = FrontCustomer;
            return front != null && front.state == CustomerState.Ordering ? front : null;
        }
    }

    public event Action<Customer> CustomerEnteredQueue;
    public event Action<Customer, int> CustomerLeftQueue;

    private void OnEnable()
    {
        if (businessClock == null || entrance == null || entryWaypoint == null || exitLane == null || exit == null
            || customerPrefabs == null || customerPrefabs.Length == 0 || Array.Exists(customerPrefabs, prefab => prefab == null)
            || lineSpots == null || lineSpots.Length == 0 || Array.Exists(lineSpots, spot => spot == null))
        {
            Debug.LogError("CustomerManager requires a clock, customer prefabs, entrance and exit routes, and ordered line spots.", this);
            enabled = false;
            return;
        }

        businessClock.OnLevelStart += BeginRound;
        businessClock.OnLevelEnd += ClearRound;
        if (businessClock.State == GameManager.Phase.Open)
            BeginRound();
    }

    private void OnDisable()
    {
        if (businessClock != null)
        {
            businessClock.OnLevelStart -= BeginRound;
            businessClock.OnLevelEnd -= ClearRound;
        }

        ClearRound();
    }

    private void BeginRound()
    {
        Spawned = 0;
        ServedCount = 0;
        LostCount = 0;
        allDoneSince = -1f;
        prefabBag.Clear();
        nextArrivalTime = Time.time + secondsBetweenCustomers;
    }

    private void Update()
    {
        if (businessClock.State != GameManager.Phase.Open)
            return;

        if (Spawned < customersPerRound && queue.Count < lineSpots.Length && Time.time >= nextArrivalTime)
        {
            SpawnCustomer();
            nextArrivalTime = Time.time + secondsBetweenCustomers;
        }

        var front = FrontCustomer;
        if (front != null && front.state == CustomerState.InLine && front.GetComponent<CustomerQueueMovement>().HasArrived)
            front.SetActiveOrder(true);

        for (int i = leaving.Count - 1; i >= 0; i--)
        {
            var customer = leaving[i];
            if (customer != null && !customer.GetComponent<CustomerQueueMovement>().HasArrived) continue;

            leaving.RemoveAt(i);
            if (customer != null)
                Destroy(customer.gameObject);
        }

        CheckAllCustomersDone();
    }

    // 這一天的客人全部來過、也都離開櫃檯了 → 提早打烊
    private void CheckAllCustomersDone()
    {
        if (!endWhenAllCustomersDone || Spawned < customersPerRound || queue.Count > 0)
        {
            allDoneSince = -1f;
            return;
        }

        if (allDoneSince < 0f)
            allDoneSince = Time.time;
        else if (Time.time - allDoneSince >= endDelayAfterLastCustomer)
            businessClock.EndLevel();
    }

    public void ServeFront(Quality quality)
    {
        ActiveCustomer?.Serve(quality);
    }

    private void SpawnCustomer()
    {
        var customer = Instantiate(TakePrefab(), entrance.position, entrance.rotation);
        if (SelectedDayIndex == 0)
            customer.SetPatience(90f, 0f);
        else if (SelectedDayIndex == 1 || SelectedDayIndex == 2)
            customer.SetPatience(60f, 0.25f);
        customer.order = Order.CreateRandom();
        customer.onPaid.AddListener(HandlePaid);
        customer.onLeftAngry.AddListener(HandlePatienceExpired);
        queue.Add(customer);
        var movement = customer.gameObject.AddComponent<CustomerQueueMovement>();
        customer.SetActiveOrder(false);
        movement.FollowRoute(lineSpots[queue.Count - 1], entryWaypoint.position);
        customer.gameObject.SetActive(true);
        Spawned++;
        CustomerEnteredQueue?.Invoke(customer);
    }

    private void HandlePaid(Customer customer, int payment)
    {
        if (queue.Contains(customer))
            ServedCount++;
        RemoveFromQueue(customer, payment);
    }

    private void HandlePatienceExpired(Customer customer)
    {
        if (queue.Contains(customer))
            LostCount++;
        RemoveFromQueue(customer, 0);
    }

    private void RemoveFromQueue(Customer customer, int payment)
    {
        int index = queue.IndexOf(customer);
        if (index < 0)
            return;

        queue.RemoveAt(index);
        customer.onPaid.RemoveListener(HandlePaid);
        customer.onLeftAngry.RemoveListener(HandlePatienceExpired);
        // Move sideways out of the queue before walking down the exit lane.
        Vector3 laneDirection = Vector3.ProjectOnPlane(exitLane.forward, Vector3.up);
        Vector3 laneEntry = exitLane.position + Vector3.Project(customer.transform.position - exitLane.position, laneDirection);
        laneEntry.y = customer.transform.position.y;
        customer.GetComponent<CustomerQueueMovement>().FollowRoute(exit, laneEntry, exitLane.position);
        leaving.Add(customer);
        MoveQueueFrom(index);
        CustomerLeftQueue?.Invoke(customer, payment);
    }

    private void MoveQueueFrom(int startIndex)
    {
        for (int i = startIndex; i < queue.Count; i++)
        {
            queue[i].SetActiveOrder(false);
            queue[i].GetComponent<CustomerQueueMovement>().SetQueueSpot(lineSpots[i]);
        }
    }

    private Customer TakePrefab()
    {
        if (prefabBag.Count == 0)
            prefabBag.AddRange(customerPrefabs);

        int index = Random.Range(0, prefabBag.Count);
        var prefab = prefabBag[index];
        prefabBag.RemoveAt(index);
        return prefab;
    }

    private void ClearRound()
    {
        RemoveCustomers(queue);
        RemoveCustomers(leaving);
    }

    private void RemoveCustomers(List<Customer> customers)
    {
        foreach (var customer in customers)
        {
            if (customer == null) continue;
            customer.gameObject.SetActive(false);
            Destroy(customer.gameObject);
        }

        customers.Clear();
    }
}
