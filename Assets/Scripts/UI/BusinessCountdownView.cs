using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public sealed class BusinessCountdownView : MonoBehaviour
{
    [SerializeField, Tooltip("The scene GameManager that owns the business timer.")] private GameManager gameManager;
    [SerializeField] private Text statusLabel;
    [SerializeField] private Text timeLabel;
    [SerializeField] private Text controlsLabel;
    [SerializeField, FormerlySerializedAs("reopenButton")] private Button businessPrompt;
    [SerializeField, FormerlySerializedAs("reopenButtonLabel")] private Text businessPromptLabel;
    [SerializeField, Tooltip("Enable test shortcuts (Space without a business prompt, 1 to close early).")] private bool useKeyboard;
    [SerializeField, Tooltip("Optional. Reveal the board when this intro reaches the counter.")] private IntroFlyIn intro;

    private Canvas countdownCanvas;
    private CanvasGroup hudVisibility;
    private Font displayFont;
    private bool useChinese;
    private int shownSeconds = -1;
    private GameManager.Phase shownPhase;
    private bool hasDisplay;
    private bool hiddenByHud;

    private bool CanInteract => countdownCanvas.enabled && (hudVisibility == null || hudVisibility.alpha > 0f);

    private void Awake()
    {
        countdownCanvas = GetComponent<Canvas>();
        hudVisibility = GetComponent<CanvasGroup>();
        if (gameManager == null)
        {
            Debug.LogError("Assign a GameManager to the Business Countdown prefab.", this);
            countdownCanvas.enabled = false;
            enabled = false;
            return;
        }

        if (intro != null)
            countdownCanvas.enabled = false;

        const string characters = "準備營業中打烊開店重新始";
        string[] fontNames = { "Microsoft JhengHei", "Noto Sans TC", "PingFang TC", "Microsoft JhengHei UI" };
        string[] installedFonts = Font.GetOSInstalledFontNames();
        char[] requiredCharacters = characters.ToCharArray();
        foreach (string name in fontNames)
        {
            if (System.Array.IndexOf(installedFonts, name) < 0)
                continue;

            displayFont = Font.CreateDynamicFontFromOSFont(name, 48);
            if (displayFont == null)
                continue;

            if (System.Array.TrueForAll(requiredCharacters, displayFont.HasCharacter))
            {
                useChinese = true;
                statusLabel.font = displayFont;
                controlsLabel.font = displayFont;
                if (businessPromptLabel != null) businessPromptLabel.font = displayFont;
                return;
            }

            Destroy(displayFont);
            displayFont = null;
        }
    }

    private void OpenBusiness()
    {
        if (CanInteract)
            gameManager.StartLevel();
    }

    private void OnEnable()
    {
        if (intro != null)
            intro.onArrived.AddListener(Reveal);
        if (businessPrompt != null)
            businessPrompt.onClick.AddListener(OpenBusiness);

        Refresh();
    }

    private void OnDisable()
    {
        if (intro != null)
            intro.onArrived.RemoveListener(Reveal);
        if (businessPrompt != null)
            businessPrompt.onClick.RemoveListener(OpenBusiness);
    }

    private void OnDestroy()
    {
        if (displayFont != null)
            Destroy(displayFont);
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (!CanInteract || keyboard == null)
            return;

        // 打烊後由結算畫面（LevelResultMenu）處理「下一關 / 重新開始」，這裡不要搶 Enter
        if (LevelResultMenu.Handles(gameManager.State))
            return;

        if (businessPrompt != null && gameManager.State != GameManager.Phase.Open
            && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            OpenBusiness();

        if (!useKeyboard)
            return;

        if (businessPrompt == null && keyboard.spaceKey.wasPressedThisFrame)
            OpenBusiness();
        if (keyboard.digit1Key.wasPressedThisFrame)
            gameManager.EndLevel();
    }

    private void LateUpdate()
    {
        // 營業中有新的 HUD（BusinessHud）時由它顯示時間，這塊看板先藏起來；營業結束再照原樣打開。
        // 只藏自己打開著的看板，不主動打開（開場時看板是 OpeningSequence 控制的，硬打開會讓 Enter 直接開店）
        if (gameManager != null)
        {
            bool replaced = BusinessHud.Replaces(gameManager.State);
            if (replaced && countdownCanvas.enabled)
            {
                countdownCanvas.enabled = false;
                hiddenByHud = true;
            }
            else if (!replaced && hiddenByHud)
            {
                countdownCanvas.enabled = true;
                hiddenByHud = false;
            }
        }
        Refresh();
    }

    private void Reveal()
    {
        countdownCanvas.enabled = true;
    }

    private void Refresh()
    {
        var phase = gameManager.State;
        int seconds = Mathf.CeilToInt(gameManager.TimeLeft);
        if (hasDisplay && phase == shownPhase && seconds == shownSeconds)
            return;

        hasDisplay = true;
        shownPhase = phase;
        shownSeconds = seconds;
        timeLabel.text = phase == GameManager.Phase.Ready ? "--:--" : $"{seconds / 60:00}:{seconds % 60:00}";

        switch (phase)
        {
            case GameManager.Phase.Ready:
                statusLabel.text = useChinese ? "準備營業" : "Ready";
                statusLabel.color = new Color32(255, 214, 141, 255);
                controlsLabel.text = useChinese ? "Space 開店" : "Space to open";
                break;
            case GameManager.Phase.Open:
                statusLabel.text = useChinese ? "營業中" : "Open";
                statusLabel.color = new Color32(203, 255, 218, 255);
                controlsLabel.text = useChinese ? "1 打烊" : "1 to close";
                break;
            case GameManager.Phase.Closed:
                statusLabel.text = useChinese ? "打烊" : "Closed";
                statusLabel.color = new Color32(255, 195, 182, 255);
                controlsLabel.text = useChinese ? "Space 重新開店" : "Space to reopen";
                break;
        }

        if (businessPrompt != null)
        {
            bool canOpen = phase != GameManager.Phase.Open && !LevelResultMenu.Handles(phase);
            businessPrompt.gameObject.SetActive(canOpen);
            if (canOpen && businessPromptLabel != null)
                businessPromptLabel.text = phase == GameManager.Phase.Closed
                    ? (useChinese ? "重新開店" : "Reopen")
                    : (useChinese ? "開始營業" : "Open for business");
        }

        controlsLabel.enabled = useKeyboard && (businessPrompt == null || phase == GameManager.Phase.Open);

    }
}
