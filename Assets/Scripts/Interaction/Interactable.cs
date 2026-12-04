using UnityEngine;

// 「按使用鍵會有反應」但不能拿起來的東西：冰箱門、水龍頭、茶壺開關…
// 繼承它，實作 Use() 就好。
public abstract class Interactable : MonoBehaviour
{
    [Tooltip("準心提示，例如「開門」")]
    public string prompt = "使用";

    // 場景裡所有啟用中的 Interactable，PlayerInteractor 用來找準心附近可以用的東西
    public static readonly System.Collections.Generic.List<Interactable> All = new System.Collections.Generic.List<Interactable>();
    protected virtual void OnEnable() { All.Add(this); }
    protected virtual void OnDisable() { All.Remove(this); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    public virtual string Prompt => prompt;
    // 提示可以看玩家手上拿什麼（例如拿著芥末對準盤子顯示「加芥末」）
    public virtual string PromptFor(PlayerInteractor who) => Prompt;
    public virtual bool CanUse(PlayerInteractor who) => isActiveAndEnabled;
    public abstract void Use(PlayerInteractor who);
}
