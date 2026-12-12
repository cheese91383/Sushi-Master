using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// 選單「Sushi Master > 把客人排隊加到目前場景」：把 Test_CustomerQueue 的客人排隊系統搬進目前打開的場景（例如 SampleScene）。
//   1. 先刪掉目前場景裡上次搬進來的物件（可以重按）。
//   2. 以「附加」方式打開 Test_CustomerQueue，把下面 5 個根物件整組搬過來（搬整組，裡面互相的參照不會斷）：
//        Business Game Manager、Business Countdown Anchor、Chef First Person Preview、Customer Queue、Customer Routes
//   3. 搬過來的元件如果還指著 Test_CustomerQueue 裡的東西（Main Camera、Canvas、Customer1–5、Entrance、LineSpot0–3…），
//      改成指向目前場景裡同名、同路徑的物件。每一個改動都會印在 Console；找不到的會清成 None 並印警告。
//   4. LineSpot0–3 的位置照 Test_CustomerQueue 擺；Main Camera 加上 BusinessFirstPersonPreview（F8 切到師傅視角）。
//   5. 跟 Test_CustomerQueue 一樣：Customer1–5 關掉（只當生成用的樣板）、LevelManager / LevelTester 關掉（Space/1/2/3 會打架），
//      CustomerQueueTester 也關掉（2–7 是假交餐的測試鍵，要除錯時可以自己勾回來）。
//   6. 關掉 Test_CustomerQueue（不存檔），目前場景標成已修改，但不會自動存檔：確認沒問題再 Ctrl+S。
// 這個動作不能 Ctrl+Z；不想要的話，直接重新打開場景、選「不存檔」就回到原本的樣子。
public static class CustomerQueueSceneIntegrator
{
    const string SourceScenePath = "Assets/Scenes/Test_CustomerQueue.unity";
    const string DialogTitle = "把客人排隊加到目前場景";
    const string LogPrefix = "[客人排隊整合] ";
    const string CameraName = "Main Camera";

    static readonly string[] MovedRootNames =
    {
        "Business Game Manager",
        "Business Countdown Anchor",
        "Chef First Person Preview",
        "Customer Queue",
        "Customer Routes",
    };

    static readonly string[] CustomerTemplateNames = { "Customer1", "Customer2", "Customer3", "Customer4", "Customer5" };
    static readonly string[] LineSpotNames = { "LineSpot0", "LineSpot1", "LineSpot2", "LineSpot3" };

