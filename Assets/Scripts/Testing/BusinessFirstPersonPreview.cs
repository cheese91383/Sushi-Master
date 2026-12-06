using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class BusinessFirstPersonPreview : MonoBehaviour
{
    [SerializeField] private IntroFlyIn intro;
    [SerializeField] private Transform chefView;
    [SerializeField] private CanvasGroup firstPersonHud;
    [SerializeField] private Canvas openingCanvas;

    private bool introFinished;
    private bool atChefView;
    private bool openingCanvasWasEnabled;
    private Pose arrivalPose;

    private void OnEnable()
    {
        intro.onArrived.AddListener(AllowPreview);
        firstPersonHud.alpha = 0f;
        firstPersonHud.blocksRaycasts = false;
    }

    private void OnDisable()
    {
        intro.onArrived.RemoveListener(AllowPreview);
        if (atChefView && openingCanvas != null)
            openingCanvas.enabled = openingCanvasWasEnabled;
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
        firstPersonHud.blocksRaycasts = atChefView;
        if (atChefView)
        {
            if (openingCanvas != null)
            {
                openingCanvasWasEnabled = openingCanvas.enabled;
                openingCanvas.enabled = false;
            }
            transform.SetPositionAndRotation(chefView.position, chefView.rotation);
        }
        else
        {
            if (openingCanvas != null)
                openingCanvas.enabled = openingCanvasWasEnabled;
            transform.SetPositionAndRotation(arrivalPose.position, arrivalPose.rotation);
        }
    }
}
