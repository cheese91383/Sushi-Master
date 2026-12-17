#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine.XR.Management;

// 上方選單 Sushi Master → VR → 套用 Cardboard 的 Android 設定
// 只改「Android」和手機用的設定（Mobile_RPAsset），Windows / 電腦版的設定一個都不動。
// 照 Google Cardboard 官方 Quickstart 的要求設定。可以重複按，會先檢查再改。
//
// 也會幫你在 XR Plug-in Management 的 Android 分頁勾上 Cardboard XR Plugin（只有 Android）。
// Windows 分頁什麼都不要勾，電腦版才會維持現在的樣子。
public static class CardboardAndroidSetup
{
    [MenuItem("Sushi Master/VR/套用 Cardboard 的 Android 設定")]
    static void Apply()
    {
        var log = new StringBuilder();
        var android = NamedBuildTarget.Android;

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        log.AppendLine("・畫面方向：橫向（Landscape Left）");

        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
        log.AppendLine("・Application Entry Point：Activity（Cardboard 不支援 GameActivity）");

        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan });
        PlayerSettings.vulkanEnablePreTransform = false;
        log.AppendLine("・Graphics API：OpenGLES3、Vulkan（關掉 Vulkan 的 display rotation）");

        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
        log.AppendLine("・Android 最低 8.0（API 26）、Target API 35");

        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        log.AppendLine("・IL2CPP + ARM64");

        PlayerSettings.Android.optimizedFramePacing = false;
        PlayerSettings.Android.forceInternetPermission = true;
        log.AppendLine("・關掉 Optimized Frame Pacing、Internet Access = Require");

        log.AppendLine(EnableCardboardLoader());
        log.AppendLine(Gradle());
        log.AppendLine(MobileRenderSettings());

        AssetDatabase.SaveAssets();
        Debug.Log("Cardboard Android 設定：\n" + log);
        EditorUtility.DisplayDialog("Cardboard Android 設定完成", log.ToString(), "好");
    }

    // 只勾 Cardboard XR Plugin（Android 分頁）
    [MenuItem("Sushi Master/VR/只在 Android 啟用 Cardboard")]
    static void EnableCardboardMenu()
    {
        string result = EnableCardboardLoader();
        Debug.Log(result);
        EditorUtility.DisplayDialog("Cardboard", result, "好");
    }

    const string LoaderType = "Google.XR.Cardboard.XRLoader";

    static string EnableCardboardLoader()
    {
        // 找（沒有就建立）每個平台的 XR 設定
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
        {
            perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            Directory.CreateDirectory("Assets/XR");
            AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
        }
        if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android)) perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
        if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android)) perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);

        var general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
        var manager = perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
        general.InitManagerOnStart = true;

        foreach (var l in manager.activeLoaders)
            if (l != null && l.GetType().FullName == LoaderType)
                return "・Cardboard XR Plugin：Android 已經是勾起來的";

        // 先用跟 Project Settings 一樣的方式勾
        bool ok = XRPackageMetadataStore.AssignLoader(manager, LoaderType, BuildTargetGroup.Android);

        // 勾不起來的話（例如外掛要的 XR Management 版本比較舊），直接把 Loader 加進去
        if (!ok || !HasCardboard(manager))
        {
            XRLoader loader = null;
            foreach (var guid in AssetDatabase.FindAssets("t:XRLoader"))
            {
                var a = AssetDatabase.LoadAssetAtPath<XRLoader>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null && a.GetType().FullName == LoaderType) { loader = a; break; }
            }
            if (loader == null)
            {
                var type = System.Type.GetType(LoaderType + ", Google.XR.Cardboard");
                if (type == null) return "・找不到 Cardboard XR Plugin：請確認 Package Manager 裡有 Google Cardboard XR Plugin";
                loader = (XRLoader)ScriptableObject.CreateInstance(type);
                Directory.CreateDirectory("Assets/XR/Loaders");
                AssetDatabase.CreateAsset(loader, "Assets/XR/Loaders/CardboardXRLoader.asset");
            }
            ok = manager.TryAddLoader(loader);
        }

        EditorUtility.SetDirty(manager);
        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(perTarget);
        AssetDatabase.SaveAssets();
        return ok && HasCardboard(manager)
            ? "・XR Plug-in Management：Android 勾上 Cardboard XR Plugin（Windows 沒動）"
            : "・沒辦法自動勾 Cardboard XR Plugin，請看 Console 的錯誤訊息";
    }

    static bool HasCardboard(XRManagerSettings manager)
    {
        foreach (var l in manager.activeLoaders)
            if (l != null && l.GetType().FullName == LoaderType) return true;
        return false;
    }

    // Custom Main Gradle Template + Gradle Properties Template，加上 Cardboard 需要的套件
    static string Gradle()
    {
        string folder = "Assets/Plugins/Android";
        Directory.CreateDirectory(folder);
        string templates = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/AndroidPlayer/Tools/GradleTemplates");
        var sb = new StringBuilder();

        string main = Path.Combine(folder, "mainTemplate.gradle");
        if (!File.Exists(main))
        {
            string src = Path.Combine(templates, "mainTemplate.gradle");
            if (!File.Exists(src)) return "・找不到 Unity 的 mainTemplate.gradle：請到 Player → Publishing Settings 勾 Custom Main Gradle Template 再按一次";
            File.Copy(src, main);
        }
        string text = File.ReadAllText(main);
        string[] deps =
        {
            "implementation 'androidx.appcompat:appcompat:1.6.1'",
            "implementation 'com.google.android.gms:play-services-vision:20.1.3'",
            "implementation 'com.google.android.material:material:1.12.0'",
            "implementation 'com.google.protobuf:protobuf-javalite:3.19.4'",
        };
        var add = new StringBuilder();
        foreach (var d in deps) if (!text.Contains(d)) add.Append("    ").Append(d).Append('\n');
        if (add.Length > 0)
        {
            int at = text.IndexOf("**DEPS**");
            if (at < 0) return "・mainTemplate.gradle 裡找不到 **DEPS**：請照 Cardboard Quickstart 手動把 4 行 implementation 加進 dependencies";
            text = text.Insert(at, add.ToString().TrimStart() + "    ");
            File.WriteAllText(main, text);
        }
        sb.AppendLine("・Assets/Plugins/Android/mainTemplate.gradle：加上 Cardboard 需要的 4 個套件");

        string props = Path.Combine(folder, "gradleTemplate.properties");
        if (!File.Exists(props))
        {
            string src = Path.Combine(templates, "gradleTemplate.properties");
            if (File.Exists(src)) File.Copy(src, props);
            else File.WriteAllText(props, "org.gradle.jvmargs=-Xmx**JVM_HEAP_SIZE**M\norg.gradle.parallel=true\n**ADDITIONAL_PROPERTIES**\n");
        }
        string p = File.ReadAllText(props);
        if (!p.Contains("android.enableJetifier")) p += "\nandroid.enableJetifier=true";
        if (!p.Contains("android.useAndroidX")) p += "\nandroid.useAndroidX=true";
        File.WriteAllText(props, p.TrimEnd() + "\n");
        sb.Append("・Assets/Plugins/Android/gradleTemplate.properties：enableJetifier、useAndroidX");

        AssetDatabase.Refresh();
        return sb.ToString();
    }

    // 手機用的 URP（Mobile_RPAsset，只有 Android 的 Mobile 畫質用它，電腦用 PC_RPAsset）
    static string MobileRenderSettings()
    {
        var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
        if (asset == null) return "・找不到 Assets/Settings/Mobile_RPAsset.asset，手機畫質沒有改";
        asset.supportsHDR = false;
        asset.msaaSampleCount = 2;
        asset.renderScale = 0.8f;
        asset.shadowDistance = 10f;
        EditorUtility.SetDirty(asset);
        return "・手機畫質（Mobile_RPAsset）：關 HDR、MSAA 2x（VR 鋸齒很明顯）、陰影距離 10m、Render Scale 0.8";
    }
}
#endif
