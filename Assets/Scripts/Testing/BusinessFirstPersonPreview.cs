using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class BusinessFirstPersonPreview : MonoBehaviour
{
    [SerializeField] private IntroFlyIn intro;
    [SerializeField] private Transform chefView;
    [SerializeField] private CanvasGroup firstPersonHud;

    private bool introFinished;
    private bool atChefView;
    private Pose arrivalPose;

    private void OnEnable()
    {
        intro.onArrived.AddListener(AllowPreview);
        firstPersonHud.alpha = 0f;
    }

    private void OnDisable()
    {
        intro.onArrived.RemoveListener(AllowPreview);
    }

    private void AllowPreview()
    {
        arrivalPose = new Pose(transform.position, transform.rotation);
        introFinished = true;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (!introFinished || keyboard == null || !keyboard.f8Key.wasPressedThisFrame)
            return;

        atChefView = !atChefView;
        firstPersonHud.alpha = atChefView ? 1f : 0f;
        if (atChefView)
            transform.SetPositionAndRotation(chefView.position, chefView.rotation);
        else
            transform.SetPositionAndRotation(arrivalPose.position, arrivalPose.rotation);
    }
}
