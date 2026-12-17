using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

// 選天數選單（第一天／第二天／第三天）
// 鏡頭飛到監視器視角 → 畫面停住、跳出選單 → 選好一天按 Enter → 選單收起來，玩家才掉下來
//
// 不用自己拼：上方選單按「Sushi Master → 建立選天數選單」就會整個做好，
// 之後點 DayMenuUI，在 Inspector 的 Days 改每天的名字、人數、時間、星星、有沒有解鎖。
// 進度會自動存：營業結束拿到 1 顆星以上 = 過關，記下星星、打開下一天。
// 想重來：點 DayMenuUI，Inspector 裡 DaySelectMenu 右上角 ⋮ → 清除進度。
public class DaySelectMenu : MonoBehaviour
{
    [Serializable]
    public class DayInfo
    {
        public string dayLabel = "DAY 1";
        public string title = "Opening Day";
        [TextArea(2, 3)] public string description = "A slow morning.\nLearn the counter.";
        public int customers = 6;
        [Tooltip("營業幾分鐘（可以打 4.5 = 4:30）")]
        public float minutes = 4f;
        [Tooltip("這天有沒有倒茶")]
        public bool hasTea;
        [Tooltip("沒打勾 = 鎖住，不能選")]
        public bool unlocked = true;
        [Tooltip("打勾 = 已經過關（蓋 CLEARED 章、按鈕變 REPLAY）")]
        public bool cleared;
        [Range(0, 3)] public int stars;
        public Sprite picture;
    }

    [Serializable]
    public class CardParts
    {
        public RectTransform root;
        public CanvasGroup group;
        public GameObject glow;
        public TMP_Text dayLabel, title, description;
        public Image picture;
        public GameObject lockIcon, stamp;
        public RectTransform peopleChip, timeChip, teaChip;
        public TMP_Text customers, time;
        public GameObject starsRow;
        public Image[] stars;
        public TMP_Text lockMessage;
        public Image button;
        public TMP_Text buttonLabel;
    }

    [Header("每一天的資料（直接改這裡）")]
    public DayInfo[] days;

    [Header("跟開場接在一起（空白會自己找）")]
    public IntroFlyIn intro;
    [Tooltip("選單出來時藏起來的標題（空白會找叫 TitleScreen 的物件）")]
    public GameObject title;
    [Tooltip("選好後把人數、時間填進 GameManager／CustomerManager（還有舊的 LevelManager）")]
    public bool applyToLevel = true;

    [Header("進度")]
    [Tooltip("營業結束時自動記錄過關、星星、解鎖下一天（關掉遊戲也會記得）")]
    public bool saveProgress = true;
    [Tooltip("拿到幾顆星以上才算過關")]
    [Range(0, 3)] public int starsToClear = 1;
    [Tooltip("空白會自己找")]
    public GameManager gameManager;

    [Header("動畫")]
    public float selectedScale = 1.1f;
    public float sideScale = 0.86f;
    [Range(0f, 1f)] public float sideAlpha = 0.85f;
    public float fadeTime = 0.4f;

    [Header("圖片和零件（建立時自動接好，不用動）")]
    public Sprite starOn;
    public Sprite starOff;
    public Sprite buttonPlay;
    public Sprite buttonReplay;
    public CanvasGroup group;
    public CardParts[] cards;

    // 其他腳本可以讀：選了第幾天（0 = 第一天）
    public static int SelectedDay = -1;
    public static DayInfo SelectedInfo;

    public bool IsOpen { get; private set; }

    Canvas canvas;
    int index;
    bool opened;

    void Awake()
    {
        canvas = GetComponent<Canvas>();
        if (group == null) group = GetComponent<CanvasGroup>();
        if (intro == null) intro = FindFirstObjectByType<IntroFlyIn>();
        if (title == null) title = GameObject.Find("TitleScreen");
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (saveProgress) LoadProgress();
        SetVisible(false);
        if (group != null) group.alpha = 0f;
    }

    void OnEnable()
    {
        if (intro != null) intro.onArrived.AddListener(OnArrived);
        if (gameManager != null) gameManager.OnLevelEnd += OnLevelEnd;
    }

