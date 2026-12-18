using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 「下一步」提示：看櫃檯前客人的點單和料理台現在的狀態，指出下一步要去哪裡。不顯示文字，只用圖示：
//   目標上方：一個金色 ▼ 上下浮動（World Space，換 VR 也看得到）
//   地板上：玩家腳前一個金色箭頭指向目標（目標在旁邊、後面或比較遠時才出現）
//   畫面邊緣：目標不在畫面裡時，邊緣出現箭頭指出方向
// 每一步的說明文字還是留在 Step.text（CurrentStepText 讀得到，除錯用），只是不顯示在畫面上。
//
// 流程（壽司）：切魚 → 拿飯 → 飯放工作台 → 魚片放到飯上 → 加芥末 / 醬油 → 放上菜區
//          有點茶：壽司放上菜區後 → 拿茶壺對空杯倒茶 → 茶放上菜區
// 站的位置都是執行時自己找（Dispenser、SnapSlot 名稱、FishCuttingController、Condiment、Teapot、ServeCounter），
// 場景不用另外設定。圖在 Assets/Resources/ControlsGuide/（GuideMarker、GuideArrow）。
// 不用手動掛：場景裡有 GameManager 和 PlayerInteractor 就會自動加（SushiFlowBootstrap）。
[DisallowMultipleComponent]
public class NextStepGuide : MonoBehaviour
{
    public float viewDistance = 0.7f;
    [Tooltip("目標上方的 ▼ 浮多高（公尺）")]
    public float markerHeight = 0.12f;
    [Tooltip("▼ 的大小（公尺）")]
    public float markerSize = 0.18f;
    [Tooltip("地上箭頭的大小（公尺）")]
    public float floorArrowSize = 0.7f;
    [Tooltip("地上箭頭在玩家前方多遠（公尺）")]
    public float floorArrowDistance = 1.0f;
    [Tooltip("目標在正前方這個角度以內、而且夠近，就不顯示地上箭頭")]
    public float floorArrowAngle = 35f;
    public float floorArrowNear = 1.0f;
    [Tooltip("不切的配料（直接從托盤拿）")]
    public string[] readyMade = { "ebi" };

    const string WorkbenchSlotName = "工作台";
    const string BoardSlotName = "砧板";
    const string UseKeys = "右鍵 / R / □";

    static readonly Dictionary<string, string> ToppingNames = new Dictionary<string, string>
    {
        { "salmon", "鮭魚" }, { "tuna", "鮪魚" }, { "tamago", "玉子" },
        { "ebi", "蝦子" }, { "unagi", "鰻魚" }, { "ika", "花枝" },
    };

    static readonly Color32 Gold = new Color32(255, 214, 110, 255);

    GameManager game;
    CustomerManager customers;
    OrderManager orders;
    PlayerInteractor player;
    FishCuttingController cutting;
    ServeCounter serve;
    Teapot teapot;
    readonly List<Dispenser> dispensers = new List<Dispenser>();
    float nextScan;

    HudPanel edge;
    RawImage edgeArrow;
    Canvas marker, floorArrow;
    RawImage markerImage, floorImage;

    // 設定選單（SettingsMenu）可以關掉箭頭
    public static bool ShowGuide = true;

    // 現在這一步的說明（不顯示，除錯用）
    public string CurrentStepText { get; private set; } = "";

    struct Step
    {
        public string text;
        public string place;      // 站名（除錯用）
        public Transform target;  // 要走去的東西；null = 不標示
    }

