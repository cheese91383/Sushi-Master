using UnityEngine;
using UnityEngine.UI;

// 營業中的營業額（左上）和倒數計時（右上），取代 BusinessScoreView 的營業額面板和倒數看板在營業中的樣子。
//   左上：金幣＋收入金額；收錢時金幣跳一下，旁邊飄出「+150」
//   右上：時鐘＋剩餘時間＋一條會變短的時間條（綠 → 黃 → 紅），最後 30 秒數字閃紅
// 跟結算畫面同一套藍染＋米色配色，圖在 Assets/Resources/BusinessHud/。
// 只在營業中出現；準備營業、打烊時還是用原本的倒數看板 / 結算畫面。
// 面板用 HudPanel：電腦上是螢幕 UI，戴 VR 頭盔時自動改成鏡頭前的 World Space。
// 不用手動掛：場景裡有 GameManager 就會自動加（SushiFlowBootstrap）。
[DisallowMultipleComponent]
public class BusinessHud : MonoBehaviour
{
    public static BusinessHud Instance { get; private set; }

    // 營業中由這個 HUD 顯示營業額和時間（BusinessScoreView、BusinessCountdownView 用來讓位）
    public static bool Replaces(GameManager.Phase phase) =>
        Instance != null && Instance.isActiveAndEnabled && phase == GameManager.Phase.Open;

    public GameManager gameManager;
    public float viewDistance = 0.7f;
    [Tooltip("剩幾秒開始閃紅")]
    public float warnSeconds = 30f;

    static readonly Color32 White = new Color32(255, 255, 255, 255);
    static readonly Color32 Green = new Color32(150, 214, 120, 255);
    static readonly Color32 Amber = new Color32(255, 196, 70, 255);
    static readonly Color32 Red = new Color32(232, 86, 64, 255);
    static readonly Color32 Gain = new Color32(255, 214, 110, 255);

    const float W = 330f, H = 120f, BarW = 180f, BarH = 16f;

    ScoreManager score;
    Font font;
    HudPanel money, clock;
    Text moneyText, timeText, gainText;
    RawImage coin, clockIcon, barFill;

    int shownEarned = -1, shownSeconds = -1;
    float gainAt = -10f, coinPopAt = -10f;

    void Awake()
    {
        if (gameManager == null) gameManager = GetComponent<GameManager>();
        if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
        font = HeadLockedPanel.ChineseFont();
        Build();
    }

    void OnEnable() => Instance = this;

    void OnDisable()
    {
        if (Instance == this) Instance = null;
        if (money != null && money.Canvas != null) money.Visible = false;
        if (clock != null && clock.Canvas != null) clock.Visible = false;
    }

    void OnDestroy()
    {
        money?.Destroy();
        clock?.Destroy();
        if (font != null && font.name != "LegacyRuntime") Destroy(font);
    }

    void LateUpdate()
    {
        if (score == null) score = FindAnyObjectByType<ScoreManager>();
        var cam = Camera.main;
        bool show = cam != null && gameManager != null && gameManager.State == GameManager.Phase.Open
                    && (SettingsMenu.Instance == null || !SettingsMenu.Instance.IsOpen);
        money.Visible = clock.Visible = show;
        if (!show)
        {
            shownEarned = -1;
            return;
        }

        money.Place(cam, new Vector2(0f, 1f), new Vector2(0.015f, 0.025f), new Vector2(0.2f, 0.11f), viewDistance);
        clock.Place(cam, new Vector2(1f, 1f), new Vector2(0.015f, 0.025f), new Vector2(0.2f, 0.11f), viewDistance);

        UpdateMoney();
        UpdateClock();
    }

    void UpdateMoney()
    {
        int earned = score != null ? score.Earned : 0;
        if (earned != shownEarned)
        {
            if (shownEarned >= 0 && earned > shownEarned)
            {
                gainText.text = $"+{earned - shownEarned:N0}";
                gainAt = coinPopAt = Time.unscaledTime;
            }
            shownEarned = earned;
            moneyText.text = $"{earned:N0} <size=24>元</size>";
        }

        // 金幣跳一下
        float c = Time.unscaledTime - coinPopAt;
        coin.rectTransform.localScale = Vector3.one * (c < 0.35f ? 1f + Mathf.Sin(c / 0.35f * Mathf.PI) * 0.25f : 1f);

        // 「+150」往上飄、淡出
        float g = Time.unscaledTime - gainAt;
        bool gainOn = g < 1.2f;
        gainText.gameObject.SetActive(gainOn);
        if (gainOn)
        {
            gainText.rectTransform.anchoredPosition = new Vector2(120f, -(78f - g * 30f));
            var col = gainText.color;
            col.a = 1f - Mathf.Clamp01((g - 0.6f) / 0.6f);
            gainText.color = col;
        }
    }

