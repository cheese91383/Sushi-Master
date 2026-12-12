using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// 選單「Sushi Master > 把切魚加到目前場景」：把 FishTea_Test 的切魚系統搬進目前打開的場景（例如 SampleScene）。
//   1. 先刪掉目前場景裡上次搬進來的 FishCuttingSystem（可以重按）。
//   2. 以「附加」方式打開 FishTea_Test，把根物件 FishCuttingSystem 整組搬過來：
//        FishCuttingController、CuttingKnife、五種魚塊（Salmon/Tuna/Tamago/Unagi/Ika_Block）、五種切片樣板、Salmon_Block_Dispenser
//      （切線、切魚 UI 都是執行時才產生，不用搬；餐廳模型、攝影機、玩家、互動道具、泡茶都不搬。）
//   3. 搬過來的元件如果還指著 FishTea_Test 裡的東西（例如 fishTrayOutput → 餐廳模型裡的魚片托盤），
//      改成指向目前場景裡同路徑的物件；路徑對不上時，改找同一個 Prefab / 模型來源的對應物件。
//      每一個改動都會印在 Console；找不到的會清成 None 並印警告。
//   4. 檢查兩個場景的餐廳模型擺放（位置、開關）是否一樣，不一樣的只印警告、不會改。
//   5. testMode 關掉、加上 CuttingOrderBridge（照櫃檯客人的訂單切魚）、
//      Salmon_Block_Dispenser 關掉（測試用：會一直補一塊可以拿的鮭魚肉塊），然後執行組員的「切魚 UI/掛到目前場景」。
//   6. 關掉 FishTea_Test（不存檔），目前場景標成已修改，但不會自動存檔：確認沒問題再 Ctrl+S。
// 這個動作不能 Ctrl+Z；不想要的話，直接重新打開場景、選「不存檔」就回到原本的樣子。
public static class FishCuttingSceneIntegrator
{
    const string SourceScenePath = "Assets/Scenes/FishTea_Test.unity";
    const string DialogTitle = "把切魚加到目前場景";
    const string LogPrefix = "[切魚整合] ";
    const string RootName = "FishCuttingSystem";
    const string RestaurantRootName = "Sushi restaurant_v13";
    const string DispenserName = "Salmon_Block_Dispenser";
    const string FishUIMenu = "Sushi Master/切魚 UI/掛到目前場景";
    const string InteractionMenu = "Sushi Master/把互動加到目前場景";

