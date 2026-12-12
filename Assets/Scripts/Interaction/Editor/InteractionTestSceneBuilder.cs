using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 選單「Sushi Master > 建立互動測試場景」：一鍵產生 Assets/Scenes/Test_Interaction.unity。
// 直接放入主場景用的餐廳模型（Sushi restaurant_v13），依照模型裡物件的位置擺互動道具：
//   左邊（切魚）：Cutting_Board 上是砧板放置點，Fish_Tray 上是魚片
//   正前方（握壽司）：前排檯面中間是工作台，旁邊有飯、芥末、醬油；外圈高的出餐檯是上菜區
//   右邊（倒茶）：Tea_Tray 是放茶杯的位置，Tea_Pot 換成可以拿的茶壺
//   冰箱：Fridge_Door_L / R 可以開關
// 道具位置是從模型算出來的，美術調整模型後重新產生一次就會跟著動。不會動到 SampleScene。
// 飯、魚片、芥末、醬油、茶杯會存成 Prefab 放在 Assets/Prefabs/Interaction，之後建場景都用那些 Prefab。
//
// 選單「Sushi Master > 把互動加到目前場景」：在目前打開的場景（例如 SampleScene）裡做同樣的事，
// 道具都放在「互動道具（自動產生）」底下，攝影機（有 CameraRig 的那台）加上準心和 PlayerInteractor。
// 可以重按：會先刪掉舊的「互動道具（自動產生）」再重新產生。Ctrl+Z 可以整個復原。
public static class InteractionTestSceneBuilder
{
    const string ScenePath = "Assets/Scenes/Test_Interaction.unity";
    const string MatFolder = "Assets/Scenes/TestMaterials";
    const string RestaurantPath = "Assets/restaurant_model/Sushi restaurant_v13.fbx";
    const string GeneratedRootName = "互動道具（自動產生）";
    const string PrefabFolder = "Assets/Prefabs/Interaction";
    // 場景裡還沒有切魚（FishCuttingController）時，托盤上先放會自動補的測試魚片（鮭魚、鮪魚、玉子、花枝、鰻魚）。
    // 有切魚的話就不放（避免跳過切割），而且自動加上 CuttingOrderBridge：照櫃檯客人的訂單開始切 / 換單時清托盤。
    static bool StockCutFishForTesting => Object.FindAnyObjectByType<FishCuttingController>(FindObjectsInactive.Include) == null;

    [MenuItem("Sushi Master/建立互動測試場景")]
    static void Build()
    {
        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RestaurantPath);
        if (modelAsset == null)
        {
            EditorUtility.DisplayDialog("互動測試場景", "找不到餐廳模型：" + RestaurantPath, "好");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("互動測試場景", ScenePath + " 已經存在，要重新產生嗎？", "重新產生", "取消"))
            return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // ── 餐廳模型：解開 Prefab（測試場景才能改裡面的東西），每個網格加 MeshCollider 才站得住、放得上去 ──
        var restaurant = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
        PrefabUtility.UnpackPrefabInstance(restaurant, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var mf in restaurant.GetComponentsInChildren<MeshFilter>(true))
            if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>();
        foreach (var c in restaurant.GetComponentsInChildren<Camera>(true))
            c.gameObject.SetActive(false);                     // 模型裡附帶的攝影機會搶畫面，關掉

        Vector3 spawn = BuildStations(restaurant, true);

        // ── 玩家 ──
        var player = new GameObject("Player");
        player.transform.SetPositionAndRotation(spawn, Quaternion.LookRotation(Vector3.back));
        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.7f;
        cc.radius = 0.25f;
        cc.center = new Vector3(0f, 0.85f, 0f);
        player.AddComponent<InteractionInput>();
        player.AddComponent<PlayerWalker>();

