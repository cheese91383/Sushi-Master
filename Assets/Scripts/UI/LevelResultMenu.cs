using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 打烊結算 + 關卡之間的選單（取代 BusinessScoreView 的打烊面板和倒數看板的「重新開店」）。
//
//   打烊 → 結算：過關 / 沒過關、為什麼打烊（時間到 / 客人都招呼完）、收入、星星、
//                 完成幾位 / 生氣離開幾位 / 沒輪到幾位、過關條件
//          按鈕：［下一關］［重新開始］（最後一關過關後是［從第一天再玩］）
//   選好 → 今日目標卡：第幾天、幾位客人、營業多久、有沒有茶、過關條件 → 按確定才開店
//
// 操作：←→ / A D / 十字鍵 / 左搖桿 選，Enter / F / 滑鼠左鍵 / × 確定
// 外觀：卡片式（參考 Overcooked 的關卡卡片，用我們自己的日式配色）：
//   藍染色標題列＋左上角 DAY 標籤＋右上角「過關 / 再挑戰」印章
//   三顆大星星，下面寫各要賺多少錢（過關那顆用深藍底標出來），大字收入，按鈕是圓角膠囊
//   星星一顆一顆彈出來，最後蓋印章。圖在 Assets/Resources/LevelResult/。
// 面板用 HudPanel：電腦上是螢幕 UI，戴 VR 頭盔時自動改成鏡頭前的 World Space。
// 不用手動掛：場景裡有 GameManager 就會自動加（SushiFlowBootstrap）。
[DisallowMultipleComponent]
public class LevelResultMenu : MonoBehaviour
{
    public static LevelResultMenu Instance { get; private set; }

    // 打烊後由這個選單接手（倒數看板、BusinessScoreView 用來讓位）
    public static bool Handles(GameManager.Phase phase) =>
        Instance != null && Instance.isActiveAndEnabled && phase == GameManager.Phase.Closed;

    public GameManager gameManager;
    [Tooltip("打烊後等幾秒才跳出結算（讓玩家看到最後一位客人離開）")]
    public float showDelay = 0.8f;
    public float viewDistance = 0.7f;

    enum Option { NextDay, Restart, FirstDay, Open }
    enum Mode { Hidden, Result, DayCard }

    static readonly Color32 Ink = new Color32(60, 48, 40, 255);
    static readonly Color32 InkSoft = new Color32(138, 117, 96, 255);
    static readonly Color32 Indigo = new Color32(43, 58, 85, 255);
    static readonly Color32 White = new Color32(255, 255, 255, 255);
    static readonly Color32 Dots = new Color32(210, 198, 178, 255);

    const float Width = 760f, Height = 580f;
    const float CardTop = 20f;
    const float ButtonW = 250f, ButtonH = 76f, ButtonGap = 30f;
    static readonly Vector2[] StarCenters = { new Vector2(230f, 200f), new Vector2(380f, 182f), new Vector2(530f, 200f) };
    static readonly float[] StarSizes = { 120f, 150f, 120f };

    ScoreManager score;
    CustomerManager customers;
    DaySelectMenu days;
    Font font;

    HudPanel hud;
    Texture2D starOn, starOff, stampPass, stampFail, buttonOn, buttonOff;
    Text title, tagText, revenueLabel, revenue, stats, goalLabel, footer;
    RawImage stamp, goalPill;
    readonly RawImage[] starImages = new RawImage[3];
    readonly Text[] amounts = new Text[3];
    readonly List<RawImage> buttons = new List<RawImage>();
    readonly List<Text> buttonLabels = new List<Text>();
    int starsEarned;
    bool animateStars;
    float shownAt;

    Mode mode = Mode.Hidden;
    readonly List<Option> options = new List<Option>();
    int choice;
    bool inputArmed;

    void Awake()
    {
        if (gameManager == null) gameManager = GetComponent<GameManager>();
        if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
        font = HeadLockedPanel.ChineseFont();
        Build();
    }

    void OnEnable()
    {
        Instance = this;
        if (gameManager != null) gameManager.OnLevelEnd += HandleLevelEnd;
    }

    void OnDisable()
    {
        if (Instance == this) Instance = null;
        if (gameManager != null) gameManager.OnLevelEnd -= HandleLevelEnd;
        if (mode != Mode.Hidden) HeadLockedPanel.Freeze(false);
        mode = Mode.Hidden;
        if (hud != null && hud.Canvas != null) hud.Visible = false;
    }

    void OnDestroy()
    {
        hud?.Destroy();
        if (font != null && font.name != "LegacyRuntime") Destroy(font);
    }

    void FindSystems()
    {
        if (score == null) score = FindAnyObjectByType<ScoreManager>();
        if (customers == null) customers = FindAnyObjectByType<CustomerManager>();
        if (days == null) days = FindAnyObjectByType<DaySelectMenu>();
    }

