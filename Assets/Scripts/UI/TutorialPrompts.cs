using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 情境按鍵提示（取代開場的大張說明卡）
//   第一次需要某個按鍵時，畫面上浮出半透明的手把（或鍵盤滑鼠），要按的鍵會一閃一閃，
//   下面寫要做什麼。一按下那個鍵，提示就淡出，之後不會再出現（重新開始關卡也不會）。
//
//   提示           什麼時候出現                         出現在哪
//   移動           鏡頭飛到、可以走路的時候               畫面下方
//   轉頭           學會移動之後                         畫面下方
//   拿起           準心第一次指到可以拿的東西              那個東西上方
//   使用           準心第一次指到可以「使用」的東西        那個東西上方
//                 （或拿著茶壺靠近杯子）
//   切魚           切魚開始的時候                       畫面下方
//
// 提示出現時玩家先停住（不能走、不能轉頭），免得動太快沒看到：
//   只有移動 / 轉頭的提示會停住：停 readTime 秒後才能推搖桿 / 按 WASD / 動滑鼠，一動就算學會
//   拿起 / 使用 / 切魚：不會停住，按下提示的鍵就算學會
//   學會之後再停 pauseAfter 秒（提示淡出），才把移動還給玩家。
// 圖跟著玩家最後用的裝置換：碰了手把就顯示手把，碰了鍵盤滑鼠就顯示鍵盤。
// 圖在 Assets/Resources/ControlsGuide/（TutorialPad、TutorialKeyboard、TutorialRing）。
// 面板用 HudPanel：電腦上是螢幕 UI，戴 VR 頭盔時自動改成 World Space、浮在物件上方。
// 不用手動掛：場景裡有 PlayerInteractor 就會自動加（SushiFlowBootstrap）。
[DisallowMultipleComponent]
public class TutorialPrompts : MonoBehaviour
{
    enum Step { None, Move, Look, Grab, Use, Cut }

    [Tooltip("提示在電腦螢幕上佔多高（螢幕高度的比例）")]
    public float screenHeight = 0.3f;
    [Tooltip("VR 時提示在空間裡多寬（公尺）")]
    public float worldWidth = 0.32f;
    [Tooltip("可以走路之後等幾秒才出現移動提示")]
    public float moveDelay = 1.0f;
    [Tooltip("提示出現後，至少停多久才能用提示的動作（秒）")]
    public float readTime = 1.0f;
    [Tooltip("按下去之後再停多久才能走動（秒）")]
    public float pauseAfter = 0.6f;
    [Tooltip("停住最多幾秒，超過就放開（提示還在），免得玩家卡死")]
    public float maxLockTime = 5f;
    [Tooltip("離砧板多近（公尺，水平距離）才出現切魚提示")]
    public float cutNear = 1.3f;
    [Tooltip("只在第一關（DAY 1）教學，其他關卡不出現")]
    public bool firstDayOnly = true;

    // 圖上按鍵的位置（0~1，左上角為 0,0），跟 Resources/ControlsGuide/Tutorial*.png 對應
    static readonly Dictionary<string, Vector2> PadKeys = new Dictionary<string, Vector2>
    {
        { "lstick", new Vector2(0.385f, 0.492f) }, { "rstick", new Vector2(0.615f, 0.492f) },
        { "cross", new Vector2(0.710f, 0.421f) },  { "square", new Vector2(0.664f, 0.347f) },
        { "dpad", new Vector2(0.290f, 0.347f) },   { "r2", new Vector2(0.685f, 0.113f) },
    };

    static readonly Dictionary<string, Vector2> KeyboardKeys = new Dictionary<string, Vector2>
    {
        { "W", new Vector2(0.160f, 0.413f) }, { "A", new Vector2(0.108f, 0.529f) },
        { "S", new Vector2(0.180f, 0.529f) }, { "D", new Vector2(0.252f, 0.529f) },
        { "F", new Vector2(0.324f, 0.529f) }, { "R", new Vector2(0.304f, 0.413f) },
        { "J", new Vector2(0.540f, 0.529f) }, { "K", new Vector2(0.612f, 0.529f) },
        { "L", new Vector2(0.684f, 0.529f) },
        { "mouseL", new Vector2(0.900f, 0.403f) }, { "mouseR", new Vector2(0.961f, 0.403f) },
        { "mouse", new Vector2(0.930f, 0.605f) },
    };

