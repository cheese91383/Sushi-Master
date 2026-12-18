using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// 開店轉場（掛在一個空物件上就好）
// 標題按 Enter → 鏡頭飛到監視器視角 → 標題淡出、玩家掉到地上
// → 提示走進吧台 → 走進 BarArea → 營業牌掉下來（準備中）
// → 按 Enter 翻成「營業中」→ 開店（倒數開始）
public class OpeningSequence : MonoBehaviour
{
    [Header("場景裡的東西")]
    public IntroFlyIn intro;            // Main Camera
    public GameManager gameManager;     // Business Game Manager
    public Canvas countdownCanvas;      // 倒數看板（BusinessCountdown）
    public Collider barArea;            // BarArea

    [Header("標題")]
    public GameObject title;            // Canvas 底下的 TitleScreen
    public float titleFadeTime = 1f;    // 標題淡出幾秒

    [Header("營業牌（Main Camera 的子物件）")]
    public Transform sign;
    public float dropHeight = 0.6f;     // 從多高掉下來
    public float dropTime = 0.8f;       // 掉下來幾秒
    public float flipTime = 0.7f;       // 翻牌幾秒
    public float showOpenTime = 1.2f;   // 翻成營業中後停幾秒才收起來

    [Header("提示字")]
    public GameObject walkHint;
    public GameObject enterHint;

    Vector3 signPos;
    Quaternion signRot;
    bool started;

    void Awake()
    {
        if (sign != null)
        {
            signPos = sign.localPosition;   // 編輯器擺好的位置 = 掉下來的終點
            signRot = sign.localRotation;
            sign.gameObject.SetActive(false);
        }
        Show(walkHint, false);
        Show(enterHint, false);

        // 「Press Enter to Open」換成跟標題一樣的圖（Enter 在奶油色框裡），接手把時變成 ×
        if (enterHint != null)
            PressPrompt.ReplaceText(enterHint.GetComponentInChildren<UnityEngine.UI.Text>(true), "PressPrompt/OpenKey", "PressPrompt/OpenPad");
    }

    void OnEnable()  { if (intro != null) intro.onArrived.AddListener(Begin); }
    void OnDisable() { if (intro != null) intro.onArrived.RemoveListener(Begin); }

    // 鏡頭飛到監視器視角的那一刻
    void Begin()
    {
        if (started) return;
        started = true;
        // 飛到之後 ChefControls 會開始作用，重力讓玩家從監視器高度掉到地上
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        // 倒數看板也會在飛到時打開，等一幀再藏起來，翻完牌才給看
        yield return null;
        if (countdownCanvas != null) countdownCanvas.enabled = false;

        // 0. 標題淡出（同時玩家正在往下掉，掉完就能走）
        yield return FadeTitle();

        // 1. 提示走進吧台
        Show(walkHint, true);
        while (!InBar()) yield return null;
        Show(walkHint, false);

        // 2. 停住玩家，營業牌掉下來
        Freeze(true);
        yield return DropSign();

        // 3. 等 Enter
        Show(enterHint, true);
        yield return null;
        while (!EnterPressed()) yield return null;
        Show(enterHint, false);

        // 4. 翻牌
        yield return FlipSign();
        yield return new WaitForSeconds(showOpenTime);
        if (sign != null) sign.gameObject.SetActive(false);

        // 5. 開店
        if (countdownCanvas != null) countdownCanvas.enabled = true;
        if (gameManager != null) gameManager.StartLevel();
        Freeze(false);
    }

    IEnumerator FadeTitle()
    {
        if (title == null) yield break;
        var group = title.GetComponent<CanvasGroup>();
        if (group == null) group = title.AddComponent<CanvasGroup>();

        float from = group.alpha;
        for (float t = 0f; t < titleFadeTime; t += Time.deltaTime)
        {
            group.alpha = Mathf.Lerp(from, 0f, t / titleFadeTime);
            yield return null;
        }
        title.SetActive(false);
    }

    bool InBar()
    {
        if (barArea == null || intro == null) return true;
        return barArea.bounds.Contains(intro.transform.position);
    }

    bool EnterPressed()
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) return true;
        foreach (var pad in Gamepad.all)
            if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) return true;   // × / OPTIONS
        return false;
    }

    // 關掉走路／轉頭／抓東西的輸入，讓玩家停在原地
    void Freeze(bool on)
    {
        var input = InteractionInput.Instance;
        if (input != null) input.enabled = !on;
    }

    IEnumerator DropSign()
    {
        if (sign == null) yield break;
        sign.gameObject.SetActive(true);
        Vector3 from = signPos + Vector3.up * dropHeight;

        for (float t = 0f; t < dropTime; t += Time.deltaTime)
        {
            float k = t / dropTime;
            sign.localPosition = Vector3.LerpUnclamped(from, signPos, EaseOutBack(k));
            float swing = Mathf.Sin(k * Mathf.PI * 3f) * 8f * (1f - k);   // 左右晃
            sign.localRotation = signRot * Quaternion.Euler(0f, 0f, swing);
            yield return null;
        }
        sign.localPosition = signPos;
        sign.localRotation = signRot;
    }

    IEnumerator FlipSign()
    {
        if (sign == null) yield break;
        for (float t = 0f; t < flipTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / flipTime);
            sign.localRotation = signRot * Quaternion.Euler(0f, 180f * k, 0f);
            yield return null;
        }
        sign.localRotation = signRot * Quaternion.Euler(0f, 180f, 0f);
    }

    static float EaseOutBack(float k)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float x = k - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    static void Show(GameObject go, bool on)
    {
        if (go != null) go.SetActive(on);
    }
}