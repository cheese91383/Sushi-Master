
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;
using System.Collections;
using System.Collections.Generic;

public class FishCuttingController : MonoBehaviour
{
    // 每種食材的獨立設定
    [System.Serializable]
    public class FishData
    {
        public string ingredientId;

        public GameObject fishBlock;
        public GameObject sliceTemplate;

        [Min(2)]
        public int totalSlices = 5;

        public Vector3 sliceRotation = Vector3.zero;
    }

    [Header("物件設定")]
    public Transform knife;
    public Transform fishTrayOutput;

    [Header("五種食材設定")]
    public FishData[] fishTypes;

    [Header("測試模式")]
    public bool testMode = true;
    public int testFishIndex = 0;

    [Header("刀具控制")]
    public float moveSpeed = 0.12f;
    public Vector3 moveAxis = Vector3.back;
    public float cutDepth = 0.08f;
    public float cutDuration = 0.2f;

    [Header("切割判定")]
    public float cutTolerance = 0.008f;
    public float bladeOffset = 0f;

    [Header("魚片裝盤設定")]
    public int trayColumns = 2;
    public int trayRows = 6;
    public float traySpacingX = 0.09f;
    public float traySpacingZ = 0.055f;

    [Header("音效")]
    public AudioSource audioSource;
    public AudioClip cutSound;
    public AudioClip successSound;
    public AudioClip failedSound;
    public AudioClip completedSound;

    [Header("事件")]
    public UnityEvent<string> onFeedback =
        new UnityEvent<string>();

    public UnityEvent<string> onCuttingCompleted =
        new UnityEvent<string>();

    private FishData currentFish;

    private Vector3 knifeOriginal;
    private Vector3 knifeStart;

    private Vector3 fishStart;
    private Vector3 fishScale;
    private Vector3 fishCenter;

    private float fishLength;
    private float fishWidth;
    private float fishTop;

    private float offset;

    private int lengthAxis;
    private int cuts;

    private bool initialized;
    private bool isCutting;
    private bool isPlaying;
    private bool completed;
    private bool waitingForTray;

    private string feedback = "Ready";

    private GameObject guideRoot;
    private GameObject[] guides;

    private Material guideMaterial;
    private Material activeGuideMaterial;

    // 已經完成切割的食材
    private readonly HashSet<string> preparedFish =
        new HashSet<string>(
            System.StringComparer.OrdinalIgnoreCase
        );

    // 記錄程式生成的魚片
    private class TrayItem
    {
        public GameObject obj;
        public int slot;
    }

    private readonly List<TrayItem> spawnedSlices =
        new List<TrayItem>();

    private Vector3 Axis =>
        transform.TransformDirection(moveAxis).normalized;

    private Vector3 CrossAxis =>
        Vector3.Cross(Vector3.up, Axis).normalized;

    private int TotalSlices =>
        currentFish == null ? 0 : currentFish.totalSlices;

    private float SliceWidth =>
        fishLength / Mathf.Max(1, TotalSlices);

    public string CurrentIngredientId =>
        currentFish == null ? "" : currentFish.ingredientId;

    public bool IsCompleted => completed;
    public bool IsPlaying => isPlaying;

    void Start()
    {
        if (!Initialize()) return;

        if (testMode && !isPlaying && !completed)
            StartTestFish();
    }

    bool Initialize()
    {
        if (initialized) return true;

        if (knife == null ||
            fishTrayOutput == null ||
            fishTypes == null ||
            fishTypes.Length == 0)
        {
            Debug.LogError(
                "請確認 Knife、FishTrayOutput 和 FishTypes！"
            );

            return false;
        }

        if (moveAxis.sqrMagnitude < 0.001f ||
            Mathf.Abs(Axis.y) > 0.01f)
        {
            Debug.LogError("Move Axis 必須為水平移動方向！");
            return false;
        }

        knifeOriginal = knife.position;

        foreach (FishData fish in fishTypes)
        {
            if (fish == null) continue;

            if (fish.fishBlock != null)
                fish.fishBlock.SetActive(false);

            if (fish.sliceTemplate != null)
                fish.sliceTemplate.SetActive(false);
        }

        initialized = true;

        return true;
    }

    // 測試模式開始指定食材
    void StartTestFish()
    {
        testFishIndex = Mathf.Clamp(
            testFishIndex,
            0,
            fishTypes.Length - 1
        );

        FishData fish = fishTypes[testFishIndex];

        if (fish != null)
            StartCutting(fish.ingredientId);
    }

