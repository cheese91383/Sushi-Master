using System;
using UnityEngine;

[DefaultExecutionOrder(-10)]
public sealed class GameManager : MonoBehaviour
{
    public enum Phase
    {
        Ready,
        Open,
        Closed
    }

    [SerializeField, Min(1f)] private float durationSeconds = 480f;

    public Phase State { get; private set; }
    public float TimeLeft { get; private set; }

    // 營業時間（秒）。選天數選單在開店前會改這個。
    public float DurationSeconds
    {
        get => durationSeconds;
        set => durationSeconds = Mathf.Max(1f, value);
    }

    public event Action OnLevelStart;
    public event Action OnLevelEnd;

    public void StartLevel()
    {
        if (!isActiveAndEnabled || State == Phase.Open)
            return;

        TimeLeft = Mathf.Max(1f, durationSeconds);
        State = Phase.Open;
        OnLevelStart?.Invoke();
    }

    public void EndLevel()
    {
        if (State != Phase.Open)
            return;

        State = Phase.Closed;
        OnLevelEnd?.Invoke();
    }

    private void Update()
    {
        if (State != Phase.Open)
            return;

        TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
        if (TimeLeft == 0f)
            EndLevel();
    }
}