    public bool IsShowing => mode != Mode.Hidden;

    void HandleLevelEnd()
    {
        StopAllCoroutines();
        StartCoroutine(ShowResultLater());
    }

    IEnumerator ShowResultLater()
    {
        yield return new WaitForSecondsRealtime(showDelay);
        if (gameManager.State != GameManager.Phase.Closed) yield break;
        FindSystems();
        ShowResult();
    }

    // ───────── 結算 ─────────

    void ShowResult()
    {
        int dayIndex = DaySelectMenu.SelectedDay;
        bool hasDays = days != null && dayIndex >= 0 && dayIndex < days.DayCount;
        int needStars = Mathf.Clamp(days != null ? days.starsToClear : 1, 1, 3);
        int got = score != null ? score.Stars : 0;
        bool passed = got >= needStars;
        bool lastDay = hasDays && dayIndex == days.DayCount - 1;

        SetHeader(hasDays ? days.days[dayIndex].dayLabel : "",
                  hasDays ? days.days[dayIndex].title : (passed ? "過關！" : "沒過關"));
        if (passed && lastDay) title.text = "全部關卡完成！";
        stamp.texture = passed ? stampPass : stampFail;
        stamp.gameObject.SetActive(true);

        // 星星和門檻：最多可賺的 30% / 60% / 90%（ScoreManager.RatioForStars）
        int possible = score != null ? score.PossibleTotal : 0;
        for (int i = 0; i < 3; i++)
        {
            int need = Mathf.CeilToInt(possible * ScoreManager.RatioForStars(i + 1));
            amounts[i].text = $"{need:N0} 元";
        }
        MarkGoal(needStars, "過關門檻");
        starsEarned = got;
        animateStars = true;

        int earned = score != null ? score.Earned : 0;
        revenueLabel.gameObject.SetActive(true);
        revenue.alignment = TextAnchor.MiddleLeft;
        revenue.rectTransform.anchoredPosition = new Vector2(316f, -(CardTop + 316f));
        revenue.rectTransform.sizeDelta = new Vector2(400f, 64f);
        revenue.text = $"{earned:N0} 元";

        stats.text = customers != null
            ? $"完成 {customers.ServedCount} 位　·　生氣離開 {customers.LostCount} 位　·　沒輪到 {customers.UnservedCount} 位"
            : "";

        options.Clear();
        if (hasDays && dayIndex + 1 < days.DayCount && (passed || days.IsUnlocked(dayIndex + 1)))
            options.Add(Option.NextDay);
        options.Add(Option.Restart);
        if (hasDays && lastDay && passed)
            options.Add(Option.FirstDay);
        choice = 0;
        if (!passed && options.Count > 1 && options[0] == Option.NextDay) choice = 1;   // 沒過關：預設重新開始

        footer.text = "← → 選擇　　Enter / × 確定";
        Show(Mode.Result);
    }

    // ───────── 今日目標卡（關卡之間） ─────────

    void ShowDayCard(bool retry)
    {
        int dayIndex = DaySelectMenu.SelectedDay;
        bool hasDays = days != null && dayIndex >= 0 && dayIndex < days.DayCount;
        int needStars = Mathf.Clamp(days != null ? days.starsToClear : 1, 1, 3);

        string info;
        if (hasDays)
        {
            var d = DaySelectMenu.SelectedInfo ?? days.days[dayIndex];
            SetHeader(d.dayLabel, retry ? "再挑戰一次" : d.title);
            info = $"客人 {customers?.CustomersPerRound ?? d.customers} 位　·　營業 {Clock(d.minutes)}　·　{(d.hasTea ? "有人會點茶" : "沒有茶")}";
            stats.text = d.description.Replace("\n", " ");
        }
        else
        {
            SetHeader("", retry ? "再挑戰一次" : "準備開店");
            info = customers != null ? $"客人 {customers.CustomersPerRound} 位　·　營業 {Clock(gameManager.DurationSeconds / 60f)}" : "";
            stats.text = "";
        }
        stamp.gameObject.SetActive(false);

        // 星星全暗，過關那顆標「過關」
        for (int i = 0; i < 3; i++) amounts[i].text = "";
        MarkGoal(needStars, "拿到這顆就過關");
        amounts[needStars - 1].text = "過關";
        starsEarned = 0;
        animateStars = false;

        revenueLabel.gameObject.SetActive(false);
        revenue.alignment = TextAnchor.MiddleCenter;
        revenue.rectTransform.anchoredPosition = new Vector2(40f, -(CardTop + 316f));
        revenue.rectTransform.sizeDelta = new Vector2(Width - 80f, 64f);
        revenue.text = $"<size=30>{info}</size>";

        footer.text = "Enter / × 開店";
        options.Clear();
        options.Add(Option.Open);
        choice = 0;
        Show(Mode.DayCard);
    }

