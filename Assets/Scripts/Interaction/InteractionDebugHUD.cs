using UnityEngine;
using UnityEngine.InputSystem;

// 電腦上測試用的準心和提示字（OnGUI，VR 頭盔裡看不到，之後換成 World Space 提示）。
// 掛在有 PlayerInteractor 的攝影機上。Esc = 放開 / 鎖回滑鼠。
public class InteractionDebugHUD : MonoBehaviour
{
    public PlayerInteractor interactor;
    public bool lockCursor = true;
    [Tooltip("準心大小（像素，從中心到線的末端）")]
    public float crosshairSize = 18f;
    [Tooltip("左下角顯示準心指到什麼（除錯用）")]
    public bool showAimDebug = true;

    GUIStyle style;

    void Start()
    {
        if (interactor == null) interactor = GetComponent<PlayerInteractor>();
        if (interactor == null) interactor = FindFirstObjectByType<PlayerInteractor>();
        if (lockCursor) SetLocked(true);
    }

    void Update()
    {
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
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.UpperCenter };
            style.normal.textColor = Color.white;
        }

        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        bool active = interactor.HoverGrabbable != null || interactor.HoverInteractable != null || interactor.TargetSlot != null;
        DrawCrosshair(cx, cy, active);

        string line1 = "", line2 = "";
        if (interactor.Held == null)
        {
            if (interactor.HoverGrabbable != null) line1 = $"[左鍵 / F / ✕] 拿起 {interactor.HoverGrabbable.Label}";
        }
        else
        {
            string target = interactor.TargetSlot != null ? $"放到 {interactor.TargetSlot.slotName}"
                          : interactor.HasSurface ? "放在這裡" : "放開";
            var pot = interactor.Held.GetComponent<Teapot>();
            if (pot != null)   // 茶壺：旁邊有空杯 = 倒茶；還沒倒過 = 不能放下
                target = pot.CanPutDown ? target : "";
            line1 = string.IsNullOrEmpty(target) ? $"手上：{interactor.Held.Label}"
                                                 : $"手上：{interactor.Held.Label}    [左鍵 / F / ✕] {target}";
            if (pot != null && !pot.IsPouring && pot.NearCup != null) line2 = "[右鍵 / R / □] 倒茶";
        }
        if (interactor.HoverInteractable != null)
        {
            bool condiment = interactor.Held != null && interactor.Held.GetComponent<Condiment>() != null;
            if (condiment)
                line1 = $"手上：{interactor.Held.Label}    [左鍵 / F / ✕] {interactor.HoverInteractable.PromptFor(interactor)}";
            else
                line2 = $"[右鍵 / R / □] {interactor.HoverInteractable.PromptFor(interactor)}";
        }

        var r = new Rect(0, cy + crosshairSize + 8, Screen.width, 30);
        Shadowed(r, line1);
        r.y += 30;
        Shadowed(r, line2);

        if (showAimDebug)
            GUI.Label(new Rect(10, Screen.height - 34, 1200, 30), interactor.AimDebug);
        GUI.Label(new Rect(10, 10, 800, 30), "WASD / 左搖桿：走路    滑鼠 / 右搖桿：轉頭    Esc：放開滑鼠 / 鎖回滑鼠");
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
