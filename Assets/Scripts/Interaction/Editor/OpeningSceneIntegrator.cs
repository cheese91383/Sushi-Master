using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// 選單「Sushi Master > 把開場加到目前場景」：把組員做的開店轉場（SampleScene _Opening）搬進目前打開的場景（例如 SampleScene）。
//   1. 先刪掉目前場景裡上次搬進來的東西（可以重按）。
//   2. 以「附加」方式打開 SampleScene _Opening，搬過來：
//        根物件：OpeningSequence（流程）、OpeningUI（走進吧台／按 Enter 的提示字）、BarArea（吧台範圍）、
//                DayMenuUI（組員的選天數選單，飛到監視器視角時跳出來）、BGM（背景音樂）
//        Main Camera 底下的 ShopSign_Japanese（營業牌，掉下來、翻牌用）→ 掛到目前場景的 Main Camera 底下，位置不變
//        餐廳模型底下的 RiceTub_WithRice（新的木製飯桶）→ 掛到目前場景的餐廳模型底下，位置不變
//   3. 餐廳模型裡被組員關掉的子物件（舊飯桶、舊飯桶蓋）在目前場景也關掉。
//   4. 互動道具的 Rice_Dispenser（拿飯的地方）移到組員擺好的位置（新飯桶上面），舊位置和新位置都會印在 Console。
//   5. 搬過來的元件如果還指著 SampleScene _Opening 裡的東西（Main Camera、Business Game Manager、倒數看板、標題…），
//      改成指向目前場景裡同名、同路徑的物件。每一個改動都會印在 Console；找不到的會清成 None 並印警告。
//   6. 流程：開場跟組員的場景一樣，飛到之後就能走路（不用 F8），所以把 Main Camera 上的 BusinessFirstPersonPreview 關掉（不刪）。
//      ChefControls 看到它被關掉，就會在飛到時直接開始走路／重力。
//   7. 選天數選單的 Intro／Title／Game Manager 接到目前場景的 Main Camera、Canvas/TitleScreen、GameManager。
//   8. 關掉 SampleScene _Opening（不存檔），目前場景標成已修改，但不會自動存檔：確認沒問題再 Ctrl+S。
// 這個動作不能 Ctrl+Z；不想要的話，直接重新打開場景、選「不存檔」就回到原本的樣子。
public static class OpeningSceneIntegrator
{
    const string SourceScenePath = "Assets/Scenes/SampleScene _Opening.unity";
    const string DialogTitle = "把開場加到目前場景";
    const string LogPrefix = "[開場整合] ";
    const string CameraName = "Main Camera";
    const string SignName = "ShopSign_Japanese";
    const string RestaurantName = "Sushi restaurant_v13";
    const string RiceTubName = "RiceTub_WithRice";
    const string RiceTubRiceChild = "RiceTub_Rice";
    const string InteractionRootName = "互動道具（自動產生）";
    const string RiceDispenserName = "Rice_Dispenser";
    const string TitlePath = "Canvas/TitleScreen";

    const string DayMenuName = "DayMenuUI";

    static readonly string[] MovedRootNames = { "OpeningSequence", "OpeningUI", "BarArea", DayMenuName, "BGM" };

    [MenuItem("Sushi Master/把開場加到目前場景")]
    static void Integrate()
    {
        var target = SceneManager.GetActiveScene();
        if (!target.IsValid() || string.IsNullOrEmpty(target.path))
        {
            EditorUtility.DisplayDialog(DialogTitle, "請先打開（並存過檔的）主場景，例如 SampleScene，再執行。", "好");
            return;
        }
        if (target.path == SourceScenePath)
        {
            EditorUtility.DisplayDialog(DialogTitle,
                "目前打開的就是 SampleScene _Opening。\n請先打開要加入開場的場景（例如 SampleScene）再執行。", "好");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScenePath) == null)
        {
            EditorUtility.DisplayDialog(DialogTitle, "找不到 " + SourceScenePath, "好");
            return;
        }
        if (SceneManager.GetSceneByPath(SourceScenePath).isLoaded)
        {
            EditorUtility.DisplayDialog(DialogTitle,
                "SampleScene _Opening 已經在 Hierarchy 裡打開了，請先把它關掉（Remove Scene）再執行。", "好");
            return;
        }
        if (target.isDirty)
        {
            if (!EditorUtility.DisplayDialog(DialogTitle,
                    "「" + target.name + "」有還沒存檔的變更。\n要先存檔再繼續嗎？", "存檔並繼續", "取消"))
                return;
            if (!EditorSceneManager.SaveScene(target))
            {
                EditorUtility.DisplayDialog(DialogTitle, "存檔失敗，已取消。", "好");
                return;
            }
        }

