using UnityEngine;

// 範例 Interactable：按使用鍵開 / 關門（冰箱門、櫃子門）。
// 掛在「門軸」物件上（門的模型當它的子物件，門軸放在鉸鍊位置），會繞自己的 Y 軸轉。
// 門的模型需要 Collider，準心才指得到。
public class ToggleDoor : Interactable
{
    public float openAngle = 100f;
    public float speed = 8f;
    public bool isOpen;

    Quaternion closedRot;

    void Awake()
    {
        closedRot = transform.localRotation;
        if (string.IsNullOrEmpty(prompt) || prompt == "使用") prompt = "開門";
    }

    public override string Prompt => isOpen ? "關門" : "開門";

    public override void Use(PlayerInteractor who)
    {
        isOpen = !isOpen;
    }

    void Update()
    {
        var target = isOpen ? closedRot * Quaternion.Euler(0f, openAngle, 0f) : closedRot;
        transform.localRotation = Quaternion.Slerp(transform.localRotation, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
    }
}