    void SetHeader(string dayLabel, string text)
    {
        tagText.text = dayLabel;
        tagText.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(dayLabel));
        title.text = text;
    }

    // 過關那顆星：門檻用深藍膠囊標起來，下面一行小字
    void MarkGoal(int needStars, string label)
    {
        int i = needStars - 1;
        for (int k = 0; k < 3; k++) amounts[k].color = k == i ? White : Ink;
        goalPill.rectTransform.anchoredPosition = new Vector2(StarCenters[i].x - 55f, -(CardTop + 252f));
        goalLabel.rectTransform.anchoredPosition = new Vector2(StarCenters[i].x - 80f, -(CardTop + 282f));
        goalLabel.text = label;
    }

    // ───────── 共用 ─────────

    void Show(Mode next)
    {
        mode = next;
        inputArmed = false;
        shownAt = Time.unscaledTime;
        hud.Visible = true;
        HeadLockedPanel.Freeze(true);
        RefreshButtons();
    }

    void Hide()
    {
        mode = Mode.Hidden;
        hud.Visible = false;
        HeadLockedPanel.Freeze(false);
    }

    void Update()
    {
        if (mode == Mode.Hidden) return;

        // 打開的那一幀不要吃到同一個按鍵
        if (!inputArmed) { inputArmed = true; return; }

        if (mode == Mode.Result)
        {
            int move = MenuInput.Horizontal();
            if (move != 0 && options.Count > 1)
            {
                choice = Mathf.Clamp(choice + move, 0, options.Count - 1);
                RefreshButtons();
            }
            if (MenuInput.Confirm()) Choose(options[choice]);
        }
        else if (mode == Mode.DayCard && MenuInput.Confirm() && Time.unscaledTime - shownAt > 0.2f)
        {
            Hide();
            gameManager.StartLevel();
        }
    }

    void LateUpdate()
    {
        if (mode == Mode.Hidden) return;
        hud.Place(Camera.main, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.6f, 0.8f), viewDistance);
        Animate();
    }

    // 星星一顆一顆彈出來，最後蓋印章
    void Animate()
    {
        float t = Time.unscaledTime - shownAt;
        for (int i = 0; i < 3; i++)
        {
            var img = starImages[i];
            bool on = i < starsEarned;
            float start = 0.3f + i * 0.28f;
            if (animateStars && on && t < start)
            {
                img.texture = starOff;
                img.rectTransform.localScale = Vector3.one;
            }
            else
            {
                img.texture = on ? starOn : starOff;
                float k = animateStars && on ? Mathf.Clamp01((t - start) / 0.3f) : 1f;
                img.rectTransform.localScale = Vector3.one * Pop(k);
            }
        }

        if (stamp.gameObject.activeSelf)
        {
            float start = 0.3f + 3 * 0.28f;
            float k = Mathf.Clamp01((t - start) / 0.15f);
            stamp.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, k);
            stamp.color = new Color(1f, 1f, 1f, k);
        }
    }

    // 0 → 放大超過一點 → 1
    static float Pop(float k)
    {
        if (k >= 1f) return 1f;
        float s = 1.70158f * 1.5f;
        float x = k - 1f;
        return 1f + (s + 1f) * x * x * x + s * x * x;
    }

    void Choose(Option option)
    {
        int day = DaySelectMenu.SelectedDay;
        switch (option)
        {
            case Option.NextDay:
                days.SelectDay(day + 1);
                ShowDayCard(false);
                break;
            case Option.Open:
                Hide();
                gameManager.StartLevel();
                break;
            case Option.FirstDay:
                days.SelectDay(0);
                ShowDayCard(false);
                break;
            default:
                if (days != null && day >= 0) days.SelectDay(day);   // 同一天的人數、時間再填一次
                ShowDayCard(true);
                break;
        }
    }

    void RefreshButtons()
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            bool on = i < options.Count;
            buttons[i].gameObject.SetActive(on);
            if (!on) continue;

            // 按鈕排在中間
            float total = options.Count * ButtonW + (options.Count - 1) * ButtonGap;
            var rt = buttons[i].rectTransform;
            rt.anchoredPosition = new Vector2((Width - total) / 2f + i * (ButtonW + ButtonGap), rt.anchoredPosition.y);

            bool selected = i == choice;
            buttons[i].texture = selected ? buttonOn : buttonOff;
            buttonLabels[i].color = selected ? White : Ink;
            buttonLabels[i].text = (selected ? "▶ " : "") + OptionLabel(options[i]);
        }
    }

    static string OptionLabel(Option o) =>
        o == Option.NextDay ? "下一關" : o == Option.FirstDay ? "從第一天再玩" : o == Option.Open ? "開店" : "重新開始";

    static string Clock(float minutes)
    {
        int total = Mathf.RoundToInt(minutes * 60f);
        return $"{total / 60}:{total % 60:00}";
    }

    void Build()
    {
        starOn = Tex("StarOn"); starOff = Tex("StarOff");
        stampPass = Tex("StampPass"); stampFail = Tex("StampFail");
        buttonOn = Tex("ButtonOn"); buttonOff = Tex("ButtonOff");

        hud = new HudPanel("Level Result Menu", new Vector2(Width, Height), new Color32(0, 0, 0, 0), 50);
        var root = hud.Root;
        var bg = root.GetComponent<Image>();
        if (bg != null) bg.raycastTarget = false;

        Raw(root, "Card", Tex("ResultCard"), new Rect(0f, CardTop, Width, 540f));
        var center = TextAnchor.MiddleCenter;

        title = HeadLockedPanel.Label(root, "Title", font, new Rect(200f, CardTop + 30f, 360f, 56f), 40, White, center, true);
        title.resizeTextForBestFit = true;
        title.resizeTextMinSize = 22;
        title.resizeTextMaxSize = 40;
        title.horizontalOverflow = HorizontalWrapMode.Wrap;
        title.verticalOverflow = VerticalWrapMode.Truncate;

        // 左上角 DAY 標籤（歪一點）
        var tag = Raw(root, "DayTag", Tex("DayTag"), new Rect(24f, CardTop - 18f, 190f, 70f));
        tag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);
        tagText = HeadLockedPanel.Label(tag.rectTransform, "Label", font, new Rect(0f, 0f, 186f, 62f), 32, Indigo, center, true);

        // 星星、門檻
        goalPill = Raw(root, "GoalPill", Tex("GoalPill"), new Rect(0f, CardTop + 252f, 110f, 40f));
        for (int i = 0; i < 3; i++)
        {
            float size = StarSizes[i];
            var c = StarCenters[i];
            starImages[i] = Raw(root, "Star" + i, starOff, new Rect(c.x - size / 2f, CardTop + c.y - size / 2f, size, size));
            starImages[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
            starImages[i].rectTransform.anchoredPosition = new Vector2(c.x, -(CardTop + c.y));
            amounts[i] = HeadLockedPanel.Label(root, "Amount" + i, font, new Rect(c.x - 75f, CardTop + 252f, 150f, 40f), 24, Ink, center, true);
        }
        // 膠囊要在字的後面：放到第一顆星前面
        goalPill.transform.SetSiblingIndex(starImages[0].transform.GetSiblingIndex());
        goalLabel = HeadLockedPanel.Label(root, "GoalLabel", font, new Rect(0f, CardTop + 282f, 160f, 24f), 16, InkSoft, center);

        // 虛線
        for (float x = 80f; x < 680f; x += 14f)
            WorldSpacePanel.AddImage(root, "Dot", new Rect(x, CardTop + 312f, 7f, 2f), Dots).raycastTarget = false;

        revenueLabel = HeadLockedPanel.Label(root, "RevenueLabel", font, new Rect(160f, CardTop + 316f, 140f, 64f), 24, InkSoft, TextAnchor.MiddleRight);
        revenueLabel.text = "收入";
        revenue = HeadLockedPanel.Label(root, "Revenue", font, new Rect(316f, CardTop + 316f, 400f, 64f), 52, Ink, TextAnchor.MiddleLeft, true);
        revenue.horizontalOverflow = HorizontalWrapMode.Overflow;
        stats = HeadLockedPanel.Label(root, "Stats", font, new Rect(40f, CardTop + 376f, Width - 80f, 30f), 20, InkSoft, center);

        // 按鈕被 RefreshButtons 擺到中間
        for (int i = 0; i < 3; i++)
        {
            var b = Raw(root, "Button" + i, buttonOff, new Rect(0f, CardTop + 414f, ButtonW, ButtonH));
            buttons.Add(b);
            buttonLabels.Add(HeadLockedPanel.Label(b.rectTransform, "Label", font, new Rect(0f, 0f, ButtonW, ButtonH - 6f), 28, Ink, center, true));
        }

        stamp = Raw(root, "Stamp", stampPass, new Rect(596f, CardTop - 12f, 150f, 150f));
        stamp.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        stamp.rectTransform.anchoredPosition = new Vector2(671f, -(CardTop + 63f));

        footer = HeadLockedPanel.Label(root, "Footer", font, new Rect(24f, CardTop + 492f, Width - 48f, 24f), 16, InkSoft, center);
    }

    Texture2D Tex(string name)
    {
        var t = Resources.Load<Texture2D>("LevelResult/" + name);
        if (t == null) Debug.LogWarning("結算畫面：找不到圖 Resources/LevelResult/" + name, this);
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
