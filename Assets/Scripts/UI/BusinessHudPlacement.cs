using UnityEngine;
using UnityEngine.Serialization;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Canvas))]
public sealed class BusinessHudPlacement : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float viewDistance = 0.9f;
    [SerializeField, FormerlySerializedAs("reopenPrompt")] private RectTransform businessPrompt;

    private static readonly Vector2 ViewportSize = new Vector2(0.21f, 0.17f);
    private static readonly Vector2 ViewportMargin = new Vector2(0.025f, 0.045f);

    private Canvas hudCanvas;
    private RectTransform hudRect;

    private void Awake()
    {
        hudCanvas = GetComponent<Canvas>();
        hudRect = (RectTransform)transform;
    }

    private void LateUpdate()
    {
        var camera = hudCanvas.worldCamera;
        if (camera == null)
            return;

        float distance = Mathf.Max(viewDistance, camera.nearClipPlane + 0.05f);
        var bottomLeft = HeadLockedPanel.ViewportToWorld(camera, new Vector3(0f, 0f, distance));
        var topRight = HeadLockedPanel.ViewportToWorld(camera, new Vector3(1f, 1f, distance));
        var diagonal = topRight - bottomLeft;
        float worldWidth = Vector3.Dot(diagonal, camera.transform.right);
        float worldHeight = Vector3.Dot(diagonal, camera.transform.up);
        Vector2 size = hudRect.rect.size;
        float scale = Mathf.Min(worldWidth * ViewportSize.x / size.x, worldHeight * ViewportSize.y / size.y);
        var center = new Vector3(
            1f - ViewportMargin.x - size.x * scale / (2f * worldWidth),
            1f - ViewportMargin.y - size.y * scale / (2f * worldHeight),
            distance);

        hudRect.SetPositionAndRotation(HeadLockedPanel.ViewportToWorld(camera, center), camera.transform.rotation);
        float parentScale = hudRect.parent == null ? 1f : hudRect.parent.lossyScale.x;
        hudRect.localScale = Vector3.one * (scale / parentScale);

        if (businessPrompt != null && businessPrompt.gameObject.activeSelf)
            businessPrompt.position = HeadLockedPanel.ViewportToWorld(camera, new Vector3(0.5f, 0.09f, distance));
    }
}
