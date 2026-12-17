using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// 切魚正式 UI（日式風格、繁體中文）。
// 只「讀」FishCuttingController 的狀態，不改任何切割邏輯。
// FishCuttingController.Awake 會自動補上這個元件；
// 要讓正式 Build 帶到字型，請在場景裡掛好（選單：Sushi Master/切魚 UI/掛到目前場景）。
[DisallowMultipleComponent]
public class FishCuttingUI : MonoBehaviour
{
    public enum DisplayMode
    {
        ScreenOverlay,
        WorldSpace
    }

    [Header("顯示方式")]
    public DisplayMode displayMode = DisplayMode.ScreenOverlay;

    [Tooltip("Screen Overlay：面板右上角距離螢幕邊緣（參考解析度 1920×1080）")]
    public Vector2 screenMargin = new Vector2(36f, 36f);

    [Tooltip("Screen Overlay：面板放大倍率（1 = 原始大小）")]
    [Range(0.6f, 2f)]
    public float screenScale = 1.3f;

    [Tooltip("Screen Overlay：面板放在螢幕右側中間，讓出右上角的營業倒數（試玩時面板擋到時間）。取消勾選 = 回到右上角")]
    public bool belowTopHud = true;

    [Tooltip("只有玩家走到砧板旁邊（正在切魚）才顯示面板")]
    public bool onlyNearBoard = true;

    [Tooltip("離砧板多近才算在切魚（公尺，水平距離）")]
    public float nearBoardDistance = 1.3f;

    public int sortingOrder = 20;

    [Tooltip("World Space：面板跟著這個物件（空的話跟著切魚系統）")]
    public Transform worldAnchor;

    public Vector3 worldOffset = new Vector3(0f, 0.45f, 0f);

    [Tooltip("World Space：1 個 UI 單位等於幾公尺")]
    public float worldScale = 0.0006f;

    public bool worldFaceCamera = true;

    [Header("字型（Noto Sans TC）")]
    [Tooltip("已做好的 TMP SDF 字型（可留空，留空就用下面的 TTF 在執行時建立 Dynamic 字型）")]
    public TMP_FontAsset fontAssetOverride;

    public Font regularFont;
    public Font boldFont;

    [Tooltip("TMP Mobile SDF Shader；掛在場景裡讓 Build 一定會帶到")]
    public Shader sdfShader;

    const string RegularFontPath =
        "Assets/Fonts/Noto_Sans_TC,Pixelify_Sans/Noto_Sans_TC/static/NotoSansTC-Medium.ttf";

    const string BoldFontPath =
        "Assets/Fonts/Noto_Sans_TC,Pixelify_Sans/Noto_Sans_TC/static/NotoSansTC-Bold.ttf";

    const string SdfShaderName = "TextMeshPro/Mobile/Distance Field";

    // ───────── 色票 ─────────
    static readonly Color Cream = Hex("#F7EFDE");
    static readonly Color Ink = Hex("#4D3B2B");
    static readonly Color Gold = Hex("#BEA277");
    static readonly Color Matcha = Hex("#76895C");
    static readonly Color Pending = Hex("#DFD4BE");
    static readonly Color Vermilion = Hex("#A44B3B");
    static readonly Color InkSoft = new Color(Ink.r, Ink.g, Ink.b, 0.72f);

    // ───────── 食材資料 ─────────
    class IngredientInfo
    {
        public string id;
        public string name;
        public Color theme;
        public Sprite icon;
    }

    static readonly string[] IngredientIds =
        { "tamago", "salmon", "tuna", "unagi", "ika" };

    static readonly string[] IngredientNames =
        { "玉子", "鮭魚", "鮪魚", "鰻魚", "花枝" };

    static readonly string[] IngredientThemes =
        { "#D8AC49", "#DB8B6D", "#A74950", "#895738", "#A7AAA8" };

    // ───────── 文字 ─────────
    const string TextCaption = "食材準備";
    const string TextProgress = "切割進度";
    const string TextMove = "移動刀具";
    const string TextCut = "下刀";
    const string TextFallbackName = "食材";
    const string TextSliceSuffix = "切片";

    const string MainStart = "請對準黃色切割線";
    const string SubStart = "對準後按下 R2";
    const string MainGood = "漂亮的一刀！";
    const string SubGood = "請對準下一條黃色切割線";
    const string SubPlacing = "正在將魚片放上食材盤";
    const string MainMiss = "再對準一點！";
    const string SubMiss = "對準黃色切割線後重試";
    const string MainTray = "請先清理食材盤";
    const string SubTray = "清出足夠空間後繼續";
    const string MainDone = "食材準備完成！";
    const string SubDone = "請至食材盤拿取魚片";

