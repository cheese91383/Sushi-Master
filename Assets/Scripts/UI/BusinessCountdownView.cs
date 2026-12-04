using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public sealed class BusinessCountdownView : MonoBehaviour
{
    [SerializeField, Tooltip("The scene GameManager that owns the business timer.")] private GameManager gameManager;
    [SerializeField] private Text statusLabel;
    [SerializeField] private Text timeLabel;
    [SerializeField] private Text controlsLabel;
    [SerializeField, Tooltip("Enable Space and 1 for keyboard testing in this scene.")] private bool useKeyboard;
    [SerializeField, Tooltip("Optional. Reveal the board when this intro reaches the counter.")] private IntroFlyIn intro;

    private Canvas countdownCanvas;
    private CanvasGroup hudVisibility;
    private Font displayFont;
    private bool useChinese;
    private int shownSeconds = -1;
    private GameManager.Phase shownPhase;
    private bool hasDisplay;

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

        const string characters = "準備營業中打烊開店重新";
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
                return;
            }

            Destroy(displayFont);
            displayFont = null;
        }
    }

    private void OnEnable()
    {
        if (intro != null)
            intro.onArrived.AddListener(Reveal);

        Refresh();
    }

    private void OnDisable()
    {
        if (intro != null)
            intro.onArrived.RemoveListener(Reveal);
    }

    private void OnDestroy()
    {
        if (displayFont != null)
            Destroy(displayFont);
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (useKeyboard && countdownCanvas.enabled && (hudVisibility == null || hudVisibility.alpha > 0f) && keyboard != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame)
                gameManager.StartLevel();
            if (keyboard.digit1Key.wasPressedThisFrame)
                gameManager.EndLevel();
        }
    }

    private void LateUpdate()
    {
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

        controlsLabel.enabled = useKeyboard;
    }
}
