using UnityEngine;

// 準心指到的物件稍微變亮。用 MaterialPropertyBlock，不會改到共用材質。
public static class Highlight
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");   // URP Lit
    static readonly int ColorId = Shader.PropertyToID("_Color");           // Built-in / 舊材質
    static readonly Color Tint = new Color(1f, 0.92f, 0.4f);
    static MaterialPropertyBlock block;

    public static void Set(Component target, bool on)
    {
        if (target == null) return;
        if (block == null) block = new MaterialPropertyBlock();

        foreach (var r in target.GetComponentsInChildren<Renderer>())
        {
            if (!on)
            {
                r.SetPropertyBlock(null);
                continue;
            }
            var mat = r.sharedMaterial;
            if (mat == null) continue;

            block.Clear();
            if (mat.HasProperty(BaseColorId))
                block.SetColor(BaseColorId, Color.Lerp(mat.GetColor(BaseColorId), Tint, 0.45f));
            else if (mat.HasProperty(ColorId))
                block.SetColor(ColorId, Color.Lerp(mat.GetColor(ColorId), Tint, 0.45f));
            r.SetPropertyBlock(block);
        }
    }
}