    void OnDisable()
    {
        if (intro != null) intro.onArrived.RemoveListener(OnArrived);
        if (gameManager != null) gameManager.OnLevelEnd -= OnLevelEnd;
    }

    // 營業結束：看星星決定有沒有過關，過關就打開下一天
    void OnLevelEnd()
    {
        if (!saveProgress || SelectedDay < 0 || SelectedDay >= days.Length) return;
        int got = CurrentStars();

        var d = days[SelectedDay];
        if (got >= starsToClear)
        {
            d.cleared = true;
            d.stars = Mathf.Max(d.stars, got);
            if (SelectedDay + 1 < days.Length) days[SelectedDay + 1].unlocked = true;
        }
        SaveProgress();
        Debug.Log($"{d.title}：{got} 顆星，" + (got >= starsToClear ? "過關！" : "沒過關，再試一次"));
    }

    const string Key = "DayMenu_";

    void LoadProgress()
    {
        for (int i = 0; i < days.Length; i++)
        {
            var d = days[i];
            if (!PlayerPrefs.HasKey(Key + i + "_saved")) continue;
            d.unlocked = PlayerPrefs.GetInt(Key + i + "_unlocked") == 1;
            d.cleared = PlayerPrefs.GetInt(Key + i + "_cleared") == 1;
            d.stars = PlayerPrefs.GetInt(Key + i + "_stars");
        }
    }

    void SaveProgress()
    {
        for (int i = 0; i < days.Length; i++)
        {
            var d = days[i];
            PlayerPrefs.SetInt(Key + i + "_saved", 1);
            PlayerPrefs.SetInt(Key + i + "_unlocked", d.unlocked ? 1 : 0);
            PlayerPrefs.SetInt(Key + i + "_cleared", d.cleared ? 1 : 0);
            PlayerPrefs.SetInt(Key + i + "_stars", d.stars);
        }
        PlayerPrefs.Save();
    }

    [ContextMenu("清除進度")]
    void ClearProgress()
    {
        for (int i = 0; i < 10; i++)
            foreach (var k in new[] { "_saved", "_unlocked", "_cleared", "_stars" })
                PlayerPrefs.DeleteKey(Key + i + k);
        PlayerPrefs.Save();
        Debug.Log("選天數選單：進度清掉了，下次 Play 會回到 Inspector 裡設定的樣子");
    }

    void OnArrived()
    {
        if (opened) return;
        opened = true;
        StartCoroutine(Run());
    }

    // 也可以從別的腳本呼叫：yield return menu.Run();
    public IEnumerator Run()
    {
        IsOpen = true;

        // 監視器畫面停住：時間暫停（玩家不會往下掉），輸入關掉（不能轉頭）
        float oldTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        Freeze(true);
        if (title != null) title.SetActive(false);

        index = FirstPlayable();
        Refresh();
        SetVisible(true);
        yield return Fade(0f, 1f);
        yield return null;   // 不要吃到同一幀的 Enter

        while (true)
        {
            int move = ReadMove();
            if (move != 0)
            {
                index = Mathf.Clamp(index + move, 0, days.Length - 1);
                Refresh();
            }
            if (ConfirmPressed() && days[index].unlocked) break;
            yield return null;
        }

        SelectedDay = index;
        SelectedInfo = days[index];
        ApplyToLevel(days[index]);

        yield return Fade(1f, 0f);
        SetVisible(false);

        Time.timeScale = oldTimeScale <= 0f ? 1f : oldTimeScale;
        Freeze(false);
        IsOpen = false;
    }

    void Update()
    {
        if (cards == null) return;
        float k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        for (int i = 0; i < cards.Length; i++)
        {
            var c = cards[i];
            if (c == null || c.root == null) continue;
            bool sel = i == index;
            float s = Mathf.Lerp(c.root.localScale.x, sel ? selectedScale : sideScale, k);
            c.root.localScale = new Vector3(s, s, 1f);
            if (c.group != null) c.group.alpha = Mathf.Lerp(c.group.alpha, sel ? 1f : sideAlpha, k);
        }
    }

