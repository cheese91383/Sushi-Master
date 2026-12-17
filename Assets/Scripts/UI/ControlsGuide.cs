using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 新手操作說明（試玩時大家都找不到按鍵）
//   1. 開場說明卡（預設關掉，改用 TutorialPrompts；勾 showOpeningCard 才會出現）：選好天數、鏡頭飛到之後，畫面中間出現「鍵盤＋滑鼠」和「PS4 手把」兩張圖，
//      從按鍵拉線標出功能。按 Enter / × 才開始（這時玩家不能動、準心不出現）。每次進場景只出現一次。
//   2. 常駐小提示：左下角一直顯示精簡版按鍵，H / 手把 OPTIONS 收起或打開。
// 圖在 Assets/Resources/ControlsGuide/（ControlsKeyboard.png、ControlsPad.png）。
// 標註的字和位置都在下面的 KeyboardCallouts / PadCallouts，要改說法直接改這裡。
// 面板用 HudPanel：電腦上是螢幕 UI，戴 VR 頭盔時自動改成鏡頭前的 World Space。
// 不用手動掛：場景裡有 PlayerInteractor 就會自動加（SushiFlowBootstrap）。
[DisallowMultipleComponent]
public class ControlsGuide : MonoBehaviour
{
    [Tooltip("開場顯示大張說明卡（現在改用 TutorialPrompts 的情境按鍵提示，預設關掉）")]
    public bool showOpeningCard = false;
    [Tooltip("顯示左下角的按鍵小提示（Nina 12/17：不要了，預設關掉；按鍵改由 TutorialPrompts 教）")]
    public bool showCorner = false;
    [Tooltip("左下角常駐小提示一開始是打開的")]
    public bool cornerStartsOpen = true;
    [Tooltip("空白會自己找；有的話等鏡頭飛到才出現")]
    public IntroFlyIn intro;
    public float viewDistance = 0.7f;

    // ── 圖上的標註 ──
    // anchor：按鍵在圖上的位置（0~1，左上角為 0,0）
    // side：Left / Right = 字在圖的左右兩側；Top / Bottom = 字在圖的上下方
    // pos：Left/Right 時是字的中心高度（面板座標）；Top/Bottom 時是字的中心 x
    enum Side { Left, Right, Top, Bottom }

    struct Callout
    {
        public Vector2 anchor;
        public Side side;
        public float pos;
        public string main, sub;
        public Callout(float ax, float ay, Side side, float pos, string main, string sub = "")
        {
            anchor = new Vector2(ax, ay);
            this.side = side;
            this.pos = pos;
            this.main = main;
            this.sub = sub;
        }
    }

    static readonly Callout[] KeyboardCallouts =
    {
        new Callout(0.088f, 0.277f, Side.Top,    165f, "放開滑鼠", "Esc"),
        new Callout(0.304f, 0.413f, Side.Top,    290f, "使用", "R"),
        new Callout(0.170f, 0.471f, Side.Bottom, 140f, "移動", "W A S D"),
        new Callout(0.324f, 0.529f, Side.Bottom, 250f, "拿起／放下", "F"),
        new Callout(0.468f, 0.529f, Side.Bottom, 355f, "說明", "H"),
        new Callout(0.612f, 0.529f, Side.Bottom, 500f, "切魚", "J L 移刀・K 下刀"),
        new Callout(0.900f, 0.403f, Side.Right,  175f, "拿起／放下", "左鍵"),
        new Callout(0.962f, 0.403f, Side.Right,  235f, "使用", "右鍵"),
        new Callout(0.931f, 0.645f, Side.Right,  305f, "轉頭", "移動滑鼠"),
    };

    static readonly Callout[] PadCallouts =
    {
        new Callout(0.290f, 0.347f, Side.Left,  190f, "切魚 移刀", "十字鍵 ← →"),
        new Callout(0.385f, 0.492f, Side.Left,  275f, "移動", "左搖桿"),
        new Callout(0.685f, 0.113f, Side.Right, 120f, "切魚 下刀", "R2"),
        new Callout(0.638f, 0.229f, Side.Right, 172f, "說明", "OPTIONS"),
        new Callout(0.664f, 0.347f, Side.Right, 224f, "使用", "□"),
        new Callout(0.710f, 0.421f, Side.Right, 276f, "拿起／放下", "×"),
        new Callout(0.615f, 0.492f, Side.Right, 330f, "轉頭", "右搖桿"),
    };

    // 「使用」是做什麼的（顯示在兩張圖下面）
    const string UseNote = "「使用」可以倒茶、加芥末／醬油、對上菜區交餐";

    // 做壽司的流程（一格一步）
    static readonly string[] Steps = { "看客人點單", "拿飯到工作台", "魚片放到飯上", "加芥末／醬油", "放到上菜區" };

