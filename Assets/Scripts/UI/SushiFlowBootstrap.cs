using UnityEngine;
using UnityEngine.SceneManagement;

// 場景載入時自動補上關卡流程和新手說明，不用改場景檔：
//   有 GameManager      → 同一個物件加 LevelResetter（重新開始時整理料理台）、LevelResultMenu（結算／下一關／重新開始）、BusinessHud（營業中的營業額和計時器）
//   有 PlayerInteractor → 加一個 ControlsGuide（左下角小提示）、TutorialPrompts（第一次要按某個鍵時浮出手把／鍵盤提示）和 SettingsMenu（Esc / OPTIONS 設定）
//   兩個都有           → 加一個 NextStepGuide（依點單提示下一步、標示要走去哪）
//   有 OrderManager 或 ServeCounter → 加一個 FoodEffects（出餐成功冒星星、倒好的茶冒熱氣）
// 場景裡已經手動掛了（不管有沒有勾選）就不會再加；想在某個場景關掉，就手動掛一個然後取消勾選。
static class SushiFlowBootstrap
{
    // 進 Play 時已經開著的場景：編輯器裡不一定會收到 sceneLoaded，所以這裡直接補一次
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Install();
    }

    // 之後切換 / 重新載入的場景
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install();

    static void Install()
    {
        var game = Object.FindAnyObjectByType<GameManager>();
        if (game != null)
        {
            if (Object.FindAnyObjectByType<LevelResetter>(FindObjectsInactive.Include) == null)
                game.gameObject.AddComponent<LevelResetter>();
            if (Object.FindAnyObjectByType<LevelResultMenu>(FindObjectsInactive.Include) == null)
                game.gameObject.AddComponent<LevelResultMenu>();
            if (Object.FindAnyObjectByType<BusinessHud>(FindObjectsInactive.Include) == null)
                game.gameObject.AddComponent<BusinessHud>();
        }

        if (Object.FindAnyObjectByType<PlayerInteractor>() != null
            && Object.FindAnyObjectByType<ControlsGuide>(FindObjectsInactive.Include) == null)
            new GameObject("Controls Guide (auto)").AddComponent<ControlsGuide>();

        if (Object.FindAnyObjectByType<PlayerInteractor>() != null
            && Object.FindAnyObjectByType<TutorialPrompts>(FindObjectsInactive.Include) == null)
            new GameObject("Tutorial Prompts (auto)").AddComponent<TutorialPrompts>();

        if (Object.FindAnyObjectByType<PlayerInteractor>() != null
            && Object.FindAnyObjectByType<SettingsMenu>(FindObjectsInactive.Include) == null)
            new GameObject("Settings Menu (auto)").AddComponent<SettingsMenu>();

        if (game != null && Object.FindAnyObjectByType<PlayerInteractor>() != null
            && Object.FindAnyObjectByType<NextStepGuide>(FindObjectsInactive.Include) == null)
            new GameObject("Next Step Guide (auto)").AddComponent<NextStepGuide>();

        if ((Object.FindAnyObjectByType<OrderManager>() != null || Object.FindAnyObjectByType<ServeCounter>() != null)
            && Object.FindAnyObjectByType<FoodEffects>(FindObjectsInactive.Include) == null)
            new GameObject("Food Effects (auto)").AddComponent<FoodEffects>();
    }
}