    void Refresh()
    {
        for (int i = 0; i < cards.Length && i < days.Length; i++)
            ShowCard(cards[i], days[i], i);
        for (int i = days.Length; i < cards.Length; i++)
            if (cards[i].root != null) cards[i].root.gameObject.SetActive(false);
        if (index < cards.Length && cards[index].root != null)
            cards[index].root.SetAsLastSibling();   // 選中的那張疊在最上面
    }

    void ShowCard(CardParts c, DayInfo d, int i)
    {
        c.root.gameObject.SetActive(true);
        bool locked = !d.unlocked;

        c.glow.SetActive(i == index);
        c.dayLabel.text = d.dayLabel;
        c.title.text = d.title;
        c.description.text = d.description;

        c.picture.sprite = d.picture;
        c.picture.enabled = d.picture != null;
        c.picture.color = locked ? new Color(0.3f, 0.3f, 0.3f, 1f) : Color.white;
        c.lockIcon.SetActive(locked);
        c.stamp.SetActive(d.cleared && !locked);

        c.customers.text = locked ? "?" : d.customers.ToString();
        int m = Mathf.FloorToInt(d.minutes);
        int sec = Mathf.RoundToInt((d.minutes - m) * 60f);
        if (sec == 60) { m++; sec = 0; }
        c.time.text = locked ? "?:??" : m + ":" + sec.ToString("00");

        // 小標排一排：有茶就三個，沒茶兩個
        bool tea = d.hasTea && !locked;
        c.teaChip.gameObject.SetActive(tea);
        if (tea)
        {
            Place(c.peopleChip, -135f, 126f);
            Place(c.timeChip, 0f, 126f);
            Place(c.teaChip, 135f, 126f);
        }
        else
        {
            Place(c.peopleChip, -75f, 140f);
            Place(c.timeChip, 75f, 140f);
        }

        c.starsRow.SetActive(!locked);
        for (int s = 0; s < c.stars.Length; s++)
            c.stars[s].sprite = s < d.stars ? starOn : starOff;

        c.lockMessage.gameObject.SetActive(locked);
        if (locked)
            c.lockMessage.text = i > 0 ? "Clear " + days[i - 1].title + " first" : "Locked";

        c.button.sprite = d.cleared || locked ? buttonReplay : buttonPlay;
        c.button.color = locked ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
        c.buttonLabel.text = locked ? "LOCKED" : d.cleared ? "REPLAY" : "START";
    }

    static void Place(RectTransform rt, float x, float width)
    {
        rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
    }

    int FirstPlayable()
    {
        for (int i = 0; i < days.Length; i++)
            if (days[i].unlocked && !days[i].cleared) return i;
        return 0;
    }

    // 星星從哪裡來：有在跑的 ScoreManager（主場景的新系統）就用它，不然用舊的 LevelManager，都沒有 = 0
    int CurrentStars()
    {
        var score = FindFirstObjectByType<ScoreManager>();
        if (score != null && score.isActiveAndEnabled) return score.Stars;
        var level = FindFirstObjectByType<LevelManager>();
        if (level != null && level.isActiveAndEnabled) return level.Stars();
        return 0;
    }

    // ── 給結算畫面（LevelResultMenu）用：下一關 / 重新開始 ──
    public int DayCount => days != null ? days.Length : 0;

    public bool IsUnlocked(int day) => days != null && day >= 0 && day < days.Length && days[day].unlocked;

    // 選定某一天並把人數、時間填進關卡（不會開店，開店由呼叫的人決定）
    public void SelectDay(int day)
    {
        if (days == null || day < 0 || day >= days.Length) return;
        SelectedDay = day;
        SelectedInfo = days[day];
        ApplyToLevel(days[day]);
    }