    enum Phase
    {
        Hidden,
        Start,
        Success,
        Miss,
        TrayFull,
        Done
    }

    struct Snapshot
    {
        public Phase phase;
        public string id;
        public int cuts;
        public int required;

        public bool SameAs(Snapshot o)
        {
            return phase == o.phase &&
                   id == o.id &&
                   cuts == o.cuts &&
                   required == o.required;
        }
    }

    // ───────── 版面（單位：參考解析度像素） ─────────
    const float PanelWidth = 440f;
    const float PanelHeight = 318f;
    const float Pad = 24f;

    FishCuttingController cutting;

    GameObject root;
    Canvas canvas;
    RectTransform panel;

    Image accentBar;
    Image iconBadge;
    Image iconRing;
    Image iconImage;
    TextMeshProUGUI titleText;
    TextMeshProUGUI countText;
    TextMeshProUGUI mainText;
    TextMeshProUGUI subText;
    RectTransform segmentRow;
    CanvasGroup messageGroup;
    RectTransform messageRect;

    readonly List<Image> segments = new List<Image>();

    readonly List<Object> ownedObjects = new List<Object>();
    readonly List<TMP_FontAsset> ownedFonts = new List<TMP_FontAsset>();

    Dictionary<string, IngredientInfo> ingredients;
    IngredientInfo fallbackInfo;

    Sprite roundSprite;
    Sprite circleSprite;
    Sprite ringSprite;
    Sprite dpadSprite;

    TMP_FontAsset regularAsset;
    TMP_FontAsset boldAsset;

    Snapshot shown;
    bool hasShown;
    bool built;

    float popTimer = -1f;
    const float PopDuration = 0.35f;

    // ─────────────────────────────────────────

    void Reset()
    {
        AutoAssignEditorReferences();
    }

    void OnValidate()
    {
        AutoAssignEditorReferences();
    }

    void AutoAssignEditorReferences()
    {
#if UNITY_EDITOR
        if (regularFont == null)
            regularFont = UnityEditor.AssetDatabase
                .LoadAssetAtPath<Font>(RegularFontPath);

        if (boldFont == null)
            boldFont = UnityEditor.AssetDatabase
                .LoadAssetAtPath<Font>(BoldFontPath);

        if (sdfShader == null)
            sdfShader = Shader.Find(SdfShaderName);
#endif
    }

    void Awake()
    {
        cutting = GetComponent<FishCuttingController>();

        // 執行時才 AddComponent 的情況（編輯器內）也要找得到字型
        AutoAssignEditorReferences();
    }

    void OnEnable()
    {
        hasShown = false;

        if (built)
            Refresh();
    }

    void Start()
    {
        Build();
        Refresh();
    }

    void OnDisable()
    {
        // 料理站停用：立即隱藏
        if (root != null)
            root.SetActive(false);

        popTimer = -1f;
    }

    void Update()
    {
        if (!built) return;

        Refresh();
        AnimatePop();
    }

    void LateUpdate()
    {
        if (!built ||
            displayMode != DisplayMode.WorldSpace ||
            root == null ||
            !root.activeSelf)
        {
            return;
        }

        Transform anchor =
            worldAnchor != null ? worldAnchor : transform;

        root.transform.position =
            anchor.position + worldOffset;

        if (worldFaceCamera && Camera.main != null)
        {
            Vector3 toCamera =
                root.transform.position -
                Camera.main.transform.position;

            if (toCamera.sqrMagnitude > 0.0001f)
                root.transform.rotation =
                    Quaternion.LookRotation(toCamera, Vector3.up);
        }
    }

    void OnDestroy()
    {
        if (root != null)
            Destroy(root);

        foreach (TMP_FontAsset asset in ownedFonts)
        {
            if (asset == null) continue;

            if (asset.atlasTextures != null)
            {
                foreach (Texture2D tex in asset.atlasTextures)
                {
                    if (tex != null) Destroy(tex);
                }
            }

            if (asset.material != null)
                Destroy(asset.material);

            Destroy(asset);
        }

        ownedFonts.Clear();

        foreach (Object obj in ownedObjects)
        {
            if (obj != null) Destroy(obj);
        }

        ownedObjects.Clear();
    }

    // ───────── 狀態 ─────────

