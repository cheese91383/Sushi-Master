using System;
using UnityEngine;
using UnityEngine.UI;

internal static class WorldSpacePanel
{
    public static Canvas Create(Transform parent, string name, Vector2 size, Color32 color)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(Image));
        var rect = (RectTransform)root.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;

        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        root.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        canvas.enabled = false;

        var background = root.GetComponent<Image>();
        background.color = color;
        background.raycastTarget = false;
        return canvas;
    }

    public static Image AddImage(RectTransform parent, string name, Rect bounds, Color32 color)
    {
        var image = AddElement<Image>(parent, name, bounds);
        image.color = color;
        return image;
    }

    public static Text AddText(RectTransform parent, string name, Font font, Rect bounds, int size, Color32 color)
    {
        var label = AddElement<Text>(parent, name, bounds);
        label.font = font;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAnchor.MiddleLeft;
        return label;
    }

    public static void Place(RectTransform rect, RectTransform parent, Rect bounds)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(bounds.x, -bounds.y);
        rect.sizeDelta = bounds.size;
    }

    public static Font FindTraditionalChineseFont(string characters)
    {
        string[] candidates = { "Microsoft JhengHei", "Noto Sans TC", "PingFang TC", "Noto Sans CJK TC" };
        string[] installed = Font.GetOSInstalledFontNames();
        char[] required = characters.ToCharArray();
        foreach (string name in candidates)
        {
            if (Array.IndexOf(installed, name) < 0)
                continue;

            var font = Font.CreateDynamicFontFromOSFont(name, 36);
            if (font == null)
                continue;

            if (Array.TrueForAll(required, font.HasCharacter))
                return font;

            UnityEngine.Object.Destroy(font);
        }

        return null;
    }

    private static T AddElement<T>(RectTransform parent, string name, Rect bounds) where T : Graphic
    {
        var element = new GameObject(name, typeof(RectTransform), typeof(T)).GetComponent<T>();
        Place(element.rectTransform, parent, bounds);
        element.raycastTarget = false;
        return element;
    }
}
