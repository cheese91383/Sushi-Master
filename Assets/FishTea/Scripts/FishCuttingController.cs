
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;
using System.Collections;

public class FishCuttingController : MonoBehaviour
{
    [Header("物件設定")]
    public Transform knife;
    public GameObject fishBlock;
    public GameObject sliceTemplate;

    [Header("刀具控制")]
    public float moveSpeed = 0.12f;
    public float moveRange = 0.11f;
    public Vector3 moveAxis = Vector3.back;
    public float cutDepth = 0.08f;
    public float cutDuration = 0.2f;

    [Header("魚肉設定")]
    public float fishLength = 0.22f;
    public int totalSlices = 5;
    public float boardY = 0.84f;
    public float outputOffset = 0.1f;
    public float sliceSpacing = 0.055f;
    public Vector3 sliceRotation = new Vector3(0, 90, 0);

    [Header("評分設定")]
    public float perfectTolerance = 0.002f;
    public float normalTolerance = 0.008f;

    [Header("音效（之後加入）")]
    public AudioSource audioSource;
    public AudioClip cutSound;
    public AudioClip perfectSound;
    public AudioClip failedSound;

    [Header("事件（之後整合）")]
    public UnityEvent<string> onFeedback = new UnityEvent<string>();
    public UnityEvent<float> onCompleted = new UnityEvent<float>();

    private Vector3 knifeStart;
    private Vector3 fishStart;
    private Vector3 fishScale;

    private float offset;
    private int cuts;
    private int attempts;
    private int totalScore;

    private bool isCutting;
    private bool completed;
    private string feedback = "Ready";

    private GameObject[] guides;
    private Material guideMaterial;

    float SliceWidth => fishLength / totalSlices;

    float AverageScore =>
        attempts == 0 ? 0f : (float)totalScore / attempts;

    Vector3 Axis => moveAxis.normalized;

    void Start()
    {
        if (knife == null || fishBlock == null ||
            sliceTemplate == null || totalSlices < 2)
        {
            Debug.LogError("請確認切魚物件設定！");
            enabled = false;
            return;
        }

        knifeStart = knife.localPosition;
        fishStart = fishBlock.transform.localPosition;
        fishScale = fishBlock.transform.localScale;

        sliceTemplate.SetActive(false);

        CreateGuides();
    }

    void Update()
    {
        if (isCutting || completed) return;

        float move = 0f;
        bool cut = false;

        // 鍵盤測試
        if (Keyboard.current != null)
        {
            if (Keyboard.current.jKey.isPressed)
                move -= 1f;

            if (Keyboard.current.lKey.isPressed)
                move += 1f;

            cut = Keyboard.current.kKey.wasPressedThisFrame;
        }

        // PS4 搖桿
        if (Gamepad.current != null)
        {
            move += Gamepad.current.rightStick.x.ReadValue();

            cut |= Gamepad.current.rightTrigger
                .wasPressedThisFrame;
        }

        move = Mathf.Clamp(move, -1f, 1f);

        if (Mathf.Abs(move) < 0.15f)
            move = 0f;

        offset += move * moveSpeed * Time.deltaTime;

        offset = Mathf.Clamp(
            offset, -moveRange, moveRange
        );

        knife.localPosition = knifeStart + Axis * offset;

        if (cut)
            StartCoroutine(CutAnimation());
    }

    IEnumerator CutAnimation()
    {
        isCutting = true;

        Vector3 top = knife.localPosition;
        Vector3 bottom = top - Vector3.up * cutDepth;

        yield return MoveKnife(top, bottom);

        PlaySound(cutSound);
        JudgeCut();

        yield return MoveKnife(bottom, top);

        isCutting = false;
    }

    IEnumerator MoveKnife(Vector3 from, Vector3 to)
    {
        float elapsed = 0f;

        while (elapsed < cutDuration)
        {
            elapsed += Time.deltaTime;

            knife.localPosition = Vector3.Lerp(
                from,
                to,
                Mathf.Clamp01(elapsed / cutDuration)
            );

            yield return null;
        }

        knife.localPosition = to;
    }