    Snapshot ReadState()
    {
        Snapshot s = new Snapshot();

        s.phase = Phase.Hidden;
        s.id = "";

        if (cutting == null ||
            !cutting.isActiveAndEnabled ||
            (!cutting.IsPlaying && !cutting.IsCompleted) ||
            string.IsNullOrEmpty(cutting.CurrentIngredientId) ||
            (onlyNearBoard && !PlayerNearBoard()))
        {
            return s;
        }

        s.id = cutting.CurrentIngredientId;
        s.cuts = cutting.CutCount;
        s.required = cutting.RequiredCuts;

        if (cutting.IsCompleted)
            s.phase = Phase.Done;
        else if (cutting.WaitingForTray)
            s.phase = Phase.TrayFull;
        else if (cutting.LastCutMissed)
            s.phase = Phase.Miss;
        else if (s.cuts > 0)
            s.phase = Phase.Success;
        else
            s.phase = Phase.Start;

        return s;
    }

    bool PlayerNearBoard()
    {
        Camera cam = Camera.main;
        if (cam == null) return true;
        Transform board = cutting.knife != null ? cutting.knife : cutting.transform;
        Vector3 d = board.position - cam.transform.position;
        d.y = 0f;
        return d.magnitude <= nearBoardDistance;
    }

    void Refresh()
    {
        if (root == null) return;

        Snapshot now = ReadState();

        if (hasShown && now.SameAs(shown))
            return;

        Phase previous = hasShown ? shown.phase : Phase.Hidden;

        shown = now;
        hasShown = true;

        if (now.phase == Phase.Hidden)
        {
            root.SetActive(false);
            popTimer = -1f;
            return;
        }

        root.SetActive(true);

        IngredientInfo info = GetInfo(now.id);

        // 標題、圖示、主題色
        titleText.text = info.name + TextSliceSuffix;
        accentBar.color = info.theme;
        iconBadge.color = WithAlpha(info.theme, 0.18f);
        iconRing.color = info.theme;
        iconImage.sprite = info.icon;

        // 進度
        int required = Mathf.Max(1, now.required);
        int done =
            now.phase == Phase.Done
                ? required
                : Mathf.Clamp(now.cuts, 0, required);

        countText.text = done + " / " + required;
        BuildSegments(required);

        for (int i = 0; i < segments.Count; i++)
        {
            segments[i].color =
                i < done ? Matcha :
                i == done && now.phase != Phase.Done ? Gold :
                Pending;
        }

        // 提示
        switch (now.phase)
        {
            case Phase.Start:
                SetMessage(MainStart, Ink, SubStart);
                break;

            case Phase.Success:
                SetMessage(
                    MainGood,
                    Matcha,
                    now.cuts >= now.required ? SubPlacing : SubGood
                );
                break;

            case Phase.Miss:
                SetMessage(MainMiss, Vermilion, SubMiss);
                break;

            case Phase.TrayFull:
                SetMessage(MainTray, Vermilion, SubTray);
                break;

            case Phase.Done:
                SetMessage(MainDone, Matcha, SubDone);
                break;
        }

        if (now.phase == Phase.Done && previous != Phase.Done)
        {
            popTimer = 0f;
            messageGroup.alpha = 0f;
        }
        else if (now.phase != Phase.Done)
        {
            popTimer = -1f;
            messageGroup.alpha = 1f;
            messageRect.localScale = Vector3.one;
        }
    }

    void SetMessage(string main, Color mainColor, string sub)
    {
        mainText.text = main;
        mainText.color = mainColor;
        subText.text = sub;
    }

    // 完成時的淡入（只用 unscaledDeltaTime，不碰遊戲時間）
    void AnimatePop()
    {
        if (popTimer < 0f || messageGroup == null) return;

        popTimer += Time.unscaledDeltaTime;

        float t = Mathf.Clamp01(popTimer / PopDuration);
        float eased = 1f - (1f - t) * (1f - t);

        messageGroup.alpha = eased;
        messageRect.localScale =
            Vector3.one * Mathf.Lerp(0.92f, 1f, eased);

        if (t >= 1f)
            popTimer = -1f;
    }

    void BuildSegments(int count)
    {
        if (segments.Count == count) return;

        foreach (Image seg in segments)
        {
            if (seg != null) Destroy(seg.gameObject);
        }

        segments.Clear();

        float gap = 8f;
        float rowWidth = PanelWidth - Pad * 2f;
        float width = (rowWidth - gap * (count - 1)) / count;

        for (int i = 0; i < count; i++)
        {
            Image seg = AddImage(
                segmentRow,
                "Segment_" + (i + 1),
                new Rect(i * (width + gap), 0f, width, 16f),
                Pending,
                roundSprite
            );

            seg.pixelsPerUnitMultiplier = 2f;
            segments.Add(seg);
        }
    }