    // 每個提示：手把要閃哪些鍵＋字，鍵盤要閃哪些鍵＋字（金色的是按鍵）
    static string[] PadRings(Step s) => s switch
    {
        Step.Move => new[] { "lstick" },
        Step.Look => new[] { "rstick" },
        Step.Grab => new[] { "cross" },
        Step.Use => new[] { "square" },
        Step.Cut => new[] { "dpad", "r2" },
        _ => new string[0],
    };

    static string[] KeyboardRings(Step s) => s switch
    {
        Step.Move => new[] { "W", "A", "S", "D" },
        Step.Look => new[] { "mouse" },
        Step.Grab => new[] { "mouseL", "F" },
        Step.Use => new[] { "mouseR", "R" },
        Step.Cut => new[] { "J", "L", "K" },
        _ => new string[0],
    };

    static string LabelFor(Step s, bool pad, string useWhat) => s switch
    {
        Step.Move => pad ? Key("左搖桿") + "　走動" : Key("W A S D") + "　走動",
        Step.Look => VrRuntime.Active ? Key("右搖桿") + "　左右轉身"
                   : pad ? Key("右搖桿") + "　轉頭看看" : Key("移動滑鼠") + "　轉頭看看",
        Step.Grab => pad ? Key("×") + "　拿起" : Key("左鍵") + " 或 " + Key("F") + "　拿起",
        Step.Use => pad ? Key("□") + "　" + useWhat : Key("右鍵") + " 或 " + Key("R") + "　" + useWhat,
        Step.Cut => pad ? Key("十字鍵") + " 移刀・" + Key("R2") + " 下刀" : Key("J L") + " 移刀・" + Key("K") + " 下刀",
        _ => "",
    };

    static string Key(string k) => "<color=#FFD66E><b>" + k + "</b></color>";

    // 學會的提示（整個遊戲過程只教一次）
    static readonly HashSet<Step> learned = new HashSet<Step>();

    // 設定選單（SettingsMenu）：關掉教學 / 重新看一次
    public static bool ShowTutorial = true;
    static bool replay;   // 重新看一次：不管是第幾關都教

