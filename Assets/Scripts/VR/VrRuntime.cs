using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

// VR（Google Cardboard）模式的總管，場景不用改，自己會掛上來。
//
// 判斷方式跟 HudPanel.UseOverlay 一樣：XRSettings.isDeviceActive。
//   電腦（Windows / 編輯器，沒開 XR）：這裡什麼都不做，電腦版完全照舊。
//   手機 + Cardboard XR Plugin：場景載入後自動
//     ・Main Camera 加 VrHead（頭部追蹤、30° 快轉的身體朝向、R3 重新置中）
//     ・有 PlayerInteractor 的攝影機加 VrGazeReticle（視線圓點 + 「✕ 拿起 ○○」提示）
//     ・場景裡的 Screen Space Overlay 畫布（標題、開場提示、選天數）改成浮在前方的 World Space 面板（VrWorldCanvas）
//     ・手機效能設定：60 FPS、不關螢幕、關掉後製
//     ・Cardboard 的齒輪（換紙盒型號）和 ✕（離開）按鈕
public class VrRuntime : MonoBehaviour
{
    public static bool Active => XRSettings.isDeviceActive;

    // VR 時關掉攝影機的後製（Bloom、色調映射）。手機每隻眼睛都要算一次，很吃效能
    public static bool DisablePostProcessing = true;

    static VrRuntime instance;
    bool sceneReady;
    bool phoneReady;
    float nextCanvasScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("VR Runtime (auto)");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<VrRuntime>();
        SceneManager.sceneLoaded += (s, m) => { if (instance != null) instance.sceneReady = false; };
    }

    void Update()
    {
        if (!Active) return;   // 電腦版到這裡就結束

        if (!phoneReady)
        {
            phoneReady = true;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Cursor.visible = false;   // PS4 手把的觸控板會被手機當成滑鼠，藏起游標
            Cardboard.FirstRun();
        }
        if (!sceneReady)
        {
            sceneReady = true;
            SetupScene();
        }
        if (Time.unscaledTime >= nextCanvasScan)
        {
            nextCanvasScan = Time.unscaledTime + 0.5f;
            ConvertOverlayCanvases();
        }
        Cardboard.Tick();
    }

    static void SetupScene()
    {
        var cam = Camera.main;
        if (cam != null)
        {
            if (cam.GetComponent<VrHead>() == null) cam.gameObject.AddComponent<VrHead>();
            if (DisablePostProcessing) SetPostProcessing(cam, false);
        }

        foreach (var interactor in FindObjectsByType<PlayerInteractor>(FindObjectsSortMode.None))
            if (interactor.GetComponent<VrGazeReticle>() == null)
                interactor.gameObject.AddComponent<VrGazeReticle>();

        ConvertOverlayCanvases();
    }

    // Screen Space Overlay 在 Cardboard 裡會直接貼在手機螢幕上（兩隻眼睛各一半），所以全部改成 World Space
    static void ConvertOverlayCanvases()
    {
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
            if (canvas.transform.parent != null && canvas.transform.parent.GetComponentInParent<Canvas>(true) != null) continue;   // 子畫布跟著上層
            if (canvas.GetComponent<VrWorldCanvas>() != null) continue;
            canvas.gameObject.AddComponent<VrWorldCanvas>();
        }
    }

    static void SetPostProcessing(Camera cam, bool on)
    {
        var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (data != null) data.renderPostProcessing = on;
    }

    // Cardboard 的 API 用反射呼叫：電腦版不用裝、也不會因為少了這個套件而編譯失敗
    static class Cardboard
    {
        static Type api;
        static bool looked;

        static bool Ready()
        {
            if (!looked)
            {
                looked = true;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    api = asm.GetType("Google.XR.Cardboard.Api");
                    if (api != null) break;
                }
                if (api == null) Debug.Log("VrRuntime：找不到 Google.XR.Cardboard.Api（不是 Cardboard 的 XR 也沒關係）");
            }
            return api != null;
        }

        static object Get(string name)
        {
            var p = api.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
            if (p != null) return p.GetValue(null);
            var m = api.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            return m != null ? m.Invoke(null, null) : null;
        }

        static void Call(string name) => api.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null)?.Invoke(null, null);

        static bool Is(string name) => Get(name) is bool b && b;

        // 第一次開：還沒掃過紙盒的 QR code 就請玩家掃（Cardboard 官方範例也是這樣做）
        public static void FirstRun()
        {
            if (!Ready()) return;
            try { if (!Is("HasDeviceParams")) Call("ScanDeviceParams"); }
            catch (Exception e) { Debug.LogWarning("VrRuntime：Cardboard 掃描失敗 " + e.Message); }
        }

        public static void Tick()
        {
            if (!Ready()) return;
            try
            {
                if (Is("IsGearButtonPressed")) Call("ScanDeviceParams");   // 右上齒輪：換紙盒型號
                if (Is("IsCloseButtonPressed")) Application.Quit();         // 左上 ✕：離開
                if (Is("HasNewDeviceParams")) Call("ReloadDeviceParams");
            }
            catch (Exception) { /* 版本不同、沒有這個 API 就略過 */ }
        }

    }
}
