using UnityEngine;
using UnityEngine.UI;
using static WorldSpacePanel;

[DisallowMultipleComponent, RequireComponent(typeof(CustomerManager))]
public sealed class CustomerOrderBoard : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField, Min(0f)] private float headClearance = 0.10f;
    [SerializeField, Min(0.0001f)] private float worldScale = 0.0043f;
    [SerializeField, Min(0f), Tooltip("Bring the board toward the camera to clear scenery while keeping it aligned with the guest.")]
    private float viewOffset;

    private const float BoardWidth = 390f;
    private const float FullHeight = 166f;
    private const float CompactHeight = 121f;

    private static readonly Color32 TextColor = new Color32(255, 246, 232, 255);
    private static readonly Color32 PatienceHigh = new Color32(149, 225, 174, 255);
    private static readonly Color32 PatienceMedium = new Color32(255, 196, 122, 255);
    private static readonly Color32 PatienceLow = new Color32(255, 137, 127, 255);

    private CustomerManager customers;
    private Canvas board;
    private Text dishLabel;
    private RectTransform condimentsRow;
    private RectTransform patienceRow;
    private Image wasabiChip;
    private Image soyChip;
    private Text wasabiLabel;
    private Text soyLabel;
    private Text timeLabel;
    private Image patienceFill;
    private Font localFont;
    private Customer shownCustomer;
    private Order shownOrder;
    private float guestHeight;
    private int shownSeconds;

    private void Awake()
    {
        customers = GetComponent<CustomerManager>();
        localFont = FindTraditionalChineseFont("鮭鮪魚玉子蝦花枝鰻壽司生片茶芥末醬油加不耐心秒");
        BuildBoard(localFont != null ? localFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
    }

    private void OnDisable()
    {
        if (board != null)
            board.enabled = false;
    }

    private void OnDestroy()
    {
        if (localFont != null)
            Destroy(localFont);
    }

    private void LateUpdate()
    {
        var customer = customers.ActiveCustomer;
        var camera = viewCamera != null ? viewCamera : Camera.main;
        if (customer == null || customer.order == null || camera == null)
        {
            board.enabled = false;
            shownCustomer = null;
            shownOrder = null;
            return;
        }

        if (shownCustomer != customer)
        {
            shownCustomer = customer;
            guestHeight = MeasureGuestHeight(customer);
        }

        if (shownOrder != customer.order)
        {
            ShowOrder(customer.order);
        }

        UpdatePatience(customer);
        var position = customer.transform.position + Vector3.up * (guestHeight + headClearance);
        var forward = position - camera.transform.position;
        float distance = forward.magnitude;
        if (distance <= camera.nearClipPlane)
        {
            board.enabled = false;
            return;
        }

        // Moving along the same sight line keeps the board over the guest in the player's view.
        float minimumDistance = Mathf.Min(distance, camera.nearClipPlane + 0.2f);
        float visibleDistance = Mathf.Max(distance - viewOffset, minimumDistance);
        float scale = visibleDistance / distance;
        var visiblePosition = camera.transform.position + forward * scale;
        // World Space Canvas text faces local -Z.
        board.transform.SetPositionAndRotation(visiblePosition, Quaternion.LookRotation(forward, camera.transform.up));
        board.transform.localScale = Vector3.one * (worldScale * scale);
        if (board.worldCamera != camera)
            board.worldCamera = camera;
        board.enabled = true;
    }

    private void ShowOrder(Order order)
    {
        shownOrder = order;
        bool chinese = localFont != null;
        dishLabel.text = DishName(order, chinese);

        bool isSushi = order.type == OrderType.Sushi;
        condimentsRow.gameObject.SetActive(isSushi);
        ((RectTransform)board.transform).sizeDelta = new Vector2(BoardWidth, isSushi ? FullHeight : CompactHeight);
        patienceRow.anchoredPosition = new Vector2(18f, isSushi ? -119f : -74f);
        if (isSushi)
        {
            ShowCondiment(wasabiChip, wasabiLabel, chinese ? "芥末" : "Wasabi", order.wantsWasabi, chinese);
            ShowCondiment(soyChip, soyLabel, chinese ? "醬油" : "Soy", order.wantsSoy, chinese);
        }

        shownSeconds = -1;
    }

    private static void ShowCondiment(Image chip, Text label, string name, bool add, bool chinese)
    {
        string choice = chinese ? (add ? "加" : "不加") : (add ? "Yes" : "No");
        label.text = $"{name}  {choice}";
        label.color = add ? new Color32(47, 30, 20, 255) : TextColor;
        chip.color = add ? new Color32(255, 212, 141, 255) : new Color32(67, 56, 61, 255);
    }

    private void UpdatePatience(Customer customer)
    {
        float remaining = customer.PatienceRemaining;
        float fraction = customer.patience > 0f ? Mathf.Clamp01(remaining / customer.patience) : 0f;
        patienceFill.rectTransform.anchorMax = new Vector2(fraction, 1f);
        patienceFill.color = fraction <= 0.25f ? PatienceLow : fraction <= 0.5f ? PatienceMedium : PatienceHigh;

        int seconds = Mathf.CeilToInt(remaining);
        if (shownSeconds != seconds)
        {
            shownSeconds = seconds;
            timeLabel.text = localFont != null ? $"{seconds} 秒" : $"{seconds}s";
        }
    }

    private void BuildBoard(Font font)
    {
        board = Create(transform, "Customer Order Canvas", new Vector2(BoardWidth, FullHeight), new Color32(34, 29, 32, 255));
        var rect = (RectTransform)board.transform;
        rect.pivot = new Vector2(0.5f, 0f);
        rect.localScale = Vector3.one * worldScale;

        AddImage(rect, "Top Accent", new Rect(0f, 0f, BoardWidth, 5f), new Color32(247, 171, 110, 255));
        dishLabel = AddText(rect, "Dish", font, new Rect(18f, 10f, 354f, 51f), 42, TextColor);
        dishLabel.fontStyle = FontStyle.Bold;

        condimentsRow = AddGroup(rect, "Condiments", new Rect(18f, 65f, 354f, 41f));
        wasabiChip = AddImage(condimentsRow, "Wasabi", new Rect(0f, 0f, 172f, 41f), Color.white);
        soyChip = AddImage(condimentsRow, "Soy", new Rect(182f, 0f, 172f, 41f), Color.white);
        wasabiLabel = AddText(wasabiChip.rectTransform, "Choice", font, new Rect(0f, 0f, 172f, 41f), 26, TextColor);
        soyLabel = AddText(soyChip.rectTransform, "Choice", font, new Rect(0f, 0f, 172f, 41f), 26, TextColor);
        wasabiLabel.alignment = soyLabel.alignment = TextAnchor.MiddleCenter;
        wasabiLabel.fontStyle = soyLabel.fontStyle = FontStyle.Bold;

        patienceRow = AddGroup(rect, "Patience", new Rect(18f, 119f, 354f, 32f));
        var caption = AddText(patienceRow, "Label", font, new Rect(0f, 0f, 84f, 32f), 22, TextColor);
        caption.text = localFont != null ? "耐心" : "Patience";
        timeLabel = AddText(patienceRow, "Seconds", font, new Rect(279f, 0f, 75f, 32f), 24, TextColor);
        timeLabel.alignment = TextAnchor.MiddleRight;
        timeLabel.fontStyle = FontStyle.Bold;

        var track = AddImage(patienceRow, "Patience Track", new Rect(88f, 10f, 182f, 12f), new Color32(94, 77, 76, 255));
        patienceFill = AddImage(track.rectTransform, "Patience Fill", new Rect(), PatienceHigh);
        patienceFill.rectTransform.anchorMin = Vector2.zero;
        patienceFill.rectTransform.anchorMax = Vector2.one;
        patienceFill.rectTransform.offsetMin = Vector2.zero;
        patienceFill.rectTransform.offsetMax = Vector2.zero;
    }

    private static RectTransform AddGroup(RectTransform parent, string name, Rect bounds)
    {
        var group = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        Place(group, parent, bounds);
        return group;
    }

    private static float MeasureGuestHeight(Customer customer)
    {
        float feet = customer.transform.position.y;
        float top = feet;
        foreach (var body in customer.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (body.enabled)
                top = Mathf.Max(top, body.bounds.max.y);
        }

        return top > feet ? top - feet : 1.8f;
    }

    private static string DishName(Order order, bool chinese)
    {
        if (order.type == OrderType.Tea)
            return chinese ? "茶" : "Tea";

        string topping = order.topping switch
        {
            "salmon" => chinese ? "鮭魚" : "Salmon",
            "tuna" => chinese ? "鮪魚" : "Tuna",
            "tamago" => chinese ? "玉子" : "Egg",
            "ebi" => chinese ? "蝦" : "Shrimp",
            "ika" => chinese ? "花枝" : "Squid",
            "unagi" => chinese ? "鰻魚" : "Eel",
            _ => order.topping
        };

        string dish = order.type == OrderType.Sushi
            ? (chinese ? "壽司" : "sushi")
            : (chinese ? "生魚片" : "sashimi");
        return chinese ? topping + dish : $"{topping} {dish}".Trim();
    }
}
