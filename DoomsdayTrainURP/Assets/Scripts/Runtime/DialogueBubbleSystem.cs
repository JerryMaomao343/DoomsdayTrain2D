using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using System.IO;
using UnityEditor;
#endif

public class DialogueBubbleSystem : MonoBehaviour
{
    private const string BubblePrefabPath = "Assets/Prefab/UI/UIDialogueItem.prefab";
    private const string ExpressionFolderPath = "Assets/Art/Sprites/Face";

    private static DialogueBubbleSystem instance;

    [SerializeField] private Canvas targetCanvas;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private GameObject bubblePrefab;
    [SerializeField] private List<Sprite> expressions = new List<Sprite>();

    private UIDialogueItemView activeBubble;
    private RectTransform canvasRect;
    private Transform currentHeadTarget;
    private Vector3 currentHeadOffset;
    private bool bubbleVisible;

    public static DialogueBubbleSystem Instance => GetOrCreate();

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        AutoConfigureDefaults();
        CacheCanvasRect();
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    void OnValidate()
    {
        AutoConfigureDefaults();
        CacheCanvasRect();
    }

    void LateUpdate()
    {
        UpdateBubblePosition();
    }

    public static DialogueBubbleSystem GetOrCreate()
    {
        if (instance == null)
            instance = TryGetExisting();

        if (instance != null)
            return instance;

        GameObject systemObject = new GameObject("DialogueBubbleSystem");
        instance = systemObject.AddComponent<DialogueBubbleSystem>();
        return instance;
    }

    public static DialogueBubbleSystem TryGetExisting()
    {
        if (instance != null)
            return instance;

        DialogueBubbleSystem[] systems = Resources.FindObjectsOfTypeAll<DialogueBubbleSystem>();
        for (int i = 0; i < systems.Length; i++)
        {
            DialogueBubbleSystem candidate = systems[i];
            if (candidate != null && IsSceneObject(candidate.gameObject))
            {
                instance = candidate;
                return instance;
            }
        }

        return null;
    }

    public void Initialize(Canvas canvas, Camera camera, GameObject prefab)
    {
        targetCanvas = canvas;
        worldCamera = camera;
        bubblePrefab = prefab;
        CacheCanvasRect();
    }

    public void SetCanvas(Canvas canvas, Camera camera)
    {
        targetCanvas = canvas;
        worldCamera = camera;
        CacheCanvasRect();
    }

    public void ShowForSpeaker(Transform headTarget, Sprite expression)
    {
        AutoConfigureDefaults();
        if (!CharacterSpeechAnchor.TryResolve(headTarget, out Transform resolvedHead, out Vector3 resolvedOffset))
            return;

        if (!EnsureBubbleInstance())
            return;

        currentHeadTarget = resolvedHead;
        currentHeadOffset = resolvedOffset;
        activeBubble.Bind(expression);
        activeBubble.transform.SetAsLastSibling();
        UpdateBubblePosition(forceShow: true);
    }

    public void HideCurrent()
    {
        currentHeadTarget = null;
        currentHeadOffset = Vector3.zero;
        bubbleVisible = false;
        if (activeBubble != null)
            activeBubble.SetVisible(false);
    }

    public void HideIfTargetInvalid()
    {
        if (currentHeadTarget == null)
        {
            if (activeBubble != null)
                activeBubble.SetVisible(false);
            return;
        }

        UpdateBubblePosition();
    }

    public Sprite GetRandomExpression()
    {
        AutoConfigureDefaults();
        if (expressions == null || expressions.Count == 0)
            return null;

        int index = Random.Range(0, expressions.Count);
        return expressions[index];
    }

    private bool EnsureBubbleInstance()
    {
        AutoConfigureDefaults();
        if (activeBubble != null)
            return true;

        if (bubblePrefab == null || targetCanvas == null)
            return false;

        GameObject bubbleObject = Instantiate(bubblePrefab, targetCanvas.transform, false);
        bubbleObject.name = bubblePrefab.name;
        activeBubble = bubbleObject.GetComponent<UIDialogueItemView>();
        if (activeBubble == null)
            activeBubble = bubbleObject.AddComponent<UIDialogueItemView>();

        activeBubble.SetVisible(false);
        return true;
    }