    // 正式版由訂單或料理站呼叫
    public bool StartCutting(string ingredientId)
    {
        if (!Initialize()) return false;

        if (isPlaying || isCutting)
        {
            Debug.LogWarning("已有切割任務進行中！");
            return false;
        }

        if (preparedFish.Contains(ingredientId))
        {
            Debug.LogWarning(
                "本次訂單已經切過：" + ingredientId
            );

            return false;
        }

        FishData selected = System.Array.Find(
            fishTypes,
            fish => fish != null &&
                string.Equals(
                    fish.ingredientId,
                    ingredientId,
                    System.StringComparison.OrdinalIgnoreCase
                )
        );

        if (selected == null ||
            selected.fishBlock == null ||
            selected.sliceTemplate == null ||
            selected.totalSlices < 2)
        {
            Debug.LogWarning(
                "找不到食材設定：" + ingredientId
            );

            return false;
        }

        if (selected.sliceTemplate
                .GetComponent<Grabbable>() == null ||
            selected.sliceTemplate
                .GetComponent<Rigidbody>() == null)
        {
            Debug.LogError(
                "切片範本缺少 Grabbable 或 Rigidbody！"
            );

            return false;
        }

        if (GetFreeSlots().Count < selected.totalSlices)
        {
            SetFeedback("Fish tray is full!");
            Debug.LogWarning("食材盤空間不足！");
            return false;
        }

        ClearGuides();

        currentFish = selected;

        foreach (FishData fish in fishTypes)
        {
            if (fish != null && fish.fishBlock != null)
                fish.fishBlock.SetActive(false);
        }

        cuts = 0;
        offset = 0f;

        completed = false;
        isCutting = false;
        waitingForTray = false;

        currentFish.fishBlock.SetActive(true);

        fishStart =
            currentFish.fishBlock.transform.position;

        fishScale =
            currentFish.fishBlock.transform.localScale;

        Bounds bounds =
            GetRenderBounds(currentFish.fishBlock);

        fishCenter = bounds.center;

        fishLength = ProjectedSize(bounds, Axis);
        fishWidth = ProjectedSize(bounds, CrossAxis);
        fishTop = bounds.max.y;

        if (fishLength < 0.001f ||
            fishWidth < 0.001f)
        {
            currentFish.fishBlock.SetActive(false);

            Debug.LogError("無法取得食材模型尺寸！");

            return false;
        }

        DetectLengthAxis();

        knifeStart = knifeOriginal;

        knifeStart += Axis * (
            Vector3.Dot(fishCenter - knifeStart, Axis)
            - bladeOffset
        );

        knife.position = knifeStart;

        CreateGuides();

        isPlaying = true;

        if (guideRoot != null)
            guideRoot.SetActive(isActiveAndEnabled);

        SetFeedback("Align with the yellow line");

        Debug.Log(
            "開始切割：" + CurrentIngredientId +
            " | 片數：" + TotalSlices
        );

        return true;
    }

    // 找出模型實際的切割長度軸
    void DetectLengthAxis()
    {
        Transform block =
            currentFish.fishBlock.transform;

        float x = Mathf.Abs(
            Vector3.Dot(block.right, Axis)
        );

        float y = Mathf.Abs(
            Vector3.Dot(block.up, Axis)
        );

        float z = Mathf.Abs(
            Vector3.Dot(block.forward, Axis)
        );

        lengthAxis =
            x >= y && x >= z ? 0 :
            y >= z ? 1 : 2;
    }

    float ProjectedSize(Bounds bounds, Vector3 axis)
    {
        return
            Mathf.Abs(axis.x) * bounds.size.x +
            Mathf.Abs(axis.y) * bounds.size.y +
            Mathf.Abs(axis.z) * bounds.size.z;
    }