    IngredientInfo GetInfo(string id)
    {
        if (!string.IsNullOrEmpty(id) &&
            ingredients.TryGetValue(id, out IngredientInfo info))
        {
            return info;
        }

        return fallbackInfo;
    }

    // ───────── 建立 UI（只做一次） ─────────

    void Build()
    {
        if (built) return;

        built = true;

        // VR（Cardboard）：螢幕 UI 看不到，改用浮在砧板上方的 World Space 面板（電腦版不變）
        if (UnityEngine.XR.XRSettings.isDeviceActive) displayMode = DisplayMode.WorldSpace;

        roundSprite = CreateRoundSprite();
        circleSprite = CreateCircleSprite(false);
        ringSprite = CreateCircleSprite(true);
        dpadSprite = CreateDpadSprite();

        BuildIngredients();
        BuildFonts();

        // Canvas
        root = new GameObject("FishCuttingUI_Canvas");
        root.layer = 5;   // UI

        canvas = root.AddComponent<Canvas>();

        if (displayMode == DisplayMode.WorldSpace)
        {
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;

            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            root.transform.localScale = Vector3.one * worldScale;
        }
        else
        {
            root.transform.SetParent(transform, false);

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        // 不加 GraphicRaycaster：UI 完全不攔截玩家操作

        // 面板
        GameObject panelObject = new GameObject(
            "Panel", typeof(RectTransform)
        );

        panel = panelObject.GetComponent<RectTransform>();
        panel.SetParent(root.transform, false);
        panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);

        if (displayMode == DisplayMode.WorldSpace)
        {
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
        }
        else
        {
            // 右上角是營業倒數，面板改放右側中間（略偏下），兩個不會疊在一起
            Vector2 corner = belowTopHud ? new Vector2(1f, 0.5f) : new Vector2(1f, 1f);
            panel.anchorMin = panel.anchorMax = corner;
            panel.pivot = corner;
            panel.anchoredPosition = belowTopHud
                ? new Vector2(-screenMargin.x, -60f)
                : new Vector2(-screenMargin.x, -screenMargin.y);
            panel.localScale = Vector3.one * Mathf.Max(0.1f, screenScale);
        }

        // 細金框 + 米白底
        Image border = AddImage(
            panel, "Border",
            new Rect(0f, 0f, PanelWidth, PanelHeight),
            Gold, roundSprite
        );
        border.pixelsPerUnitMultiplier = 1.2f;

        Image fill = AddImage(
            panel, "Background",
            new Rect(2f, 2f, PanelWidth - 4f, PanelHeight - 4f),
            Cream, roundSprite
        );
        fill.pixelsPerUnitMultiplier = 1.25f;

        // 標題區
        accentBar = AddImage(
            panel, "Accent",
            new Rect(Pad, 24f, 6f, 60f),
            Gold, roundSprite
        );
        accentBar.pixelsPerUnitMultiplier = 6f;

        TextMeshProUGUI caption = AddText(
            panel, "Caption",
            new Rect(Pad + 18f, 20f, 260f, 28f),
            TextCaption, 20f, InkSoft, regularAsset,
            TextAlignmentOptions.Left
        );
        caption.characterSpacing = 6f;

        titleText = AddText(
            panel, "Title",
            new Rect(Pad + 18f, 46f, 280f, 44f),
            "", 34f, Ink, boldAsset,
            TextAlignmentOptions.Left
        );

        iconBadge = AddImage(
            panel, "IconBadge",
            new Rect(PanelWidth - Pad - 80f, 14f, 80f, 80f),
            Gold, circleSprite
        );

        iconRing = AddImage(
            panel, "IconRing",
            new Rect(PanelWidth - Pad - 80f, 14f, 80f, 80f),
            Gold, ringSprite
        );

        iconImage = AddImage(
            panel, "Icon",
            new Rect(PanelWidth - Pad - 70f, 24f, 60f, 60f),
            Color.white, null
        );
        iconImage.preserveAspect = true;

        // 分隔線
        AddImage(
            panel, "Divider",
            new Rect(Pad, 106f, PanelWidth - Pad * 2f, 2f),
            Gold, null
        );

        // 進度
        AddText(
            panel, "ProgressLabel",
            new Rect(Pad, 118f, 200f, 30f),
            TextProgress, 20f, Ink, regularAsset,
            TextAlignmentOptions.Left
        );

        countText = AddText(
            panel, "ProgressCount",
            new Rect(PanelWidth - Pad - 160f, 118f, 160f, 30f),
            "", 22f, Ink, boldAsset,
            TextAlignmentOptions.Right
        );

        GameObject rowObject = new GameObject(
            "Segments", typeof(RectTransform)
        );

        segmentRow = rowObject.GetComponent<RectTransform>();
        segmentRow.SetParent(panel, false);
        Place(segmentRow, new Rect(Pad, 156f, PanelWidth - Pad * 2f, 16f));

        // 提示
        GameObject messageObject = new GameObject(
            "Message", typeof(RectTransform), typeof(CanvasGroup)
        );

        messageRect = messageObject.GetComponent<RectTransform>();
        messageRect.SetParent(panel, false);
        Place(messageRect, new Rect(Pad, 184f, PanelWidth - Pad * 2f, 72f));

        messageGroup = messageObject.GetComponent<CanvasGroup>();
        messageGroup.interactable = false;
        messageGroup.blocksRaycasts = false;

        mainText = AddText(
            messageRect, "Main",
            new Rect(0f, 0f, PanelWidth - Pad * 2f, 40f),
            "", 28f, Ink, boldAsset,
            TextAlignmentOptions.Center
        );

        subText = AddText(
            messageRect, "Sub",
            new Rect(0f, 42f, PanelWidth - Pad * 2f, 28f),
            "", 20f, InkSoft, regularAsset,
            TextAlignmentOptions.Center
        );

        // 下方淡分隔線
        AddImage(
            panel, "Divider2",
            new Rect(Pad, 264f, PanelWidth - Pad * 2f, 1f),
            WithAlpha(Gold, 0.55f), null
        );

        BuildControls(274f);

        root.SetActive(false);
    }