    public static void Replay()
    {
        learned.Clear();
        ShowTutorial = true;
        replay = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLearned() { learned.Clear(); replay = false; }

    const float PanelW = 520f, PanelH = 410f;
    static readonly Rect ArtRect = new Rect(40f, 0f, 440f, 273f);
    const float PadRingSize = 64f, KeyRingSize = 40f;   // 鍵盤的鍵比較小，光圈也小一點

    static readonly Color32 RingColor = new Color32(255, 214, 110, 255);
    static readonly Color32 LabelBg = new Color32(16, 38, 48, 190);
    static readonly Color32 ArtTint = new Color32(255, 255, 255, 225);

    PlayerInteractor player;
    FishCuttingController cutting;
    Font font;
    Texture2D padTex, keyboardTex, ringTex;

    HudPanel panel;
    CanvasGroup group;
    RawImage art;
    Text label;
    Text pointer;
    readonly List<RawImage> rings = new List<RawImage>();

    Step showing = Step.None;
    bool showingPad;
    Component target;          // 拿起 / 使用：提示浮在這個東西上方
    float shownAt;
    float alpha;
    bool fadingOut;            // 剛學會：快速淡出（不是單純條件消失）
    float canMoveSince = -1f;
    float lookAmount;
    bool lastUsedPad;
    float releaseAt = -1f;     // 學會之後，到這個時間才放開移動

    void Awake()
    {
        font = HeadLockedPanel.ChineseFont();
        padTex = Resources.Load<Texture2D>("ControlsGuide/TutorialPad");
        keyboardTex = Resources.Load<Texture2D>("ControlsGuide/TutorialKeyboard");
        ringTex = Resources.Load<Texture2D>("ControlsGuide/TutorialRing");
        if (padTex == null || keyboardTex == null || ringTex == null)
            Debug.LogWarning("按鍵提示：找不到 Resources/ControlsGuide/Tutorial*.png", this);
        lastUsedPad = Gamepad.current != null || VrRuntime.Active;
        Build();
    }

    void OnEnable()
    {
        if (player == null) player = FindAnyObjectByType<PlayerInteractor>();
        if (player != null)
        {
            player.Grabbed += OnGrabbed;
            player.Used += OnUsed;
        }
    }

    void OnDisable()
    {
        if (player != null)
        {
            player.Grabbed -= OnGrabbed;
            player.Used -= OnUsed;
        }
        SetLocks(false, false);
        if (panel != null && panel.Canvas != null) panel.Visible = false;
        showing = Step.None;
        alpha = 0f;
    }

    void OnDestroy()
    {
        panel?.Destroy();
        if (font != null && font.name != "LegacyRuntime") Destroy(font);
    }

    // 自己做到了（不管提示有沒有出現）就算學會
    void OnGrabbed(Grabbable g) => Learn(Step.Grab);
    void OnUsed(Interactable i) => Learn(Step.Use);

    void Learn(Step s)
    {
        if (!learned.Add(s)) return;
        if (showing == s)
        {
            fadingOut = true;
            if (s == Step.Move || s == Step.Look) releaseAt = Time.unscaledTime + pauseAfter;
        }
    }

    // ───────── 每一格 ─────────

    void Update()
    {
        if (player == null) player = FindAnyObjectByType<PlayerInteractor>();
        if (cutting == null) cutting = FindAnyObjectByType<FishCuttingController>();
        TrackDevice();

        bool playing = CanPlay();
        if (playing)
        {
            if (canMoveSince < 0f) canMoveSince = Time.unscaledTime;
            CheckPressed();
        }
        else canMoveSince = -1f;

        Component wantTarget = null;
        Step want = playing ? Wanted(out wantTarget) : Step.None;

        // 同一個提示、準心換到旁邊另一個東西：直接跟過去，不用重新淡入
        if (!fadingOut && want == showing && want != Step.None && wantTarget != null && target != null
            && lastUsedPad == showingPad)
            target = wantTarget;

        if (fadingOut || want != showing || wantTarget != target || lastUsedPad != showingPad)
        {
            // 先淡出目前的，再換下一個
            if (showing != Step.None && alpha > 0.01f)
            {
                alpha = Mathf.MoveTowards(alpha, 0f, Time.unscaledDeltaTime / (fadingOut ? 0.25f : 0.2f));
            }
            else
            {
                fadingOut = false;
                Show(want, wantTarget);
            }
        }
        else if (showing != Step.None)
        {
            alpha = Mathf.MoveTowards(alpha, 1f, Time.unscaledDeltaTime / 0.25f);
        }

        UpdateLocks(playing);
    }

    // 提示出現時停住玩家；移動 / 轉頭提示在 readTime 之後放開那一個動作讓玩家試
    void UpdateLocks(bool playing)
    {
        if (!playing) { releaseAt = -1f; SetLocks(false, false); return; }

        // 只有走路、轉頭的提示會停住玩家；拿起 / 使用 / 切魚不鎖（Nina 12/17）
        bool basics = showing == Step.Move || showing == Step.Look;
        bool active = basics && !fadingOut;
        bool pausing = Time.unscaledTime < releaseAt;
        if (!active && !pausing) { SetLocks(false, false); return; }

        if (active && Time.unscaledTime - shownAt > maxLockTime) { SetLocks(false, false); return; }

        bool read = active && Time.unscaledTime - shownAt >= readTime;
        SetLocks(!(read && showing == Step.Move), !(read && showing == Step.Look));
    }

    static void SetLocks(bool move, bool look)
    {
        var input = InteractionInput.Instance;
        if (input == null) return;
        input.MoveLocked = move;
        input.LookLocked = look;
    }

    bool CanPlay()
    {
        var input = InteractionInput.Instance;
        if (input == null || !input.isActiveAndEnabled || player == null) return false;
        if (!ShowTutorial) return false;
        if (firstDayOnly && !replay && DaySelectMenu.SelectedDay > 0) return false;
        if (ControlsGuide.Instance != null && ControlsGuide.Instance.BlocksGameplay) return false;
        if (LevelResultMenu.Instance != null && LevelResultMenu.Instance.IsShowing) return false;
        var day = FindAnyObjectByType<DaySelectMenu>();
        if (day != null && day.IsOpen) return false;
        return Camera.main != null;
    }

    // 現在該教哪一個（越後面越優先：手上正在做的事比較重要）
    Step Wanted(out Component at)
    {
        at = null;

        // 切魚：一來客人就開始了，所以要等玩家走到砧板旁邊才教
        if (!learned.Contains(Step.Cut) && cutting != null && cutting.IsPlaying && NearBoard())
            return Step.Cut;

        if (!learned.Contains(Step.Use))
        {
            var hover = player.HoverInteractable;
            if (hover != null && hover.CanUse(player)) { at = hover; return Step.Use; }
            var pot = player.Held != null ? player.Held.GetComponent<Teapot>() : null;
            if (pot != null && pot.NearCup != null) { at = pot.NearCup; return Step.Use; }
        }

        if (!learned.Contains(Step.Grab) && player.Held == null && player.HoverGrabbable != null)
        {
            at = player.HoverGrabbable;
            return Step.Grab;
        }

        if (Time.unscaledTime - canMoveSince < moveDelay) return Step.None;
        if (!learned.Contains(Step.Move)) return Step.Move;
        if (!learned.Contains(Step.Look)) return Step.Look;
        return Step.None;
    }

    // 按下對應的鍵 = 學會
    void CheckPressed()
    {
        var input = InteractionInput.Instance;
        if (Time.unscaledTime - shownAt < readTime) return;
        if (showing == Step.Move && input.Move.ReadValue<Vector2>().sqrMagnitude > 0.25f)
            Learn(Step.Move);

        if (showing == Step.Look)
        {
            lookAmount += input.LookStick.ReadValue<Vector2>().magnitude * Time.unscaledDeltaTime * 60f
                          + input.LookMouse.ReadValue<Vector2>().magnitude * 0.5f;
            if (lookAmount > 40f) Learn(Step.Look);
            if (VrRuntime.Active && Mathf.Abs(input.LookStick.ReadValue<Vector2>().x) > 0.7f) Learn(Step.Look);   // VR：推一下右搖桿就快轉了
        }

        if (showing == Step.Grab && input.Grab.WasPressedThisFrame()) Learn(Step.Grab);
        if (showing == Step.Use && input.Use.WasPressedThisFrame()) Learn(Step.Use);

        if (showing == Step.Cut)
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if ((kb != null && kb.kKey.wasPressedThisFrame)
                || (pad != null && pad.rightTrigger.wasPressedThisFrame))
                Learn(Step.Cut);
        }
    }