        var cam = Camera.main.gameObject;
        cam.name = "Main Camera (Player)";
        cam.transform.SetParent(player.transform, false);
        cam.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        cam.transform.localRotation = Quaternion.Euler(25f, 0f, 0f);   // 一開始稍微往下看前排檯面
        cam.AddComponent<PlayerInteractor>();
        cam.AddComponent<InteractionDebugHUD>();

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("已建立 " + ScenePath + "。按 Play：WASD / 左搖桿走路、滑鼠 / 右搖桿轉頭、左鍵 / F / ✕ 拿起放下、右鍵 / R / □ 開冰箱或加芥末醬油、Esc 放開滑鼠。上菜結果會印在 Console。");
    }

    // 依照餐廳模型擺所有互動道具，回傳玩家站的位置（ㄇ字中間）。
    // withDoors = false 時不做冰箱門（主場景的模型是 Prefab，不能把門移到門軸底下）
    static Vector3 BuildStations(GameObject restaurant, bool withDoors)
    {
        // ── 從模型量出檯面高度和前排位置 ──
        float chefTop = TopY(restaurant, "Counter_Top_Chef", 0.80f);
        var chefBounds = BoundsOf(restaurant, "Counter_Top_Chef");
        var passBounds = BoundsOf(restaurant, "Counter_Top_Pass");
        var riceTub = BoundsOf(restaurant, "Rice_Tub");
        float frontZ = riceTub.HasValue ? riceTub.Value.center.z
                     : chefBounds.HasValue ? chefBounds.Value.min.z + 0.235f : -0.72f;   // 前排檯面的中線
        Vector3 spawn = new Vector3(0f, 0.05f, frontZ + 1.2f);                           // 玩家站在ㄇ字中間，面對前排

        var dark = Mat("Mat", new Color(0.2f, 0.2f, 0.22f));

        // ── 左邊：切魚站 ──
        var board = BoundsOf(restaurant, "Cutting_Board");
        if (board.HasValue)
        {
            var bb = board.Value;
            Slot("Slot_砧板", "砧板", new Vector3(bb.center.x, bb.max.y, bb.center.z), new Vector3(bb.size.x, 0.12f, bb.size.z), "topping");
        }

        // 魚片（組員的模型）排在 Fish_Tray 上，3 排 x 2 列。
        //   蝦子：現成的配料，一直放在托盤上，拿走一片會自動補一片
        //   鮭魚、鮪魚、玉子、花枝、鰻魚：要用切魚小遊戲切，切好的魚片會放到托盤上（帶 CutQuality）。
        //   場景裡沒有切魚小遊戲時，先放會自動補的測試魚片；有的話不放，魚片只能用切的。
        //   不管放不放，六種魚片都會存成 Prefab（Assets/Prefabs/Interaction/Fish_xxx），給切魚小遊戲生成用。
        var tray = BoundsOf(restaurant, "Fish_Tray");
        Vector3 trayTop = tray.HasValue ? new Vector3(tray.Value.center.x, tray.Value.max.y, tray.Value.center.z)
                                        : new Vector3(2.2f, chefTop, 3.3f);
        string[,] toppings =
        {
            { "salmon", "鮭魚", "Salmon_Slice" }, { "tuna", "鮪魚", "Tuna_Slice" },
            { "tamago", "玉子", "Tamago_Slice" }, { "ebi", "蝦", "Ebi_Slice" },
            { "ika", "花枝", "Ika_Slice" },       { "unagi", "鰻魚", "Unagi_Slice" },
        };
        for (int i = 0; i < toppings.GetLength(0); i++)
        {
            var at = trayTop + new Vector3((i % 2 == 0 ? -0.06f : 0.06f), 0f, (i / 2 - 1) * 0.13f);
            var fish = ModelItem(toppings[i, 2], toppings[i, 1], "topping", "Assets/Ingredients/" + toppings[i, 2] + ".fbx", at,
                                 new Vector3(0.08f, 0.02f, 0.04f), Mat("Salmon", new Color(1f, 0.55f, 0.3f)));
            fish.AddComponent<Ingredient>().id = toppings[i, 0];
            fish = AsPrefab(fish, "Fish_" + toppings[i, 0]);
            bool readyMade = toppings[i, 0] == "ebi";
            if (readyMade || StockCutFishForTesting) MakeDispenser(fish);
            else Object.DestroyImmediate(fish);
        }
        var cutter = Object.FindAnyObjectByType<FishCuttingController>(FindObjectsInactive.Include);
        if (cutter != null && cutter.GetComponent<CuttingOrderBridge>() == null)
            Undo.AddComponent<CuttingOrderBridge>(cutter.gameObject);

        // ── 正前方：握壽司站（前排檯面）──
        // 流程：飯放到工作台 → 魚片放到飯上 → 芥末 / 醬油對準壽司按使用鍵 → 整貫壽司拿到上菜區
        Box("WorkMat", new Vector3(0f, chefTop + 0.005f, frontZ), new Vector3(0.3f, 0.01f, 0.3f), dark);
        Slot("Slot_工作台", "工作台", new Vector3(0f, chefTop + 0.01f, frontZ), new Vector3(0.3f, 0.12f, 0.3f), "rice", "topping");

        // 飯（組員的 Shari_Rice 模型）放在飯桶蓋上；拿走會自動補
        var lid = BoundsOf(restaurant, "Rice_Tub_Lid") ?? riceTub;
        Vector3 riceAt = lid.HasValue ? new Vector3(lid.Value.center.x, lid.Value.max.y, lid.Value.center.z)
                                      : new Vector3(0.6f, chefTop, frontZ);
        var rice = ModelItem("Rice", "飯", "rice", "Assets/Ingredients/Shari_Rice.fbx", riceAt,
                             new Vector3(0.06f, 0.035f, 0.04f), Mat("Rice", Color.white));
        rice.AddComponent<Ingredient>().id = "rice";
        float riceHalf = rice.GetComponent<BoxCollider>().size.y * 0.5f;
        var onRice = Slot("Slot_飯上", "飯上", Vector3.zero, new Vector3(0.09f, 0.05f, 0.06f), "topping");
        onRice.transform.SetParent(rice.transform, false);
        onRice.transform.localPosition = new Vector3(0f, riceHalf, 0f);   // 飯的頂面
        onRice.GetComponent<SnapSlot>().grabWholeStack = true;             // 對準魚片也是拿整貫壽司
        var piece = rice.AddComponent<SushiPiece>();
        piece.prompt = "加調味";
        piece.toppingSlot = onRice.GetComponent<SnapSlot>();
        piece.wasabiMarker = Marker("WasabiMarker", rice.transform, PrimitiveType.Sphere, new Vector3(0.025f, riceHalf, 0f), Vector3.one * 0.012f, Mat("Wasabi", new Color(0.5f, 0.8f, 0.2f)));
        piece.soyMarker = Marker("SoyMarker", rice.transform, PrimitiveType.Sphere, new Vector3(-0.025f, riceHalf, 0f), new Vector3(0.015f, 0.006f, 0.015f), Mat("Soy", new Color(0.2f, 0.1f, 0.05f)));
        rice = AsPrefab(rice, "Rice");
        MakeDispenser(rice);

        // 前排的生魚展示盒（Neta_Case，裡面一堆魚）不用，藏起來
        Hide(restaurant, "Neta_Case");

        // 芥末：放在模型的芥末碟上；醬油瓶在它旁邊
        var wasabiDish = BoundsOf(restaurant, "Wasabi_Dish");
        Vector3 wasabiAt = wasabiDish.HasValue ? new Vector3(wasabiDish.Value.center.x, wasabiDish.Value.max.y, wasabiDish.Value.center.z)
                                               : new Vector3(-0.85f, chefTop, frontZ);
        // 芥末：用模型裡的芥末碟複製一份（原本那個藏起來），碟子上加一小坨綠色芥末
        var wasabiMound = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(wasabiMound.GetComponent<Collider>());
        wasabiMound.name = "WasabiMound";
        wasabiMound.GetComponent<Renderer>().sharedMaterial = Mat("Wasabi", new Color(0.5f, 0.8f, 0.2f));
        wasabiMound.transform.localScale = new Vector3(0.035f, 0.018f, 0.03f);
        wasabiMound.transform.position = wasabiAt + Vector3.up * 0.006f;
        var wasabi = PropItem(restaurant, "Wasabi_Dish", "Wasabi", "芥末", "wasabi", wasabiAt - Vector3.up * (wasabiDish.HasValue ? wasabiDish.Value.size.y : 0f), wasabiMound);
        if (wasabi == null)
            wasabi = Item("Wasabi", "芥末", "wasabi", PrimitiveType.Sphere, wasabiAt + Vector3.up * 0.02f, Vector3.one * 0.04f, Mat("Wasabi", new Color(0.5f, 0.8f, 0.2f)));
        else
            Hide(restaurant, "Wasabi_Dish");
        wasabi.AddComponent<Condiment>().type = CondimentType.Wasabi;
        wasabi = AsPrefab(wasabi, "Wasabi");
        // 醬油：複製模型裡客人桌上的醬油瓶（原本的留著）
        var soy = PropItem(restaurant, "Soy_Bottle_02", "Soy", "醬油", "soy", new Vector3(wasabiAt.x + 0.2f, chefTop, frontZ), null);
        if (soy == null)
            soy = Item("Soy", "醬油", "soy", PrimitiveType.Cylinder, new Vector3(wasabiAt.x + 0.2f, chefTop + 0.06f, frontZ), new Vector3(0.05f, 0.06f, 0.05f), Mat("Soy", new Color(0.2f, 0.1f, 0.05f)));
        soy.AddComponent<Condiment>().type = CondimentType.Soy;
        soy = AsPrefab(soy, "Soy");

        // 上菜區：前排外圈比較高的出餐檯（Counter_Top_Pass），正中間。收壽司和生魚片（單獨一片魚）
        float passTop = TopY(restaurant, "Counter_Top_Pass", chefTop + 0.25f);
        float serveZ = passBounds.HasValue && chefBounds.HasValue
                     ? (passBounds.Value.min.z + chefBounds.Value.min.z) * 0.5f : frontZ - 0.38f;
        Box("ServeZone", new Vector3(0f, passTop + 0.003f, serveZ), new Vector3(0.4f, 0.006f, 0.24f), Mat("Serve", new Color(0.85f, 0.25f, 0.25f)));
        var serveSlot = Slot("Slot_上菜區", "上菜區", new Vector3(0f, passTop + 0.006f, serveZ), new Vector3(0.4f, 0.12f, 0.24f), "rice", "topping", "cup", "dish");   // cup = 茶杯、dish = 小遊戲做好的菜
        serveSlot.AddComponent<ServeCounter>();                 // 放上來就送出 ServeResult（看 Console）

        // ── 右邊：倒茶站（倒茶小遊戲是組員做的，這裡只放可以拿的道具）──
        var teaTray = BoundsOf(restaurant, "Tea_Tray");
        if (teaTray.HasValue)
        {
            var t = teaTray.Value;
            for (int i = 1; i <= 4; i++) Hide(restaurant, "Tea_Cup_0" + i);   // 模型裡的杯子先藏起來，換成可以拿的
            var teaSlot = Slot("Slot_茶杯", "倒茶位置", new Vector3(t.center.x, t.max.y, t.center.z), new Vector3(0.12f, 0.12f, 0.12f), "cup");
            teaSlot.AddComponent<TeaTray>();                   // 倒茶小遊戲的 onCompleted 接到這裡，結果交給放在茶盤上的杯子
            // 茶杯：組員的新茶杯模型（Assets/teacup：空杯 / 滿杯），放在茶盤旁邊；倒好茶就能拿去上菜（TeaCup），拿走一個會自動補一個
            // 大小照模型裡原本的 Tea_Cup_01；找不到新模型就複製 Tea_Cup_01
            var cupAt = new Vector3(t.center.x, chefTop, t.min.z - 0.15f);
            var oldCup = BoundsOf(restaurant, "Tea_Cup_01");
            float cupHeight = oldCup.HasValue ? oldCup.Value.size.y : 0.07f;
            var cup = TeacupItem(cupAt, cupHeight);
            if (cup == null)
            {
                cup = PropItem(restaurant, "Tea_Cup_01", "Cup", "茶杯", "cup", cupAt, null);
                if (cup == null)
                    cup = Item("Cup", "茶杯", "cup", PrimitiveType.Cylinder, cupAt + Vector3.up * 0.035f, new Vector3(0.06f, 0.035f, 0.06f), Mat("Cup", new Color(0.9f, 0.88f, 0.8f)));
                cup.AddComponent<TeaCup>();
            }
            cup = AsPrefab(cup, "TeaCup", true);   // 換成新模型：覆蓋舊的 TeaCup prefab
            MakeDispenser(cup);
        }
        // 茶壺：複製模型裡的 Tea_Pot，放在原本的位置（原本的藏起來）。
        // 可以拿：拿著靠近空茶杯就自動播倒茶動畫，倒完杯子可以上菜（Teapot；倒茶不評分，一律 Perfect）
        var teaPot = BoundsOf(restaurant, "Tea_Pot");
        if (teaPot.HasValue)
        {
            var p = teaPot.Value;
            var pot = PropItem(restaurant, "Tea_Pot", "Teapot", "茶壺", "teapot", new Vector3(p.center.x, p.min.y, p.center.z), null);
            if (pot == null)
                pot = Item("Teapot", "茶壺", "teapot", PrimitiveType.Cylinder, new Vector3(p.center.x, p.min.y + 0.07f, p.center.z), new Vector3(0.12f, 0.07f, 0.12f), Mat("Teapot", new Color(0.25f, 0.35f, 0.3f)));
            var teapot = pot.AddComponent<Teapot>();
            teapot.popupFont = AssetDatabase.LoadAssetAtPath<Font>(PopupFontPath);   // 「倒茶中…」「倒完了！」用的中文字型
            Hide(restaurant, "Tea_Pot");
        }

        // ── 冰箱門：右鍵 / R / □ 開關 ──
        var doorL = Find(restaurant, "Fridge_Door_L");
        var doorR = Find(restaurant, "Fridge_Door_R");
        if (withDoors && doorL != null && doorR != null)
        {
            MakeDoor(doorL, BoundsOf(doorR).center, spawn);
            MakeDoor(doorR, BoundsOf(doorL).center, spawn);
        }

        return spawn;
    }

    [MenuItem("Sushi Master/把互動加到目前場景")]
    static void AddToCurrentScene()
    {
        var scene = SceneManager.GetActiveScene();
        Transform chef = null;
        foreach (var r in scene.GetRootGameObjects())
            if ((chef = Find(r, "Counter_Top_Chef")) != null) break;
        if (chef == null)
        {
            EditorUtility.DisplayDialog("把互動加到目前場景", "目前場景裡找不到餐廳模型（Counter_Top_Chef）。請先打開主場景。", "好");
            return;
        }
        var restaurant = PrefabUtility.GetOutermostPrefabInstanceRoot(chef.gameObject);
        if (restaurant == null) restaurant = chef.root.gameObject;

        var rig = Object.FindFirstObjectByType<CameraRig>();
        var camGo = rig != null ? rig.gameObject : Camera.main != null ? Camera.main.gameObject : null;
        if (camGo == null)
        {
            EditorUtility.DisplayDialog("把互動加到目前場景", "場景裡找不到攝影機（CameraRig 或 Main Camera）。", "好");
            return;
        }
        if (!EditorUtility.DisplayDialog("把互動加到目前場景",
                "會在「" + scene.name + "」裡：\n・餐廳模型加上碰撞\n・加入魚片、飯、芥末、醬油、茶杯、放置點、上菜區（放在「" + GeneratedRootName + "」底下）\n・" + camGo.name + " 加上準心\n\n可以用 Ctrl+Z 復原。", "加入", "取消"))
            return;

        Undo.SetCurrentGroupName("把互動加到目前場景");
        int group = Undo.GetCurrentGroup();

        var old = GameObject.Find(GeneratedRootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        foreach (var mf in restaurant.GetComponentsInChildren<MeshFilter>(true))
            if (mf.GetComponent<Collider>() == null) Undo.AddComponent<MeshCollider>(mf.gameObject);

        var before = new HashSet<GameObject>(scene.GetRootGameObjects());
        BuildStations(restaurant, false);
        var root = new GameObject(GeneratedRootName);
        foreach (var go in scene.GetRootGameObjects())
            if (go != root && !before.Contains(go)) go.transform.SetParent(root.transform, true);
        Undo.RegisterCreatedObjectUndo(root, "互動道具");

        if (camGo.GetComponent<PlayerInteractor>() == null) Undo.AddComponent<PlayerInteractor>(camGo);
        if (camGo.GetComponent<InteractionDebugHUD>() == null) Undo.AddComponent<InteractionDebugHUD>(camGo);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("已把互動加到 " + scene.name + "（記得存檔）。進店後用 Q / E 換站位，滑鼠轉頭，左鍵 / F 拿起放下，右鍵 / R 使用。");
    }

    // ── 找模型裡的物件 ──
    static Transform Find(GameObject root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // 用網格算世界座標的範圍；藏起來的物件也量得到（Renderer.bounds 在停用時是 0）
    static Bounds BoundsOf(Transform t)
    {
        var mf = t.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null)
        {
            var r = t.GetComponent<Renderer>();
            return r != null ? r.bounds : new Bounds(t.position, Vector3.zero);
        }
        var lb = mf.sharedMesh.bounds;
        var m = t.localToWorldMatrix;
        var b = new Bounds(m.MultiplyPoint3x4(lb.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            var c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            b.Encapsulate(m.MultiplyPoint3x4(c));
        }
        return b;
    }

    static Bounds? BoundsOf(GameObject root, string name)
    {
        var t = Find(root, name);
        if (t == null)
        {
            Debug.LogWarning("互動測試場景：模型裡找不到 " + name + "，改用預設位置");
            return null;
        }
        return BoundsOf(t);
    }

    static float TopY(GameObject root, string name, float fallback)
    {
        var b = BoundsOf(root, name);
        return b.HasValue ? b.Value.max.y : fallback;
    }

    static void Hide(GameObject root, string name)
    {
        var t = Find(root, name);
        if (t == null) return;
        Undo.RecordObject(t.gameObject, "藏起來");
        t.gameObject.SetActive(false);
    }

    // 冰箱門：門軸放在離另一扇門比較遠的那一邊，往玩家那側打開
    static void MakeDoor(Transform door, Vector3 otherDoorCenter, Vector3 openToward)
    {
        var b = BoundsOf(door);
        bool hingeAtMaxX = otherDoorCenter.x < b.center.x;
        var hingePos = new Vector3(hingeAtMaxX ? b.max.x : b.min.x, b.min.y, b.center.z);

        var hinge = new GameObject(door.name + "_Hinge").transform;
        hinge.position = hingePos;
        hinge.SetParent(door.parent, true);
        door.SetParent(hinge, true);

        var toggle = hinge.gameObject.AddComponent<ToggleDoor>();
        Vector3 arm = b.center - hingePos;
        arm.y = 0f;
        Vector3 swung = Quaternion.Euler(0f, 90f, 0f) * arm;     // 轉 +90 度後門的方向
        toggle.openAngle = Vector3.Dot(swung, openToward - hingePos) > 0f ? 100f : -100f;
    }

    static GameObject Box(string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static GameObject Slot(string name, string label, Vector3 pos, Vector3 size, params string[] tags)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var col = go.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = size;
        col.center = new Vector3(0f, size.y * 0.5f, 0f);
        var slot = go.AddComponent<SnapSlot>();
        slot.slotName = label;
        slot.acceptTags = tags;
        return go;
    }

    // 根物件放 Rigidbody + Grabbable，外觀放在子物件，這樣縮放不會影響放在它上面的東西
    static GameObject Item(string name, string label, string tag, PrimitiveType shape, Vector3 pos, Vector3 scale, Material mat)
    {
        var root = new GameObject(name);
        root.transform.position = pos;
        var visual = GameObject.CreatePrimitive(shape);
        visual.name = "Visual";
        visual.transform.SetParent(root.transform, false);
        visual.transform.localScale = scale;
        visual.GetComponent<Renderer>().sharedMaterial = mat;

        var g = root.AddComponent<Grabbable>();       // 會自動加 Rigidbody
        g.itemTag = tag;
        g.displayName = label;
        root.GetComponent<Rigidbody>().mass = 0.2f;
        return root;
    }

    // 用組員的模型當外觀；找不到模型就用方塊代替。根物件的中心 = 模型中心，碰撞是一個剛好包住模型的 BoxCollider
    static GameObject ModelItem(string name, string label, string tag, string modelPath, Vector3 surface, Vector3 fallbackSize, Material fallbackMat)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (asset == null)
        {
            Debug.LogWarning("互動測試場景：找不到模型 " + modelPath + "，先用方塊代替");
            return Item(name, label, tag, PrimitiveType.Cube, surface + Vector3.up * (fallbackSize.y * 0.5f), fallbackSize, fallbackMat);
        }

        var root = new GameObject(name);
        root.transform.position = surface;
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        visual.name = "Visual";
        visual.transform.SetParent(root.transform, false);
        foreach (var c in visual.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        var rs = visual.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(root.transform.position, fallbackSize);
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        visual.transform.position += root.transform.position - b.center;   // 模型中心對齊根物件
        root.transform.position = surface + Vector3.up * b.extents.y;       // 底部貼在桌面上

        var box = root.AddComponent<BoxCollider>();
        box.size = b.size;
        var g = root.AddComponent<Grabbable>();       // 會自動加 Rigidbody
        g.itemTag = tag;
        g.displayName = label;
        root.GetComponent<Rigidbody>().mass = 0.05f;
        return root;
    }

    // 把場景裡的食材變成「範本」，外面包一個 Dispenser：玩家拿走一個就補一個
    // 把餐廳模型裡的某個小物件複製一份，變成可以拿的東西（底部貼在 surface 上）；extra 是要一起拿的附加外觀
    static GameObject PropItem(GameObject restaurant, string sourceName, string name, string label, string tag, Vector3 surface, GameObject extra)
    {
        var src = Find(restaurant, sourceName);
        if (src == null)
        {
            Debug.LogWarning("互動測試場景：模型裡找不到 " + sourceName + "，先用簡單形狀代替");
            if (extra != null) Object.DestroyImmediate(extra);
            return null;
        }
        var visual = Object.Instantiate(src.gameObject, src.position, src.rotation);
        visual.transform.localScale = src.lossyScale;
        visual.name = "Visual";
        visual.SetActive(true);
        foreach (var c in visual.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        if (extra != null) extra.transform.SetParent(visual.transform, true);

        var root = new GameObject(name);
        var rs = visual.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        root.transform.position = b.center;
        visual.transform.SetParent(root.transform, true);
        root.transform.position = new Vector3(surface.x, surface.y + b.extents.y, surface.z);   // 底部貼在桌面上

        var box = root.AddComponent<BoxCollider>();
        box.size = b.size;
        var g = root.AddComponent<Grabbable>();       // 會自動加 Rigidbody
        g.itemTag = tag;
        g.displayName = label;
        root.GetComponent<Rigidbody>().mass = 0.1f;
        return root;
    }

    // 可以拿的東西都存成 Prefab（Assets/Prefabs/Interaction）。
    // 第一次建場景時，用程式組好的東西存成 Prefab；之後如果 Prefab 已經存在，就改用 Prefab（妳在 Prefab 裡改的大小、材質都會保留）。
    // 想讓程式重新產生某個 Prefab，把那個 .prefab 檔刪掉再建一次場景就好。
    const string TeacupEmptyPath = "Assets/teacup/Teacup_Empty.fbx";
    const string TeacupFullPath = "Assets/teacup/Teacup_Tea_Full.fbx";
    const string PopupFontPath = "Assets/Fonts/Noto_Sans_TC,Pixelify_Sans/Noto_Sans_TC/static/NotoSansTC-Bold.ttf";

    // 新茶杯：外觀用空杯模型（Visual），滿杯模型（Visual_Full）先藏起來，倒完茶才換；高度縮放成 height
    static GameObject TeacupItem(Vector3 surface, float height)
    {
        var emptyAsset = AssetDatabase.LoadAssetAtPath<GameObject>(TeacupEmptyPath);
        var fullAsset = AssetDatabase.LoadAssetAtPath<GameObject>(TeacupFullPath);
        if (emptyAsset == null || fullAsset == null)
        {
            Debug.LogWarning("互動測試場景：找不到新茶杯模型（" + TeacupEmptyPath + "），先用餐廳模型裡的杯子");
            return null;
        }

        var root = new GameObject("Cup");
        root.transform.position = surface;
        var empty = (GameObject)PrefabUtility.InstantiatePrefab(emptyAsset);
        empty.name = "Visual";
        empty.transform.SetParent(root.transform, false);
        var full = (GameObject)PrefabUtility.InstantiatePrefab(fullAsset);
        full.name = "Visual_Full";
        full.transform.SetParent(root.transform, false);
        foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        // 縮放成跟原本的杯子一樣高，再把空杯的中心對齊根物件、底部貼桌面（滿杯跟著一起移）
        var b = RendererBounds(empty);
        float s = b.size.y > 1e-4f ? height / b.size.y : 1f;
        empty.transform.localScale *= s;
        full.transform.localScale *= s;
        b = RendererBounds(empty);
        Vector3 shift = root.transform.position - b.center;
        empty.transform.position += shift;
        full.transform.position += shift;
        root.transform.position = surface + Vector3.up * b.extents.y;
        full.SetActive(false);

        var box = root.AddComponent<BoxCollider>();
        box.size = b.size;
        var g = root.AddComponent<Grabbable>();       // 會自動加 Rigidbody
        g.itemTag = "cup";
        g.displayName = "茶杯";
        root.GetComponent<Rigidbody>().mass = 0.1f;

        var cup = root.AddComponent<TeaCup>();
        cup.emptyVisual = empty;
        cup.fullVisual = full;
        return root;
    }

    static Bounds RendererBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.07f);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // overwrite = true：已經有同名 prefab 也用這次做的覆蓋（模型換了的時候）
    static GameObject AsPrefab(GameObject built, string file, bool overwrite = false)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Prefabs", "Interaction");

        string path = PrefabFolder + "/" + file + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing == null || overwrite)
        {
            PrefabUtility.SaveAsPrefabAssetAndConnect(built, path, InteractionMode.AutomatedAction);
            return built;
        }

        var inst = (GameObject)PrefabUtility.InstantiatePrefab(existing, built.scene);
        inst.transform.SetPositionAndRotation(built.transform.position, built.transform.rotation);
        inst.name = built.name;
        Object.DestroyImmediate(built);
        return inst;
    }

    static void MakeDispenser(GameObject item)
    {
        var root = new GameObject(item.name + "_Dispenser");
        root.transform.SetPositionAndRotation(item.transform.position, item.transform.rotation);
        item.transform.SetParent(root.transform, true);
        root.AddComponent<Dispenser>().template = item.GetComponent<Grabbable>();
    }

    // 沒有碰撞的小裝飾（芥末、醬油碟），一開始隱藏
    static GameObject Marker(string name, Transform parent, PrimitiveType shape, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.SetActive(false);
        return go;
    }

    static Material Mat(string name, Color color)
    {
        if (!AssetDatabase.IsValidFolder(MatFolder))
            AssetDatabase.CreateFolder("Assets/Scenes", "TestMaterials");

        string path = MatFolder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
