
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Events;
using System.Collections.Generic;

public class TeaPouringController : MonoBehaviour
{
    [Header("面板位置")]
    public Vector3 panelPosition =
        new Vector3(1.95f, 1.25f, 2f);

    public Vector3 panelRotation =
        new Vector3(0, 90, 0);

    public float panelScale = 0.001f;

    [Header("倒茶設定")]
    public float pourSpeed = 0.25f;
    public float targetLevel = 0.8f;
    public float perfectTolerance = 0.05f;
    public float normalTolerance = 0.15f;

    [Header("3D 茶壺（選填）")]
    public Transform physicalPot;
    public Vector3 tiltAxis = Vector3.forward;
    public float maxTilt = 65f;

    [Header("音效（選填）")]
    public AudioSource audioSource;
    public AudioClip pourSound;

    [Header("評分回傳")]
    public UnityEvent<float> onCompleted =
        new UnityEvent<float>();

    public UnityEvent<string> onFeedback =
        new UnityEvent<string>();

    private RectTransform panel;
    private RectTransform pot;
    private RectTransform stream;

    private Image liquid;
    private Image progress;
    private Image streamImage;

    private Text feedback;
    private Text percentage;

    private Font uiFont;
    private Quaternion potStartRotation;

    private float level;
    private float tilt;
    private bool wasPouring;
    private bool completed;

    private List<Object> generatedAssets =
        new List<Object>();

    private Color teaColor =
        new Color(0.68f, 0.77f, 0.28f);

    void Start()
    {
        uiFont = Resources.GetBuiltinResource<Font>(
            "LegacyRuntime.ttf"
        );

        if (physicalPot != null)
            potStartRotation = physicalPot.localRotation;

        CreatePanel();
        ResetTea();
    }

    void Update()
    {
        // 鍵盤重置
        if (Keyboard.current != null &&
            Keyboard.current.tKey.wasPressedThisFrame)
        {
            ResetTea();
        }

        // 手把三角鍵重置
        if (Gamepad.current != null &&
            Gamepad.current.buttonNorth.wasPressedThisFrame)
        {
            ResetTea();
        }

        float pressure = 0f;

        if (!completed)
        {
            // 鍵盤測試
            if (Keyboard.current != null &&
                Keyboard.current.kKey.isPressed)
            {
                pressure = 1f;
            }

            // PS4 R2 類比控制
            if (Gamepad.current != null)
            {
                pressure = Mathf.Max(
                    pressure,
                    Gamepad.current.rightTrigger.ReadValue()
                );
            }
        }

        if (pressure < 0.05f)
            pressure = 0f;

        bool pouring = pressure > 0f;

        // 傾斜動畫
        tilt = Mathf.MoveTowards(
            tilt,
            pressure,
            Time.deltaTime * 4f
        );

        pot.localRotation = Quaternion.Euler(
            0, 0, tilt * maxTilt
        );

        if (physicalPot != null)
        {
            physicalPot.localRotation =
                potStartRotation *
                Quaternion.AngleAxis(
                    tilt * maxTilt,
                    tiltAxis
                );
        }

        if (pouring)
        {
            level += pressure *
                pourSpeed * Time.deltaTime;

            level = Mathf.Min(level, 1.2f);

            if (level > 1f)
            {
                feedback.text = "OVERFLOW!";
                feedback.color = new Color(
                    0.8f, 0.2f, 0.15f
                );
            }
            else
            {
                feedback.text = "Pouring...";
                feedback.color = Color.white;
            }

            if (!wasPouring &&
                audioSource != null &&
                pourSound != null)
            {
                audioSource.clip = pourSound;
                audioSource.loop = true;
                audioSource.Play();
            }
        }

        UpdateVisuals(pouring, pressure);

        // 放開 R2 或 K 後結算
        if (wasPouring && !pouring && !completed)
        {
            FinishPour();
        }

        wasPouring = pouring;
    }

