using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// VR 用的淡入淡出（整個視野變黑 / 變亮）。蓋在眼睛前面 0.15m 的黑幕，永遠畫在最上層。
// 例如開場：黑幕 → 玩家瞬間換到吧台 → 淡出，不用移動鏡頭（VR 裡鏡頭自己移動很容易暈）。
public static class VrFade
{
    static Image curtain;
    static Canvas curtainCanvas;   // 直接記住畫布：畫布關掉時 Image.canvas 會變成 null

    static Image Curtain()
    {
        var cam = Camera.main;
        if (curtain != null)
        {
            if (cam != null && curtainCanvas.transform.parent != cam.transform) Attach(curtainCanvas.transform, cam.transform);
            return curtain;
        }
        var go = new GameObject("VR Fade", typeof(RectTransform), typeof(Canvas));
        var canvas = go.GetComponent<Canvas>();
        curtainCanvas = canvas;
        canvas.renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)go.transform;
        rect.sizeDelta = new Vector2(100f, 100f);
        if (cam != null) Attach(rect, cam.transform);

        curtain = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rt = curtain.rectTransform;
        rt.SetParent(rect, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        curtain.color = new Color(0f, 0f, 0f, 0f);
        curtain.raycastTarget = false;
        curtain.material = VrUi.OnTopMaterial;
        canvas.enabled = false;
        return curtain;
    }

    static void Attach(Transform rect, Transform cam)
    {
        rect.SetParent(cam, false);
        rect.localPosition = new Vector3(0f, 0f, 0.15f);
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one * 0.02f;   // 100 單位 × 0.02 = 2m 寬，0.15m 前面，整個視野都蓋住
    }

    public static bool IsBlack => curtain != null && curtainCanvas.enabled && curtain.color.a > 0.99f;

    // 漸變到 alpha（1 = 全黑、0 = 看得到），用不受暫停影響的時間
    public static IEnumerator To(float alpha, float seconds)
    {
        var img = Curtain();
        curtainCanvas.enabled = true;
        float from = img.color.a;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            img.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, alpha, Mathf.SmoothStep(0f, 1f, t / seconds)));
            yield return null;
        }
        img.color = new Color(0f, 0f, 0f, alpha);
        if (alpha <= 0f) curtainCanvas.enabled = false;
    }
}