    void JudgeCut()
    {
        float target =
            -fishLength / 2f + SliceWidth * (cuts + 1);

        float actual = Vector3.Dot(
            knife.localPosition - fishStart, Axis
        );

        float error = Mathf.Abs(actual - target);

        attempts++;

        int score;

        if (error <= perfectTolerance)
        {
            score = 100;
            feedback = "Perfect!";
            PlaySound(perfectSound);
        }
        else if (error <= normalTolerance)
        {
            score = 60;
            feedback = "Normal";
        }
        else
        {
            score = 0;
            feedback = "Failed - Try Again";
            PlaySound(failedSound);
        }

        totalScore += score;

        onFeedback.Invoke(feedback);

        Debug.Log(
            feedback +
            " | Error: " + (error * 1000f).ToString("F1") +
            " mm | Score: " + score
        );

        if (score == 0) return;

        if (guides[cuts] != null)
            guides[cuts].SetActive(false);

        SpawnSlice(cuts);
        cuts++;

        UpdateFishBlock();

        if (cuts >= totalSlices - 1)
        {
            SpawnSlice(totalSlices - 1);

            fishBlock.SetActive(false);

            completed = true;
            feedback = "Completed!";

            onCompleted.Invoke(AverageScore);

            Debug.Log(
                "切魚完成！平均分數：" + AverageScore
            );
        }
    }

    void UpdateFishBlock()
    {
        float remaining =
            (float)(totalSlices - cuts) / totalSlices;

        Vector3 scale = fishScale;

        // 魚肉原始模型的長度方向為 local X
        scale.x *= remaining;

        fishBlock.transform.localScale = scale;

        fishBlock.transform.localPosition =
            fishStart + Axis * (cuts * SliceWidth / 2f);
    }

    void SpawnSlice(int index)
    {
        GameObject slice = Instantiate(
            sliceTemplate, transform
        );

        slice.name = "SalmonSlice_" + (index + 1);

        float distance =
            (index - (totalSlices - 1) / 2f) *
            sliceSpacing;

        // 將切好的魚片移到砧板前方
        slice.transform.localPosition =
            fishStart + Axis * distance
            + Vector3.left * outputOffset;

        slice.transform.localRotation =
            Quaternion.Euler(sliceRotation);

        slice.SetActive(true);

        Grabbable grab = slice.GetComponent<Grabbable>();

        if (grab != null)
        {
            grab.Body.isKinematic = true;

            Bounds bounds = grab.GetRenderBounds();

            float height =
                transform.TransformPoint(
                    new Vector3(0, boardY, 0)
                ).y;

            slice.transform.position +=
                Vector3.up * (height - bounds.min.y);
        }
    }

    void CreateGuides()
    {
        guides = new GameObject[totalSlices - 1];

        Shader shader = Shader.Find(
            "Universal Render Pipeline/Unlit"
        );

        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        if (shader == null) return;

        guideMaterial = new Material(shader);
        guideMaterial.color = Color.white;

        float guideY = boardY + 0.049f;

        for (int i = 0; i < totalSlices - 1; i++)
        {
            GameObject guide = new GameObject(
                "CutGuide_" + (i + 1)
            );

            guide.transform.SetParent(transform, false);

            guides[i] = guide;

            float target =
                -fishLength / 2f + SliceWidth * (i + 1);

            Vector3 center = fishStart + Axis * target;
            center.y = guideY;

            // 每條切割線由七段白色短線組成
            for (int j = 0; j < 7; j++)
            {
                GameObject dash = new GameObject("Dash");
                dash.transform.SetParent(
                    guide.transform, false
                );

                LineRenderer line =
                    dash.AddComponent<LineRenderer>();

                line.useWorldSpace = false;
                line.positionCount = 2;
                line.startWidth = 0.0015f;
                line.endWidth = 0.0015f;
                line.sharedMaterial = guideMaterial;

                float x = -0.035f + j * 0.01f;

                line.SetPosition(
                    0, center + Vector3.right * x
                );

                line.SetPosition(
                    1, center + Vector3.right * (x + 0.006f)
                );
            }
        }
    }

    void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }

    void OnGUI()
    {
        if (!enabled) return;

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 22;
        style.fontStyle = FontStyle.Bold;

        style.normal.textColor =
            feedback == "Perfect!" ? Color.green :
            feedback.StartsWith("Failed") ? Color.red :
            Color.white;

        GUI.Label(
            new Rect(20, 20, 500, 40),
            feedback,
            style
        );

        GUI.Label(
            new Rect(20, 60, 500, 40),
            "Cuts: " + cuts + " / " + (totalSlices - 1),
            style
        );

        GUI.Label(
            new Rect(20, 100, 500, 40),
            "Score: " + AverageScore.ToString("F0"),
            style
        );

        GUI.Label(
            new Rect(20, 140, 600, 40),
            "J / L: Move     K: Cut",
            style
        );
    }

    void OnDestroy()
    {
        if (guideMaterial != null)
            Destroy(guideMaterial);
    }
}