    void FinishPour()
    {
        completed = true;

        if (audioSource != null)
            audioSource.Stop();

        float error = Mathf.Abs(level - targetLevel);
        float score;
        string result;

        if (level > 1f)
        {
            score = 0f;
            result = "OVERFLOW!";
            feedback.color = new Color(
                1f, 0.35f, 0.25f
            );
        }
        else if (error <= perfectTolerance)
        {
            score = 100f;
            result = "PERFECT!";
            feedback.color = new Color(
                0.95f, 0.8f, 0.35f
            );
        }
        else if (error <= normalTolerance)
        {
            score = 60f;
            result = "NORMAL";
            feedback.color = Color.white;
        }
        else
        {
            score = 0f;
            result = level < targetLevel
                ? "TOO LITTLE!"
                : "TOO MUCH!";

            feedback.color = new Color(
                1f, 0.4f, 0.3f
            );
        }

        feedback.text =
            result + "   " + score.ToString("F0") + " pts";

        onFeedback.Invoke(result);
        onCompleted.Invoke(score);

        Debug.Log(
            "Tea result: " + result +
            " | Level: " + (level * 100f).ToString("F1") +
            "% | Score: " + score
        );
    }

    public void ResetTea()
    {
        level = 0f;
        tilt = 0f;
        completed = false;
        wasPouring = false;

        if (audioSource != null)
            audioSource.Stop();

        if (physicalPot != null)
            physicalPot.localRotation = potStartRotation;

        feedback.text = "Hold R2 / K to pour";
        feedback.color = Color.white;

        pot.localRotation = Quaternion.identity;

        UpdateVisuals(false, 0f);
    }

    void UpdateVisuals(bool pouring, float pressure)
    {
        float visibleLevel = Mathf.Clamp01(level);

        liquid.fillAmount = visibleLevel;

        progress.rectTransform.sizeDelta =
            new Vector2(400f * visibleLevel, 12);

        progress.rectTransform.anchoredPosition =
            new Vector2(-200f + 200f * visibleLevel, -193);

        percentage.text =
            (level * 100f).ToString("F0") + "%";

        stream.gameObject.SetActive(pouring);

        if (pouring)
        {
            // 取得旋轉後的壺嘴位置
            Vector3 tipWorld = pot.TransformPoint(
                new Vector3(-104f, -18f, 0)
            );

            Vector3 tipLocal =
                panel.InverseTransformPoint(tipWorld);

            Vector2 start = new Vector2(
                tipLocal.x, tipLocal.y
            );

            Vector2 end = new Vector2(
                0, -130f + 180f * visibleLevel
            );

            Vector2 direction = end - start;

            stream.anchoredPosition =
                (start + end) / 2f;

            stream.sizeDelta = new Vector2(
                direction.magnitude,
                5f + pressure * 12f
            );

            float angle = Mathf.Atan2(
                direction.y, direction.x
            ) * Mathf.Rad2Deg;

            stream.localRotation =
                Quaternion.Euler(0, 0, angle);

            float wave = Mathf.Sin(
                Time.time * 18f
            ) * 0.08f;

            streamImage.color = new Color(
                teaColor.r + wave,
                teaColor.g,
                teaColor.b,
                0.95f
            );
        }
    }