    // 精簡版（左下角）
    static readonly string[,] CornerRows =
    {
        { "移動",   "WASD",        "左搖桿" },
        { "轉頭",   "滑鼠",        "右搖桿" },
        { "拿／放", "左鍵・F",     "×" },
        { "使用",   "右鍵・R",     "□" },
        { "切魚",   "J L ・ K",    "十字・R2" },
    };

    const string StartPrompt = "Enter / ×　開始";
    const string HelpPrompt = "H / OPTIONS 隨時打開說明";
    const string CornerClosedText = "H / OPTIONS　操作說明";

    // 跟切魚面板同一套日式配色
    static readonly Color32 Cream = new Color32(247, 239, 222, 252);
    static readonly Color32 PanelBg = new Color32(236, 226, 206, 255);
    static readonly Color32 Ink = new Color32(77, 59, 43, 255);
    static readonly Color32 InkSoft = new Color32(138, 117, 96, 255);
    static readonly Color32 Gold = new Color32(190, 162, 119, 255);
    static readonly Color32 Matcha = new Color32(118, 137, 92, 255);
    static readonly Color32 CornerColor = new Color32(247, 239, 222, 235);

    const float CardWidth = 1500f, CardHeight = 820f;
    const float PanelW = 690f, PanelH = 470f;
    static readonly Rect ArtRect = new Rect(125f, 110f, 440f, 273f);   // 圖在小面板裡的位置
    const float CornerWidth = 330f, CornerHeight = 200f;
    const float CornerClosedWidth = 250f, CornerClosedHeight = 40f;

    Font font;
    DaySelectMenu dayMenu;
    HudPanel card, corner, cornerClosed;
    Text dayGoal;
    // 開場說明卡出現時，暫時藏起開場的「走進吧台」提示，免得疊在一起
    GameObject hiddenHint;

    bool arrived;
    bool cardShowing;
    bool cardDone;
    bool cornerOpen;
    bool inputArmed;

    public static ControlsGuide Instance { get; private set; }

    public bool IsCardShowing => cardShowing;

    // 還沒進到能玩的畫面（標題、飛入、說明卡）：準心先不要出現
    public bool BlocksGameplay => isActiveAndEnabled && (!arrived || cardShowing);

    void Awake()
    {
        if (intro == null) intro = FindAnyObjectByType<IntroFlyIn>();
        dayMenu = FindAnyObjectByType<DaySelectMenu>();
        arrived = intro == null;
        cornerOpen = cornerStartsOpen;
        font = HeadLockedPanel.ChineseFont();
        BuildCard();
        BuildCorner();
    }

    void OnEnable()
    {
        Instance = this;
        if (intro != null) intro.onArrived.AddListener(OnArrived);
    }

    void OnDisable()
    {
        if (Instance == this) Instance = null;
        if (intro != null) intro.onArrived.RemoveListener(OnArrived);
        if (cardShowing) HeadLockedPanel.Freeze(false);
        RestoreHint();
        cardShowing = false;
        foreach (var p in new[] { card, corner, cornerClosed })
            if (p != null && p.Canvas != null) p.Visible = false;
    }

    void OnDestroy()
    {
        foreach (var p in new[] { card, corner, cornerClosed })
            p?.Destroy();
        if (font != null && font.name != "LegacyRuntime") Destroy(font);
    }

    void Start()
    {
        if (arrived) StartCoroutine(OpenCardWhenReady());
    }

    void OnArrived()
    {
        arrived = true;
        StartCoroutine(OpenCardWhenReady());
    }

    // 等選天數選單收起來再出現（選單開著時時間是停的，所以用 Realtime）
    IEnumerator OpenCardWhenReady()
    {
        if (!showOpeningCard || cardDone) yield break;
        yield return null;
        while (dayMenu != null && dayMenu.IsOpen) yield return null;
        yield return new WaitForSecondsRealtime(0.4f);
        ShowCard();
    }

    // 也可以從別的腳本叫出來（例如暫停選單裡的「操作說明」）
    public void ShowCard()
    {
        if (cardShowing) return;
        var info = DaySelectMenu.SelectedInfo;
        dayGoal.text = info != null
            ? $"今天　{info.dayLabel} {info.title}　・　客人 {info.customers} 位　・　營業 {Clock(info.minutes)}"
            : "";
        cardShowing = true;
        inputArmed = false;
        card.Visible = true;
        HeadLockedPanel.Freeze(true);
    }

    void HideCard()
    {
        cardShowing = false;
        cardDone = true;
        card.Visible = false;
        HeadLockedPanel.Freeze(false);
        RestoreHint();
    }

