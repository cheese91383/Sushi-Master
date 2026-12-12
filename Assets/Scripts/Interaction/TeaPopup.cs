using UnityEngine;
using UnityEngine.UI;

// 茶杯上方的小提示（World Space，VR 也看得到）：倒茶中… / ！倒完了！
// Teapot 會自己產生，不用放在場景裡。
public class TeaPopup : MonoBehaviour
{
    Text label;
    CanvasGroup group;
    RectTransform rect;
    Transform follow;
    float height, life, age;
    bool pop;

    static Font fallbackFont;

    public static TeaPopup Create(Font font)
    {
        var go = new GameObject("TeaPopup", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 50;
        var p = go.AddComponent<TeaPopup>();
        p.group = go.GetComponent<CanvasGroup>();
        p.rect = (RectTransform)go.transform;
        p.rect.sizeDelta = new Vector2(360f, 96f);
        p.rect.localScale = Vector3.one * 0.0007f;          // 360 px ≈ 25 cm

        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(go.transform, false);
        Stretch((RectTransform)bg.transform);
        bg.GetComponent<Image>().color = new Color32(34, 29, 32, 220);

        var text = new GameObject("Label", typeof(RectTransform), typeof(Text));
        text.transform.SetParent(go.transform, false);
        Stretch((RectTransform)text.transform);
        p.label = text.GetComponent<Text>();
        p.label.font = font != null ? font : DefaultFont();
        p.label.fontSize = 48;
        p.label.fontStyle = FontStyle.Bold;
        p.label.alignment = TextAnchor.MiddleCenter;
        p.label.color = new Color32(255, 244, 222, 255);
        p.label.supportRichText = true;
        p.label.horizontalOverflow = HorizontalWrapMode.Overflow;

        go.SetActive(false);
        return p;
    }

    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    // 沒指定字型：用系統的中文字型（Windows 微軟正黑體…），再不行用 Unity 內建
    static Font DefaultFont()
    {
        if (fallbackFont == null)
            fallbackFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft JhengHei", "Noto Sans TC", "PingFang TC", "Microsoft YaHei" }, 48);
        if (fallbackFont == null)
            fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return fallbackFont;
    }

    // life <= 0：一直顯示到 Hide()；popIn：跳出來的動畫
    public void Show(Transform target, float aboveY, string text, float life, bool popIn)
    {
        follow = target;
        height = aboveY;
        label.text = text;
        this.life = life;
        pop = popIn;
        age = 0f;
        group.alpha = 1f;
        gameObject.SetActive(true);
        LateUpdate();
    }

    public void Hide() { gameObject.SetActive(false); }

    void LateUpdate()
    {
        if (follow == null) { Hide(); return; }
        age += Time.deltaTime;

        float rise = pop ? Mathf.Min(age, 0.4f) * 0.08f : 0f;
        transform.position = follow.position + Vector3.up * (height + rise);

        var cam = Camera.main;
        if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);

        float s = 1f;
        if (pop)   // 0 → 1.25 → 1
        {
            float t = Mathf.Clamp01(age / 0.25f);
            s = t < 0.6f ? Mathf.Lerp(0f, 1.25f, t / 0.6f) : Mathf.Lerp(1.25f, 1f, (t - 0.6f) / 0.4f);
        }
        rect.localScale = Vector3.one * 0.0007f * s;

        if (life > 0f)
        {
            float fade = 0.4f;
            group.alpha = Mathf.Clamp01((life - age) / fade);
            if (age >= life) Hide();
        }
    }
}