    // ［十字鍵］移動刀具　［R2］下刀
    void BuildControls(float y)
    {
        float dpadSize = 34f;
        float moveWidth = 84f;
        float badgeWidth = 50f;
        float cutWidth = 42f;
        float gapSmall = 8f;
        float gapLarge = 28f;

        float total =
            dpadSize + gapSmall + moveWidth +
            gapLarge + badgeWidth + gapSmall + cutWidth;

        float x = (PanelWidth - total) / 2f;

        AddImage(
            panel, "DpadIcon",
            new Rect(x, y, dpadSize, dpadSize),
            Color.white, dpadSprite
        );
        x += dpadSize + gapSmall;

        AddText(
            panel, "MoveLabel",
            new Rect(x, y, moveWidth, dpadSize),
            TextMove, 20f, Ink, regularAsset,
            TextAlignmentOptions.Left
        );
        x += moveWidth + gapLarge;

        Image badgeOuter = AddImage(
            panel, "R2Badge",
            new Rect(x, y + 3f, badgeWidth, 28f),
            Ink, roundSprite
        );
        badgeOuter.pixelsPerUnitMultiplier = 2.5f;

        Image badgeInner = AddImage(
            badgeOuter.rectTransform, "Inner",
            new Rect(2f, 2f, badgeWidth - 4f, 24f),
            Cream, roundSprite
        );
        badgeInner.pixelsPerUnitMultiplier = 2.8f;

        AddText(
            badgeOuter.rectTransform, "Label",
            new Rect(0f, 0f, badgeWidth, 28f),
            "R2", 18f, Ink, boldAsset,
            TextAlignmentOptions.Center
        );
        x += badgeWidth + gapSmall;

        AddText(
            panel, "CutLabel",
            new Rect(x, y, cutWidth, dpadSize),
            TextCut, 20f, Ink, regularAsset,
            TextAlignmentOptions.Left
        );
    }

    void BuildIngredients()
    {
        ingredients = new Dictionary<string, IngredientInfo>(
            System.StringComparer.OrdinalIgnoreCase
        );

        for (int i = 0; i < IngredientIds.Length; i++)
        {
            IngredientInfo info = new IngredientInfo();

            info.id = IngredientIds[i];
            info.name = IngredientNames[i];
            info.theme = Hex(IngredientThemes[i]);
            info.icon = CreateIngredientIcon(info.id, info.theme);

            ingredients[info.id] = info;
        }

        fallbackInfo = new IngredientInfo();
        fallbackInfo.id = "";
        fallbackInfo.name = TextFallbackName;
        fallbackInfo.theme = Gold;
        fallbackInfo.icon = CreateIngredientIcon("", Gold);
    }

