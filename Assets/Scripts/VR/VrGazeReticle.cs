using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

// VR 的視線準心 + 提示字（電腦版的 InteractionDebugHUD 是 OnGUI，VR 裡看不到）。
// VrRuntime 在 VR 時自動掛到有 PlayerInteractor 的攝影機上，電腦版不會出現。
//
//   ・視線正中間一個小白點，落在你看著的東西表面上（不會一眼近一眼遠，看起來不會疊兩個）
//   ・看到拿得起 / 能用的東西：外面多一圈金色光圈，白點變金色
//   ・下面一行深色小膠囊：「× 拿起 鮭魚」「□ 倒茶」（用 ×，✕ 很多字型沒有）…（設定選單關掉提示字時只剩圓點）
// 大小用「視角幾度」算，不管看多遠都一樣大。
[DefaultExecutionOrder(10001)]
public class VrGazeReticle : MonoBehaviour
{
    [Tooltip("白點直徑（度）")]
    public float dotDegrees = 0.45f;
    [Tooltip("指到東西時金色光圈直徑（度）")]
    public float ringDegrees = 1.6f;
    [Tooltip("提示字高度（度）")]
    public float textDegrees = 1.3f;
    [Tooltip("提示字在白點下面多少（度）")]
    public float hintBelowDegrees = 2.6f;
    public float minDistance = 0.35f;
    public float maxDistance = 4f;

    static readonly Color32 Gold = new Color32(0xFF, 0xD4, 0x8D, 0xFF);
    static readonly Color32 Pill = new Color32(20, 15, 18, 200);

    PlayerInteractor interactor;
    Camera cam;
    Canvas canvas;
    RectTransform root;
    Image shadow, dot, ring;
    RectTransform[] rows;
    Image[] pills;
    Text[] texts;
    float distance = 1.5f;
    float ringAmount;
    readonly string[] shown = { null, null };

    const float PerDegree = 100f;   // 畫布上 100 單位 = 視角 1 度

    void Start()
    {
        interactor = GetComponent<PlayerInteractor>();
        if (interactor == null) interactor = FindFirstObjectByType<PlayerInteractor>();
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        Build();
        Application.onBeforeRender += Follow;
    }

    void OnDestroy()
    {
        Application.onBeforeRender -= Follow;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void Build()
    {
        var go = new GameObject("VR Gaze Reticle", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = cam;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 1f;
        root = (RectTransform)go.transform;
        root.sizeDelta = new Vector2(1000f, 1000f);

        shadow = Circle("Shadow", VrUi.Disc, new Color(0f, 0f, 0f, 0.45f));
        ring = Circle("Ring", VrUi.Ring, Gold);
        dot = Circle("Dot", VrUi.Disc, Color.white);

        var font = HeadLockedPanel.ChineseFont();
        rows = new RectTransform[2];
        pills = new Image[2];
        texts = new Text[2];
        for (int i = 0; i < 2; i++)
        {
            var row = new GameObject("Hint" + i, typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(root, false);
            rows[i] = row;

            pills[i] = new GameObject("Pill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            pills[i].rectTransform.SetParent(row, false);
            pills[i].sprite = PillSprite();
            pills[i].type = Image.Type.Sliced;
            pills[i].color = Pill;
            pills[i].raycastTarget = false;

            texts[i] = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            texts[i].rectTransform.SetParent(row, false);
            texts[i].font = font;
            texts[i].fontSize = Mathf.RoundToInt(textDegrees * PerDegree * 0.62f);
            texts[i].color = Color.white;
            texts[i].alignment = TextAnchor.MiddleCenter;
            texts[i].supportRichText = true;
            texts[i].horizontalOverflow = HorizontalWrapMode.Overflow;
            texts[i].verticalOverflow = VerticalWrapMode.Overflow;
            texts[i].raycastTarget = false;
        }
        VrUi.DrawOnTop(go);
        canvas.enabled = false;
    }

    Image Circle(string name, Sprite sprite, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(root, false);
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static Sprite pill;
    static Sprite PillSprite()
    {
        if (pill != null) return pill;
        var tex = VrUi.Disc.texture;
        pill = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, new Vector4(60, 60, 60, 60));
        return pill;
    }

    void Update()
    {
        if (canvas == null || interactor == null) return;
        bool on = VrRuntime.Active && InteractionDebugHUD.InGameplay();
        canvas.enabled = on;
        if (!on) return;

        bool active = interactor.HoverGrabbable != null || interactor.HoverInteractable != null || interactor.TargetSlot != null;
        ringAmount = Mathf.MoveTowards(ringAmount, active ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        float ease = 1f - (1f - ringAmount) * (1f - ringAmount);

        Size(shadow, dotDegrees * 1.5f);
        Size(dot, dotDegrees * Mathf.Lerp(1f, 1.15f, ease));
        dot.color = Color.Lerp(Color.white, Gold, ease);
        Size(ring, ringDegrees * Mathf.Lerp(0.6f, 1f, ease));
        var rc = ring.color; rc.a = ease; ring.color = rc;

        InteractionDebugHUD.Prompts(interactor, "×", "□", out string line1, out string line2);
        if (!InteractionDebugHUD.ShowPromptText) line1 = line2 = "";
        SetRow(0, line1, -hintBelowDegrees);
        SetRow(1, line2, -hintBelowDegrees - textDegrees * 1.45f);

        // 白點落在看著的東西上（沿著視線方向量距離）
        Vector3 to = interactor.AimPoint - cam.transform.position;
        float d = Mathf.Clamp(Vector3.Dot(to, cam.transform.forward) * 0.97f, minDistance, maxDistance);
        distance = Mathf.Lerp(distance, d, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
    }

    void Size(Image img, float degrees) => img.rectTransform.sizeDelta = Vector2.one * degrees * PerDegree;

    void SetRow(int i, string text, float yDegrees)
    {
        bool has = !string.IsNullOrEmpty(text);
        rows[i].gameObject.SetActive(has);
        if (!has) { shown[i] = null; return; }
        if (shown[i] != text)
        {
            shown[i] = text;
            // [×] 拿起 → 金色粗體的 ×，後面白字
            texts[i].text = Regex.Replace(text, @"\[(.*?)\]", "<color=#FFD48D><b>$1</b></color>");
        }
        float h = textDegrees * PerDegree;
        float w = texts[i].preferredWidth + h * 0.9f;
        rows[i].anchoredPosition = new Vector2(0f, yDegrees * PerDegree);
        pills[i].rectTransform.sizeDelta = new Vector2(w, h);
        pills[i].pixelsPerUnitMultiplier = 120f / h;   // 兩端剛好是半圓
        texts[i].rectTransform.sizeDelta = new Vector2(w, h);
    }

    // 最後一刻（頭部追蹤更新之後）才擺位置，跟頭轉不會慢一拍
    void Follow()
    {
        if (canvas == null || !canvas.enabled || cam == null) return;
        var head = cam.transform;
        root.SetPositionAndRotation(head.position + head.forward * distance, head.rotation);
        root.localScale = Vector3.one * (distance * Mathf.Tan(Mathf.Deg2Rad) / PerDegree);
    }
}