    [MenuItem("Sushi Master/把客人排隊加到目前場景")]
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
                "目前打開的就是 Test_CustomerQueue。\n請先打開要加入客人排隊的場景（例如 SampleScene）再執行。", "好");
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
                "Test_CustomerQueue 已經在 Hierarchy 裡打開了，請先把它關掉（Remove Scene）再執行。", "好");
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
        try
        {
            RemovePreviousIntegration(target, summary);

            source = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(target);

            // ── 搬整組物件 ──
            var moved = new List<GameObject>();
            foreach (var name in MovedRootNames)
            {
                var root = FindRoot(source, name);
                if (root == null)
                {
                    warnings.Add("Test_CustomerQueue 裡找不到根物件「" + name + "」，略過。");
                    continue;
                }
                SceneManager.MoveGameObjectToScene(root, target);
                moved.Add(root);
                summary.AppendLine("＋ " + name);
            }

            // ── 修正指回 Test_CustomerQueue 的參照 ──
            int remapped = 0;
            foreach (var root in moved)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    foreach (var c in t.GetComponents<Component>())
                        if (c != null)
                            remapped += RemapReferences(c, source, target, warnings);

            // ── LineSpot 位置照 Test_CustomerQueue ──
            foreach (var name in LineSpotNames)
            {
                var from = FindRoot(source, name);
                var to = FindRoot(target, name);
                if (from == null || to == null)
                {
                    warnings.Add("找不到 " + name + "（" + (from == null ? "Test_CustomerQueue" : target.name) + "），位置沒有同步。");
                    continue;
                }
                to.transform.SetPositionAndRotation(from.transform.position, from.transform.rotation);
                EditorUtility.SetDirty(to.transform);
                Debug.Log(LogPrefix + name + " 位置改成 " + from.transform.position.ToString("F3"), to);
            }
            summary.AppendLine("・LineSpot0–3 位置改成跟 Test_CustomerQueue 一樣");

            // ── Main Camera 加上 BusinessFirstPersonPreview（F8 師傅視角）──
            var sourceCamera = FindRoot(source, CameraName);
            var targetCamera = FindRoot(target, CameraName);
            if (sourceCamera == null || targetCamera == null)
            {
                warnings.Add("找不到 " + CameraName + "，沒有加 BusinessFirstPersonPreview。");
            }
            else
            {
                var sourcePreview = sourceCamera.GetComponent<BusinessFirstPersonPreview>();
                if (sourcePreview == null)
                {
                    warnings.Add("Test_CustomerQueue 的 Main Camera 上沒有 BusinessFirstPersonPreview。");
                }
                else
                {
                    if (targetCamera.GetComponent<IntroFlyIn>() == null)
                        warnings.Add(target.name + " 的 Main Camera 沒有 IntroFlyIn；BusinessFirstPersonPreview 需要它，F8 會不能用。");
                    var preview = targetCamera.AddComponent<BusinessFirstPersonPreview>();
                    EditorUtility.CopySerialized(sourcePreview, preview);
                    remapped += RemapReferences(preview, source, target, warnings);
                    summary.AppendLine("・Main Camera 加上 BusinessFirstPersonPreview（F8 切師傅視角）");
                }

                // F8 到師傅視角後可以走路、轉頭（IntroFlyIn 會把 CameraRig 關掉，不加的話鏡頭是固定的）
                if (targetCamera.GetComponent<ChefControls>() == null)
                {
                    targetCamera.AddComponent<ChefControls>();   // RequireComponent 會一起加 CharacterController
                    summary.AppendLine("・Main Camera 加上 ChefControls（師傅視角 WASD 走路、滑鼠轉頭）");
                }
            }

            // ── 跟 Test_CustomerQueue 一樣的設定，避免打架 ──
            foreach (var name in CustomerTemplateNames)
            {
                var customer = FindRoot(target, name);
                if (customer == null)
                {
                    warnings.Add("找不到 " + name + "，CustomerManager 的客人樣板會少一個。");
                    continue;
                }
                if (customer.activeSelf)
                {
                    customer.SetActive(false);
                    EditorUtility.SetDirty(customer);
                }
            }
            summary.AppendLine("・Customer1–5 設成不啟用（只當生成樣板）");

            int levelOff = 0;
            foreach (var root in target.GetRootGameObjects())
            {
                foreach (var level in root.GetComponentsInChildren<LevelManager>(true))
                    levelOff += Disable(level);
                foreach (var tester in root.GetComponentsInChildren<LevelTester>(true))
                    levelOff += Disable(tester);
            }
            if (levelOff > 0)
                summary.AppendLine("・關掉舊的 LevelManager / LevelTester（Space/1/2/3 會跟營業倒數打架）");

            foreach (var root in moved)
                foreach (var tester in root.GetComponentsInChildren<CustomerQueueTester>(true))
                    Disable(tester);
            summary.AppendLine("・關掉 CustomerQueueTester（2–7 假交餐測試鍵；要除錯可以自己勾回來）");

            summary.AppendLine("・修正 " + remapped + " 個指回 Test_CustomerQueue 的參照（細節在 Console）");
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

        foreach (var w in warnings)
            Debug.LogWarning(LogPrefix + w);

        var message = new StringBuilder();
        message.AppendLine("已經把客人排隊加到「" + target.name + "」：");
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
        foreach (var root in target.GetRootGameObjects())
        {
            if (Array.IndexOf(MovedRootNames, root.name) < 0)
                continue;
            Debug.Log(LogPrefix + "刪掉舊的「" + root.name + "」");
            Object.DestroyImmediate(root);
            summary.AppendLine("－ 先刪掉舊的 " + root.name);
        }

        var camera = FindRoot(target, CameraName);
        if (camera != null)
        {
            foreach (var preview in camera.GetComponents<BusinessFirstPersonPreview>())
            {
                Debug.Log(LogPrefix + "刪掉 Main Camera 上舊的 BusinessFirstPersonPreview", camera);
                Object.DestroyImmediate(preview);
            }
        }
    }

    static int Disable(Behaviour behaviour)
    {
        if (!behaviour.enabled)
            return 0;
        behaviour.enabled = false;
        EditorUtility.SetDirty(behaviour);
        Debug.Log(LogPrefix + "關掉 " + behaviour.GetType().Name + "（" + PathText(behaviour.transform) + "）", behaviour);
        return 1;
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
                warnings.Add(where + " 指向 Test_CustomerQueue 的 " + Describe(value) + "，在目前場景找不到對應物件，已清成 None。");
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

    static GameObject FindRoot(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == name)
                return root;
        return null;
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
