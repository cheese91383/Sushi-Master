using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 遊戲選單（電腦是右側側欄；戴 VR 頭盔時改成一排弧形卡片圍在玩家眼前，Nina 12/17 選的 A）：右下角有齒輪＋「Esc / OPTIONS」提示，按 Esc / 手把 OPTIONS 打開，
// 側欄從右邊滑進來、畫面變暗、遊戲暫停。
//   主選單：繼續遊戲 / 設定 / 重看教學 / 回到選單（選天數）/ 回到標題 / 離開遊戲
//   設定：  準心提示字、下一步箭頭、按鍵教學（開 / 關）/ 返回
// 設定存在 PlayerPrefs，下次開遊戲還在。
// 操作：↑↓ / W S / 十字鍵 / 左搖桿 選，Enter / F / × 確定，Esc / ○ 返回（主選單時 = 關閉）；電腦上也可以用滑鼠點。
// 樣式跟營業 HUD 同一套：淺藍底、米色邊和選取條。圖在 Assets/Resources/GameMenu/（SidePanel、RowHighlight、PillOn/Off）和 LevelResult/Gear。
// 面板用 HudPanel：電腦上是螢幕 UI，戴 VR 頭盔時自動改成鏡頭前的 World Space。
// 不用手動掛：場景裡有 PlayerInteractor 就會自動加（SushiFlowBootstrap）。
[DisallowMultipleComponent]
public class SettingsMenu : MonoBehaviour
{
    public static SettingsMenu Instance { get; private set; }

    public float viewDistance = 0.7f;
    [Tooltip("右下角顯示齒輪＋Esc / OPTIONS 提示")]
    public bool showMenuButton = true;
    [Tooltip("VR：卡片圍在玩家前方幾公尺（電腦上是右側側欄，不受影響）")]
    public float vrDistance = 1.2f;
    [Tooltip("VR：卡片之間隔幾度")]
    public float vrSpacingDegrees = 14f;
    [Tooltip("VR：每張卡片寬幾公尺")]
    public float vrCardWidth = 0.24f;
    [Tooltip("側欄滑進來要幾秒")]
    public float slideTime = 0.25f;


    const string KeyPrompts = "SushiMaster.ShowPromptText";
    const string KeyGuide = "SushiMaster.ShowGuide";
    const string KeyTutorial = "SushiMaster.ShowTutorial";

    enum Item { Resume, Settings, Tutorial, DayMenu, Title, Quit, Prompts, Guide, TutorialToggle, Back }
    static readonly Item[] MainItems = { Item.Resume, Item.Settings, Item.Tutorial, Item.DayMenu, Item.Title, Item.Quit };
    static readonly Item[] SettingItems = { Item.Prompts, Item.Guide, Item.TutorialToggle, Item.Back };

    static readonly Color32 White = new Color32(255, 255, 255, 255);
    static readonly Color32 Cream = new Color32(250, 240, 222, 255);
    static readonly Color32 Soft = new Color32(250, 240, 222, 170);
    static readonly Color32 Blue = new Color32(44, 68, 102, 255);

    // 側欄座標（左上角為原點）
    const float PanelW = 560f, PanelH = 1080f;
    const float RowX = 64f, RowW = 480f, RowH = 64f, RowTop = 250f, RowStep = 74f;
    const int MaxRows = 6;

    Font font;
    HudPanel dim, side, button;
    CanvasGroup sideGroup;
    Text title, buttonHint;
    RawImage highlight;
    readonly RectTransform[] rows = new RectTransform[MaxRows];
    readonly Text[] labels = new Text[MaxRows];
    readonly RawImage[] pills = new RawImage[MaxRows];
    readonly Text[] pillTexts = new Text[MaxRows];
    Texture2D pillOn, pillOff;

    Item[] items = MainItems;
    bool open, closing;
    int choice;
    float oldTimeScale = 1f;
    float animStart;
    bool armed;

    public bool IsOpen => open;

    // 「回到選單」：重新載入場景後跳過標題和鏡頭飛入，直接打開選天數
    static bool skipToDayMenu;