    [MenuItem("Sushi Master/把切魚加到目前場景")]
    static void Integrate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(DialogTitle, "請先停止 Play 模式再執行。", "好");
            return;
        }
        var target = SceneManager.GetActiveScene();
        if (!target.IsValid() || string.IsNullOrEmpty(target.path))
        {
            EditorUtility.DisplayDialog(DialogTitle, "請先打開（並存過檔的）主場景，例如 SampleScene，再執行。", "好");
            return;
        }
        if (target.path == SourceScenePath)
        {
            EditorUtility.DisplayDialog(DialogTitle,
                "目前打開的就是 FishTea_Test。\n請先打開要加入切魚的場景（例如 SampleScene）再執行。", "好");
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
                "FishTea_Test 已經在 Hierarchy 裡打開了，請先把它關掉（Remove Scene）再執行。", "好");
            return;
        }
        var other = FindOtherController(target);
        if (other != null)
        {
            EditorUtility.DisplayDialog(DialogTitle,
                "「" + target.name + "」裡已經有一個不在 " + RootName + " 底下的切魚系統：\n" + PathText(other.transform) +
                "\n\n為了不要變成兩套，已取消。要用這個選單的話，請先刪掉它。", "好");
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
        bool movedOk = false;
        try
        {
            RemovePreviousIntegration(target, summary);

            source = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(target);

            // ── 搬整組物件 ──
            var root = FindRoot(source, RootName);
            if (root == null)
                throw new InvalidOperationException("FishTea_Test 裡找不到根物件「" + RootName + "」。");

            CheckRestaurant(source, target, warnings, summary);

            SceneManager.MoveGameObjectToScene(root, target);
            summary.AppendLine("＋ " + RootName + "（切魚系統、刀、五種魚塊與切片樣板）");

            // ── 修正指回 FishTea_Test 的參照 ──
            int remapped = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                foreach (var c in t.GetComponents<Component>())
                    if (c != null)
                        remapped += RemapReferences(c, source, target, warnings);
            summary.AppendLine("・修正 " + remapped + " 個指回 FishTea_Test 的參照（細節在 Console）");

            // ── 正式場景的設定 ──
            var controller = root.GetComponent<FishCuttingController>();
            if (controller == null)
            {
                warnings.Add(RootName + " 上沒有 FishCuttingController。");
            }
            else
            {
                if (controller.testMode)
                {
                    controller.testMode = false;
                    EditorUtility.SetDirty(controller);
                }
                summary.AppendLine("・FishCuttingController.testMode 關掉（F6/F7 測試鍵不會作用，照訂單切）");

                if (controller.fishTrayOutput == null)
                    warnings.Add("FishCuttingController.fishTrayOutput 是 None，切好的魚片沒地方放，請手動指定 Fish_Tray。");
                else if (!controller.fishTrayOutput.gameObject.activeInHierarchy)
                    warnings.Add("fishTrayOutput（" + PathText(controller.fishTrayOutput) + "）在 " + target.name +
                                 " 裡是關著的，魚片會排在看不見的托盤位置上。");
                else
                    Debug.Log(LogPrefix + "fishTrayOutput = " + PathText(controller.fishTrayOutput), controller);

                if (controller.knife == null)
                    warnings.Add("FishCuttingController.knife 是 None。");

                if (controller.GetComponent<CuttingOrderBridge>() == null)
                {
                    controller.gameObject.AddComponent<CuttingOrderBridge>();
                    summary.AppendLine("・加上 CuttingOrderBridge（櫃檯客人點壽司就開始切對應的魚）");
                }
                if (Object.FindAnyObjectByType<CustomerManager>(FindObjectsInactive.Include) == null)
                    warnings.Add(target.name + " 裡沒有 CustomerManager，CuttingOrderBridge 等不到訂單。請先跑「把客人排隊加到目前場景」。");
            }

            var dispenserTf = root.transform.Find(DispenserName);
            if (dispenserTf != null)
            {
                foreach (var d in dispenserTf.GetComponents<Dispenser>())
                    if (d.enabled)
                    {
                        d.enabled = false;
                        EditorUtility.SetDirty(d);
                    }
                summary.AppendLine("・關掉 " + DispenserName + "（測試用，會一直補一塊鮭魚肉塊；要的話自己勾回來）");
            }

            movedOk = true;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            warnings.Add("中途出錯：" + e.Message + "（建議重新打開場景、不要存檔）");
        }
        finally
        {
            if (source.IsValid() && source.isLoaded)
                EditorSceneManager.CloseScene(source, true);      // 不存檔、整個移除
            SceneManager.SetActiveScene(target);
        }

        EditorSceneManager.MarkSceneDirty(target);

        // ── 組員的切魚 UI 選單（掛 FishCuttingUI + 字型）──
        if (movedOk)
        {
            if (EditorApplication.ExecuteMenuItem(FishUIMenu))
                summary.AppendLine("・執行「" + FishUIMenu + "」（掛切魚 UI 與字型）");
            else
                warnings.Add("找不到選單「" + FishUIMenu + "」，切魚 UI 會在執行時自動補上，但字型可能沒指定。");
        }

        foreach (var w in warnings)
            Debug.LogWarning(LogPrefix + w);

        var message = new StringBuilder();
        message.AppendLine(movedOk ? "已經把切魚加到「" + target.name + "」：" : "切魚沒有加成功：");
        message.Append(summary);
        if (warnings.Count > 0)
            message.AppendLine().AppendLine("⚠ 有 " + warnings.Count + " 個警告，請看 Console。");
        if (!movedOk)
        {
            message.AppendLine().Append("建議重新打開場景並選「不存檔」。");
            EditorUtility.DisplayDialog(DialogTitle, message.ToString(), "好");
            return;
        }
        message.AppendLine().AppendLine("接著還要重跑一次「" + InteractionMenu + "」：");
        message.AppendLine("它看到切魚系統後，托盤上就不再放鮭魚／鮪魚／玉子／花枝／鰻魚（改成用切的），只留蝦子。");
        message.AppendLine().AppendLine("場景還沒存檔：都確認沒問題後請按 Ctrl+S。");
        message.Append("不想要的話，重新打開場景並選「不存檔」。");

        bool runInteraction = EditorUtility.DisplayDialog(DialogTitle, message.ToString(),
            "現在重跑「把互動加到目前場景」", "我等一下自己按");
        if (runInteraction && !EditorApplication.ExecuteMenuItem(InteractionMenu))
            EditorUtility.DisplayDialog(DialogTitle, "找不到選單「" + InteractionMenu + "」，請自己從選單執行。", "好");
    }

    // 刪掉上次搬進來的東西，讓這個選單可以重按
    static void RemovePreviousIntegration(Scene target, StringBuilder summary)
    {
        foreach (var root in target.GetRootGameObjects())
        {
            if (root.name != RootName)
                continue;
            Debug.Log(LogPrefix + "刪掉舊的「" + root.name + "」");
            Object.DestroyImmediate(root);
            summary.AppendLine("－ 先刪掉舊的 " + RootName);
        }
    }

    static FishCuttingController FindOtherController(Scene target)
    {
        foreach (var root in target.GetRootGameObjects())
        {
            if (root.name == RootName)
                continue;
            var c = root.GetComponentInChildren<FishCuttingController>(true);
            if (c != null)
                return c;
        }
        return null;
    }

    // 兩個場景的餐廳模型要擺得一樣，切魚的刀、魚塊才會對到砧板；不一樣只印警告
    static void CheckRestaurant(Scene source, Scene target, List<string> warnings, StringBuilder summary)
    {
        var from = FindRoot(source, RestaurantRootName);
        var to = FindRoot(target, RestaurantRootName);
        if (from == null || to == null)
        {
            warnings.Add("找不到餐廳模型「" + RestaurantRootName + "」（" + (from == null ? "FishTea_Test" : target.name) +
                         "），沒辦法確認位置有沒有對齊。");
            return;
        }

        int diffs = 0;
        var a = from.transform;
        var b = to.transform;
        if ((a.position - b.position).sqrMagnitude > 1e-6f || Quaternion.Angle(a.rotation, b.rotation) > 0.01f ||
            (a.lossyScale - b.lossyScale).sqrMagnitude > 1e-6f)
        {
            diffs++;
            warnings.Add("餐廳模型位置不一樣：FishTea_Test " + a.position.ToString("F3") + " / " + a.eulerAngles.ToString("F1") +
                         "，" + target.name + " " + b.position.ToString("F3") + " / " + b.eulerAngles.ToString("F1") +
                         "。切魚的刀、魚塊會對不到砧板。");
        }

        // 子物件：同路徑比較開關與位置
        foreach (var t in a.GetComponentsInChildren<Transform>(true))
        {
            if (t == a) continue;
            var rel = RelativePath(a, t);
            var u = b.Find(rel);
            if (u == null)
            {
                Debug.Log(LogPrefix + "餐廳模型：" + target.name + " 裡沒有 " + rel + "（可能改過名字）");
                continue;
            }
            if (t.gameObject.activeSelf != u.gameObject.activeSelf)
            {
                diffs++;
                warnings.Add("餐廳模型的「" + rel + "」：FishTea_Test 是" + (t.gameObject.activeSelf ? "開" : "關") +
                             "，" + target.name + " 是" + (u.gameObject.activeSelf ? "開" : "關") + "（沒有改，請自己確認）。");
            }
            if ((t.position - u.position).sqrMagnitude > 1e-6f)
            {
                diffs++;
                warnings.Add("餐廳模型的「" + rel + "」位置不一樣：FishTea_Test " + t.position.ToString("F3") +
                             "，" + target.name + " " + u.position.ToString("F3") + "。");
            }
        }
        summary.AppendLine(diffs == 0
            ? "・餐廳模型兩邊擺放一樣（位置對得上）"
            : "・餐廳模型有 " + diffs + " 個地方跟 FishTea_Test 不一樣（看 Console）");
    }

    // 把元件上所有「指向 source 場景」的參照，換成 target 場景裡的對應物件。回傳改了幾個。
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
            var how = "同路徑";
            var replacement = FindCounterpart(value, target);
            if (replacement == null)
            {
                replacement = FindByPrefabSource(value, target);
                how = "同 Prefab 來源";
            }
            it.objectReferenceValue = replacement;
            if (replacement != null)
            {
                count++;
                Debug.Log(LogPrefix + where + "：" + Describe(value) + " → " + Describe(replacement) + "（" + how + "）", component);
            }
            else
            {
                warnings.Add(where + " 指向 FishTea_Test 的 " + Describe(value) + "，在目前場景找不到對應物件，已清成 None。");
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

    // 路徑對不上（例如模型裡的物件被改過名字）時：找 target 裡來自同一個 Prefab / 模型物件的唯一對應
    static Object FindByPrefabSource(Object original, Scene target)
    {
        var asset = PrefabUtility.GetCorrespondingObjectFromSource(original);
        if (asset == null)
            return null;

        Object match = null;
        foreach (var root in target.GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (original is GameObject)
                {
                    if (PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) != asset) continue;
                    if (match != null) return null;   // 不只一個，不猜
                    match = t.gameObject;
                }
                else
                {
                    foreach (var c in t.GetComponents(original.GetType()))
                    {
                        if (PrefabUtility.GetCorrespondingObjectFromSource(c) != asset) continue;
                        if (match != null) return null;
                        match = c;
                    }
                }
            }
        }
        return match;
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