        var summary = new StringBuilder();
        var warnings = new List<string>();
        Scene source = default;
        Exception failure = null;
        try
        {
            RemovePreviousIntegration(target, summary);

            source = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(target);

            var moved = new List<GameObject>();

            // ── 根物件整組搬過來 ──
            foreach (var name in MovedRootNames)
            {
                var root = FindRoot(source, name);
                if (root == null)
                {
                    warnings.Add("SampleScene _Opening 裡找不到根物件「" + name + "」，略過。");
                    continue;
                }
                SceneManager.MoveGameObjectToScene(root, target);
                moved.Add(root);
                summary.AppendLine("＋ " + name);
            }

            // ── 營業牌：Main Camera 底下 ──
            var sourceCamera = FindRoot(source, CameraName);
            var targetCamera = FindRoot(target, CameraName);
            if (sourceCamera == null || targetCamera == null)
                warnings.Add("找不到 " + CameraName + "（" + (sourceCamera == null ? "SampleScene _Opening" : target.name) + "），營業牌沒有搬。");
            else
            {
                var sign = MoveChild(sourceCamera.transform, SignName, target, targetCamera.transform, warnings);
                if (sign != null)
                {
                    moved.Add(sign);
                    summary.AppendLine("＋ " + CameraName + "/" + SignName + "（營業牌）");
                }
            }

            // ── 新飯桶：餐廳模型底下 ──
            var sourceRestaurant = FindRoot(source, RestaurantName);
            var targetRestaurant = FindRoot(target, RestaurantName);
            GameObject riceTub = null;
            if (sourceRestaurant == null || targetRestaurant == null)
                warnings.Add("找不到餐廳模型「" + RestaurantName + "」（" + (sourceRestaurant == null ? "SampleScene _Opening" : target.name) + "），新飯桶沒有搬。");
            else
            {
                riceTub = MoveChild(sourceRestaurant.transform, RiceTubName, target, targetRestaurant.transform, warnings);
                if (riceTub != null)
                {
                    moved.Add(riceTub);
                    summary.AppendLine("＋ " + RestaurantName + "/" + RiceTubName + "（新的木製飯桶）");
                }
                int hidden = SyncHiddenParts(sourceRestaurant, targetRestaurant, warnings);
                summary.AppendLine("・餐廳模型裡關掉 " + hidden + " 個組員關掉的子物件（舊飯桶）");
            }

            // ── 拿飯的位置：移到新飯桶上 ──
            MoveRiceDispenser(source, target, riceTub, summary, warnings);

            // ── 修正指回 SampleScene _Opening 的參照 ──
            int remapped = 0;
            foreach (var root in moved)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    foreach (var c in t.GetComponents<Component>())
                        if (c != null)
                            remapped += RemapReferences(c, source, target, warnings);
            summary.AppendLine("・修正 " + remapped + " 個指回 SampleScene _Opening 的參照（細節在 Console）");

            // ── 流程：飛到之後直接走路（跟組員的場景一樣），F8 師傅視角關掉 ──
            if (targetCamera != null)
            {
                foreach (var preview in targetCamera.GetComponents<BusinessFirstPersonPreview>())
                    Disable(preview);
                summary.AppendLine("・關掉 Main Camera 的 BusinessFirstPersonPreview（F8）：開場飛到後直接走進吧台");
                if (targetCamera.GetComponent<ChefControls>() == null)
                    warnings.Add(CameraName + " 上沒有 ChefControls，飛到之後不能走路，走不進吧台。");
                if (targetCamera.GetComponent<IntroFlyIn>() == null)
                    warnings.Add(CameraName + " 上沒有 IntroFlyIn，開場不會開始（OpeningSequence 等它飛到）。");
            }
            if (FindPath(target, TitlePath) == null)
                warnings.Add("目前場景找不到 " + TitlePath + "，標題不會淡出。");

            CheckOpeningSequence(target, warnings);
            WireDayMenu(target, targetCamera, summary, warnings);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            failure = e;
        }
        finally
        {
            if (source.IsValid() && source.isLoaded)
                EditorSceneManager.CloseScene(source, true);      // 不存檔、整個移除
            if (target.IsValid() && target.isLoaded)
                SceneManager.SetActiveScene(target);
        }

