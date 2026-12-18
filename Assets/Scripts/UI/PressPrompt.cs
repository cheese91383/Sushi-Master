using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 「Press Enter to …」提示圖：有接手把（或在 VR 裡）就換成「Press × to …」，拔掉手把會換回來。
// 圖放在 Resources/PressPrompt/（同一種白字 + 奶油色按鍵框的格式）。
public class PressPrompt : MonoBehaviour
{
    Graphic target;
    Sprite keySprite, padSprite;
    int shown = -1;

    public static bool UsePad => UnityEngine.XR.XRSettings.isDeviceActive || Gamepad.all.Count > 0;

    // 給已經是圖片的提示（標題的 Press Enter to Start）：keySprite = null 表示沿用原本那張
    public static PressPrompt Attach(Graphic graphic, string keyResource, string padResource)
    {
        if (graphic == null) return null;
        var p = graphic.GetComponent<PressPrompt>();
        if (p == null) p = graphic.gameObject.AddComponent<PressPrompt>();
        p.target = graphic;
        var image = graphic as Image;
        p.keySprite = keyResource != null ? Resources.Load<Sprite>(keyResource) : image != null ? image.sprite : null;
        p.padSprite = Resources.Load<Sprite>(padResource);
        if (p.padSprite == null) Debug.LogWarning("PressPrompt：找不到 Resources/" + padResource, graphic);
        p.shown = -1;
        p.Apply();
        return p;
    }

    // 給文字版的提示（開店的 Press Enter to Open）：把字藏起來，換成同樣格式的圖
    public static PressPrompt ReplaceText(Text text, string keyResource, string padResource)
    {
        if (text == null) return null;
        var go = new GameObject("Press Prompt", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(text.transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        float h = text.fontSize * 170f / 64f;       // 圖是 900x170，字高跟原本 64 號字差不多
        rt.sizeDelta = new Vector2(h * 900f / 170f, h);
        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.preserveAspect = true;
        text.enabled = false;                       // 原本的字（連帶描邊、陰影）不畫了
        return Attach(image, keyResource, padResource);
    }

    void LateUpdate() => Apply();

    void Apply()
    {
        if (target == null) return;
        int want = UsePad && padSprite != null ? 1 : 0;
        if (want == shown) return;
        shown = want;
        var sprite = want == 1 ? padSprite : keySprite;
        if (sprite == null) return;
        if (target is Image image) image.sprite = sprite;
        else if (target is RawImage raw) raw.texture = sprite.texture;
    }
}
