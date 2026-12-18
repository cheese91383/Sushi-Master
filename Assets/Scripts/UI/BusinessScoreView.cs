using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent, RequireComponent(typeof(ScoreManager), typeof(CustomerManager))]
public sealed class BusinessScoreView : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField, Min(0.1f)] private float viewDistance = 0.8f;

    private static readonly Color32 PanelColor = new Color32(34, 29, 32, 255);
    private static readonly Color32 TextColor = new Color32(255, 246, 232, 255);
    private static readonly Color32 Mint = new Color32(149, 225, 174, 255);
    private static readonly Color32 Gold = new Color32(255, 212, 141, 255);
    private static readonly Vector2 RevenueSize = new Vector2(0.22f, 0.15f);
    private static readonly Vector2 SettlementSize = new Vector2(0.42f, 0.40f);
    private static readonly Vector2 TopLeftMargin = new Vector2(0.035f, 0.05f);

    private ScoreManager score;
    private GameManager businessClock;
    private Font localFont;
    private Canvas revenuePanel;
    private Canvas settlementPanel;
    private Text runningTotal;
    private Text finalTotal;
    private Text rating;
    private GameManager.Phase shownPhase;
    private int shownEarned = -1;

    private void Awake()
    {
        score = GetComponent<ScoreManager>();
        businessClock = GetComponent<CustomerManager>().BusinessClock;
        if (businessClock == null)
        {
            enabled = false;
            return;
        }

        localFont = WorldSpacePanel.FindTraditionalChineseFont("目前營業額元打烊結算本輪收入星級");
        BuildPanels(localFont != null ? localFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
    }

    private void OnDisable()
    {
        if (revenuePanel != null)
            revenuePanel.enabled = false;
        if (settlementPanel != null)
            settlementPanel.enabled = false;
    }

    private void OnDestroy()
    {
        if (localFont != null)
            Destroy(localFont);
    }

    private void LateUpdate()
    {
        var camera = viewCamera != null ? viewCamera : Camera.main;
        var phase = businessClock.State;
        // 營業中有新的 HUD（BusinessHud）時由它顯示營業額
        revenuePanel.enabled = camera != null && phase == GameManager.Phase.Open && !BusinessHud.Replaces(phase);
        // 有結算畫面（LevelResultMenu）時由它顯示收入和星星，這裡的打烊面板就不出來
        settlementPanel.enabled = camera != null && phase == GameManager.Phase.Closed && !LevelResultMenu.Handles(phase);
        if (!revenuePanel.enabled && !settlementPanel.enabled)
            return;

        if (shownPhase != phase || shownEarned != score.Earned)
        {
            shownPhase = phase;
            shownEarned = score.Earned;
            bool chinese = localFont != null;
            string amount = chinese ? $"{score.Earned:N0} 元" : $"$ {score.Earned:N0}";
            if (phase == GameManager.Phase.Open)
            {
                runningTotal.text = amount;
            }
            else
            {
                finalTotal.text = amount;
                rating.text = chinese ? $"星級  {score.Stars} / 3" : $"Stars  {score.Stars} / 3";
            }
        }

        if (revenuePanel.enabled)
            PositionPanel(revenuePanel, camera, RevenueSize, true);
        else
            PositionPanel(settlementPanel, camera, SettlementSize, false);
    }

    private void PositionPanel(Canvas canvas, Camera camera, Vector2 viewportSize, bool topLeft)
    {
        if (canvas.worldCamera != camera)
            canvas.worldCamera = camera;

        float distance = Mathf.Max(viewDistance, camera.nearClipPlane + 0.05f);
        var bottomLeft = HeadLockedPanel.ViewportToWorld(camera, new Vector3(0f, 0f, distance));
        var topRight = HeadLockedPanel.ViewportToWorld(camera, new Vector3(1f, 1f, distance));
        Vector3 diagonal = topRight - bottomLeft;
        float worldWidth = Vector3.Dot(diagonal, camera.transform.right);
        float worldHeight = Vector3.Dot(diagonal, camera.transform.up);
        var panel = (RectTransform)canvas.transform;
        Vector2 size = panel.rect.size;
        float scale = Mathf.Min(worldWidth * viewportSize.x / size.x, worldHeight * viewportSize.y / size.y);
        var center = topLeft
            ? new Vector2(TopLeftMargin.x + size.x * scale / (2f * worldWidth),
                          1f - TopLeftMargin.y - size.y * scale / (2f * worldHeight))
            : new Vector2(0.5f, 0.56f);
        panel.SetPositionAndRotation(HeadLockedPanel.ViewportToWorld(camera, new Vector3(center.x, center.y, distance)), camera.transform.rotation);
        panel.localScale = Vector3.one * (scale / transform.lossyScale.x);
    }

    private void BuildPanels(Font font)
    {
        bool chinese = localFont != null;
        revenuePanel = WorldSpacePanel.Create(transform, "Business Revenue", new Vector2(266f, 104f), PanelColor);
        var revenue = (RectTransform)revenuePanel.transform;
        WorldSpacePanel.AddImage(revenue, "Accent", new Rect(0f, 0f, 5f, 104f), Mint);
        var caption = WorldSpacePanel.AddText(revenue, "Caption", font, new Rect(20f, 12f, 226f, 28f), 22, TextColor);
        caption.text = chinese ? "目前營業額" : "Revenue";
        runningTotal = WorldSpacePanel.AddText(revenue, "Running Total", font, new Rect(20f, 39f, 226f, 55f), 40, Mint);
        runningTotal.fontStyle = FontStyle.Bold;

        settlementPanel = WorldSpacePanel.Create(transform, "Business Settlement", new Vector2(500f, 260f), PanelColor);
        var settlement = (RectTransform)settlementPanel.transform;
        WorldSpacePanel.AddImage(settlement, "Accent", new Rect(0f, 0f, 500f, 6f), Gold);
        var title = WorldSpacePanel.AddText(settlement, "Title", font, new Rect(24f, 19f, 452f, 54f), 38, TextColor);
        title.alignment = TextAnchor.MiddleCenter;
        title.fontStyle = FontStyle.Bold;
        title.text = chinese ? "打烊結算" : "Daily results";

        var finalCaption = WorldSpacePanel.AddText(settlement, "Caption", font, new Rect(24f, 78f, 452f, 34f), 24, TextColor);
        finalCaption.alignment = TextAnchor.MiddleCenter;
        finalCaption.text = chinese ? "本輪收入" : "Total revenue";
        finalTotal = WorldSpacePanel.AddText(settlement, "Final Total", font, new Rect(24f, 110f, 452f, 69f), 56, Mint);
        finalTotal.alignment = TextAnchor.MiddleCenter;
        finalTotal.fontStyle = FontStyle.Bold;

        WorldSpacePanel.AddImage(settlement, "Divider", new Rect(46f, 190f, 408f, 2f), new Color32(105, 85, 83, 255));
        rating = WorldSpacePanel.AddText(settlement, "Rating", font, new Rect(24f, 202f, 452f, 43f), 29, Gold);
        rating.alignment = TextAnchor.MiddleCenter;
    }
}