    void HideOpeningHint()
    {
        var opening = FindAnyObjectByType<OpeningSequence>();
        if (opening == null || opening.walkHint == null || !opening.walkHint.activeSelf) return;
        hiddenHint = opening.walkHint;
        hiddenHint.SetActive(false);
    }

    void RestoreHint()
    {
        if (hiddenHint != null) hiddenHint.SetActive(true);
        hiddenHint = null;
    }

    void Update()
    {
        if (cardShowing)
        {
            if (!inputArmed) { inputArmed = true; return; }
            if (MenuInput.Confirm() || MenuInput.ToggleHelp()) HideCard();
            return;
        }

        if (arrived && MenuInput.ToggleHelp()) cornerOpen = !cornerOpen;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        bool otherMenu = (LevelResultMenu.Instance != null && LevelResultMenu.Instance.IsShowing)
                         || (dayMenu != null && dayMenu.IsOpen);

        bool cornerOn = showCorner && arrived && !cardShowing && !otherMenu && cam != null;
        corner.Visible = cornerOn && cornerOpen;
        cornerClosed.Visible = cornerOn && !cornerOpen;

        if (cardShowing)
        {
            HideOpeningHint();
            card.Place(cam, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.9f, 0.86f), viewDistance);
        }
        if (corner.Visible)
            corner.Place(cam, Vector2.zero, new Vector2(0.015f, 0.05f), new Vector2(0.2f, 0.2f), viewDistance);
        if (cornerClosed.Visible)
            cornerClosed.Place(cam, Vector2.zero, new Vector2(0.015f, 0.05f), new Vector2(0.15f, 0.045f), viewDistance);
    }

    static string Clock(float minutes)
    {
        int total = Mathf.RoundToInt(minutes * 60f);
        return $"{total / 60}:{total % 60:00}";
    }

    // ───────── 建立面板 ─────────

    void BuildCard()
    {
        // 金色細框 + 米白底
        card = new HudPanel("Controls Guide Card", new Vector2(CardWidth, CardHeight), Gold, 60);
        var root = WorldSpacePanel.AddImage(card.Root, "Paper", new Rect(4f, 4f, CardWidth - 8f, CardHeight - 8f), Cream).rectTransform;
        float w = CardWidth - 8f;
        var center = TextAnchor.MiddleCenter;

        HeadLockedPanel.Label(root, "Title", font, new Rect(0f, 18f, w, 60f), 46, Ink, center, true).text = "操作說明";

        BuildDevice(root, new Vector2(36f, 92f), "鍵盤＋滑鼠", "ControlsGuide/ControlsKeyboard", KeyboardCallouts);
        BuildDevice(root, new Vector2(w - 36f - PanelW, 92f), "PS4 手把", "ControlsGuide/ControlsPad", PadCallouts);

        float y = 92f + PanelH + 10f;
        HeadLockedPanel.Label(root, "UseNote", font, new Rect(0f, y, w, 28f), 20, InkSoft, center).text = UseNote;

        // 做壽司流程：5 格
        y += 40f;
        const float stepW = 196f, gap = 26f;
        float sx = (w - (Steps.Length * stepW + (Steps.Length - 1) * gap)) / 2f;
        HeadLockedPanel.Label(root, "FlowTitle", font, new Rect(sx - 110f, y, 100f, 46f), 22, Ink, TextAnchor.MiddleRight, true).text = "做壽司";
        for (int i = 0; i < Steps.Length; i++)
        {
            float x = sx + i * (stepW + gap);
            var box = WorldSpacePanel.AddImage(root, "Step" + i, new Rect(x, y, stepW, 46f), Matcha);
            HeadLockedPanel.Label(box.rectTransform, "Text", font, new Rect(0f, 0f, stepW, 46f), 21, Cream, center, true)
                .text = (i + 1) + "  " + Steps[i];
            if (i < Steps.Length - 1)
                HeadLockedPanel.Label(root, "Arrow" + i, font, new Rect(x + stepW, y, gap, 46f), 24, Gold, center, true).text = "›";
        }
        y += 60f;

        dayGoal = HeadLockedPanel.Label(root, "DayGoal", font, new Rect(0f, y, w, 30f), 22, Matcha, center, true);
        HeadLockedPanel.Label(root, "Start", font, new Rect(0f, CardHeight - 74f, w, 36f), 28, Ink, center, true).text = StartPrompt;
        HeadLockedPanel.Label(root, "Help", font, new Rect(0f, CardHeight - 40f, w, 26f), 17, InkSoft, center).text = HelpPrompt;
    }

    // 一張裝置圖 + 標題 + 拉線標註
    void BuildDevice(RectTransform parent, Vector2 at, string title, string artPath, Callout[] callouts)
    {
        var panel = WorldSpacePanel.AddImage(parent, title, new Rect(at.x, at.y, PanelW, PanelH), PanelBg).rectTransform;
        HeadLockedPanel.Label(panel, "Title", font, new Rect(18f, 10f, 300f, 34f), 26, Ink, TextAnchor.MiddleLeft, true).text = title;

        var tex = Resources.Load<Texture2D>(artPath);
        var art = new GameObject("Art", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        WorldSpacePanel.Place(art.rectTransform, panel, ArtRect);
        art.texture = tex;
        art.raycastTarget = false;
        if (tex == null) Debug.LogWarning("操作說明：找不到圖 Resources/" + artPath, this);

        foreach (var c in callouts)
        {
            var anchor = new Vector2(ArtRect.x + c.anchor.x * ArtRect.width, ArtRect.y + c.anchor.y * ArtRect.height);
            string text = string.IsNullOrEmpty(c.sub)
                ? $"<b>{c.main}</b>"
                : $"<b>{c.main}</b>\n<size=16><color=#8A7560>{c.sub}</color></size>";

            Rect box;
            TextAnchor align;
            Vector2 lineStart;
            switch (c.side)
            {
                case Side.Left:
                    box = new Rect(6f, c.pos - 24f, ArtRect.x - 18f, 48f);
                    align = TextAnchor.MiddleRight;
                    lineStart = new Vector2(ArtRect.x - 8f, c.pos);
                    break;
                case Side.Right:
                    box = new Rect(ArtRect.xMax + 12f, c.pos - 24f, PanelW - ArtRect.xMax - 16f, 48f);
                    align = TextAnchor.MiddleLeft;
                    lineStart = new Vector2(ArtRect.xMax + 6f, c.pos);
                    break;
                case Side.Top:
                    box = new Rect(c.pos - 60f, 50f, 120f, 48f);
                    align = TextAnchor.LowerCenter;
                    lineStart = new Vector2(c.pos, 100f);
                    break;
                default:
                    float bw = c.sub.Length > 6 ? 180f : 104f;   // 長的說明給寬一點
                    box = new Rect(c.pos - bw / 2f, ArtRect.yMax + 14f, bw, 48f);
                    align = TextAnchor.UpperCenter;
                    lineStart = new Vector2(c.pos, ArtRect.yMax + 10f);
                    break;
            }

            HudPanel.Line(panel, lineStart, anchor, 3f, Ink);
            WorldSpacePanel.AddImage(panel, "Dot", new Rect(anchor.x - 3.5f, anchor.y - 3.5f, 7f, 7f), Ink);
            HeadLockedPanel.Label(panel, "Callout " + c.main, font, box, 20, Ink, align).text = text;
        }
    }

    void BuildCorner()
    {
        corner = new HudPanel("Controls Guide Corner", new Vector2(CornerWidth, CornerHeight), Gold, 30);
        var root = WorldSpacePanel.AddImage(corner.Root, "Paper",
            new Rect(3f, 3f, CornerWidth - 6f, CornerHeight - 6f), CornerColor).rectTransform;
        const float x0 = 14f, x1 = 92f, x2 = 210f, rowH = 32f;
        float y = 8f;
        for (int r = 0; r < CornerRows.GetLength(0); r++)
        {
            HeadLockedPanel.Label(root, "Action" + r, font, new Rect(x0, y, x1 - x0, rowH), 18, InkSoft).text = CornerRows[r, 0];
            HeadLockedPanel.Label(root, "Key" + r, font, new Rect(x1, y, x2 - x1, rowH), 18, Ink, TextAnchor.MiddleLeft, true).text = CornerRows[r, 1];
            HeadLockedPanel.Label(root, "Pad" + r, font, new Rect(x2, y, CornerWidth - x2 - 12f, rowH), 18, Ink, TextAnchor.MiddleLeft, true).text = CornerRows[r, 2];
            y += rowH;
        }
        HeadLockedPanel.Label(root, "Hide", font, new Rect(x0, y + 2f, CornerWidth - 34f, 22f), 14, InkSoft).text = "H / OPTIONS 收起";

        cornerClosed = new HudPanel("Controls Guide Corner (closed)", new Vector2(CornerClosedWidth, CornerClosedHeight), Gold, 30);
        var closed = WorldSpacePanel.AddImage(cornerClosed.Root, "Paper",
            new Rect(2f, 2f, CornerClosedWidth - 4f, CornerClosedHeight - 4f), CornerColor).rectTransform;
        HeadLockedPanel.Label(closed, "Label", font, new Rect(0f, 0f, CornerClosedWidth - 4f, CornerClosedHeight - 4f), 17, Ink,
            TextAnchor.MiddleCenter, true).text = CornerClosedText;
    }
}