    void ApplyToLevel(DayInfo d)
    {
        if (!applyToLevel || d == null) return;

        // 新系統：營業時間在 GameManager，客人數在 CustomerManager
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager != null) gameManager.DurationSeconds = d.minutes * 60f;
        var customers = FindFirstObjectByType<CustomerManager>();
        if (customers != null)
        {
            customers.CustomersPerRound = d.customers;
            customers.SelectedDayIndex = SelectedDay;
        }

        // 舊系統（有的話照樣填）
        var level = FindFirstObjectByType<LevelManager>();
        if (level != null)
        {
            level.totalCustomers = d.customers;
            level.timeLimit = d.minutes * 60f;
        }
    }

    void SetVisible(bool on)
    {
        if (canvas != null) canvas.enabled = on;
        if (group != null) group.blocksRaycasts = on;
    }

    IEnumerator Fade(float from, float to)
    {
        if (group == null) yield break;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, t / fadeTime);
            yield return null;
        }
        group.alpha = to;
    }

    static void Freeze(bool on)
    {
        var input = InteractionInput.Instance;
        if (input != null) input.enabled = !on;
    }

    static int ReadMove()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) return -1;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) return 1;
        }
        var pad = Gamepad.current;
        if (pad != null)
        {
            if (pad.dpad.left.wasPressedThisFrame) return -1;
            if (pad.dpad.right.wasPressedThisFrame) return 1;
        }
        return 0;
    }

    static bool ConfirmPressed()
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            return true;
        var pad = Gamepad.current;
        return pad != null && pad.buttonSouth.wasPressedThisFrame;
    }
}

#if UNITY_EDITOR
// 一鍵建立：上方選單 Sushi Master → 建立選天數選單
public static class DaySelectMenuBuilder
{
    const string SpriteFolder = "Assets/DayMenu/";
    const string PrefabPath = "Assets/Prefabs/UI/DayMenuUI.prefab";

    static readonly Color Brown = Hex("4A2E17");
    static readonly Color SubBrown = Hex("7A5A3A");
    static readonly Color Cream = Hex("FFF3DC");

    static TMP_FontAsset font;

    [MenuItem("Sushi Master/建立選天數選單")]
    static void Build()
    {
        if (Spr("Card") == null)
        {
            EditorUtility.DisplayDialog("找不到圖片", "Assets/DayMenu 裡沒有 Card 圖。請先把 DayMenu 資料夾放進 Assets。", "好");
            return;
        }
        font = FindFont();

        // 舊的（包含手動做到一半的）先刪掉，可以 Ctrl+Z 復原
        var scene = EditorSceneManager.GetActiveScene();
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "DayMenuUI") Undo.DestroyObjectImmediate(go);