    // ───────── 字型 ─────────

    void BuildFonts()
    {
        if (fontAssetOverride != null)
        {
            regularAsset = fontAssetOverride;
            boldAsset = fontAssetOverride;
        }
        else
        {
            regularAsset = CreateDynamicFont(regularFont);
            boldAsset = CreateDynamicFont(boldFont);

            if (regularAsset == null) regularAsset = boldAsset;
            if (boldAsset == null) boldAsset = regularAsset;
        }

        if (regularAsset == null)
        {
            Debug.LogError(
                "切魚 UI：找不到 Noto Sans TC 字型，中文會顯示成方框。" +
                "請用選單 Sushi Master/切魚 UI/掛到目前場景 重新指定字型。",
                this
            );

            // 不指定字型 → TMP 用預設字型（只為了不讓 UI 整個消失）
            return;
        }

        // 先把會用到的字放進 Atlas，順便檢查缺字
        string glyphs = CollectGlyphs();

        WarmUp(regularAsset, glyphs);

        if (boldAsset != regularAsset)
            WarmUp(boldAsset, glyphs);
    }

    TMP_FontAsset CreateDynamicFont(Font source)
    {
        if (source == null) return null;

        // 讓 Build 一定帶到 TMP Mobile SDF Shader
        if (sdfShader == null)
            sdfShader = Shader.Find(SdfShaderName);

        TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(
            source,
            64,
            6,
            GlyphRenderMode.SDFAA,
            1024,
            1024,
            AtlasPopulationMode.Dynamic,
            true
        );

        if (asset == null)
        {
            Debug.LogWarning(
                "切魚 UI：無法從 " + source.name + " 建立 TMP 字型。",
                this
            );

            return null;
        }

        asset.name = source.name + " (FishCuttingUI Dynamic)";
        asset.hideFlags = HideFlags.DontSave;

        if (sdfShader != null && asset.material != null)
            asset.material.shader = sdfShader;

        ownedFonts.Add(asset);

        return asset;
    }

    void WarmUp(TMP_FontAsset asset, string glyphs)
    {
        if (asset == null ||
            asset.atlasPopulationMode != AtlasPopulationMode.Dynamic)
        {
            return;
        }

        if (!asset.TryAddCharacters(glyphs, out string missing) &&
            !string.IsNullOrEmpty(missing))
        {
            Debug.LogWarning(
                "切魚 UI：字型 " + asset.name + " 缺字：" + missing,
                this
            );
        }
    }

    static string CollectGlyphs()
    {
        System.Text.StringBuilder sb =
            new System.Text.StringBuilder();

        sb.Append(TextCaption).Append(TextProgress)
          .Append(TextMove).Append(TextCut)
          .Append(TextFallbackName).Append(TextSliceSuffix)
          .Append(MainStart).Append(SubStart)
          .Append(MainGood).Append(SubGood).Append(SubPlacing)
          .Append(MainMiss).Append(SubMiss)
          .Append(MainTray).Append(SubTray)
          .Append(MainDone).Append(SubDone)
          .Append("0123456789 /R");

        foreach (string name in IngredientNames)
            sb.Append(name);

        HashSet<char> seen = new HashSet<char>();
        System.Text.StringBuilder unique =
            new System.Text.StringBuilder();

        foreach (char c in sb.ToString())
        {
            if (seen.Add(c)) unique.Append(c);
        }

        return unique.ToString();
    }

    // ───────── UI 小工具 ─────────

    static void Place(RectTransform rect, Rect r)
    {
        // r 以父物件左上角為原點、往下為正
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(r.x, -r.y);
        rect.sizeDelta = new Vector2(r.width, r.height);
    }

    Image AddImage(
        RectTransform parent, string name, Rect r,
        Color color, Sprite sprite)
    {
        GameObject go = new GameObject(
            name, typeof(RectTransform), typeof(Image)
        );

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Place(rect, r);

        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;

        if (sprite != null && sprite.border.sqrMagnitude > 0f)
            image.type = Image.Type.Sliced;

        return image;
    }

    TextMeshProUGUI AddText(
        RectTransform parent, string name, Rect r,
        string text, float size, Color color,
        TMP_FontAsset font, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(
            name, typeof(RectTransform)
        );

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Place(rect, r);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();

        if (font != null) tmp.font = font;

        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;

        return tmp;
    }