    void CreatePanel()
    {
        // 自動建立 World Space Canvas
        GameObject canvasObject = new GameObject(
            "TeaCanvas",
            typeof(RectTransform),
            typeof(Canvas)
        );

        canvasObject.transform.SetParent(
            transform, false
        );

        Canvas canvas =
            canvasObject.GetComponent<Canvas>();

        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;

        panel =
            canvasObject.GetComponent<RectTransform>();

        panel.sizeDelta = new Vector2(600, 500);
        panel.localPosition = panelPosition;

        panel.localRotation =
            Quaternion.Euler(panelRotation);

        panel.localScale =
            Vector3.one * panelScale;

        // 外框
        AddImage(
            "WoodFrame",
            new Vector2(600, 500),
            Vector2.zero,
            new Color(0.42f, 0.25f, 0.12f)
        );

        // 背景
        AddImage(
            "Background",
            new Vector2(576, 476),
            Vector2.zero,
            new Color(0.94f, 0.89f, 0.78f)
        );

        // 日式格線
        Color gridColor =
            new Color(0.65f, 0.55f, 0.4f, 0.12f);

        for (int x = -250; x <= 250; x += 50)
        {
            AddImage(
                "GridVertical",
                new Vector2(1, 330),
                new Vector2(x, 10),
                gridColor
            );
        }

        for (int y = -150; y <= 150; y += 50)
        {
            AddImage(
                "GridHorizontal",
                new Vector2(550, 1),
                new Vector2(0, y),
                gridColor
            );
        }

        // 標題
        AddImage(
            "TitleBar",
            new Vector2(576, 65),
            new Vector2(0, 205),
            new Color(0.35f, 0.23f, 0.14f)
        );

        AddText(
            "Title",
            "GREEN TEA",
            new Vector2(0, 214),
            30,
            Color.white
        );

        AddText(
            "Subtitle",
            "Pour to the right level",
            new Vector2(0, 190),
            16,
            new Color(0.95f, 0.85f, 0.65f)
        );

        // 杯子剖面
        Sprite cupSprite = CreateCupSprite(false);

        Image cup = AddImage(
            "CupSection",
            new Vector2(240, 220),
            new Vector2(0, -40),
            Color.white
        );

        cup.sprite = cupSprite;

        // 水流
        streamImage = AddImage(
            "TeaStream",
            new Vector2(10, 10),
            Vector2.zero,
            teaColor
        );

        stream = streamImage.rectTransform;

        // 杯內茶水
        liquid = AddImage(
            "TeaLiquid",
            new Vector2(196, 180),
            new Vector2(0, -40),
            teaColor
        );

        liquid.sprite = CreateCupSprite(true);
        liquid.type = Image.Type.Filled;
        liquid.fillMethod = Image.FillMethod.Vertical;
        liquid.fillOrigin = 0;
        liquid.fillAmount = 0f;

        // 八分滿虛線
        float targetY = -130f + 180f * targetLevel;

        for (int i = 0; i < 10; i++)
        {
            AddImage(
                "TargetDash",
                new Vector2(13, 3),
                new Vector2(-81 + i * 18, targetY),
                Color.white
            );
        }

        AddText(
            "TargetLabel",
            (targetLevel * 100f).ToString("F0") + "%",
            new Vector2(150, targetY),
            22,
            new Color(0.3f, 0.45f, 0.2f)
        );

        // 茶壺
        Image potImage = AddImage(
            "Teapot",
            new Vector2(220, 135),
            new Vector2(165, 100),
            Color.white
        );

        potImage.sprite = CreatePotSprite();
        pot = potImage.rectTransform;

        // 水量百分比
        percentage = AddText(
            "Percentage",
            "0%",
            new Vector2(0, -163),
            25,
            new Color(0.25f, 0.35f, 0.18f)
        );

        // 進度條
        AddImage(
            "ProgressBackground",
            new Vector2(400, 12),
            new Vector2(0, -193),
            new Color(0.65f, 0.6f, 0.48f)
        );

        progress = AddImage(
            "ProgressFill",
            new Vector2(0, 12),
            new Vector2(-200, -193),
            teaColor
        );

        AddImage(
            "ProgressTarget",
            new Vector2(3, 20),
            new Vector2(-200 + 400 * targetLevel, -193),
            Color.white
        );

        // 評分區域
        AddImage(
            "FeedbackBar",
            new Vector2(576, 42),
            new Vector2(0, -216),
            new Color(0.35f, 0.23f, 0.14f)
        );

        feedback = AddText(
            "Feedback",
            "Ready",
            new Vector2(0, -211),
            22,
            Color.white
        );

        AddText(
            "Controls",
            "Release: Finish   T / Triangle: Reset",
            new Vector2(0, -228),
            13,
            new Color(0.95f, 0.85f, 0.65f)
        );
    }

