using System.Collections.Generic;
using UnityEngine;

// 小特效（程式產生，不用另外做 Prefab 或材質）：
//   出餐成功（OrderManager.OrderCompleted，品質不是 Fail）→ 上菜區冒出一圈金色小星星＋「叮叮叮」成功音效
//     音效預設用 Resources/Sfx/ServeSuccess.wav，想換就把別的 AudioClip 拖到 Success Sound
//   茶杯倒好（TeaCup.ready）→ 杯口一直冒淡淡的熱氣，杯子重置或收走就停
// 用 Sprites/Default 這個內建 shader（一定會被打包，手機 / Cardboard 也能跑），粒子數很少。
// 不用手動掛：場景裡有 OrderManager 或 ServeCounter 就會自動加（SushiFlowBootstrap）。
[DisallowMultipleComponent]
public class FoodEffects : MonoBehaviour
{
    [Header("出餐星星")]
    public bool serveStars = true;
    [Tooltip("一次冒幾顆星星")]
    public int starCount = 16;
    public Color starColorA = new Color(1f, 0.84f, 0.35f);
    public Color starColorB = new Color(1f, 0.97f, 0.85f);

    [Header("出餐音效")]
    [Tooltip("空白就用 Resources/Sfx/ServeSuccess")]
    public AudioClip successSound;
    [Range(0f, 1f)] public float successVolume = 0.8f;

    [Header("茶的熱氣")]
    public bool teaSteam = true;
    [Tooltip("每秒冒幾團")]
    public float steamRate = 7f;
    [Range(0f, 1f)] public float steamAlpha = 0.4f;

    OrderManager orders;
    AudioSource audioSource;
    Material starMat, dotMat, steamMat;
    readonly Dictionary<TeaCup, ParticleSystem> steams = new Dictionary<TeaCup, ParticleSystem>();
    readonly List<TeaCup> toRemove = new List<TeaCup>();

    void Start()
    {
        starMat = MakeMaterial("Star", StarTexture(64));
        dotMat = MakeMaterial("Sparkle", SoftDot(32, 0.5f));
        steamMat = MakeMaterial("Steam", SoftDot(64, 1f));

        if (successSound == null) successSound = Resources.Load<AudioClip>("Sfx/ServeSuccess");
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;   // 2D：不管轉頭到哪都聽得清楚（VR 也一樣）

        orders = FindAnyObjectByType<OrderManager>();
        if (orders != null) orders.OrderCompleted += OnOrderCompleted;
    }

    void OnDestroy()
    {
        if (orders != null) orders.OrderCompleted -= OnOrderCompleted;
        foreach (var m in new[] { starMat, dotMat, steamMat })
            if (m != null) { Destroy(m.mainTexture); Destroy(m); }
    }

    // ───────── 出餐星星 ─────────

    void OnOrderCompleted(Order order, Quality quality)
    {
        if (quality == Quality.Fail) return;
        if (successSound != null) audioSource.PlayOneShot(successSound, successVolume);
        if (!serveStars) return;
        var counter = FindAnyObjectByType<ServeCounter>();
        if (counter == null) return;
        StarBurst(ServePoint(counter));
    }

    static Vector3 ServePoint(ServeCounter counter)
    {
        var col = counter.GetComponent<Collider>();
        if (col == null) return counter.transform.position + Vector3.up * 0.05f;
        var b = col.bounds;
        return new Vector3(b.center.x, b.min.y + 0.03f, b.center.z);
    }