    System.Collections.IEnumerator Start()
    {
        if (!skipToDayMenu) yield break;
        skipToDayMenu = false;
        yield return null;   // 等 IntroFlyIn.Start 把鏡頭放到起點之後再跳

        var titleScreen = FindAnyObjectByType<TitleScreen>();
        if (titleScreen != null) titleScreen.gameObject.SetActive(false);

        var intro = FindAnyObjectByType<IntroFlyIn>();
        if (intro == null || intro.path == null || intro.path.Length == 0 || intro.path[intro.path.Length - 1] == null) yield break;
        var end = intro.path[intro.path.Length - 1];
        intro.transform.SetPositionAndRotation(end.position, end.rotation);
        intro.enabled = false;            // 不然在選天數時按 Enter 會重新飛一次
        intro.onArrived.Invoke();         // 跟飛到時一樣：選天數 → 走進吧台 → 開店
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void LoadPrefs()
    {
        InteractionDebugHUD.ShowPromptText = PlayerPrefs.GetInt(KeyPrompts, 1) == 1;
        NextStepGuide.ShowGuide = PlayerPrefs.GetInt(KeyGuide, 1) == 1;
        TutorialPrompts.ShowTutorial = PlayerPrefs.GetInt(KeyTutorial, 1) == 1;
    }

    void Awake()
    {
        font = HeadLockedPanel.ChineseFont();
        Build();
    }

    void OnEnable() => Instance = this;

    void OnDisable()
    {
        if (open) FinishClose();
        if (Instance == this) Instance = null;
        if (button != null && button.Canvas != null) button.Visible = false;
    }

    void OnDestroy()
    {
        dim?.Destroy();
        side?.Destroy();
        if (vrRoot != null) Destroy(vrRoot.gameObject);
        button?.Destroy();
        if (font != null && font.name != "LegacyRuntime") Destroy(font);
    }

    // 玩家能操作的時候才能打開（標題、選天數、結算時不行）
    static bool CanOpen()
    {
        var input = InteractionInput.Instance;
        if (input == null || !input.enabled) return false;
        if (ControlsGuide.Instance != null && ControlsGuide.Instance.BlocksGameplay) return false;
        if (LevelResultMenu.Instance != null && LevelResultMenu.Instance.IsShowing) return false;
        var day = FindAnyObjectByType<DaySelectMenu>();
        return day == null || !day.IsOpen;
    }

    // 右下角的 Esc 提示現在有沒有顯示
    public bool ButtonShowing => button != null && button.Visible;

    // ───────── 輸入 ─────────

    void Update()
    {
        if (!open)
        {
            if (MenuInput.ToggleSettings() && CanOpen()) Open();
            return;
        }
        if (closing) return;
        if (!armed) { armed = true; return; }   // 打開的那一幀不要吃到同一個按鍵

        int move = HudPanel.UseOverlay ? MenuInput.Vertical() : MenuInput.Horizontal() + MenuInput.Vertical();
        if (move != 0) choice = (choice + move + items.Length) % items.Length;
        if (!HudPanel.UseOverlay) GazeSelect();

        // 滑鼠：指到哪一行就選那一行，點下去 = 確定（只有螢幕 UI 才算得準）
        bool click = false;
        var mouse = Mouse.current;
        if (mouse != null && HudPanel.UseOverlay)
        {
            Vector2 p = mouse.position.ReadValue();
            for (int i = 0; i < items.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(rows[i], p, null))
                {
                    if (mouse.delta.ReadValue().sqrMagnitude > 0.5f) choice = i;
                    if (mouse.leftButton.wasPressedThisFrame && choice == i) click = true;
                }
        }

        if (MenuInput.Back())
        {
            if (items == SettingItems) ShowPage(MainItems, 1);
            else StartClose();
            return;
        }

        var kb = Keyboard.current;
        bool confirm = click
                       || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame))
                       || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
        if (confirm) Activate(items[choice]);
    }

    void Activate(Item item)
    {
        switch (item)
        {
            case Item.Resume: StartClose(); return;
            case Item.Settings: ShowPage(SettingItems, 0); return;
            case Item.Back: ShowPage(MainItems, 1); return;
            case Item.Tutorial:
                TutorialPrompts.Replay();
                Save(KeyTutorial, true);
                StartClose();
                return;
            case Item.DayMenu:
                // 重新載入場景，跳過標題和飛入，直接打開選天數
                FinishClose();
                skipToDayMenu = true;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            case Item.Title:
                FinishClose();
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            case Item.Quit:
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                return;
            case Item.Prompts:
                InteractionDebugHUD.ShowPromptText = !InteractionDebugHUD.ShowPromptText;
                Save(KeyPrompts, InteractionDebugHUD.ShowPromptText);
                break;
            case Item.Guide:
                NextStepGuide.ShowGuide = !NextStepGuide.ShowGuide;
                Save(KeyGuide, NextStepGuide.ShowGuide);
                break;
            case Item.TutorialToggle:
                TutorialPrompts.ShowTutorial = !TutorialPrompts.ShowTutorial;
                Save(KeyTutorial, TutorialPrompts.ShowTutorial);
                break;
        }
        RefreshRows();
    }

    static void Save(string key, bool on)
    {
        PlayerPrefs.SetInt(key, on ? 1 : 0);
        PlayerPrefs.Save();
    }

    // ───────── 開關 ─────────

    void Open()
    {
        open = true;
        closing = false;
        armed = false;
        oldTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        HeadLockedPanel.Freeze(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ShowPage(MainItems, 0);
        animStart = Time.unscaledTime;
        dim.Visible = true;
        side.Visible = HudPanel.UseOverlay;
        if (!HudPanel.UseOverlay) AnchorVrCards();
    }

    void StartClose()
    {
        if (closing) return;
        closing = true;
        animStart = Time.unscaledTime;
    }

    void FinishClose()
    {
        open = closing = false;
        Time.timeScale = oldTimeScale <= 0f ? 1f : oldTimeScale;
        HeadLockedPanel.Freeze(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        dim.Visible = side.Visible = false;
        SetVrVisible(false);
    }

    void ShowPage(Item[] page, int select)
    {
        items = page;
        choice = Mathf.Clamp(select, 0, page.Length - 1);
        title.text = page == SettingItems ? "設定" : "選單";
        for (int i = 0; i < MaxRows; i++) rows[i].gameObject.SetActive(i < page.Length);
        RefreshRows();
        rowsStart = Time.unscaledTime;   // 換頁時每一行再滑一次
        if (!HudPanel.UseOverlay) SetVrVisible(true);
    }

    float rowsStart;

    void RefreshRows()
    {
        for (int i = 0; i < items.Length; i++)
        {
            bool? on = items[i] switch
            {
                Item.Prompts => InteractionDebugHUD.ShowPromptText,
                Item.Guide => NextStepGuide.ShowGuide,
                Item.TutorialToggle => TutorialPrompts.ShowTutorial,
                _ => (bool?)null,
            };
            pills[i].gameObject.SetActive(on.HasValue);
            if (on.HasValue)
            {
                pills[i].texture = on.Value ? pillOn : pillOff;
                pillTexts[i].text = on.Value ? "開" : "關";
                pillTexts[i].color = on.Value ? White : Cream;
            }
            labels[i].text = ItemLabel(items[i]);
            if (vrCards[i] != null) vrCards[i].Show(items[i], ItemLabel(items[i]), on, this);
        }
        if (vrTitle != null) vrTitle.text = items == SettingItems ? "設定" : "暫停";
    }

    static string ItemLabel(Item item) => item switch
    {
        Item.Resume => "繼續遊戲",
        Item.Settings => "設定",
        Item.Tutorial => "重看教學",
        Item.DayMenu => "回到選單",
        Item.Title => "回到標題",
        Item.Quit => "離開遊戲",
        Item.Prompts => "準心提示字",
        Item.Guide => "下一步箭頭",
        Item.TutorialToggle => "按鍵教學",
        _ => "返回",
    };

    // ───────── 擺放、動畫 ─────────

    void LateUpdate()
    {
        var cam = Camera.main;

        button.Visible = showMenuButton && !open && cam != null && CanOpen();
        if (button.Visible)
        {
            if (HudPanel.UseOverlay)
                button.Place(cam, new Vector2(1f, 0f), new Vector2(0.008f, 0.012f), new Vector2(0.3f, 0.045f), viewDistance);
            else
                // Cardboard：鏡片邊緣會糊掉、也看不到，往中間收一點；手機 VR 沒有 Esc，只寫 OPTIONS
                button.Place(cam, new Vector2(1f, 0f), new Vector2(0.18f, 0.2f), new Vector2(0.22f, 0.04f), viewDistance);
        }

        if (!open || cam == null) return;

        // 0 → 1：打開；關閉時反過來
        float k = Mathf.Clamp01((Time.unscaledTime - animStart) / slideTime);
        if (closing && k >= 1f) { FinishClose(); return; }
        float shown = closing ? 1f - k : k;
        float ease = 1f - Mathf.Pow(1f - shown, 3f);

        if (HudPanel.UseOverlay)
        {
            // 電腦：右側側欄，從右邊滑進來
            dim.Place(cam, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 3f), viewDistance + 0.01f);
            side.Place(cam, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0.34f, 1f), viewDistance);
            side.Root.anchoredPosition += new Vector2((1f - ease) * PanelW * side.Root.localScale.x, 0f);
            sideGroup.alpha = 1f;
        }
        else
        {
            // VR：變暗的底放在卡片後面，卡片自己排成弧形
            dim.Place(cam, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 3f), vrDistance + 0.3f);
            dim.Root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f * ease);
            UpdateVrCards(ease);
            return;
        }
        dim.Root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.4f * ease);

        // 每一行晚一點點滑進來；選到的那一行底下的米色條滑過去，字變深藍
        float t = Time.unscaledTime - rowsStart;
        for (int i = 0; i < items.Length; i++)
        {
            float rk = closing ? ease : Mathf.Clamp01((t - i * 0.04f) / slideTime);
            float re = 1f - Mathf.Pow(1f - rk, 3f);
            rows[i].anchoredPosition = new Vector2(RowX + (1f - re) * 80f, -(RowTop + i * RowStep));
            labels[i].color = i == choice ? (Color)Blue : (Color)White;
        }

        var hl = highlight.rectTransform;
        hl.anchoredPosition = Vector2.Lerp(hl.anchoredPosition, new Vector2(RowX - 8f, -(RowTop + choice * RowStep)),
                                           1f - Mathf.Exp(-Time.unscaledDeltaTime * 20f));
    }

    // ───────── 建立面板 ─────────

    void Build()
    {
        pillOn = Tex("GameMenu/PillOn");
        pillOff = Tex("GameMenu/PillOff");

        dim = new HudPanel("Game Menu Dim", new Vector2(1000f, 1000f), new Color32(0, 0, 0, 0), 58);
        dim.Root.GetComponent<Image>().raycastTarget = false;

        side = new HudPanel("Game Menu", new Vector2(PanelW, PanelH), new Color32(0, 0, 0, 0), 60);
        var root = side.Root;
        root.GetComponent<Image>().raycastTarget = false;
        sideGroup = root.gameObject.AddComponent<CanvasGroup>();
        sideGroup.blocksRaycasts = false;

        Raw(root, "Panel", Tex("GameMenu/SidePanel"), new Rect(0f, 0f, PanelW, PanelH));
        title = HeadLockedPanel.Label(root, "Title", font, new Rect(RowX + 16f, 140f, 400f, 64f), 44, Cream, TextAnchor.MiddleLeft, true);
        WorldSpacePanel.AddImage(root, "TitleLine", new Rect(RowX + 16f, 210f, 300f, 2f), new Color32(250, 240, 222, 150)).raycastTarget = false;

        highlight = Raw(root, "Highlight", Tex("GameMenu/RowHighlight"), new Rect(RowX - 8f, RowTop, RowW, RowH));
        for (int i = 0; i < MaxRows; i++)
        {
            var row = new GameObject("Row" + i, typeof(RectTransform)).GetComponent<RectTransform>();
            WorldSpacePanel.Place(row, root, new Rect(RowX, RowTop + i * RowStep, RowW, RowH));
            rows[i] = row;
            labels[i] = HeadLockedPanel.Label(row, "Label", font, new Rect(28f, 0f, 300f, RowH), 30, White, TextAnchor.MiddleLeft, true);
            pills[i] = Raw(row, "Pill", pillOff, new Rect(RowW - 150f, 8f, 120f, 48f));
            pillTexts[i] = HeadLockedPanel.Label(pills[i].rectTransform, "Text", font, new Rect(0f, 0f, 120f, 48f), 24, Cream, TextAnchor.MiddleCenter, true);
        }

        HeadLockedPanel.Label(root, "Footer", font, new Rect(RowX + 16f, 980f, 460f, 40f), 20, Soft, TextAnchor.MiddleLeft).text =
            "Enter / × 確定　　Esc / ○ 返回";

        if (!HudPanel.UseOverlay) BuildVrCards();

        // 右下角：Esc / OPTIONS 提示＋齒輪
        button = new HudPanel("Game Menu Button", new Vector2(240f, 48f), new Color32(0, 0, 0, 0), 30);
        button.Root.GetComponent<Image>().raycastTarget = false;
        buttonHint = HeadLockedPanel.Label(button.Root, "Hint", font, new Rect(0f, 8f, 184f, 32f), 20, White, TextAnchor.MiddleRight, true);
        buttonHint.horizontalOverflow = HorizontalWrapMode.Overflow;
        buttonHint.text = HudPanel.UseOverlay ? "Esc / OPTIONS" : "OPTIONS";
        var outline = buttonHint.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.75f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        Raw(button.Root, "Gear", Tex("LevelResult/Gear"), new Rect(192f, 0f, 48f, 48f));
    }

    // ───────── VR：弧形卡片 ─────────
    // 打開時記下玩家位置和面向（只取水平方向），卡片固定在世界裡圍成一段弧，不跟著頭動，比較不暈。
    // 左右（搖桿 / 十字鍵）選，或轉頭看向某張卡片也會選到；× 確定、○ 返回。

    const float CardW = 256f, CardH = 320f;

    sealed class VrCard
    {
        public Canvas canvas;
        public CanvasGroup group;
        public RawImage face, icon, pill;
        public Text label, pillText;
        public Texture2D on, off, pillOn, pillOff;
        public float scale = 1f, lift;

        public void Show(Item item, string text, bool? toggle, SettingsMenu menu)
        {
            label.text = text;
            icon.texture = menu.Tex("GameMenu/VR/Icon" + item);
            pill.gameObject.SetActive(toggle.HasValue);
            if (toggle.HasValue)
            {
                pill.texture = toggle.Value ? pillOn : pillOff;
                pillText.text = toggle.Value ? "開" : "關";
            }
        }
    }

    readonly VrCard[] vrCards = new VrCard[MaxRows];
    Transform vrRoot;
    Canvas vrTitleCanvas;
    Text vrTitle;
    Vector3 vrCenter, vrForward;

    void BuildVrCards()
    {
        vrRoot = new GameObject("Game Menu (VR)").transform;
        var cardOn = Tex("GameMenu/VR/CardOn");
        var cardOff = Tex("GameMenu/VR/CardOff");
        for (int i = 0; i < MaxRows; i++)
        {
            var c = new VrCard { on = cardOn, off = cardOff, pillOn = pillOn, pillOff = pillOff };
            c.canvas = WorldSpacePanel.Create(vrRoot, "Card" + i, new Vector2(CardW, CardH), new Color32(0, 0, 0, 0));
            c.canvas.sortingOrder = 60;
            c.group = c.canvas.gameObject.AddComponent<CanvasGroup>();
            var rt = (RectTransform)c.canvas.transform;
            c.face = Raw(rt, "Face", cardOff, new Rect(0f, 0f, CardW, CardH));
            c.icon = Raw(rt, "Icon", null, new Rect(80f, 62f, 96f, 96f));
            c.label = HeadLockedPanel.Label(rt, "Label", font, new Rect(10f, 178f, CardW - 20f, 50f), 32, Cream, TextAnchor.MiddleCenter, true);
            c.pill = Raw(rt, "Pill", pillOff, new Rect(78f, 236f, 100f, 40f));
            c.pillText = HeadLockedPanel.Label(c.pill.rectTransform, "Text", font, new Rect(0f, 0f, 100f, 40f), 22, Cream, TextAnchor.MiddleCenter, true);
            vrCards[i] = c;
        }

        vrTitleCanvas = WorldSpacePanel.Create(vrRoot, "Title", new Vector2(700f, 160f), new Color32(0, 0, 0, 0));
        var trt = (RectTransform)vrTitleCanvas.transform;
        vrTitle = HeadLockedPanel.Label(trt, "Title", font, new Rect(0f, 0f, 700f, 96f), 64, Cream, TextAnchor.MiddleCenter, true);
        var shadow = vrTitle.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(2f, -3f);
        HeadLockedPanel.Label(trt, "Hint", font, new Rect(0f, 104f, 700f, 44f), 26, Soft, TextAnchor.MiddleCenter).text =
            "← → 或轉頭選擇　× 確定　○ 返回";
    }

    void SetVrVisible(bool on)
    {
        if (vrRoot == null) return;
        for (int i = 0; i < MaxRows; i++)
            vrCards[i].canvas.enabled = on && i < items.Length;
        vrTitleCanvas.enabled = on;
    }

    void AnchorVrCards()
    {
        var cam = Camera.main;
        if (cam == null || vrRoot == null) return;
        Vector3 f = cam.transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.001f) f = Vector3.forward;
        vrForward = f.normalized;
        vrCenter = cam.transform.position;
        for (int i = 0; i < MaxRows; i++) { vrCards[i].scale = 1f; vrCards[i].lift = 0f; }
    }

    // 第 i 張卡片的方向（以玩家為中心，左右排開）
    Vector3 VrDirection(int i)
    {
        float angle = (i - (items.Length - 1) * 0.5f) * vrSpacingDegrees;
        return Quaternion.AngleAxis(angle, Vector3.up) * vrForward;
    }

    // 轉頭看向某張卡片 = 選它（頭要真的有在轉，不然搖桿選的會被蓋掉）
    Quaternion lastHead;
    void GazeSelect()
    {
        var cam = Camera.main;
        if (cam == null) return;
        bool turned = Quaternion.Angle(cam.transform.rotation, lastHead) > 0.5f;
        lastHead = cam.transform.rotation;
        if (!turned) return;
        Vector3 f = cam.transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.001f) return;
        for (int i = 0; i < items.Length; i++)
            if (Vector3.Angle(f, VrDirection(i)) < vrSpacingDegrees * 0.45f) { choice = i; return; }
    }

    void UpdateVrCards(float ease)
    {
        if (vrRoot == null) return;
        float t = Time.unscaledTime - rowsStart;
        float smooth = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f);
        float baseScale = vrCardWidth / CardW;
        Vector3 eye = vrCenter + Vector3.down * 0.12f;

        for (int i = 0; i < items.Length; i++)
        {
            var c = vrCards[i];
            bool sel = i == choice;

            // 一張一張從下面升上來、淡入；關閉時一起淡出
            float k = closing ? ease : Mathf.Clamp01((t - i * 0.05f) / slideTime);
            float e = 1f - Mathf.Pow(1f - k, 3f);
            c.group.alpha = closing ? ease : e;

            c.scale = Mathf.Lerp(c.scale, sel ? 1.12f : 1f, smooth);
            c.lift = Mathf.Lerp(c.lift, sel ? 1f : 0f, smooth);

            Vector3 dir = VrDirection(i);
            float r = vrDistance - c.lift * 0.08f;                  // 選到的往前靠一點
            Vector3 pos = eye + dir * r + Vector3.up * (c.lift * 0.02f - (1f - e) * 0.15f);
            var tr = c.canvas.transform;
            tr.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
            tr.localScale = Vector3.one * baseScale * c.scale;
            c.canvas.worldCamera = Camera.main;

            c.face.texture = sel ? c.on : c.off;
            c.icon.color = sel ? (Color)Blue : (Color)Cream;
            c.label.color = sel ? (Color)Blue : (Color)Cream;
            c.pillText.color = sel && c.pill.texture == pillOff ? (Color)Cream : (Color)White;
        }

        // 標題浮在卡片上方
        var title = vrTitleCanvas.transform;
        title.SetPositionAndRotation(eye + vrForward * (vrDistance + 0.05f) + Vector3.up * 0.3f,
                                     Quaternion.LookRotation(vrForward, Vector3.up));
        title.localScale = Vector3.one * (0.5f / 700f);
        vrTitle.color = new Color(1f, 0.94f, 0.87f, closing ? ease : Mathf.Clamp01(t / slideTime));
    }

    Texture2D Tex(string path)
    {
        var t = Resources.Load<Texture2D>(path);
        if (t == null) Debug.LogWarning("遊戲選單：找不到圖 Resources/" + path, this);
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
