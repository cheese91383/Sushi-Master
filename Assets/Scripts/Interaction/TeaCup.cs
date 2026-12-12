using System.Collections.Generic;
using UnityEngine;

// 茶杯：拿茶壺碰到它就會倒茶（Teapot），倒完 ready = true，就可以放到上菜區送出 ServeResult（Tea）。
// 物件要有 Collider + Grabbable（itemTag = cup）。空杯（還沒倒）放上菜區不會送出。
// 舊的介面 Finish(分數) / TeaTray.Finish 還留著，其他程式要直接完成也可以用。
[RequireComponent(typeof(Grabbable))]
public class TeaCup : MonoBehaviour, IServable
{
    public Quality quality = Quality.Fail;
    public bool ready;
    public Color teaColor = new Color(0.42f, 0.6f, 0.18f);   // 抹茶綠

    [Tooltip("空杯的外觀（Teacup_Empty）；倒好後藏起來")]
    public GameObject emptyVisual;
    [Tooltip("滿杯的外觀（Teacup_Tea_Full）；倒好後才顯示。兩個都空白就用簡單的綠色圓柱當茶")]
    public GameObject fullVisual;

    // 場景裡所有茶杯（停用的不算），Teapot 用來找附近的杯子
    public static readonly List<TeaCup> All = new List<TeaCup>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    Grabbable grab;
    Transform tea;          // 杯子裡的茶（倒茶時才產生）
    float startedAt;

    public bool IsHeld => grab != null && grab.IsHeld;

    void Awake()
    {
        grab = GetComponent<Grabbable>();
        GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeRotation;   // 裝了茶不要翻倒
        TintTea(fullVisual);
    }

    // 滿杯模型裡的茶（材質名有 Matcha / Tea，但不是 Teacup）匯入後是白色的：改成抹茶綠
    void TintTea(GameObject visual)
    {
        if (visual == null) return;
        var block = new MaterialPropertyBlock();
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string n = mats[i].name.ToLowerInvariant();
                bool isTea = n.Contains("matcha") || (n.Contains("tea") && !n.Contains("teacup"));
                if (!isTea) continue;
                r.GetPropertyBlock(block, i);
                block.SetColor("_BaseColor", teaColor);
                block.SetColor("_Color", teaColor);
                block.SetTexture("_BaseMap", Texture2D.whiteTexture);
                block.SetTexture("_MainTex", Texture2D.whiteTexture);
                r.SetPropertyBlock(block, i);
            }
        }
    }
    void OnEnable() { startedAt = Time.time; All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public void Finish(float score)
    {
        quality = score >= 90f ? Quality.Perfect : score >= 50f ? Quality.Normal : Quality.Fail;
        ready = true;
        SetFill(1f);
    }

    public void ResetCup()
    {
        ready = false;
        quality = Quality.Fail;
        startedAt = Time.time;
        SetFill(0f);
    }

    public bool CanServe => ready;

    public ServeResult BuildResult() => new ServeResult
    {
        dish = OrderType.Tea,
        topping = "",
        quality = quality,
        timeSpent = Time.time - startedAt,
    };

    // ── 杯子裡的茶 ──
    Bounds CupBounds() => grab != null ? grab.GetRenderBoundsExcept(tea) : new Bounds(transform.position, Vector3.one * 0.06f);

    // 茶水線要打到的位置：杯口中間往下一點
    public Vector3 TeaSurface
    {
        get
        {
            var b = CupBounds();
            return new Vector3(b.center.x, b.max.y - b.size.y * 0.25f, b.center.z);
        }
    }

    // 提示字要放在杯子上方多高（從杯子中心算）
    public float PopupHeight
    {
        get
        {
            var b = CupBounds();
            return b.max.y - transform.position.y + 0.08f;
        }
    }

    // 0 = 空杯，1 = 滿杯。有新茶杯模型時只分空杯 / 滿杯（倒完那一刻換）
    public void SetFill(float k)
    {
        k = Mathf.Clamp01(k);
        if (emptyVisual != null && fullVisual != null)
        {
            bool isFull = k >= 1f;
            emptyVisual.SetActive(!isFull);
            fullVisual.SetActive(isFull);
            return;
        }
        if (tea == null)
        {
            if (k <= 0f) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Tea";
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = TeaMaterial(teaColor);
            tea = go.transform;
            tea.SetParent(transform, true);
        }
        tea.gameObject.SetActive(k > 0f);
        if (k <= 0f) return;

        // 用世界座標算，再換回杯子底下（杯子拿著走也會跟著）
        tea.SetParent(null, true);
        var b = CupBounds();
        float bottom = b.min.y + b.size.y * 0.12f;
        float full = b.size.y * 0.68f;
        float h = Mathf.Max(0.002f, full * k);
        float w = Mathf.Min(b.size.x, b.size.z) * 0.78f;
        tea.rotation = Quaternion.identity;
        tea.localScale = new Vector3(w, h * 0.5f, w);        // Unity 的圓柱高 2
        tea.position = new Vector3(b.center.x, bottom + h * 0.5f, b.center.z);
        tea.SetParent(transform, true);
    }

    static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
    public static Material TeaMaterial(Color c)
    {
        if (materials.TryGetValue(c, out var m) && m != null) return m;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        m = new Material(shader) { name = "Tea" };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.85f);
        m.color = c;
        materials[c] = m;
        return m;
    }
}
