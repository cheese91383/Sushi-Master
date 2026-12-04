using UnityEngine;

public enum CondimentType { Wasabi, Soy }

// 芥末、醬油這種「拿著對準壽司按使用鍵加上去」的調味料，本身不會被用掉。
[RequireComponent(typeof(Grabbable))]
public class Condiment : MonoBehaviour
{
    public CondimentType type;

    public string Label => type == CondimentType.Wasabi ? "芥末" : "醬油";
}