    void UpdateClock()
    {
        float left = gameManager.TimeLeft;
        float total = Mathf.Max(1f, gameManager.DurationSeconds);
        int seconds = Mathf.CeilToInt(left);
        if (seconds != shownSeconds)
        {
            shownSeconds = seconds;
            timeText.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }

        float k = Mathf.Clamp01(left / total);
        barFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(BarH, BarW * k), BarH);
        barFill.color = k > 0.5f ? Color.Lerp(Amber, Green, (k - 0.5f) * 2f) : Color.Lerp(Red, Amber, k * 2f);
        barFill.enabled = k > 0.001f;

        // 最後 30 秒：數字閃紅、時鐘抖一下
        bool warn = left <= warnSeconds;
        float t = Time.unscaledTime;
        timeText.color = warn && Mathf.Repeat(t, 1f) < 0.5f ? (Color)Red : (Color)White;
        clockIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, warn ? Mathf.Sin(t * 25f) * 6f : 0f);
    }

    // ───────── 建立面板 ─────────

    void Build()
    {
        var tab = Tex("HudTab");

        money = new HudPanel("Business HUD Money", new Vector2(W, H), new Color32(0, 0, 0, 0), 25);
        NoRaycast(money);
        Raw(money.Root, "Tab", tab, new Rect(22f, 6f, 306f, 108f));
        coin = Raw(money.Root, "Coin", Tex("Coin"), new Rect(0f, 4f, 108f, 108f));
        Center(coin.rectTransform, new Vector2(54f, 58f));
        moneyText = HeadLockedPanel.Label(money.Root, "Money", font, new Rect(116f, 18f, 200f, 64f), 46, White, TextAnchor.MiddleLeft, true);
        moneyText.horizontalOverflow = HorizontalWrapMode.Overflow;
        gainText = HeadLockedPanel.Label(money.Root, "Gain", font, new Rect(120f, 78f, 160f, 40f), 30, Gain, TextAnchor.MiddleLeft, true);
        var outline = gainText.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
        outline.effectDistance = new Vector2(2f, -2f);
        gainText.gameObject.SetActive(false);

        clock = new HudPanel("Business HUD Clock", new Vector2(W, H), new Color32(0, 0, 0, 0), 25);
        NoRaycast(clock);
        Raw(clock.Root, "Tab", tab, new Rect(2f, 6f, 306f, 108f));
        clockIcon = Raw(clock.Root, "Clock", Tex("Clock"), new Rect(222f, 4f, 108f, 108f));
        Center(clockIcon.rectTransform, new Vector2(276f, 58f));
        timeText = HeadLockedPanel.Label(clock.Root, "Time", font, new Rect(38f, 16f, 180f, 58f), 46, White, TextAnchor.MiddleLeft, true);
        timeText.horizontalOverflow = HorizontalWrapMode.Overflow;
        Raw(clock.Root, "BarBg", Tex("BarBg"), new Rect(36f, 76f, BarW, BarH));
        barFill = Raw(clock.Root, "BarFill", Tex("BarFill"), new Rect(36f, 76f, BarW, BarH));
    }

    static void NoRaycast(HudPanel p)
    {
        var bg = p.Root.GetComponent<Image>();
        if (bg != null) bg.raycastTarget = false;
    }

    // 以中心為軸（縮放 / 旋轉時不會偏）
    static void Center(RectTransform rt, Vector2 center)
    {
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(center.x, -center.y);
    }

    Texture2D Tex(string name)
    {
        var t = Resources.Load<Texture2D>("BusinessHud/" + name);
        if (t == null) Debug.LogWarning("營業 HUD：找不到圖 Resources/BusinessHud/" + name, this);
        return t;
    }

    static RawImage Raw(RectTransform parent, string name, Texture2D tex, Rect bounds)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        WorldSpacePanel.Place(img.rectTransform, parent, bounds);
        img.texture = tex;
        img.raycastTarget = false;
        return img;
    }
}