    Bounds GetRenderBounds(GameObject obj)
    {
        Renderer[] renderers =
            obj.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
        {
            return new Bounds(
                obj.transform.position,
                Vector3.zero
            );
        }

        Bounds bounds = renderers[0].bounds;

        foreach (Renderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        return bounds;
    }

    void Update()
    {
        if (!initialized) return;

        // F6：下一種食材
        // F7：重新測試目前食材
        if (testMode &&
            Keyboard.current != null &&
            !isCutting)
        {
            if (Keyboard.current.f6Key.wasPressedThisFrame)
            {
                EndOrder();

                testFishIndex =
                    (testFishIndex + 1) %
                    fishTypes.Length;

                StartTestFish();
                return;
            }

            if (Keyboard.current.f7Key.wasPressedThisFrame)
            {
                EndOrder();
                StartTestFish();
                return;
            }
        }

        if (!isPlaying ||
            isCutting ||
            completed)
        {
            return;
        }

        // 完成切割，但食材盤暫時沒有空間
        if (waitingForTray)
        {
            TryCompleteCutting();
            return;
        }

        float move = 0f;
        bool cut = false;

        // 電腦鍵盤
        if (Keyboard.current != null)
        {
            if (Keyboard.current.jKey.isPressed)
                move -= 1f;

            if (Keyboard.current.lKey.isPressed)
                move += 1f;

            cut = Keyboard.current.kKey
                .wasPressedThisFrame;
        }

        // PS4 手把
        if (Gamepad.current != null)
        {
            move += Gamepad.current.dpad.x.ReadValue();

            cut |= Gamepad.current.rightTrigger
                .wasPressedThisFrame;
        }

        move = Mathf.Clamp(move, -1f, 1f);

        if (Mathf.Abs(move) < 0.15f)
            move = 0f;

        offset += move *
            moveSpeed *
            Time.deltaTime;

        offset = Mathf.Clamp(
            offset,
            -fishLength / 2f,
            fishLength / 2f
        );

        knife.position =
            knifeStart + Axis * offset;

        if (cut)
        {
            StartCoroutine(CutAnimation());
        }
    }

    IEnumerator CutAnimation()
    {
        isCutting = true;

        Vector3 top = knife.position;

        Vector3 bottom =
            top - Vector3.up * cutDepth;

        yield return MoveKnife(top, bottom);

        bool correct = IsCorrectCut();

        if (correct)
        {
            PlaySound(cutSound);

            AcceptCut();
        }
        else
        {
            PlaySound(failedSound);

            SetFeedback("Try again!");
        }

        yield return MoveKnife(bottom, top);

        isCutting = false;

        if (correct && cuts >= TotalSlices - 1)
        {
            TryCompleteCutting();
        }
    }

    IEnumerator MoveKnife(Vector3 from, Vector3 to)
    {
        float elapsed = 0f;

        while (elapsed < cutDuration)
        {
            elapsed += Time.deltaTime;

            knife.position = Vector3.Lerp(
                from,
                to,
                Mathf.Clamp01(elapsed / cutDuration)
            );

            yield return null;
        }

        knife.position = to;
    }

    // 只判斷是否對準當前切割線
    // 不再計算分數
    bool IsCorrectCut()
    {
        float target =
            -fishLength / 2f +
            SliceWidth * (cuts + 1);

        float actual = Vector3.Dot(
            knife.position - fishCenter,
            Axis
        ) + bladeOffset;

        float error =
            Mathf.Abs(actual - target);

        return error <= cutTolerance;
    }

    void AcceptCut()
    {
        if (guides != null &&
            cuts < guides.Length &&
            guides[cuts] != null)
        {
            guides[cuts].SetActive(false);
        }

        cuts++;

        PlaySound(successSound);

        UpdateFishBlock();
        UpdateGuideColors();

        SetFeedback(
            "Good! " + cuts + "/" + (TotalSlices - 1)
        );

        if (cuts >= TotalSlices - 1)
        {
            currentFish.fishBlock.SetActive(false);
        }
    }

    // 每切成功一刀，縮短剩餘肉塊
    void UpdateFishBlock()
    {
        GameObject block =
            currentFish.fishBlock;

        float remaining =
            (float)(TotalSlices - cuts) /
            TotalSlices;

        Vector3 scale = fishScale;

        scale[lengthAxis] *= remaining;

        block.transform.localScale = scale;

        block.transform.position = fishStart;

        // 修正不同模型中心點造成的位移
        Vector3 targetCenter =
            fishCenter +
            Axis * (cuts * SliceWidth / 2f);

        Bounds newBounds =
            GetRenderBounds(block);

        block.transform.position +=
            targetCenter - newBounds.center;
    }

    void TryCompleteCutting()
    {
        List<int> freeSlots = GetFreeSlots();

        if (freeSlots.Count < TotalSlices)
        {
            waitingForTray = true;
            SetFeedback("Make space on the tray!");
            return;
        }

        waitingForTray = false;

        // 全部切完才一次生成魚片
        for (int i = 0; i < TotalSlices; i++)
        {
            SpawnSlice(i, freeSlots[i]);
        }

        RestoreBlock();

        completed = true;
        isPlaying = false;

        string finishedId = CurrentIngredientId;

        preparedFish.Add(finishedId);

        ClearGuides();

        SetFeedback("Cutting completed!");

        PlaySound(completedSound);

        Debug.Log(
            finishedId +
            " 切割完成，共生成 " +
            TotalSlices + " 片"
        );

        // 通知組員食材準備完成
        onCuttingCompleted.Invoke(finishedId);
    }

    // 計算盤子上的魚片位置
    Vector3 GetSlotPosition(int slot)
    {
        int columns = Mathf.Max(1, trayColumns);
        int rows = Mathf.Max(1, trayRows);

        int column = slot % columns;
        int row = slot / columns;

        float x =
            (column - (columns - 1) / 2f)
            * traySpacingX;

        float z =
            (row - (rows - 1) / 2f)
            * traySpacingZ;

        return fishTrayOutput.position +
            fishTrayOutput.right * x +
            fishTrayOutput.forward * z;
    }

    bool IsStillOnTray(TrayItem item)
    {
        if (item.obj == null) return false;

        Grabbable grab =
            item.obj.GetComponent<Grabbable>();

        if (grab == null || grab.IsHeld)
            return false;

        if (grab.CurrentSlot != null)
            return false;

        Bounds bounds =
            GetRenderBounds(item.obj);

        Vector3 local =
            fishTrayOutput.InverseTransformPoint(
                bounds.center
            );

        float halfWidth =
            Mathf.Max(1, trayColumns)
            * traySpacingX / 2f;

        float halfLength =
            Mathf.Max(1, trayRows)
            * traySpacingZ / 2f;

        return
            Mathf.Abs(local.x) <= halfWidth &&
            Mathf.Abs(local.z) <= halfLength &&
            Mathf.Abs(local.y) < 0.15f;
    }

    List<int> GetFreeSlots()
    {
        List<int> freeSlots = new List<int>();

        HashSet<int> occupied = new HashSet<int>();

        int capacity =
            Mathf.Max(1, trayColumns) *
            Mathf.Max(1, trayRows);

        foreach (TrayItem item in spawnedSlices)
        {
            if (!IsStillOnTray(item))
                continue;

            // 依實際位置找出目前占用的格子
            int nearest = 0;
            float distance = float.MaxValue;

            for (int i = 0; i < capacity; i++)
            {
                float d = Vector3.Distance(
                    item.obj.transform.position,
                    GetSlotPosition(i)
                );

                if (d < distance)
                {
                    distance = d;
                    nearest = i;
                }
            }

            occupied.Add(nearest);
        }

        for (int i = 0; i < capacity; i++)
        {
            if (!occupied.Contains(i))
                freeSlots.Add(i);
        }

        return freeSlots;
    }

    // 生成可以獨立拿取的魚片
    void SpawnSlice(int index, int slot)
    {
        GameObject slice = Instantiate(
            currentFish.sliceTemplate,
            GetSlotPosition(slot),
            fishTrayOutput.rotation *
                Quaternion.Euler(currentFish.sliceRotation)
        );

        slice.name =
            CurrentIngredientId +
            "_CutSlice_" + (index + 1);

        slice.SetActive(true);

        Rigidbody body =
            slice.GetComponent<Rigidbody>();

        if (body != null)
        {
            body.isKinematic = true;
        }

        // 支援鮭魚底下有 Visual 子物件的情況
        Bounds bounds = GetRenderBounds(slice);

        Vector3 target = GetSlotPosition(slot);

        slice.transform.position += new Vector3(
            target.x - bounds.center.x,
            target.y - bounds.min.y,
            target.z - bounds.center.z
        );

        TrayItem item = new TrayItem();

        item.obj = slice;
        item.slot = slot;

        spawnedSlices.Add(item);
    }

    void CreateGuides()
    {
        ClearGuides();

        Shader shader = Shader.Find(
            "Universal Render Pipeline/Unlit"
        );

        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        if (shader == null)
            return;

        if (guideMaterial == null)
        {
            guideMaterial = new Material(shader);
            guideMaterial.color = Color.white;

            activeGuideMaterial = new Material(shader);
            activeGuideMaterial.color = Color.yellow;
        }

        guideRoot =
            new GameObject("CuttingGuides");

        guideRoot.transform.SetParent(
            transform, false
        );

        guides = new GameObject[TotalSlices - 1];

        for (int i = 0; i < guides.Length; i++)
        {
            GameObject guide =
                new GameObject("CutGuide_" + (i + 1));

            guide.transform.SetParent(
                guideRoot.transform, false
            );

            guides[i] = guide;

            float target =
                -fishLength / 2f +
                SliceWidth * (i + 1);

            Vector3 center =
                fishCenter + Axis * target;

            center.y = fishTop + 0.004f;

            float width = fishWidth + 0.01f;

            for (int j = 0; j < 7; j++)
            {
                GameObject dash =
                    new GameObject("Dash");

                dash.transform.SetParent(
                    guide.transform, false
                );

                LineRenderer line =
                    dash.AddComponent<LineRenderer>();

                line.useWorldSpace = true;
                line.positionCount = 2;

                line.startWidth = 0.0015f;
                line.endWidth = 0.0015f;

                line.sharedMaterial =
                    i == cuts
                        ? activeGuideMaterial
                        : guideMaterial;

                float start =
                    -width / 2f +
                    j * width / 7f;

                float end =
                    start + width / 7f * 0.65f;

                line.SetPosition(
                    0, center + CrossAxis * start
                );

                line.SetPosition(
                    1, center + CrossAxis * end
                );
            }
        }
    }

    // 黃色：目前要切的線
    // 白色：後面要切的線
    void UpdateGuideColors()
    {
        if (guides == null) return;

        for (int i = 0; i < guides.Length; i++)
        {
            if (guides[i] == null) continue;

            LineRenderer[] lines =
                guides[i]
                    .GetComponentsInChildren<LineRenderer>();

            foreach (LineRenderer line in lines)
            {
                line.sharedMaterial =
                    i == cuts
                        ? activeGuideMaterial
                        : guideMaterial;
            }
        }
    }

    void ClearGuides()
    {
        if (guideRoot != null)
        {
            guideRoot.SetActive(false);
            Destroy(guideRoot);
        }

        guideRoot = null;
        guides = null;
    }

    void RestoreBlock()
    {
        if (currentFish == null ||
            currentFish.fishBlock == null)
        {
            return;
        }

        GameObject block =
            currentFish.fishBlock;

        block.transform.position = fishStart;
        block.transform.localScale = fishScale;

        block.SetActive(false);
    }

    public void CancelCutting()
    {
        StopAllCoroutines();

        if (isPlaying)
            RestoreBlock();

        isCutting = false;
        isPlaying = false;
        completed = false;
        waitingForTray = false;

        cuts = 0;
        offset = 0f;

        ClearGuides();

        if (knife != null && initialized)
            knife.position = knifeOriginal;

        currentFish = null;
    }

    // 清除仍留在 Fish_Tray 的剩餘魚片
    public void ClearTray()
    {
        foreach (TrayItem item in spawnedSlices)
        {
            if (IsStillOnTray(item))
            {
                item.obj.SetActive(false);
                Destroy(item.obj);
            }
        }

        spawnedSlices.Clear();
    }

    // 顧客訂單完成後由組員呼叫
    public void EndOrder()
    {
        CancelCutting();

        ClearTray();

        preparedFish.Clear();

        SetFeedback("Waiting for next order");
    }

    void SetFeedback(string message)
    {
        if (feedback == message) return;

        feedback = message;

        onFeedback.Invoke(message);
    }

    void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }

    void OnEnable()
    {
        if (guideRoot != null)
            guideRoot.SetActive(true);
    }

    void OnDisable()
    {
        StopAllCoroutines();

        isCutting = false;

        if (guideRoot != null)
            guideRoot.SetActive(false);

        if (initialized && knife != null)
        {
            knife.position = isPlaying
                ? knifeStart + Axis * offset
                : knifeOriginal;
        }
    }

    void OnGUI()
    {
        if (!enabled ||
            (!isPlaying && !completed))
        {
            return;
        }

        GUIStyle style =
            new GUIStyle(GUI.skin.label);

        style.fontSize = 22;
        style.fontStyle = FontStyle.Bold;

        style.normal.textColor =
            completed ? Color.green :
            feedback == "Try again!" ? Color.red :
            Color.white;

        GUI.Label(
            new Rect(20, 60, 600, 35),
            "Ingredient: " + CurrentIngredientId,
            style
        );

        GUI.Label(
            new Rect(20, 95, 600, 35),
            "Cuts: " + cuts +
            " / " + (TotalSlices - 1),
            style
        );

        GUI.Label(
            new Rect(20, 130, 600, 35),
            feedback,
            style
        );

        GUI.Label(
            new Rect(20, 165, 700, 35),
            "J / L: Move    K: Cut",
            style
        );

        if (testMode)
        {
            GUI.Label(
                new Rect(20, 200, 700, 35),
                "F6: Next Fish    F7: Restart",
                style
            );
        }
    }

    void OnDestroy()
    {
        ClearGuides();

        if (guideMaterial != null)
            Destroy(guideMaterial);

        if (activeGuideMaterial != null)
            Destroy(activeGuideMaterial);
    }
}