        // 畫布
        var root = new GameObject("DayMenuUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                                  typeof(GraphicRaycaster), typeof(CanvasGroup));
        Undo.RegisterCreatedObjectUndo(root, "建立選天數選單");
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var rootT = root.transform;

        // 變暗
        var dim = Img(rootT, "Dim", null, Vector2.zero, Vector2.zero);
        var dimRt = (RectTransform)dim.transform;
        dimRt.anchorMin = Vector2.zero; dimRt.anchorMax = Vector2.one; dimRt.sizeDelta = Vector2.zero;
        dim.color = new Color(0.08f, 0.05f, 0.03f, 0.6f);

        // 標題木牌
        var plank = Img(rootT, "Header", "Plank", new Vector2(0, 430), new Vector2(660, 150));
        Txt(plank.transform, "HeaderText", "SELECT A DAY", 60, Cream, Vector2.zero, new Vector2(600, 100));
        Txt(rootT, "Subtitle", "The shop is ready. Which day will you run?", 28, Cream,
            new Vector2(0, 335), new Vector2(1000, 44));

        // 卡片
        var cardsParent = new GameObject("Cards", typeof(RectTransform));
        cardsParent.transform.SetParent(rootT, false);
        ((RectTransform)cardsParent.transform).anchoredPosition = new Vector2(0, -60);

        var menu = root.AddComponent<DaySelectMenu>();
        menu.group = root.GetComponent<CanvasGroup>();
        menu.starOn = Spr("StarOn");
        menu.starOff = Spr("StarOff");
        menu.buttonPlay = Spr("ButtonGreen");
        menu.buttonReplay = Spr("ButtonBrown");
        menu.days = new[]
        {
            Day("DAY 1", "Opening Day", "A slow morning.\nLearn the counter.", 6, 4f, false, true, false, 0, "Art_Day1"),
            Day("DAY 2", "Lunch Rush", "Office workers want\nsushi, fast.", 10, 6f, true, false, false, 0, "Art_Day2"),
            Day("DAY 3", "Busy Night", "The whole street\nis coming to eat.", 14, 8f, true, false, false, 0, "Art_Day3"),
        };
        float[] xs = { -520f, 0f, 520f };
        menu.cards = new DaySelectMenu.CardParts[3];
        for (int i = 0; i < 3; i++)
            menu.cards[i] = BuildCard(cardsParent.transform, "Card" + (i + 1), new Vector2(xs[i], 0));

        // 左右箭頭
        Img(rootT, "ArrowLeft", "Arrow", new Vector2(-820, -60), new Vector2(60, 80))
            .rectTransform.localEulerAngles = new Vector3(0, 0, 180);
        Img(rootT, "ArrowRight", "Arrow", new Vector2(820, -60), new Vector2(60, 80));

        // 下方提示
        var hint = Img(rootT, "HintBar", "HintBar", new Vector2(0, -475), new Vector2(640, 72));
        Txt(hint.transform, "HintText", "<  >   Choose          Enter   Open the shop", 26, Color.white,
            Vector2.zero, new Vector2(600, 60));

        // 存成 Prefab
        EnsureFolder("Assets/Prefabs");
        EnsureFolder("Assets/Prefabs/UI");
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.UserAction);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log("選天數選單建立好了：場景裡的 DayMenuUI，Prefab 在 " + PrefabPath + "。記得 Ctrl+S 存場景。");
    }

    static DaySelectMenu.CardParts BuildCard(Transform parent, string name, Vector2 pos)
    {
        var c = new DaySelectMenu.CardParts();
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(parent, false);
        c.root = (RectTransform)go.transform;
        c.root.anchoredPosition = pos;
        c.root.sizeDelta = new Vector2(420, 600);
        c.group = go.GetComponent<CanvasGroup>();
        var t = go.transform;

        c.glow = Img(t, "Glow", "CardGlow", Vector2.zero, new Vector2(440, 620)).gameObject;
        Img(t, "Background", "Card", Vector2.zero, new Vector2(420, 600));

        var tab = Img(t, "Tab", "Tab", new Vector2(0, 300), new Vector2(220, 70));
        c.dayLabel = Txt(tab.transform, "DayLabel", "DAY 1", 30, Cream, Vector2.zero, new Vector2(200, 60));

        c.title = Txt(t, "Title", "Opening Day", 40, Brown, new Vector2(0, 225), new Vector2(380, 56));
        c.description = Txt(t, "Desc", "", 20, SubBrown, new Vector2(0, 172), new Vector2(360, 56));

        Img(t, "ArtFrame", "ArtFrame", new Vector2(0, 30), new Vector2(344, 224));
        c.picture = Img(t, "Art", null, new Vector2(0, 30), new Vector2(260, 160));
        c.picture.preserveAspect = true;
        c.lockIcon = Img(t, "Lock", "Lock", new Vector2(0, 30), new Vector2(80, 96)).gameObject;
        var stamp = Img(t, "Stamp", "StampCleared", new Vector2(95, 105), new Vector2(170, 76));
        stamp.rectTransform.localEulerAngles = new Vector3(0, 0, -12);
        c.stamp = stamp.gameObject;

        c.peopleChip = Chip(t, "PeopleChip", "IconPeople", -75f, out c.customers);
        c.timeChip = Chip(t, "TimeChip", "IconClock", 75f, out c.time);
        c.teaChip = Chip(t, "TeaChip", "IconTea", 135f, out var teaText);
        teaText.text = "Tea";

        var row = new GameObject("Stars", typeof(RectTransform));
        row.transform.SetParent(t, false);
        ((RectTransform)row.transform).anchoredPosition = new Vector2(0, -185);
        c.starsRow = row;
        c.stars = new Image[3];
        for (int s = 0; s < 3; s++)
            c.stars[s] = Img(row.transform, "Star" + (s + 1), "StarOff", new Vector2((s - 1) * 54f, 0), new Vector2(44, 44));

        c.lockMessage = Txt(t, "LockMessage", "", 22, SubBrown, new Vector2(0, -185), new Vector2(360, 44));

        c.button = Img(t, "Button", "ButtonGreen", new Vector2(0, -250), new Vector2(240, 80));
        c.buttonLabel = Txt(c.button.transform, "Label", "START", 32, Cream, new Vector2(0, 3), new Vector2(220, 70));
        return c;
    }

    static RectTransform Chip(Transform parent, string name, string icon, float x, out TMP_Text label)
    {
        var chip = Img(parent, name, "Chip", new Vector2(x, -125), new Vector2(140, 52));
        var ic = Img(chip.transform, "Icon", icon, Vector2.zero, new Vector2(30, 30));
        ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0, 0.5f);
        ic.rectTransform.anchoredPosition = new Vector2(28, 0);
        label = Txt(chip.transform, "Value", "", 24, Brown, Vector2.zero, Vector2.zero);
        var rt = label.rectTransform;
        rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 1);
        rt.offsetMin = new Vector2(46, 0); rt.offsetMax = new Vector2(-8, 0);
        return chip.rectTransform;
    }

    static DaySelectMenu.DayInfo Day(string label, string title, string desc, int customers, float minutes,
                                     bool tea, bool unlocked, bool cleared, int stars, string art)
    {
        return new DaySelectMenu.DayInfo
        {
            dayLabel = label, title = title, description = desc, customers = customers, minutes = minutes,
            hasTea = tea, unlocked = unlocked, cleared = cleared, stars = stars, picture = Spr(art)
        };
    }

    static Image Img(Transform parent, string name, string sprite, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.raycastTarget = false;
        if (sprite != null) img.sprite = Spr(sprite);
        return img;
    }

    static TextMeshProUGUI Txt(Transform parent, string name, string text, float size, Color color, Vector2 pos, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    static Sprite Spr(string name)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(SpriteFolder + name + ".png"))
            if (o is Sprite s) return s;
        return null;
    }

    // 選單用的字型：Fredoka SemiBold（跟標題畫面 Press Enter to Start 同一種圓圓的字）
    const string FontTtf = "Assets/Fonts/Fredoka/Fredoka-SemiBold.ttf";
    const string FontName = "Fredoka-SemiBold SDF";

    static TMP_FontAsset FindFont()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
        {
            var f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (f != null && f.name == FontName) return f;
        }
        return CreateFont();
    }

    // 專案裡還沒有這個字的 TMP 字型檔，就自己做一個（放在 ttf 旁邊）
    static TMP_FontAsset CreateFont()
    {
        var ttf = AssetDatabase.LoadAssetAtPath<Font>(FontTtf);
        if (ttf == null)
        {
            EditorUtility.DisplayDialog("找不到字型", "請先把 Fredoka 資料夾放進 Assets/Fonts（要有 " + FontTtf + "）。這次先用預設字型。", "好");
            return null;
        }
        var fa = TMP_FontAsset.CreateFontAsset(ttf);
        if (fa == null) { Debug.LogWarning("字型檔做不出來，先用預設字型。"); return null; }

        string path = FontTtf.Replace(".ttf", " SDF.asset");
        fa.name = FontName;
        AssetDatabase.CreateAsset(fa, path);
        if (fa.material != null)
        {
            fa.material.name = FontName + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
        }
        if (fa.atlasTextures != null)
            foreach (var tex in fa.atlasTextures)
                if (tex != null)
                {
                    tex.name = FontName + " Atlas";
                    AssetDatabase.AddObjectToAsset(tex, fa);
                }
        AssetDatabase.SaveAssets();
        Debug.Log("做好字型檔：" + path);
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        return c;
    }
}
#endif
