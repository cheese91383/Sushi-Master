using UnityEngine;

// 食材補充：場景裡放一個範本（例如一塊鮭魚），玩家拿走一個就在原位補一個新的。
// 範本會在開始時隱藏，實際拿到的都是複製品。
public class Dispenser : MonoBehaviour
{
    [Tooltip("要複製的食材（場景裡的物件，會被隱藏）")]
    public Grabbable template;
    [Tooltip("新食材出現的位置；空白就用自己")]
    public Transform spawnPoint;
    public float respawnDelay = 0.3f;

    Grabbable current;

    void Start()
    {
        if (template == null) return;
        template.gameObject.SetActive(false);
        Spawn();
    }

    void Spawn()
    {
        var p = spawnPoint != null ? spawnPoint : transform;
        current = Instantiate(template, p.position, p.rotation);
        current.name = template.name;
        current.gameObject.SetActive(true);
        current.Body.isKinematic = true;                         // 拿起來之前乖乖待在原位
        current.destroyWhenLost = true;                          // 掉到地上就消失（這裡會一直補新的）
        current.onGrabbed.AddListener(OnTaken);
    }

    // 這個東西是不是還放在補充位置、沒被拿走（NextStepGuide 用來分辨「飯桶裡的飯」和「拿出來的飯」）
    public bool IsWaiting(Grabbable g) => g != null && g == current;

    // 重新開始關卡時用：清掉原位那個、馬上補一個新的（LevelResetter 呼叫）
    public void Restock()
    {
        CancelInvoke(nameof(Spawn));
        if (current != null)
        {
            current.onGrabbed.RemoveListener(OnTaken);
            Destroy(current.gameObject);
            current = null;
        }
        if (template != null) Spawn();
    }

    void OnTaken()
    {
        current.onGrabbed.RemoveListener(OnTaken);
        current = null;
        Invoke(nameof(Spawn), respawnDelay);
    }
}
