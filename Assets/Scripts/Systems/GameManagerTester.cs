using UnityEngine;
using UnityEngine.InputSystem;

public sealed class GameManagerTester : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField] private TextMesh display;

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame)
                gameManager.StartLevel();
            if (keyboard.digit1Key.wasPressedThisFrame)
                gameManager.EndLevel();
        }

        int seconds = Mathf.CeilToInt(gameManager.TimeLeft);
        string status = gameManager.State switch
        {
            GameManager.Phase.Ready => "Ready\nSpace to open",
            GameManager.Phase.Open => $"Open  {seconds / 60:00}:{seconds % 60:00}\n1 to close early",
            _ => $"Closed  {seconds / 60:00}:{seconds % 60:00}\nSpace to reopen"
        };

        if (display.text != status)
            display.text = status;
    }
}