    private void UpdateBubblePosition(bool forceShow = false)
    {
        if (activeBubble == null)
            return;

        if (!ShouldShowForCurrentView())
        {
            activeBubble.SetVisible(false);
            bubbleVisible = false;
            return;
        }

        if (currentHeadTarget == null)
        {
            activeBubble.SetVisible(false);
            bubbleVisible = false;
            return;
        }

        AutoConfigureDefaults();
        if (targetCanvas == null || canvasRect == null || worldCamera == null)
            return;

        Vector3 worldPosition = currentHeadTarget.position + currentHeadOffset;
        Vector3 viewportPosition = worldCamera.WorldToViewportPoint(worldPosition);
        bool shouldShow = viewportPosition.z > 0f &&
                          viewportPosition.x >= 0f && viewportPosition.x <= 1f &&
                          viewportPosition.y >= 0f && viewportPosition.y <= 1f;

        if (!shouldShow)
        {
            activeBubble.SetVisible(false);
            bubbleVisible = false;
            return;
        }

        Camera canvasCamera = GetCanvasEventCamera();
        Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(worldCamera, worldPosition);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, canvasCamera, out Vector2 canvasPosition))
        {
            activeBubble.SetVisible(false);
            bubbleVisible = false;
            return;
        }

        activeBubble.SetAnchoredPosition(canvasPosition);
        if (forceShow || !bubbleVisible)
        {
            activeBubble.SetVisible(true);
            bubbleVisible = true;
        }
    }

    private bool ShouldShowForCurrentView()
    {
        if (TrainController.Instance == null)
            return true;

        return TrainController.Instance.IsObserving || TrainController.Instance.IsCharacterFocusActive;
    }

    private Camera GetCanvasEventCamera()
    {
        if (targetCanvas == null)
            return null;

        if (targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return targetCanvas.worldCamera != null ? targetCanvas.worldCamera : worldCamera;
    }

    private void AutoConfigureDefaults()
    {
        if (targetCanvas == null)
            targetCanvas = FindPrimaryCanvas();

        if (worldCamera == null)
            worldCamera = ResolveWorldCamera();

        CacheCanvasRect();

#if UNITY_EDITOR
        if (bubblePrefab == null)
            bubblePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BubblePrefabPath);

        if (expressions == null)
            expressions = new List<Sprite>();

        if (expressions.Count == 0)
            RefreshExpressionsInEditor();
#endif
    }

    private void CacheCanvasRect()
    {
        canvasRect = targetCanvas != null ? targetCanvas.transform as RectTransform : null;
    }

    private Canvas FindPrimaryCanvas()
    {
        Canvas[] canvases = Resources.FindObjectsOfTypeAll<Canvas>();
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas candidate = canvases[i];
            if (candidate == null || !IsSceneObject(candidate.gameObject))
                continue;

            if (candidate.isRootCanvas)
                return candidate;
        }

        return null;
    }

    private Camera ResolveWorldCamera()
    {
        if (TrainController.Instance != null)
        {
            CameraTrainFollow trainCamera = TrainController.Instance.GetCamera();
            if (trainCamera != null)
            {
                Camera followCamera = trainCamera.GetRenderCamera();
                if (followCamera != null)
                    return followCamera;
            }
        }

        if (Camera.main != null)
            return Camera.main;

        Camera[] cameras = Resources.FindObjectsOfTypeAll<Camera>();
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera candidate = cameras[i];
            if (candidate != null && IsSceneObject(candidate.gameObject) && candidate.enabled)
                return candidate;
        }

        return null;
    }

#if UNITY_EDITOR
    private void RefreshExpressionsInEditor()
    {
        expressions.Clear();

        if (!Directory.Exists(ExpressionFolderPath))
            return;

        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { ExpressionFolderPath });
        for (int i = 0; i < guids.Length; i++)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int j = 0; j < assets.Length; j++)
            {
                Sprite sprite = assets[j] as Sprite;
                if (sprite != null && !expressions.Contains(sprite))
                    expressions.Add(sprite);
            }
        }

        expressions.Sort((left, right) => string.Compare(left.name, right.name, System.StringComparison.Ordinal));
    }
#endif

    private static bool IsSceneObject(GameObject target)
    {
        return target != null &&
               target.hideFlags == HideFlags.None &&
               target.scene.IsValid() &&
               target.scene.isLoaded;
    }

    public static void ResetStaticState()
    {
        instance = null;
    }
}
