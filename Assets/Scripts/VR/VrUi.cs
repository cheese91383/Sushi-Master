using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// VR 的 UI 小工具：
//   ・永遠畫在最上層的材質（ZTest Always）：面板不會被吧台、客人擋住，跟電腦的 Overlay 一樣
//   ・程式畫的圓點 / 圓圈圖（不用另外放圖檔）
internal static class VrUi
{
    static Material onTop;
    static Sprite disc, ring;

    public static Material OnTopMaterial
    {
        get
        {
            if (onTop == null)
            {
                onTop = new Material(Shader.Find("UI/Default")) { name = "VR UI (always on top)" };
                onTop.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            }
            return onTop;
        }
    }

    // 把畫布底下的 UI 都改成畫在最上層（原本用預設材質的才改，自訂材質的不動）
    public static void DrawOnTop(GameObject root)
    {
        foreach (var g in root.GetComponentsInChildren<Graphic>(true))
        {
            if (g is TMPro.TMP_Text tmp)
            {
                var m = tmp.fontMaterial;   // 這個文字自己的一份，不會改到字型本身
                if (m != null && m.HasProperty("unity_GUIZTestMode")) m.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                continue;
            }
            if (g.material == g.defaultMaterial || g.material == null) g.material = OnTopMaterial;
        }
    }

    public static Sprite Disc => disc != null ? disc : disc = Circle(false);
    public static Sprite Ring => ring != null ? ring : ring = Circle(true);

    // 128px 平滑邊緣的實心圓 / 圓環
    static Sprite Circle(bool hollow)
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f, outer = n * 0.5f - 2f, inner = outer - n * 0.11f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01(outer - d + 0.5f);
                if (hollow) a = Mathf.Min(a, Mathf.Clamp01(d - inner + 0.5f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }
}