    // 也可以從別的地方呼叫，例如想在其他時候放星星
    public void StarBurst(Vector3 at)
    {
        var root = new GameObject("Serve Stars");
        root.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f));   // 粒子往上噴

        // 大星星：往上往外噴、轉著、慢慢縮小落下
        var stars = NewSystem(root.transform, "Stars", starMat);
        var main = stars.main;
        main.duration = 1f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.065f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(starColorA, starColorB);
        main.gravityModifier = 0.9f;
        main.maxParticles = Mathf.Max(starCount, 1);
        var emission = stars.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)starCount) });
        var shape = stars.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 38f;
        shape.radius = 0.06f;
        var size = stars.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.4f), new Keyframe(0.12f, 1.15f), new Keyframe(0.6f, 1f), new Keyframe(1f, 0f)));
        var spin = stars.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        FadeOut(stars, 0.7f, 1f);

        // 小亮點：比較快、比較多，一閃就不見
        var dots = NewSystem(root.transform, "Sparkles", dotMat);
        var dm = dots.main;
        dm.duration = 1f;
        dm.loop = false;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
        dm.startColor = new ParticleSystem.MinMaxGradient(Color.white, starColorA);
        dm.gravityModifier = 0.3f;
        dm.maxParticles = 24;
        var de = dots.emission;
        de.rateOverTime = 0f;
        de.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)20) });
        var ds = dots.shape;
        ds.shapeType = ParticleSystemShapeType.Cone;
        ds.angle = 55f;
        ds.radius = 0.04f;
        FadeOut(dots, 0.4f, 1f);

        stars.Play();
        dots.Play();
        Destroy(root, 2f);
    }

    // ───────── 茶的熱氣 ─────────

    void Update()
    {
        toRemove.Clear();
        foreach (var pair in steams)
        {
            bool keep = teaSteam && pair.Key != null && pair.Key.ready && pair.Value != null;
            if (keep) continue;
            if (pair.Value != null)
            {
                pair.Value.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(pair.Value.gameObject, 2.5f);
            }
            toRemove.Add(pair.Key);
        }
        foreach (var cup in toRemove) steams.Remove(cup);

        if (!teaSteam || steamMat == null) return;
        foreach (var cup in TeaCup.All)
            if (cup != null && cup.ready && !steams.ContainsKey(cup))
                steams[cup] = Steam(cup);
    }

    ParticleSystem Steam(TeaCup cup)
    {
        var go = new GameObject("Tea Steam");
        go.transform.SetParent(cup.transform, true);
        go.transform.SetPositionAndRotation(cup.TeaSurface + Vector3.up * 0.01f, Quaternion.Euler(-90f, 0f, 0f));

        var ps = NewSystem(go.transform, null, steamMat);
        var main = ps.main;
        main.duration = 2f;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // 拿著杯子走，熱氣會留在後面
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.04f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = Color.white;
        main.maxParticles = 30;
        var emission = ps.emission;
        emission.rateOverTime = steamRate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.015f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
        var drift = ps.velocityOverLifetime;   // 輕輕左右飄
        drift.enabled = true;
        drift.space = ParticleSystemSimulationSpace.World;
        drift.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
        drift.y = new ParticleSystem.MinMaxCurve(0f, 0.02f);
        drift.z = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        // 淡入 → 淡出
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(steamAlpha, 0.25f), new GradientAlphaKey(0f, 1f) });
        color.color = g;

        ps.Play();
        return ps;
    }

    // ───────── 共用 ─────────

    static ParticleSystem NewSystem(Transform parent, string name, Material mat)
    {
        GameObject go;
        if (name == null) go = parent.gameObject;
        else
        {
            go = new GameObject(name);
            go.transform.SetParent(parent, false);
        }
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);   // 加上去會自動播，先停下來才能改設定
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    static void FadeOut(ParticleSystem ps, float from, float to)
    {
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, from), new GradientAlphaKey(0f, to) });
        color.color = g;
    }

    static Material MakeMaterial(string name, Texture2D tex)
    {
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;
        return new Material(shader) { name = name, mainTexture = tex };
    }

    // 五角星，邊緣柔一點、外面一圈淡淡的光
    static Texture2D StarTexture(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "StarFx", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Atan2(dx, dy);                              // 尖角朝上
                float seg = Mathf.Repeat(a, Mathf.PI * 2f / 5f) / (Mathf.PI * 2f / 5f);
                float edge = Mathf.Lerp(0.38f, 0.9f, Mathf.Abs(seg - 0.5f) * 2f);   // 尖角 0.9、凹處 0.38
                float body = Mathf.Clamp01((edge - r) * c * 0.35f);
                float glow = Mathf.Clamp01(1f - r) * 0.25f;
                float alpha = Mathf.Max(body, glow);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // 中間實、外面慢慢透明的圓點（熱氣、小亮點用）
    static Texture2D SoftDot(int n, float hardness)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "DotFx", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01(1f - r);
                a = hardness < 1f ? Mathf.Pow(a, 0.6f) : a * a * (3f - 2f * a);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