    // 玩家最後碰的是手把還是鍵盤滑鼠
    void TrackDevice()
    {
        if (VrRuntime.Active) { lastUsedPad = true; return; }   // VR（Cardboard）只用手把，永遠顯示手把圖
        var pad = Gamepad.current;
        if (pad != null)
        {
            bool padUsed = pad.leftStick.ReadValue().sqrMagnitude > 0.2f || pad.rightStick.ReadValue().sqrMagnitude > 0.2f
                           || pad.buttonSouth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame
                           || pad.buttonEast.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame
                           || pad.rightTrigger.wasPressedThisFrame || pad.dpad.ReadValue().sqrMagnitude > 0.2f
                           || pad.startButton.wasPressedThisFrame;
            if (padUsed) { lastUsedPad = true; return; }
        }
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if ((kb != null && kb.anyKey.wasPressedThisFrame)
            || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame
                                  || mouse.delta.ReadValue().sqrMagnitude > 25f)))
            lastUsedPad = false;
        if (pad == null) lastUsedPad = false;
    }

    // ───────── 顯示 ─────────

    void Show(Step step, Component at)
    {
        showing = step;
        target = at;
        showingPad = lastUsedPad;
        alpha = 0f;
        shownAt = Time.unscaledTime;
        lookAmount = 0f;

        foreach (var r in rings) r.gameObject.SetActive(false);
        if (step == Step.None)
        {
            panel.Visible = false;
            return;
        }

        string useWhat = "使用";
        if (step == Step.Use)
        {
            if (at is Interactable it) useWhat = it.PromptFor(player);
            else if (at is TeaCup) useWhat = "倒茶";
        }

        art.texture = showingPad ? padTex : keyboardTex;
        label.text = LabelFor(step, showingPad, useWhat);
        pointer.gameObject.SetActive(at != null);

        var keys = showingPad ? PadKeys : KeyboardKeys;
        var names = showingPad ? PadRings(step) : KeyboardRings(step);
        for (int i = 0; i < names.Length; i++)
        {
            if (!keys.TryGetValue(names[i], out var a)) continue;
            var ring = RingAt(i);
            ring.rectTransform.anchoredPosition = new Vector2(ArtRect.x + a.x * ArtRect.width, -(ArtRect.y + a.y * ArtRect.height));
            float size = showingPad ? PadRingSize : KeyRingSize;
            ring.rectTransform.sizeDelta = new Vector2(size, size);
            ring.gameObject.SetActive(true);
        }
        panel.Visible = true;
    }

    void LateUpdate()
    {
        if (showing == Step.None) return;
        var cam = Camera.main;
        panel.Visible = cam != null;
        if (cam == null) return;

        // 動畫：出現時從小變大、上下輕輕浮動、按鍵光圈一直擴散閃爍；學會時放大一下再淡出
        float t = Time.unscaledTime - shownAt;
        float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(alpha), 3f);
        float pop = fadingOut ? 1f + (1f - alpha) * 0.12f : Mathf.Lerp(0.85f, 1f, ease);
        group.alpha = alpha;

        for (int i = 0; i < rings.Count; i++)
        {
            if (!rings[i].gameObject.activeSelf) continue;
            float p = Mathf.Repeat(t * 1.1f + i * 0.15f, 1f);
            rings[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.45f, p);
            var c = rings[i].color;
            c.a = Mathf.Lerp(1f, 0.15f, p);
            rings[i].color = c;
        }

        float bob = Mathf.Sin(t * 2.2f) * 0.012f;

        if (target != null && PlaceAbove(cam, Top(target), pop, bob)) return;

        // 沒有目標（或目標在身後）：固定在畫面下方中間。
        // 開場「走進吧台」那行字（OpeningSequence 的提示）顯示時，往上挪、縮小一點，不要疊在一起。
        bool hintShowing = OpeningHintShowing();
        float y = hintShowing ? 0.34f : 0.27f;
        float h = hintShowing ? screenHeight * 0.85f : screenHeight;
        panel.Place(cam, new Vector2(0.5f, y + bob), Vector2.zero, new Vector2(0.5f, h), 0.7f);
        if (HudPanel.UseOverlay) panel.Root.localScale *= pop;
        else panel.Canvas.transform.localScale *= pop;
    }

    // 拿起 / 使用：浮在東西上方，小箭頭指著它
    OpeningSequence opening;
    bool openingSearched;

    bool OpeningHintShowing()
    {
        if (!openingSearched) { opening = FindAnyObjectByType<OpeningSequence>(); openingSearched = true; }
        if (opening == null) return false;
        return (opening.walkHint != null && opening.walkHint.activeInHierarchy)
               || (opening.enterHint != null && opening.enterHint.activeInHierarchy);
    }

    bool PlaceAbove(Camera cam, Vector3 top, float pop, float bob)
    {
        if (HudPanel.UseOverlay)
        {
            Vector3 sp = cam.WorldToScreenPoint(top);
            if (sp.z <= 0f) return false;
            float scale = Screen.height * screenHeight / PanelH * pop;
            float halfW = PanelW * scale * 0.5f;
            float x = Mathf.Clamp(sp.x, halfW + 10f, Screen.width - halfW - 10f);
            float y = Mathf.Clamp(sp.y + 12f + bob * Screen.height, 10f, Screen.height - PanelH * scale - 10f);
            var root = panel.Root;
            root.anchorMin = root.anchorMax = Vector2.zero;
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(x, y);
            root.localScale = Vector3.one * scale;
            return true;
        }

        // VR：放在東西上方的空間裡、面向玩家
        var canvas = (RectTransform)panel.Canvas.transform;
        if (Vector3.Dot(top - cam.transform.position, cam.transform.forward) <= 0f) return false;
        if (panel.Canvas.worldCamera != cam) panel.Canvas.worldCamera = cam;
        float s = worldWidth / PanelW * pop;
        Vector3 pos = top + Vector3.up * (PanelH * s * 0.5f + 0.02f + bob);
        canvas.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - cam.transform.position, Vector3.up));
        canvas.localScale = Vector3.one * s;
        return true;
    }

    bool NearBoard()
    {
        var cam = Camera.main;
        if (cam == null) return false;
        Transform board = null;
        foreach (var slot in SnapSlot.All)
            if (slot != null && slot.slotName == "砧板") { board = slot.transform; break; }
        if (board == null) board = cutting.knife != null ? cutting.knife : cutting.transform;
        Vector3 d = board.position - cam.transform.position;
        d.y = 0f;
        return d.magnitude <= cutNear;
    }

    static Vector3 Top(Component c)
    {
        var renderers = c.GetComponentsInChildren<Renderer>();
        bool any = false;
        var b = new Bounds(c.transform.position, Vector3.zero);
        foreach (var r in renderers)
        {
            if (!r.enabled || r is ParticleSystemRenderer || r is LineRenderer) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!any)
        {
            var col = c.GetComponentInChildren<Collider>();
            if (col != null) b = col.bounds;
        }
        return new Vector3(b.center.x, b.max.y + 0.03f, b.center.z);
    }

    // ───────── 建立面板 ─────────

    void Build()
    {
        panel = new HudPanel("按鍵提示", new Vector2(PanelW, PanelH), new Color32(0, 0, 0, 0), 45);
        var bg = panel.Root.GetComponent<Image>();
        if (bg != null) bg.raycastTarget = false;
        group = panel.Root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        art = new GameObject("Device", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        WorldSpacePanel.Place(art.rectTransform, panel.Root, ArtRect);
        art.color = ArtTint;
        art.raycastTarget = false;

        var labelBg = WorldSpacePanel.AddImage(panel.Root, "LabelBg", new Rect(30f, 285f, PanelW - 60f, 76f), LabelBg);
        labelBg.raycastTarget = false;
        label = HeadLockedPanel.Label(labelBg.rectTransform, "Label", font, new Rect(0f, 0f, PanelW - 60f, 76f), 38,
                                      new Color32(255, 255, 255, 255), TextAnchor.MiddleCenter, true);
        label.raycastTarget = false;

        pointer = HeadLockedPanel.Label(panel.Root, "Pointer", font, new Rect(0f, 362f, PanelW, 48f), 36,
                                        RingColor, TextAnchor.MiddleCenter);
        pointer.text = "▼";
        pointer.raycastTarget = false;
    }

    RawImage RingAt(int index)
    {
        while (rings.Count <= index)
        {
            var ring = new GameObject("Ring", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            var rt = ring.rectTransform;
            rt.SetParent(panel.Root, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
                        ring.texture = ringTex;
            ring.color = RingColor;
            ring.raycastTarget = false;
            ring.gameObject.SetActive(false);
            rings.Add(ring);
        }
        return rings[index];
    }
}