    Image AddImage(
        string objectName,
        Vector2 size,
        Vector2 position,
        Color color)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Image)
        );

        obj.transform.SetParent(panel, false);

        RectTransform rect =
            obj.GetComponent<RectTransform>();

        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        Image image = obj.GetComponent<Image>();

        image.color = color;
        image.raycastTarget = false;

        return image;
    }

    Text AddText(
        string objectName,
        string content,
        Vector2 position,
        int fontSize,
        Color color)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Text)
        );

        obj.transform.SetParent(panel, false);

        RectTransform rect =
            obj.GetComponent<RectTransform>();

        rect.sizeDelta = new Vector2(550, 35);
        rect.anchoredPosition = position;

        Text text = obj.GetComponent<Text>();

        text.font = uiFont;
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;

        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;

        return text;
    }

    // 生成有弧度的剖面杯與茶水形狀
    Sprite CreateCupSprite(bool waterOnly)
    {
        int width = 240;
        int height = 220;

        Texture2D tex = new Texture2D(
            width, height,
            TextureFormat.RGBA32, false
        );

        tex.filterMode = FilterMode.Bilinear;

        Color clear = new Color(0, 0, 0, 0);
        Color ceramic = new Color(0.20f, 0.30f, 0.26f);
        Color inside = new Color(0.29f, 0.36f, 0.30f);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = Mathf.Abs(
                    x / (float)(width - 1) * 2f - 1f
                );

                float v =
                    y / (float)(height - 1);

                float outerWidth =
                    Mathf.Lerp(0.65f, 0.96f, v);

                if (v < 0.18f)
                {
                    outerWidth *= Mathf.Lerp(
                        0.65f, 1f, v / 0.18f
                    );
                }

                if (waterOnly)
                {
                    float innerWidth =
                        Mathf.Lerp(0.62f, 0.99f, v);

                    if (v < 0.12f)
                    {
                        innerWidth *= Mathf.Lerp(
                            0.65f, 1f, v / 0.12f
                        );
                    }

                    tex.SetPixel(
                        x, y,
                        u < innerWidth
                            ? Color.white : clear
                    );
                }
                else
                {
                    Color pixel = clear;

                    if (u < outerWidth)
                        pixel = ceramic;

                    float innerWidth =
                        Mathf.Lerp(0.51f, 0.80f, v);

                    if (v > 0.09f && u < innerWidth)
                        pixel = inside;

                    if (v > 0.94f && u < outerWidth &&
                        u > innerWidth)
                    {
                        pixel = new Color(
                            0.38f, 0.50f, 0.42f
                        );
                    }

                    tex.SetPixel(x, y, pixel);
                }
            }
        }

        tex.Apply();

        return MakeSprite(tex);
    }

    // 生成茶壺圖形
    Sprite CreatePotSprite()
    {
        int width = 220;
        int height = 135;

        Texture2D tex = new Texture2D(
            width, height,
            TextureFormat.RGBA32, false
        );

        tex.filterMode = FilterMode.Bilinear;

        Color clear = new Color(0, 0, 0, 0);
        Color blue = new Color(0.20f, 0.40f, 0.48f);
        Color dark = new Color(0.12f, 0.25f, 0.30f);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Color pixel = clear;

                float body =
                    Mathf.Pow((x - 132f) / 55f, 2) +
                    Mathf.Pow((y - 58f) / 40f, 2);

                float handle =
                    Mathf.Pow((x - 188f) / 29f, 2) +
                    Mathf.Pow((y - 67f) / 34f, 2);

                if (handle < 1f && handle > 0.50f)
                    pixel = dark;

                if (body < 1f)
                {
                    float light =
                        Mathf.Clamp01(y / 135f);

                    pixel = Color.Lerp(
                        dark, blue, light + 0.3f
                    );
                }

                // 壺嘴
                if (x >= 6 && x <= 100)
                {
                    float center =
                        Mathf.Lerp(49, 43, (x - 6) / 94f);

                    float thickness =
                        Mathf.Lerp(9, 19, (x - 6) / 94f);

                    if (Mathf.Abs(y - center) < thickness)
                        pixel = blue;
                }

                // 壺蓋
                if (
                    Mathf.Pow((x - 132f) / 39f, 2) +
                    Mathf.Pow((y - 99f) / 8f, 2) < 1f
                )
                {
                    pixel = dark;
                }

                // 壺蓋把手
                if (
                    Mathf.Pow((x - 132f) / 11f, 2) +
                    Mathf.Pow((y - 113f) / 9f, 2) < 1f
                )
                {
                    pixel = blue;
                }

                tex.SetPixel(x, y, pixel);
            }
        }

        tex.Apply();

        return MakeSprite(tex);
    }

    Sprite MakeSprite(Texture2D texture)
    {
        Sprite sprite = Sprite.Create(
            texture,
            new Rect(
                0, 0, texture.width, texture.height
            ),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect
        );

        generatedAssets.Add(sprite);
        generatedAssets.Add(texture);

        return sprite;
    }

    void OnDestroy()
    {
        if (panel != null)
            Destroy(panel.gameObject);

        foreach (Object asset in generatedAssets)
        {
            if (asset != null)
                Destroy(asset);
        }
    }
}