    void Awake()
    {
        var markerTex = Resources.Load<Texture2D>("ControlsGuide/GuideMarker");
        var arrowTex = Resources.Load<Texture2D>("ControlsGuide/GuideArrow");
        if (markerTex == null || arrowTex == null)
            Debug.LogWarning("下一步提示：找不到 Resources/ControlsGuide/GuideMarker、GuideArrow", this);

        marker = WorldIcon("Next Step Marker", markerTex, out markerImage);
        floorArrow = WorldIcon("Next Step Floor Arrow", arrowTex, out floorImage);

        edge = new HudPanel("Next Step Edge Arrow", new Vector2(100f, 100f), new Color32(0, 0, 0, 0), 35);
        var bg = edge.Root.GetComponent<Image>();
        if (bg != null) bg.raycastTarget = false;
        edgeArrow = new GameObject("Arrow", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        WorldSpacePanel.Place(edgeArrow.rectTransform, edge.Root, new Rect(0f, 0f, 100f, 100f));
        edgeArrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        edgeArrow.rectTransform.anchoredPosition = new Vector2(50f, -50f);
        edgeArrow.texture = arrowTex;
        edgeArrow.color = Gold;
        edgeArrow.raycastTarget = false;
    }

    // 場景裡的圖示：100x100 的 World Space 畫布，大小用 localScale 調
    static Canvas WorldIcon(string name, Texture2D tex, out RawImage image)
    {
        var canvas = WorldSpacePanel.Create(null, name, new Vector2(100f, 100f), new Color32(0, 0, 0, 0));
        var bg = canvas.GetComponentInChildren<Image>();
        if (bg != null) bg.raycastTarget = false;
        image = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        WorldSpacePanel.Place(image.rectTransform, (RectTransform)canvas.transform, new Rect(0f, 0f, 100f, 100f));
        image.texture = tex;
        image.color = Gold;
        image.raycastTarget = false;
        canvas.enabled = false;
        return canvas;
    }

    void OnDisable()
    {
        if (edge != null && edge.Canvas != null) edge.Visible = false;
        if (marker != null) marker.enabled = false;
        if (floorArrow != null) floorArrow.enabled = false;
    }

    void OnDestroy()
    {
        edge?.Destroy();
        if (marker != null) Destroy(marker.gameObject);
        if (floorArrow != null) Destroy(floorArrow.gameObject);
    }

    void Scan()
    {
        nextScan = Time.unscaledTime + 1f;
        if (game == null) game = FindAnyObjectByType<GameManager>();
        if (customers == null) customers = FindAnyObjectByType<CustomerManager>();
        if (orders == null) orders = FindAnyObjectByType<OrderManager>();
        if (player == null) player = FindAnyObjectByType<PlayerInteractor>();
        if (cutting == null) cutting = FindAnyObjectByType<FishCuttingController>();
        if (serve == null) serve = FindAnyObjectByType<ServeCounter>();
        if (teapot == null) teapot = FindAnyObjectByType<Teapot>();
        dispensers.Clear();
        dispensers.AddRange(FindObjectsByType<Dispenser>());
    }

    void LateUpdate()
    {
        if (Time.unscaledTime >= nextScan) Scan();
        var cam = Camera.main;

        bool menuOpen = (LevelResultMenu.Instance != null && LevelResultMenu.Instance.IsShowing)
                        || (InteractionInput.Instance != null && !InteractionInput.Instance.enabled);
        bool open = game != null && game.State == GameManager.Phase.Open;
        Step step = default;
        if (cam != null && open && !menuOpen && customers != null && ShowGuide) step = Decide();
        CurrentStepText = step.text ?? "";

        var target = step.target;
        if (target == null)
        {
            marker.enabled = floorArrow.enabled = false;
            edge.Visible = false;
            return;
        }

        Vector3 top = TopOf(target);
        PlaceMarker(cam, top);
        PlaceFloorArrow(cam, target.position);
        PlaceEdgeArrow(cam, top);
    }

    // ───────── 決定下一步 ─────────

    Step Decide()
    {
        var customer = customers.ActiveCustomer;
        if (customer == null || customer.order == null)
            return new Step { text = customers.WaitingCount > 0 ? "客人走到櫃檯前就可以點餐了" : "等客人上門" };

        var order = customer.order;
        bool mainStaged = orders != null && orders.StagedMain.HasValue;
        bool teaStaged = orders != null && orders.HasStagedTea;

        if (order.type == OrderType.Tea) return TeaStep();
        if (!mainStaged) return SushiStep(order);
        if (order.wantsTea && !teaStaged) return TeaStep();
        return new Step { text = "交餐中…" };
    }

    Step SushiStep(Order order)
    {
        string topping = order.topping ?? "";
        string name = ToppingName(topping);
        var held = player != null ? player.Held : null;
        var sushi = FindSushi(held);
        bool needsCut = cutting != null && System.Array.IndexOf(readyMade, topping) < 0;
        bool cuttingNow = needsCut && cutting.IsPlaying && !cutting.IsCompleted;
        var slice = FindSlice(topping, held);

        if (sushi == null)
        {
            if (cuttingNow && slice == null)
                return CutStep(name);
            return new Step { text = "到【飯桶】拿一份飯", place = "飯桶", target = RiceSource() };
        }

        var bench = Workbench();
        var sushiGrab = sushi.GetComponent<Grabbable>();
        var topIng = sushi.Topping;

        if (topIng == null)
        {
            if (sushiGrab.IsHeld && bench != null)
                return new Step { text = "把飯放到【工作台】", place = "工作台", target = bench.transform };
            if (held != null && IsSliceOf(held, topping))
                return new Step { text = $"把{name}放到飯上", place = "放到飯上", target = sushi.transform };
            if (slice != null)
                return new Step { text = $"到【魚片盤】拿一片{name}，放到飯上", place = name, target = slice.transform };
            if (cuttingNow)
                return CutStep(name);
            return new Step { text = $"等{name}切好（在【砧板】）", place = "砧板", target = BoardTarget() };
        }

        if (topIng.id != topping)
            return new Step { text = $"配料放錯了！這位客人要{name}：把魚片拿起來換掉", place = "換配料", target = sushi.transform };

        if (order.wantsWasabi && !sushi.HasWasabi) return CondimentStep(CondimentType.Wasabi, sushi, held);
        if (order.wantsSoy && !sushi.HasSoy) return CondimentStep(CondimentType.Soy, sushi, held);

        string extra = (!order.wantsWasabi && sushi.HasWasabi) || (!order.wantsSoy && sushi.HasSoy)
            ? "（多加了客人沒點的醬料，會算做錯）" : "";
        var target = serve != null ? serve.transform : null;
        return new Step { text = "把壽司拿到【上菜區】" + extra, place = "上菜區", target = target };
    }

    Step CutStep(string name) => new Step
    {
        text = $"到【砧板】切{name}：J / L 或 十字鍵 移刀，K 或 R2 下刀",
        place = "砧板",
        target = BoardTarget(),
    };

    Step CondimentStep(CondimentType type, SushiPiece sushi, Grabbable held)
    {
        string label = type == CondimentType.Wasabi ? "芥末" : "醬油";
        var c = held != null ? held.GetComponent<Condiment>() : null;
        if (c != null && c.type == type)
            return new Step { text = $"對著壽司按 {UseKeys} 加{label}", place = "加" + label, target = sushi.transform };
        if (c != null)
            return new Step { text = $"先把{c.Label}放下，改拿{label}" };
        var bottle = FindCondiment(type);
        return new Step { text = $"到【{label}】拿起來，對著壽司按 {UseKeys}", place = label, target = bottle != null ? bottle.transform : null };
    }

    Step TeaStep()
    {
        var held = player != null ? player.Held : null;
        string skip = $"（不等茶：對上菜區按 {UseKeys}）";

        TeaCup ready = null, empty = null;
        foreach (var cup in TeaCup.All)
        {
            if (cup == null) continue;
            var g = cup.GetComponent<Grabbable>();
            if (g == null || !g.enabled) continue;             // 已經送出、等著收走的
            if (cup.ready) { if (ready == null || cup.IsHeld) ready = cup; }
            else if (empty == null || IsWaitingInDispenser(empty.GetComponent<Grabbable>())) empty = cup;   // 優先已經拿出來的空杯
        }

        if (ready != null)
        {
            if (ready.IsHeld || serve == null)
                return new Step { text = "把茶放到【上菜區】", place = "上菜區", target = serve != null ? serve.transform : null };
            return new Step { text = "拿起倒好的茶，放到【上菜區】", place = "茶", target = ready.transform };
        }

        bool holdingPot = held != null && held.GetComponent<Teapot>() != null;
        if (holdingPot)
            return new Step { text = $"走到空茶杯旁，對著杯子按 {UseKeys} 倒茶", place = "空茶杯", target = empty != null ? empty.transform : null };
        return new Step { text = "到【茶壺】拿起茶壺" + skip, place = "茶壺", target = teapot != null ? teapot.transform : null };
    }

    // ───────── 找東西 ─────────

    // 正在做的那一貫：手上拿的 > 工作台上的 > 其他已經拿出來的（飯桶裡還沒拿的不算）
    SushiPiece FindSushi(Grabbable held)
    {
        if (held != null)
        {
            var s = held.GetComponent<SushiPiece>();
            if (s != null) return s;
        }
        SushiPiece best = null;
        foreach (var g in Grabbable.All)
        {
            if (g == null || !g.enabled) continue;
            var s = g.GetComponent<SushiPiece>();
            if (s == null || IsWaitingInDispenser(g)) continue;
            if (g.CurrentSlot != null && g.CurrentSlot.slotName == WorkbenchSlotName) return s;
            if (best == null || s.Topping != null) best = s;
        }
        return best;
    }

    // 還沒放到飯上的那種魚片（手上的優先）
    Grabbable FindSlice(string topping, Grabbable held)
    {
        if (held != null && IsSliceOf(held, topping)) return held;
        foreach (var g in Grabbable.All)
        {
            if (g == null || !g.enabled || !IsSliceOf(g, topping)) continue;
            if (g.CurrentSlot != null && g.CurrentSlot.GetComponentInParent<SushiPiece>() != null) continue;   // 已經在飯上
            return g;
        }
        return null;
    }

    static bool IsSliceOf(Grabbable g, string topping)
    {
        var ing = g.GetComponent<Ingredient>();
        return ing != null && !ing.IsRice && ing.id == topping && g.GetComponent<SushiPiece>() == null;
    }

    Transform RiceSource()
    {
        foreach (var d in dispensers)
            if (d != null && d.template != null && d.template.GetComponent<SushiPiece>() != null)
                return d.spawnPoint != null ? d.spawnPoint : d.transform;
        return null;
    }

    SnapSlot Workbench()
    {
        foreach (var s in SnapSlot.All)
            if (s != null && s.slotName == WorkbenchSlotName) return s;
        return null;
    }

    Transform BoardTarget()
    {
        foreach (var s in SnapSlot.All)
            if (s != null && s.slotName == BoardSlotName) return s.transform;
        return cutting != null ? (cutting.knife != null ? cutting.knife : cutting.transform) : null;
    }

    static Grabbable FindCondiment(CondimentType type)
    {
        foreach (var g in Grabbable.All)
        {
            if (g == null || !g.enabled) continue;
            var c = g.GetComponent<Condiment>();
            if (c != null && c.type == type) return g;
        }
        return null;
    }

    bool IsWaitingInDispenser(Grabbable g)
    {
        foreach (var d in dispensers)
            if (d != null && d.IsWaiting(g)) return true;
        return false;
    }

    static string ToppingName(string id) =>
        ToppingNames.TryGetValue(id ?? "", out var n) ? n : (string.IsNullOrEmpty(id) ? "配料" : id);

    // ───────── 方向和標示 ─────────

    static Vector3 TopOf(Transform target)
    {
        Vector3 top = target.position;
        var g = target.GetComponentInParent<Grabbable>();
        if (g != null) return new Vector3(top.x, g.GetRenderBounds().max.y, top.z);
        var r = target.GetComponentInChildren<Renderer>();
        if (r != null) top.y = Mathf.Max(top.y, r.bounds.max.y);
        return top;
    }

    // 目標上方的 ▼：上下浮動、輕輕呼吸，永遠面向玩家
    void PlaceMarker(Camera cam, Vector3 top)
    {
        float t = Time.unscaledTime;
        var rt = (RectTransform)marker.transform;
        rt.pivot = new Vector2(0.5f, 0f);
        rt.position = top + Vector3.up * (markerHeight * 0.3f + Mathf.Sin(t * 4f) * 0.015f);
        Vector3 look = rt.position - cam.transform.position;
        if (look.sqrMagnitude > 0.0001f) rt.rotation = Quaternion.LookRotation(look, Vector3.up);
        rt.localScale = Vector3.one * (markerSize / 100f * (1f + Mathf.Sin(t * 4f) * 0.06f));
        if (marker.worldCamera != cam) marker.worldCamera = cam;
        marker.enabled = true;
    }

    // 地上的箭頭：在玩家腳前，平躺在地上指向目標，沿著方向一直往前滑
    void PlaceFloorArrow(Camera cam, Vector3 targetPos)
    {
        Vector3 eye = cam.transform.position;
        Vector3 to = targetPos - eye;
        to.y = 0f;
        Vector3 fwd = cam.transform.forward;
        fwd.y = 0f;
        float dist = to.magnitude;
        bool show = dist > 0.2f && fwd.sqrMagnitude > 0.0001f
                    && (dist > floorArrowNear || Vector3.Angle(fwd, to) > floorArrowAngle);
        floorArrow.enabled = show;
        if (!show) return;

        Vector3 dir = to / dist;
        float floorY = eye.y - 1.6f;
        if (Physics.Raycast(eye, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore))
            floorY = hit.point.y;

        float slide = Mathf.Repeat(Time.unscaledTime * 0.8f, 1f);
        float along = Mathf.Min(floorArrowDistance, dist * 0.6f) + slide * 0.15f;
        var rt = (RectTransform)floorArrow.transform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.SetPositionAndRotation(new Vector3(eye.x, floorY + 0.02f, eye.z) + dir * along,
                                  Quaternion.LookRotation(Vector3.down, dir));
        rt.localScale = Vector3.one * (floorArrowSize / 100f);
        var c = floorImage.color;
        c.a = Mathf.Sin(slide * Mathf.PI);   // 滑出來時淡入、滑到底淡出
        floorImage.color = c;
        if (floorArrow.worldCamera != cam) floorArrow.worldCamera = cam;
    }

    // 目標不在畫面裡：畫面邊緣出現箭頭指向它
    void PlaceEdgeArrow(Camera cam, Vector3 top)
    {
        Vector3 vp = HeadLockedPanel.WorldToViewport(cam, top);
        bool behind = vp.z < 0f;
        bool onScreen = !behind && vp.x > 0.05f && vp.x < 0.95f && vp.y > 0.05f && vp.y < 0.95f;
        edge.Visible = !onScreen;
        if (onScreen) return;

        Vector2 d = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
        if (behind) d = -d;
        if (d.sqrMagnitude < 0.0001f) d = Vector2.down;
        d.Normalize();
        float k = 0.38f / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y));   // 推到方框邊上
        float pulse = Mathf.Sin(Time.unscaledTime * 5f) * 0.012f;
        Vector2 pos = new Vector2(0.5f, 0.5f) + d * (k + pulse);
        // 先擺在中間算好大小，再移到邊上（電腦：螢幕座標；VR：鏡頭前平面上的位置）
        edge.Place(cam, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.12f, 0.12f), viewDistance);
        if (HudPanel.UseOverlay)
            edge.Root.anchoredPosition = new Vector2(pos.x * Screen.width, pos.y * Screen.height);
        else
            edge.Canvas.transform.position = HeadLockedPanel.ViewportToWorld(cam, new Vector3(pos.x, pos.y, viewDistance));
        edgeArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
    }
}
