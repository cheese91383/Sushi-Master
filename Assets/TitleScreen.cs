using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TitleScreen : MonoBehaviour
{
    public Graphic prompt;          // 「Press Enter to Start」那張圖
    public IntroFlyIn flyIn;        // Main Camera
    public float fadeIn = 1.2f;
    public float fadeOut = 0.8f;
    public float blinkSpeed = 2.2f;

    CanvasGroup group;
    float shown;
    bool leaving;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
    }

    void Update()
    {
        if (leaving) return;

        shown += Time.deltaTime;
        group.alpha = Mathf.Clamp01(shown / fadeIn);

        // 提示字慢慢一明一暗
        var c = prompt.color;
        c.a = Mathf.Lerp(0.35f, 1f, (Mathf.Sin(Time.time * blinkSpeed) + 1f) * 0.5f);
        prompt.color = c;

        if (shown >= fadeIn && Pressed()) StartCoroutine(Leave());
    }

    bool Pressed()
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) return true;
        var pad = Gamepad.current;
        return pad != null && pad.buttonSouth.wasPressedThisFrame;   // 手把的 A 鍵
    }

    IEnumerator Leave()
    {
        leaving = true;
        flyIn.StartFly();
        float from = group.alpha;
        for (float t = 0f; t < fadeOut; t += Time.deltaTime)
        {
            group.alpha = Mathf.Lerp(from, 0f, t / fadeOut);
            yield return null;
        }
        gameObject.SetActive(false);
    }
}