using UnityEngine;
using UnityEngine.InputSystem;

// 電腦版的準心和提示字（OnGUI）。VR 時不畫，改由 VrGazeReticle 在視線上畫圓點和提示。
// 掛在有 PlayerInteractor 的攝影機上。Esc = 放開 / 鎖回滑鼠。
public class InteractionDebugHUD : MonoBehaviour
{
    public PlayerInteractor interactor;
    public bool lockCursor = true;
    [Tooltip("準心大小（像素，從中心到線的末端）")]
    public float crosshairSize = 18f;
    [Tooltip("左下角顯示準心指到什麼（除錯用）")]
    public bool showAimDebug = true;
    [Tooltip("準心下面提示字的大小（像素，1080p 時）")]
    public int promptFontSize = 30;

    GUIStyle style;

    // 設定選單（SettingsMenu）可以關掉準心下面的提示字
    public static bool ShowPromptText = true;

    void Start()
    {
        if (interactor == null) interactor = GetComponent<PlayerInteractor>();
        if (interactor == null) interactor = FindFirstObjectByType<PlayerInteractor>();
        if (lockCursor && !VrRuntime.Active) SetLocked(true);
    }

    void Update()
    {
        if (SettingsMenu.Instance != null) return;   // 有設定選單時，Esc 給設定選單（打開時會自己放開滑鼠）
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
            SetLocked(Cursor.lockState != CursorLockMode.Locked);
    }

