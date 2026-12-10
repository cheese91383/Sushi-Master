using UnityEngine;
using UnityEngine.InputSystem;

public sealed class CustomerQueueTester : MonoBehaviour
{
    [SerializeField] private CustomerManager customers;

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.digit2Key.wasPressedThisFrame)
            customers.ServeFront(Quality.Perfect);
    }
}
