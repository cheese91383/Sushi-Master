using System.Collections.Generic;
using UnityEngine;

// 重新開始 / 下一關時把料理台整理回開店前的樣子。
// 試玩時「重新開店」後，上一輪做到一半的壽司、切好的魚片、倒好的茶都還留在桌上，這個元件負責清掉。
//
//   打烊（OnLevelEnd）：手上拿的東西放掉
//   再次開店（OnLevelStart，第一次開店不動）：
//     • 開店前就在場景裡的東西（茶壺、茶杯、醬油瓶…）→ 放回原位，原本在 Slot 裡的放回 Slot
//     • 食材補充（Dispenser）的複製品、切魚做出來的魚片、其他執行中才生出來的東西 → 刪掉
//     • 每個 Dispenser 補回一個新的食材
//     • 茶杯倒空
// 客人、分數、計時器、切魚進度由系統層自己重設（CustomerManager / ScoreManager / GameManager / CuttingOrderBridge）。
//
// 不用手動掛：場景裡有 GameManager 就會自動加到它身上（SushiFlowBootstrap）。想關掉就自己掛一個再取消勾選。
[DisallowMultipleComponent]
public class LevelResetter : MonoBehaviour
{
    public GameManager gameManager;

    // 開店前就在場景裡的東西，和它們當時所在的 Slot
    readonly Dictionary<Grabbable, SnapSlot> baseline = new Dictionary<Grabbable, SnapSlot>();
    bool hasBaseline;
    bool hadRound;

    void Awake()
    {
        if (gameManager == null) gameManager = GetComponent<GameManager>();
        if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
    }

    void OnEnable()
    {
        if (gameManager == null) return;
        gameManager.OnLevelStart += HandleLevelStart;
        gameManager.OnLevelEnd += HandleLevelEnd;
    }

    void OnDisable()
    {
        if (gameManager == null) return;
        gameManager.OnLevelStart -= HandleLevelStart;
        gameManager.OnLevelEnd -= HandleLevelEnd;
    }

    void HandleLevelStart()
    {
        if (!hasBaseline) TakeBaseline();
        if (hadRound) ResetStations();
    }

    void HandleLevelEnd()
    {
        hadRound = true;
        ReleaseHeld();
    }

    void TakeBaseline()
    {
        hasBaseline = true;
        foreach (var g in Grabbable.All)
            if (g != null && !g.destroyWhenLost)
                baseline[g] = g.CurrentSlot;
    }

    static void ReleaseHeld()
    {
        foreach (var who in FindObjectsByType<PlayerInteractor>())
            who.ForceRelease();
    }

    [ContextMenu("現在整理料理台")]
    public void ResetStations()
    {
        ReleaseHeld();

        // 執行中生出來的東西：食材補充的複製品、切好的魚片…（先從 Slot 拿出來，讓出位置）
        var doomed = new List<Grabbable>();
        foreach (var g in Grabbable.All)
            if (g != null && (g.destroyWhenLost || !baseline.ContainsKey(g)))
                doomed.Add(g);
        foreach (var g in doomed)
            if (g.CurrentSlot != null) g.CurrentSlot.Release(g);

        // 1. 原本就在場景裡的東西放回原位（先搬走，免得被放在要刪的東西上一起刪掉）
        foreach (var pair in baseline)
        {
            var g = pair.Key;
            if (g == null || !g.isActiveAndEnabled) continue;
            g.ReturnHome();
            var slot = pair.Value;
            if (slot != null && slot.isActiveAndEnabled && slot.CanAccept(g))
                slot.TryPlace(g);
        }

        // 2. 刪掉執行中生出來的東西
        foreach (var g in doomed)
        {
            if (g == null) continue;
            g.gameObject.SetActive(false);   // 馬上從 Grabbable.All / Slot 搜尋裡消失
            Destroy(g.gameObject);
        }

        // 3. 食材補充回滿、茶杯倒空
        foreach (var d in FindObjectsByType<Dispenser>())
            d.Restock();
        foreach (var cup in new List<TeaCup>(TeaCup.All))
            if (cup != null) cup.ResetCup();
    }
}
