using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 把正式切魚 UI 掛到目前場景的每個 FishCuttingController 上，並指定 Noto Sans TC 字型。
// 只動切魚系統那個物件（加一個元件），可以 Undo；跑幾次都只會有一個。
public static class FishCuttingUIMenu
{
    const string RegularFontPath =
        "Assets/Fonts/Noto_Sans_TC,Pixelify_Sans/Noto_Sans_TC/static/NotoSansTC-Medium.ttf";

    const string BoldFontPath =
        "Assets/Fonts/Noto_Sans_TC,Pixelify_Sans/Noto_Sans_TC/static/NotoSansTC-Bold.ttf";

    const string SdfShaderName = "TextMeshPro/Mobile/Distance Field";

    [MenuItem("Sushi Master/切魚 UI/掛到目前場景")]
    static void AttachToOpenScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(
                "切魚 UI", "請先停止 Play 模式再執行。", "好");
            return;
        }

        Font regular = AssetDatabase.LoadAssetAtPath<Font>(RegularFontPath);
        Font bold = AssetDatabase.LoadAssetAtPath<Font>(BoldFontPath);
        Shader shader = Shader.Find(SdfShaderName);

        if (regular == null || bold == null)
        {
            Debug.LogError(
                "切魚 UI：找不到 Noto Sans TC 字型：" + RegularFontPath);
            return;
        }

        // 含停用中的物件；排除 Prefab 資產
        var controllers = new System.Collections.Generic.List<FishCuttingController>();

        foreach (FishCuttingController c in
                 Resources.FindObjectsOfTypeAll<FishCuttingController>())
        {
            if (!EditorUtility.IsPersistent(c) && c.gameObject.scene.IsValid())
                controllers.Add(c);
        }

        if (controllers.Count == 0)
        {
            Debug.LogWarning("切魚 UI：目前場景沒有 FishCuttingController。");
            return;
        }

        int added = 0;

        foreach (FishCuttingController controller in controllers)
        {
            FishCuttingUI ui = controller.GetComponent<FishCuttingUI>();

            if (ui == null)
            {
                ui = Undo.AddComponent<FishCuttingUI>(controller.gameObject);
                added++;
            }
            else
            {
                Undo.RecordObject(ui, "指定切魚 UI 字型");
            }

            ui.regularFont = regular;
            ui.boldFont = bold;

            if (shader != null)
                ui.sdfShader = shader;

            EditorUtility.SetDirty(ui);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        }

        Debug.Log(
            "切魚 UI：已處理 " + controllers.Count + " 個切魚系統（新增 " +
            added + " 個元件）。記得儲存場景。");
    }
}
