using UnityEngine;
using UnityEngine.UI;

// 把 World Space 面板擺在鏡頭前固定位置（跟著頭走的 HUD）。
// 不用 Screen Space Overlay，之後換 VR 頭盔一樣看得到。
// 擺法跟 BusinessScoreView / BusinessHudPlacement 一樣：用視野比例決定大小和位置。
internal static class HeadLockedPanel
{
    // anchor：(0,0) 左下、(0.5,0.5) 正中、(1,1) 右上；margin：離視野邊緣多少（視野比例）
    // size：面板最多佔視野多少（寬、高的比例），會等比例縮放塞進去
    public static void Place(Canvas canvas, Camera camera, Vector2 anchor, Vector2 margin, Vector2 size, float distance)
    {
        if (canvas == null || camera == null) return;
        if (canvas.worldCamera != camera) canvas.worldCamera = camera;

        distance = Mathf.Max(distance, camera.nearClipPlane + 0.05f);
        Vector3 bottomLeft = ViewportToWorld(camera, new Vector3(0f, 0f, distance));
        Vector3 topRight = ViewportToWorld(camera, new Vector3(1f, 1f, distance));
        Vector3 diagonal = topRight - bottomLeft;
        float worldWidth = Vector3.Dot(diagonal, camera.transform.right);
        float worldHeight = Vector3.Dot(diagonal, camera.transform.up);

        var rect = (RectTransform)canvas.transform;
        Vector2 pixels = rect.rect.size;
        if (pixels.x <= 0f || pixels.y <= 0f || worldWidth <= 0f || worldHeight <= 0f) return;

        float scale = Mathf.Min(worldWidth * size.x / pixels.x, worldHeight * size.y / pixels.y);
        float halfW = pixels.x * scale / (2f * worldWidth);
        float halfH = pixels.y * scale / (2f * worldHeight);
        float x = Axis(anchor.x, margin.x, halfW);
        float y = Axis(anchor.y, margin.y, halfH);

        rect.SetPositionAndRotation(ViewportToWorld(camera, new Vector3(x, y, distance)), camera.transform.rotation);
        float parentScale = rect.parent == null ? 1f : rect.parent.lossyScale.x;
        rect.localScale = Vector3.one * (scale / parentScale);
    }

    // VR（Cardboard）可以舒服看到的範圍（度）。鏡頭本身的 Viewport 在 VR 裡是「兩隻眼睛合起來」的超寬畫面，
    // 直接用的話角落的 HUD 會跑到鏡片外面看不到，所以 VR 時改用這個虛擬的視野來算位置。
    public static float VrViewWidthDegrees = 58f;
    public static float VrViewHeightDegrees = 50f;

    // 跟 Camera.ViewportToWorldPoint 一樣（x、y 是 0~1 的視野比例，z 是距離），VR 時用上面的虛擬視野
    public static Vector3 ViewportToWorld(Camera camera, Vector3 vp)
    {
        if (!UnityEngine.XR.XRSettings.isDeviceActive) return camera.ViewportToWorldPoint(vp);
        float w = Mathf.Tan(VrViewWidthDegrees * 0.5f * Mathf.Deg2Rad) * 2f;
        float h = Mathf.Tan(VrViewHeightDegrees * 0.5f * Mathf.Deg2Rad) * 2f;
        var local = new Vector3((vp.x - 0.5f) * w * vp.z, (vp.y - 0.5f) * h * vp.z, vp.z);
        return camera.transform.position + camera.transform.rotation * local;
    }