        // 出錯：場景只做了一半。開始前已經存過檔，所以重新載入硬碟上的版本＝回到執行前。
        if (failure != null)
        {
            foreach (var w in warnings)
                Debug.LogWarning(LogPrefix + w);
            Debug.LogError(LogPrefix + "中途出錯：" + failure.Message + "（場景只改了一半）");
            if (EditorUtility.DisplayDialog(DialogTitle,
                    "中途出錯，場景只改了一半：\n" + failure.Message +
                    "\n\n要把「" + target.name + "」還原成執行前的樣子嗎？（重新載入硬碟上的版本，不存這次的改動）",
                    "還原", "保持現狀（自己處理）"))
            {
                EditorSceneManager.OpenScene(target.path, OpenSceneMode.Single);
                Debug.Log(LogPrefix + "已還原成執行前的「" + target.name + "」。");
            }
            else
            {
                EditorSceneManager.MarkSceneDirty(target);
                Debug.LogWarning(LogPrefix + "場景保持只改了一半的狀態：不要存檔，重新打開場景選「不存檔」就能回到執行前。");
            }
            return;
        }

        EditorSceneManager.MarkSceneDirty(target);

        foreach (var w in warnings)
            Debug.LogWarning(LogPrefix + w);

        var message = new StringBuilder();
        message.AppendLine("已經把開場加到「" + target.name + "」：");
        message.Append(summary);
        if (warnings.Count > 0)
            message.AppendLine().AppendLine("⚠ 有 " + warnings.Count + " 個警告，請看 Console。");
        message.AppendLine().AppendLine("場景還沒存檔：確認沒問題後請按 Ctrl+S。");
        message.Append("不想要的話，重新打開場景並選「不存檔」。");
        EditorUtility.DisplayDialog(DialogTitle, message.ToString(), "好");
    }

    // 刪掉上次搬進來的東西，讓這個選單可以重按
    static void RemovePreviousIntegration(Scene target, StringBuilder summary)
    {
        // 先收集，再刪；刪掉之後就不再碰那個物件（名字先記下來）
        var old = new List<GameObject>();
        foreach (var root in target.GetRootGameObjects())
            if (root != null && Array.IndexOf(MovedRootNames, root.name) >= 0)
                old.Add(root);
        foreach (var root in old)
        {
            if (root == null)
                continue;
            string name = root.name;
            Debug.Log(LogPrefix + "刪掉舊的「" + name + "」");
            Object.DestroyImmediate(root);
            summary.AppendLine("－ 先刪掉舊的 " + name);
        }

        // 刪完之後重新找父物件
        RemoveChildren(FindRoot(target, CameraName), SignName, summary);
        RemoveChildren(FindRoot(target, RestaurantName), RiceTubName, summary);
    }

    static void RemoveChildren(GameObject parent, string childName, StringBuilder summary)
    {
        if (parent == null)
            return;
        var old = new List<GameObject>();
        foreach (Transform child in parent.transform)
            if (child.name == childName)
                old.Add(child.gameObject);
        foreach (var go in old)
        {
            if (go == null)
                continue;
            Debug.Log(LogPrefix + "刪掉舊的「" + parent.name + "/" + childName + "」", parent);
            Object.DestroyImmediate(go);
            summary.AppendLine("－ 先刪掉舊的 " + parent.name + "/" + childName);
        }
    }

    // 把 sourceParent 底下的 childName 搬到 target 場景的 targetParent 底下，local 位置／角度／大小不變。
    // 優先整個搬（保留所有 Prefab 覆寫）；搬不了就重新生成同一個 Prefab，再照抄位置和子物件開關。
    static GameObject MoveChild(Transform sourceParent, string childName, Scene target, Transform targetParent, List<string> warnings)
    {
        var child = sourceParent.Find(childName);
        if (child == null)
        {
            warnings.Add("SampleScene _Opening 的 " + PathText(sourceParent) + " 底下找不到 " + childName + "，略過。");
            return null;
        }

        var localPos = child.localPosition;
        var localRot = child.localRotation;
        var localScale = child.localScale;
        int sibling = child.GetSiblingIndex();
        GameObject result;
        try
        {
            child.SetParent(null, false);
            SceneManager.MoveGameObjectToScene(child.gameObject, target);
            child.SetParent(targetParent, false);
            result = child.gameObject;
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogPrefix + childName + " 沒辦法整個搬（" + e.Message + "），改成重新生成 Prefab。");
            result = Recreate(child, sibling, sourceParent, targetParent, warnings);
            if (result == null)
                return null;
        }

        var t = result.transform;
        t.localPosition = localPos;
        t.localRotation = localRot;
        t.localScale = localScale;
        EditorUtility.SetDirty(t);
        Debug.Log(LogPrefix + "搬過來 " + PathText(t) + "  local 位置 " + localPos.ToString("F3") + "  世界位置 " + t.position.ToString("F3")
                  + (PrefabUtility.IsAddedGameObjectOverride(result) ? "（餐廳 Prefab 上新增的物件）" : ""), result);
        return result;
    }

    static GameObject Recreate(Transform original, int sibling, Transform sourceParent, Transform targetParent, List<string> warnings)
    {
        // 如果剛才 SetParent(null) 成功但搬場景失敗，先放回原位
        if (original.parent == null && original.gameObject.scene == sourceParent.gameObject.scene)
        {
            try { original.SetParent(sourceParent, false); original.SetSiblingIndex(sibling); }
            catch (Exception) { }
        }

        var asset = PrefabUtility.GetCorrespondingObjectFromOriginalSource(original.gameObject);
        if (asset == null)
        {
            warnings.Add(original.name + " 不是 Prefab，也沒辦法搬，略過。");
            return null;
        }
        var copy = (GameObject)PrefabUtility.InstantiatePrefab(asset, targetParent);
        copy.name = original.name;
        copy.SetActive(original.gameObject.activeSelf);
        // 子物件的開關照抄（例如營業牌背面）
        foreach (var src in original.GetComponentsInChildren<Transform>(true))
        {
            if (src == original) continue;
            var rel = RelativePath(original, src);
            var dst = copy.transform.Find(rel);
            if (dst != null && dst.gameObject.activeSelf != src.gameObject.activeSelf)
                dst.gameObject.SetActive(src.gameObject.activeSelf);
        }
        return copy;
    }

    // 餐廳模型裡，組員在 _Opening 關掉的子物件（舊飯桶），目前場景也關掉。只關不開。
    static int SyncHiddenParts(GameObject sourceRestaurant, GameObject targetRestaurant, List<string> warnings)
    {
        var targetByAsset = new Dictionary<Object, GameObject>();
        foreach (var t in targetRestaurant.GetComponentsInChildren<Transform>(true))
        {
            var asset = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
            if (asset != null && !targetByAsset.ContainsKey(asset))
                targetByAsset.Add(asset, t.gameObject);
        }

        int count = 0;
        foreach (var t in sourceRestaurant.GetComponentsInChildren<Transform>(true))
        {
            var asset = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
            if (asset == null || !targetByAsset.TryGetValue(asset, out var match))
                continue;
            if (t.gameObject.activeSelf == match.activeSelf)
                continue;
            if (!t.gameObject.activeSelf)
            {
                match.SetActive(false);
                EditorUtility.SetDirty(match);
                count++;
                Debug.Log(LogPrefix + "關掉 " + PathText(match.transform) + "（組員在 _Opening 關掉的，被新飯桶取代）", match);
            }
            else
            {
                warnings.Add(PathText(match.transform) + " 在 _Opening 是開的、在目前場景是關的；沒有改，請自己確認。");
            }
        }
        return count;
    }

    // 組員把 Rice_Dispenser 擺到新飯桶上；目前場景的 Rice_Dispenser 改到同一個世界位置。
    static void MoveRiceDispenser(Scene source, Scene target, GameObject riceTub, StringBuilder summary, List<string> warnings)
    {
        var from = FindPath(source, InteractionRootName + "/" + RiceDispenserName);
        var to = FindPath(target, InteractionRootName + "/" + RiceDispenserName);
        if (to == null)
        {
            warnings.Add("目前場景找不到 " + InteractionRootName + "/" + RiceDispenserName + "（拿飯的地方），沒有對齊新飯桶。");
            return;
        }

        var before = to.transform.position;
        if (from != null)
        {
            to.transform.SetPositionAndRotation(from.transform.position, from.transform.rotation);
            EditorUtility.SetDirty(to.transform);
            Debug.Log(LogPrefix + RiceDispenserName + " 從 " + before.ToString("F3") + " 移到 " + to.transform.position.ToString("F3")
                      + "（照 _Opening 裡組員擺的位置）", to);
            summary.AppendLine("・Rice_Dispenser（拿飯的地方）移到新飯桶上：" + before.ToString("F2") + " → " + to.transform.position.ToString("F2"));
            CompareChildPoses(from.transform, to.transform, warnings);
        }
        else
        {
            warnings.Add("_Opening 裡找不到 " + RiceDispenserName + "，拿飯的位置沒有改。");
        }

        // 報告跟新飯桶的相對位置
        if (riceTub == null)
            return;
        var riceSurface = riceTub.transform.Find(RiceTubRiceChild);
        var bounds = RendererBounds(riceSurface != null ? riceSurface.gameObject : riceTub);
        if (!bounds.HasValue)
        {
            warnings.Add(RiceTubName + " 沒有 Renderer，量不到飯桶位置。");
            return;
        }
        var b = bounds.Value;
        var p = to.transform.position;
        float horizontal = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(b.center.x, b.center.z));
        Debug.Log(LogPrefix + "新飯桶" + (riceSurface != null ? "裡的飯" : "") + "：中心 " + b.center.ToString("F3") + "、頂面 y = " + b.max.y.ToString("F3")
                  + "；Rice_Dispenser 在 " + p.ToString("F3") + "，水平差 " + horizontal.ToString("F3") + " m、高度差 " + (p.y - b.max.y).ToString("F3") + " m", to);
        if (horizontal > Mathf.Max(b.extents.x, b.extents.z))
            warnings.Add("Rice_Dispenser 不在新飯桶正上方（水平差 " + horizontal.ToString("F2") + " m），請在 Scene 裡看一下。");
    }

    static void CompareChildPoses(Transform from, Transform to, List<string> warnings)
    {
        foreach (Transform src in from)
        {
            var dst = to.Find(src.name);
            if (dst == null) continue;
            if ((dst.localPosition - src.localPosition).sqrMagnitude > 1e-6f)
                warnings.Add(PathText(dst) + " 的 local 位置跟 _Opening 不一樣（" + dst.localPosition.ToString("F3") + " vs " + src.localPosition.ToString("F3") + "），沒有改。");
        }
    }

    static Bounds? RendererBounds(GameObject go)
    {
        Bounds? result = null;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (result == null) result = r.bounds;
            else { var b = result.Value; b.Encapsulate(r.bounds); result = b; }
        }
        return result;
    }

    // 搬完之後確認 OpeningSequence 的欄位都有接上
    static void CheckOpeningSequence(Scene target, List<string> warnings)
    {
        var root = FindRoot(target, "OpeningSequence");
        if (root == null)
            return;
        foreach (var seq in root.GetComponentsInChildren<OpeningSequence>(true))
        {
            var so = new SerializedObject(seq);
            var it = so.GetIterator();
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.name == "m_Script")
                    continue;
                if (it.objectReferenceValue == null)
                    warnings.Add("OpeningSequence." + it.propertyPath + " 是 None。");
                else
                    Debug.Log(LogPrefix + "OpeningSequence." + it.propertyPath + " = " + Describe(it.objectReferenceValue), seq);
            }
        }
    }

    // 選天數選單：Intro／Title／Game Manager 直接接好（不靠執行時自己找）
    static void WireDayMenu(Scene target, GameObject camera, StringBuilder summary, List<string> warnings)
    {
        var root = FindRoot(target, DayMenuName);
        if (root == null)
            return;
        var menu = root.GetComponent<DaySelectMenu>();
        if (menu == null)
        {
            warnings.Add(DayMenuName + " 上沒有 DaySelectMenu。");
            return;
        }

        var intro = camera != null ? camera.GetComponent<IntroFlyIn>() : null;
        var title = FindPath(target, TitlePath);
        GameManager gameManager = null;
        foreach (var r in target.GetRootGameObjects())
        {
            gameManager = r.GetComponentInChildren<GameManager>(true);
            if (gameManager != null) break;
        }

        var so = new SerializedObject(menu);
        so.FindProperty("intro").objectReferenceValue = intro;
        so.FindProperty("title").objectReferenceValue = title;
        so.FindProperty("gameManager").objectReferenceValue = gameManager;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(menu);

        if (intro == null) warnings.Add("DayMenuUI.Intro 找不到 Main Camera 的 IntroFlyIn，選單不會跳出來。");
        if (title == null) warnings.Add("DayMenuUI.Title 找不到 " + TitlePath + "。");
        if (gameManager == null) warnings.Add("DayMenuUI.Game Manager 找不到 GameManager，人數／時間和過關進度不會生效。");
        Debug.Log(LogPrefix + "DayMenuUI：Intro = " + (intro != null ? Describe(intro) : "None")
                  + "、Title = " + (title != null ? Describe(title) : "None")
                  + "、Game Manager = " + (gameManager != null ? Describe(gameManager) : "None"), menu);
        summary.AppendLine("・選天數選單接到 Main Camera（IntroFlyIn）、TitleScreen、" + (gameManager != null ? gameManager.name : "（找不到 GameManager）"));
    }

    static void Disable(Behaviour behaviour)
    {
        if (!behaviour.enabled)
            return;
        behaviour.enabled = false;
        EditorUtility.SetDirty(behaviour);
        Debug.Log(LogPrefix + "關掉 " + behaviour.GetType().Name + "（" + PathText(behaviour.transform) + "）", behaviour);
    }

    // 把元件上所有「指向 source 場景」的參照，換成 target 場景裡同路徑、同型別、同順序的物件。回傳改了幾個。
    static int RemapReferences(Component component, Scene source, Scene target, List<string> warnings)
    {
        var so = new SerializedObject(component);
        var it = so.GetIterator();
        int count = 0;
        while (it.Next(true))
        {
            if (it.propertyType != SerializedPropertyType.ObjectReference)
                continue;
            var value = it.objectReferenceValue;
            if (value == null || SceneOf(value) != source)
                continue;

            var where = PathText(component.transform) + " ▸ " + component.GetType().Name + "." + it.propertyPath;
            var replacement = FindCounterpart(value, target);
            it.objectReferenceValue = replacement;
            if (replacement != null)
            {
                count++;
                Debug.Log(LogPrefix + where + "：" + Describe(value) + " → " + Describe(replacement), component);
            }
            else
            {
                warnings.Add(where + " 指向 SampleScene _Opening 的 " + Describe(value) + "，在目前場景找不到對應物件，已清成 None。");
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return count;
    }

    static Scene SceneOf(Object obj)
    {
        if (obj is GameObject go) return go.scene;
        if (obj is Component c) return c.gameObject.scene;
        return default;
    }

    static Object FindCounterpart(Object original, Scene target)
    {
        var sourceObject = original is GameObject g ? g : ((Component)original).gameObject;
        var names = new List<string>();
        for (var t = sourceObject.transform; t != null; t = t.parent)
            names.Insert(0, t.name);

        GameObject found = null;
        foreach (var root in target.GetRootGameObjects())
        {
            if (root.name != names[0])
                continue;
            found = FindChildPath(root.transform, names, 1);
            if (found != null)
                break;
        }
        if (found == null)
            return null;
        if (original is GameObject)
            return found;

        var type = original.GetType();
        int index = IndexAmongType(sourceObject, (Component)original, type);
        int i = 0;
        foreach (var c in found.GetComponents(type))
        {
            if (c.GetType() != type) continue;
            if (i++ == index) return c;
        }
        return null;
    }

    static GameObject FindChildPath(Transform current, List<string> names, int depth)
    {
        if (depth == names.Count)
            return current.gameObject;
        foreach (Transform child in current)
        {
            if (child.name != names[depth]) continue;
            var found = FindChildPath(child, names, depth + 1);
            if (found != null) return found;
        }
        return null;
    }

    static int IndexAmongType(GameObject owner, Component component, Type type)
    {
        int i = 0;
        foreach (var c in owner.GetComponents(type))
        {
            if (c.GetType() != type) continue;
            if (c == component) return i;
            i++;
        }
        return 0;
    }

    static GameObject FindPath(Scene scene, string path)
    {
        var names = new List<string>(path.Split('/'));
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != names[0]) continue;
            var found = FindChildPath(root.transform, names, 1);
            if (found != null) return found;
        }
        return null;
    }

    static GameObject FindRoot(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == name)
                return root;
        return null;
    }

    static string RelativePath(Transform root, Transform t)
    {
        var path = t.name;
        for (var p = t.parent; p != null && p != root; p = p.parent)
            path = p.name + "/" + path;
        return path;
    }

    static string PathText(Transform t)
    {
        var path = t.name;
        for (var p = t.parent; p != null; p = p.parent)
            path = p.name + "/" + path;
        return path;
    }

    static string Describe(Object obj)
    {
        if (obj is GameObject go) return PathText(go.transform);
        if (obj is Component c) return PathText(c.transform) + " (" + c.GetType().Name + ")";
        return obj.name;
    }
}