    static void SetLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void OnGUI()
    {
        if (interactor == null) return;
        if (VrRuntime.Active) return;   // VR：OnGUI 會貼在手機螢幕上，改由 VrGazeReticle 畫視線圓點和提示
        if (!InGameplay()) return;   // 標題、飛入、說明卡、選單開著時不畫準心和提示
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = true, wordWrap = false };
            // 滑鼠鎖在畫面中間，剛好在提示字上面：hover 狀態也要是白字，不然字會變黑
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = Color.white;
            style.onNormal.textColor = style.onHover.textColor = Color.white;
        }
        style.fontSize = Mathf.RoundToInt(promptFontSize * Screen.height / 1080f);

        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        bool active = interactor.HoverGrabbable != null || interactor.HoverInteractable != null || interactor.TargetSlot != null;
        DrawCrosshair(cx, cy, active);

        Prompts(interactor, "左鍵 / F / ✕", "右鍵 / R / □", out string line1, out string line2);

        float lineH = style.fontSize * 1.7f;
        var r = new Rect(0, cy + crosshairSize * 1.3f + 14, Screen.width, lineH);
        PromptLine(r, line1);
        r.y += lineH + 6;
        PromptLine(r, line2);

        if (showAimDebug)
            GUI.Label(new Rect(10, Screen.height - 34, 1200, 30), interactor.AimDebug);
        // 有 ControlsGuide（左下角操作說明）時就不用再印這行，也不會擋到左上角的營業額
        if (FindAnyObjectByType<ControlsGuide>() == null)
            GUI.Label(new Rect(10, 10, 800, 30), "WASD / 左搖桿：走路    滑鼠 / 右搖桿：轉頭    Esc：放開滑鼠 / 鎖回滑鼠");
    }

    // 準心下面的兩行提示（電腦版和 VR 的 VrGazeReticle 共用）。grabKey / useKey 是按鍵的寫法，會用 [ ] 包起來
    public static void Prompts(PlayerInteractor interactor, string grabKey, string useKey, out string line1, out string line2)
    {
        line1 = ""; line2 = "";
        string grab = "[" + grabKey + "] ", use = "[" + useKey + "] ";
        if (interactor.Held == null)
        {
            if (interactor.HoverGrabbable != null) line1 = $"{grab}拿起 {interactor.HoverGrabbable.Label}";
        }
        else
        {
            string target = interactor.TargetSlot != null ? $"放到 {interactor.TargetSlot.slotName}"
                          : interactor.HasSurface ? "放在這裡" : "放開";
            var pot = interactor.Held.GetComponent<Teapot>();
            if (pot != null)   // 茶壺：旁邊有空杯 = 倒茶；還沒倒過 = 不能放下
                target = pot.CanPutDown ? target : "";
            line1 = string.IsNullOrEmpty(target) ? $"手上：{interactor.Held.Label}"
                                                 : $"手上：{interactor.Held.Label}    {grab}{target}";
            if (pot != null && !pot.IsPouring && pot.NearCup != null) line2 = $"{use}倒茶";
        }
        if (interactor.HoverInteractable != null)
        {
            bool condiment = interactor.Held != null && interactor.Held.GetComponent<Condiment>() != null;
            if (condiment)
                line1 = $"手上：{interactor.Held.Label}    {grab}{interactor.HoverInteractable.PromptFor(interactor)}";
            else
                line2 = $"{use}{interactor.HoverInteractable.PromptFor(interactor)}";
        }
    }

    // 玩家能操作時才算「遊玩畫面」：輸入被選單 / 開場轉場關掉、或操作說明卡還開著，就不畫準心
    public static bool InGameplay()
    {
        var input = InteractionInput.Instance;
        if (input != null && !input.enabled) return false;
        var guide = ControlsGuide.Instance;
        return guide == null || !guide.BlocksGameplay;
    }

    // 十字準心：中間留空，四條短線加黑邊，指到東西時變黃色、變大
    void DrawCrosshair(float cx, float cy, bool active)
    {
        float size = active ? crosshairSize * 1.3f : crosshairSize;
        float gap = size * 0.35f, thick = 3f;
        Color c = active ? Color.yellow : Color.white;
        for (int pass = 0; pass < 2; pass++)
        {
            float t = pass == 0 ? thick + 2f : thick;              // 第一次畫黑邊，第二次畫顏色
            GUI.color = pass == 0 ? new Color(0f, 0f, 0f, 0.6f) : c;
            GUI.DrawTexture(new Rect(cx - size, cy - t / 2, size - gap, t), Texture2D.whiteTexture);   // 左
            GUI.DrawTexture(new Rect(cx + gap, cy - t / 2, size - gap, t), Texture2D.whiteTexture);    // 右
            GUI.DrawTexture(new Rect(cx - t / 2, cy - size, t, size - gap), Texture2D.whiteTexture);   // 上
            GUI.DrawTexture(new Rect(cx - t / 2, cy + gap, t, size - gap), Texture2D.whiteTexture);    // 下
        }
        GUI.color = c;
        GUI.DrawTexture(new Rect(cx - 2, cy - 2, 4, 4), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    // 提示字：半透明底 + 按鍵用金色粗體（[左鍵 / F / ✕] 那一段）
    static Texture2D backdrop;
    void PromptLine(Rect r, string text)
    {
        if (string.IsNullOrEmpty(text) || !ShowPromptText) return;
        string plain = text.Replace("[", "").Replace("]", "");
        string rich = System.Text.RegularExpressions.Regex.Replace(text, @"\[(.*?)\]", "<color=#FFD48D><b>$1</b></color>");
        Vector2 size = style.CalcSize(new GUIContent("<b>" + plain + "</b>"));
        if (backdrop == null)
        {
            backdrop = new Texture2D(1, 1);
            backdrop.SetPixel(0, 0, new Color(0.08f, 0.06f, 0.07f, 0.72f));
            backdrop.Apply();
        }
        float padX = style.fontSize * 0.7f;
        var box = new Rect(r.center.x - size.x / 2f - padX, r.y, size.x + padX * 2f, r.height);
        GUI.DrawTexture(box, backdrop);
        // 字直接畫在底色框裡（之前畫在整個螢幕寬度的框裡，有時候會跑到左邊）
        style.alignment = TextAnchor.MiddleCenter;
        style.clipping = TextClipping.Overflow;
        // 整行包一層白色：不管 Unity 選到哪個狀態的顏色，字都是白的（按鍵那段有自己的金色）
        GUI.Label(box, "<color=#FFFFFF>" + rich + "</color>", style);
    }

    void Shadowed(Rect r, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var c = style.normal.textColor;
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
        style.normal.textColor = c;
        GUI.Label(r, text, style);
    }
}