    // 跟 Camera.WorldToViewportPoint 一樣，VR 時用上面的虛擬視野
    public static Vector3 WorldToViewport(Camera camera, Vector3 world)
    {
        if (!UnityEngine.XR.XRSettings.isDeviceActive) return camera.WorldToViewportPoint(world);
        var local = Quaternion.Inverse(camera.transform.rotation) * (world - camera.transform.position);
        float w = Mathf.Tan(VrViewWidthDegrees * 0.5f * Mathf.Deg2Rad) * 2f;
        float h = Mathf.Tan(VrViewHeightDegrees * 0.5f * Mathf.Deg2Rad) * 2f;
        float z = Mathf.Abs(local.z) < 0.0001f ? 0.0001f : local.z;
        return new Vector3(local.x / (w * z) + 0.5f, local.y / (h * z) + 0.5f, local.z);
    }

    static float Axis(float anchor, float margin, float half)
    {
        if (anchor < 0.25f) return margin + half;
        if (anchor > 0.75f) return 1f - margin - half;
        return anchor;
    }

    // 文字欄（置中 / 靠左），回傳 Text 方便之後改字
    public static Text Label(RectTransform parent, string name, Font font, Rect bounds, int size, Color32 color,
                             TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
    {
        var text = WorldSpacePanel.AddText(parent, name, font, bounds, size, color);
        text.alignment = align;
        text.supportRichText = true;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        if (bold) text.fontStyle = FontStyle.Bold;
        return text;
    }

    // 中文字型：系統的微軟正黑體 / Noto Sans TC，沒有就用 Unity 內建（中文會變方塊）
    public static Font ChineseFont()
    {
        var font = WorldSpacePanel.FindTraditionalChineseFont("操作說明過關重新開始下一");
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    public static void Freeze(bool on)
    {
        var input = InteractionInput.Instance;
        if (input != null) input.enabled = !on;
    }
}

// 新的 HUD 面板（操作說明、結算、下一步提示用）
//   電腦（沒有戴 VR 頭盔）：Screen Space Overlay，顏色不會被場景的後製（色調映射）弄淡
//   VR 頭盔啟動時：World Space、固定在鏡頭前（HeadLockedPanel.Place），頭盔裡看得到
// 內容都放在 Root 底下，座標用「左上角為原點、往下為正」（跟 WorldSpacePanel.Place 一樣）。
internal sealed class HudPanel
{
    public readonly Canvas Canvas;
    public readonly RectTransform Root;
    readonly bool overlay;
    readonly Vector2 size;
    bool drawnOnTop;

    public static bool UseOverlay => !UnityEngine.XR.XRSettings.isDeviceActive;

    public HudPanel(string name, Vector2 size, Color32 color, int sortingOrder = 40)
    {
        this.size = size;
        overlay = UseOverlay;
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas = go.GetComponent<Canvas>();
        var rect = (RectTransform)go.transform;
        if (overlay)
        {
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = sortingOrder;
        }
        else
        {
            Canvas.renderMode = RenderMode.WorldSpace;
            rect.sizeDelta = size;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        }
        Root = WorldSpacePanel.AddImage(rect, "Panel", new Rect(0f, 0f, size.x, size.y), color).rectTransform;
        Canvas.enabled = false;
    }

    public bool Visible
    {
        get => Canvas.enabled;
        set { if (Canvas.enabled != value) Canvas.enabled = value; }
    }

    public void Destroy()
    {
        if (Canvas != null) Object.Destroy(Canvas.gameObject);
    }

    // 參數跟 HeadLockedPanel.Place 一樣（視野比例）
    public void Place(Camera camera, Vector2 anchor, Vector2 margin, Vector2 viewSize, float distance)
    {
        if (!overlay)
        {
            if (!drawnOnTop) { drawnOnTop = true; VrUi.DrawOnTop(Canvas.gameObject); }   // VR：靠近牆壁、櫃台也不會被擋住
            HeadLockedPanel.Place(Canvas, camera, anchor, margin, viewSize, distance);
            return;
        }

        float sw = Screen.width, sh = Screen.height;
        if (sw <= 0f || sh <= 0f) return;
        float scale = Mathf.Min(sw * viewSize.x / size.x, sh * viewSize.y / size.y);
        float halfW = size.x * scale / (2f * sw);
        float halfH = size.y * scale / (2f * sh);
        float x = anchor.x < 0.25f ? margin.x + halfW : anchor.x > 0.75f ? 1f - margin.x - halfW : anchor.x;
        float y = anchor.y < 0.25f ? margin.y + halfH : anchor.y > 0.75f ? 1f - margin.y - halfH : anchor.y;
        Root.anchorMin = Root.anchorMax = Vector2.zero;
        Root.pivot = new Vector2(0.5f, 0.5f);
        Root.anchoredPosition = new Vector2(x * sw, y * sh);
        Root.localScale = Vector3.one * scale;
    }

    // 畫一條線（座標：左上角為原點、往下為正）
    public static Image Line(RectTransform parent, Vector2 from, Vector2 to, float thickness, Color32 color)
    {
        var line = WorldSpacePanel.AddImage(parent, "Line", new Rect(from.x, from.y, 1f, thickness), color);
        var rt = line.rectTransform;
        Vector2 d = to - from;
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(from.x, -from.y);
        rt.sizeDelta = new Vector2(d.magnitude, thickness);
        rt.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        return line;
    }
}

// 選單用的按鍵（直接讀裝置，選單開著時 InteractionInput 是關掉的）
//   左右：A / D、← →、十字鍵、左搖桿    確定：Enter、F、滑鼠左鍵、×（不用 Space：舊的 LevelTester 拿 Space 開店）
internal static class MenuInput
{
    static float stickReadyAt;

    public static int Horizontal()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) return -1;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) return 1;
        }
        var pad = UnityEngine.InputSystem.Gamepad.current;
        if (pad != null)
        {
            if (pad.dpad.left.wasPressedThisFrame) return -1;
            if (pad.dpad.right.wasPressedThisFrame) return 1;
            float x = pad.leftStick.ReadValue().x;
            if (Mathf.Abs(x) < 0.3f) stickReadyAt = 0f;
            else if (Mathf.Abs(x) > 0.6f && Time.unscaledTime >= stickReadyAt)
            {
                stickReadyAt = Time.unscaledTime + 0.35f;
                return x > 0f ? 1 : -1;
            }
        }
        return 0;
    }

    public static bool Confirm()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame
                           || kb.fKey.wasPressedThisFrame))
            return true;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;
        var pad = UnityEngine.InputSystem.Gamepad.current;
        return pad != null && pad.buttonSouth.wasPressedThisFrame;
    }

    // 上下：W / S、↑ ↓、十字鍵、左搖桿（回傳 -1 = 往上）
    static float stickYReadyAt;

    public static int Vertical()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) return -1;
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) return 1;
        }
        var pad = UnityEngine.InputSystem.Gamepad.current;
        if (pad != null)
        {
            if (pad.dpad.up.wasPressedThisFrame) return -1;
            if (pad.dpad.down.wasPressedThisFrame) return 1;
            float y = pad.leftStick.ReadValue().y;
            if (Mathf.Abs(y) < 0.3f) stickYReadyAt = 0f;
            else if (Mathf.Abs(y) > 0.6f && Time.unscaledTime >= stickYReadyAt)
            {
                stickYReadyAt = Time.unscaledTime + 0.35f;
                return y > 0f ? -1 : 1;
            }
        }
        return 0;
    }

    // Esc / 手把 OPTIONS：開關設定選單
    public static bool ToggleSettings()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
        var pad = UnityEngine.InputSystem.Gamepad.current;
        return pad != null && pad.startButton.wasPressedThisFrame;
    }

    // 返回：Esc / 手把 ○
    public static bool Back()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
        var pad = UnityEngine.InputSystem.Gamepad.current;
        return pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
    }

    // H / 手把 OPTIONS：開關操作說明
    public static bool ToggleHelp()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.hKey.wasPressedThisFrame) return true;
        var pad = UnityEngine.InputSystem.Gamepad.current;
        return pad != null && pad.startButton.wasPressedThisFrame;
    }
}