    // ───────── 程式產生的圖片（只建立一次，OnDestroy 釋放） ─────────

    Texture2D NewTexture(int w, int h, string name)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.DontSave;

        ownedObjects.Add(tex);

        return tex;
    }

    Sprite NewSprite(Texture2D tex, Vector4 border)
    {
        Sprite sprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            border
        );

        sprite.name = tex.name;
        sprite.hideFlags = HideFlags.DontSave;

        ownedObjects.Add(sprite);

        return sprite;
    }

    Sprite CreateRoundSprite()
    {
        const int size = 64;
        const float radius = 20f;

        Texture2D tex = NewTexture(size, size, "FishUI_Round");
        Color32[] px = new Color32[size * size];

        Vector2 half = new Vector2(size / 2f, size / 2f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - half;
                float d = RoundRectDistance(p, half, radius);
                float a = Mathf.Clamp01(0.5f - d);

                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);

        return NewSprite(tex, new Vector4(22f, 22f, 22f, 22f));
    }

    Sprite CreateCircleSprite(bool ring)
    {
        const int size = 128;

        Texture2D tex = NewTexture(
            size, size, ring ? "FishUI_Ring" : "FishUI_Circle"
        );

        Color32[] px = new Color32[size * size];
        float r = size / 2f - 1f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(
                    new Vector2(x + 0.5f, y + 0.5f),
                    new Vector2(size / 2f, size / 2f)
                ) - r;

                float a = ring
                    ? Mathf.Clamp01(0.5f - Mathf.Abs(d + 2f) + 1.5f)
                    : Mathf.Clamp01(0.5f - d);

                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);

        return NewSprite(tex, Vector4.zero);
    }

    // 十字鍵：左右兩臂深色 + 白色箭頭，上下兩臂淡色
    Sprite CreateDpadSprite()
    {
        const int size = 96;

        Texture2D tex = NewTexture(size, size, "FishUI_Dpad");
        Color32[] px = new Color32[size * size];

        Color active = Ink;
        Color idle = Pending;
        Color arrow = Cream;

        float c = size / 2f;
        float arm = 15f;      // 半寬
        float reach = 46f;    // 半長

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - c, y + 0.5f - c);

                float horizontal = RoundRectDistance(
                    p, new Vector2(reach, arm), 6f);

                float vertical = RoundRectDistance(
                    p, new Vector2(arm, reach), 6f);

                Color col = Color.clear;

                float aV = Mathf.Clamp01(0.5f - vertical);

                if (aV > 0f)
                    col = Blend(col, idle, aV);

                float aH = Mathf.Clamp01(0.5f - horizontal);

                if (aH > 0f)
                    col = Blend(col, active, aH);

                // 左右箭頭
                float ax = Mathf.Abs(p.x);

                if (ax > 22f && ax < 40f)
                {
                    float tip = 40f - ax;   // 0 在尖端
                    float halfHeight = tip * 0.62f;
                    float edge = halfHeight - Mathf.Abs(p.y);
                    float aA = Mathf.Clamp01(edge + 0.5f) *
                               Mathf.Clamp01(ax - 22f + 0.5f);

                    if (aA > 0f && aH > 0f)
                        col = Blend(col, arrow, aA * aH);
                }

                px[y * size + x] = col;
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);

        return NewSprite(tex, Vector4.zero);
    }

    // 五種食材的簡潔圖示（切片造型）
    Sprite CreateIngredientIcon(string id, Color theme)
    {
        const int size = 128;

        Texture2D tex = NewTexture(size, size, "FishUI_Icon_" + id);
        Color32[] px = new Color32[size * size];

        Vector2 center = new Vector2(size / 2f, size / 2f);
        Vector2 half = new Vector2(52f, 30f);

        Color baseColor = theme;
        Color outline = theme * 0.72f;
        outline.a = 1f;

        switch (id)
        {
            case "tamago":
                baseColor = Hex("#F0CB63");
                outline = Hex("#B78C2E");
                break;

            case "ika":
                baseColor = Hex("#F1F2EF");
                outline = theme;
                break;
        }

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - center;

                // 稍微傾斜，看起來像一片魚片
                Vector2 q = Rotate(p, 8f);

                float d = RoundRectDistance(q, half, 14f);
                float a = Mathf.Clamp01(0.5f - d);

                if (a <= 0f)
                {
                    px[y * size + x] = Color.clear;
                    continue;
                }

                Color col = Pattern(id, q, half, baseColor, theme);

                // 上方高光
                float highlight =
                    Mathf.Clamp01((q.y - half.y * 0.35f) / half.y) * 0.18f;

                col = Color.Lerp(col, Color.white, highlight);

                // 外框
                float border = Mathf.Clamp01(d + 3.5f);
                col = Color.Lerp(col, outline, border);
                col.a = a;

                px[y * size + x] = col;
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);

        return NewSprite(tex, Vector4.zero);
    }

    static Color Pattern(
        string id, Vector2 q, Vector2 half,
        Color baseColor, Color theme)
    {
        switch (id)
        {
            case "salmon":
            {
                // 白色油花斜紋
                float s = Mathf.Repeat(q.x * 0.8f + q.y * 0.6f, 20f);
                float stripe = Mathf.Clamp01(1.5f - Mathf.Abs(s - 10f) * 0.5f);
                return Color.Lerp(baseColor, Hex("#F8E4D6"), stripe * 0.85f);
            }

            case "tuna":
            {
                // 細緻的深紅肌理
                float s = Mathf.Repeat(q.x * 0.5f + q.y, 26f);
                float line = Mathf.Clamp01(1.2f - Mathf.Abs(s - 13f) * 0.6f);
                return Color.Lerp(baseColor, baseColor * 0.82f, line * 0.6f);
            }

            case "tamago":
            {
                // 層狀蛋皮 + 中間海苔帶
                float layer = Mathf.Repeat(q.y + half.y, 12f);
                float l = Mathf.Clamp01(1.2f - Mathf.Abs(layer - 6f) * 0.8f);
                Color col = Color.Lerp(baseColor, theme, l * 0.55f);

                float band = Mathf.Clamp01(10f - Mathf.Abs(q.x) + 0.5f);
                return Color.Lerp(col, Hex("#2F3A2C"), band);
            }

            case "unagi":
            {
                // 醬汁光澤 + 烤痕
                float s = Mathf.Repeat(q.x - q.y * 0.35f, 22f);
                float mark = Mathf.Clamp01(1.5f - Mathf.Abs(s - 11f) * 0.45f);
                Color glaze = Color.Lerp(baseColor, Hex("#B07A47"),
                    Mathf.Clamp01((q.y + half.y) / (half.y * 2f)) * 0.35f);
                return Color.Lerp(glaze, Hex("#4E2E1C"), mark * 0.8f);
            }

            case "ika":
            {
                // 花枝切花（交叉刻紋）
                float a = Mathf.Repeat(q.x + q.y, 16f);
                float b = Mathf.Repeat(q.x - q.y, 16f);
                float l1 = Mathf.Clamp01(1.2f - Mathf.Abs(a - 8f) * 0.8f);
                float l2 = Mathf.Clamp01(1.2f - Mathf.Abs(b - 8f) * 0.8f);
                return Color.Lerp(baseColor, theme, Mathf.Max(l1, l2) * 0.55f);
            }

            default:
                return Color.Lerp(baseColor, Cream, 0.35f);
        }
    }

    // ───────── 數學 / 顏色 ─────────

    static float RoundRectDistance(Vector2 p, Vector2 half, float radius)
    {
        Vector2 q = new Vector2(
            Mathf.Abs(p.x) - half.x + radius,
            Mathf.Abs(p.y) - half.y + radius
        );

        Vector2 outside = new Vector2(
            Mathf.Max(q.x, 0f),
            Mathf.Max(q.y, 0f)
        );

        return outside.magnitude +
               Mathf.Min(Mathf.Max(q.x, q.y), 0f) -
               radius;
    }

    static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r);
        float s = Mathf.Sin(r);

        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    static Color Blend(Color under, Color over, float alpha)
    {
        Color result = under.a <= 0f
            ? over
            : Color.Lerp(under, over, alpha);

        result.a = Mathf.Max(under.a, alpha);
        return result;
    }

    static Color WithAlpha(Color c, float a)
    {
        c.a = a;
        return c;
    }

    // 純 C# 解析 #RRGGBB（靜態欄位初始化時也能安全使用）
    static Color Hex(string hex)
    {
        string h = hex.TrimStart('#');

        if (h.Length != 6) return Color.magenta;

        int value = System.Convert.ToInt32(h, 16);

        return new Color(
            ((value >> 16) & 0xFF) / 255f,
            ((value >> 8) & 0xFF) / 255f,
            (value & 0xFF) / 255f,
            1f
        );
    }
}
