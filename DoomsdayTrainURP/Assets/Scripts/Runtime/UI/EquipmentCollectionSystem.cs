using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class EquipmentCollectionSystem : MonoBehaviour
{
    private const string DefaultBubblePrefabPath = "Assets/Prefab/UI/UICollectionBubble.prefab";
    private const string DefaultPopPrefabPath = "Assets/Prefab/UI/UICollectionPop.prefab";

    [SerializeField] private Canvas targetCanvas;
    [SerializeField] private RectTransform collectionRoot;
    [SerializeField] private UICenterPanelView centerPanelView;
    [SerializeField] private GameObject defaultBubblePrefab;
    [SerializeField] private GameObject defaultPopPrefab;
    [SerializeField] private string collectionBubblePointName = "CollectionBubblePoint";
    [SerializeField] private Vector3 bubbleWorldOffset = new Vector3(0f, 1.6f, 0f);

    private readonly Dictionary<Equipment, ActiveBubble> activeBubbles = new Dictionary<Equipment, ActiveBubble>();
    private readonly HashSet<Equipment> subscribedEquipment = new HashSet<Equipment>();
    private RectTransform canvasRect;
    private Camera worldCamera;

    void Awake()
    {
        ResolveReferences();
    }

    void OnEnable()
    {
        ResolveReferences();
        CleanupOrphanBubbles();
        SubscribeExistingEquipment();
    }

    void OnDisable()
    {
        foreach (Equipment equipment in subscribedEquipment)
        {
            if (equipment != null)
                equipment.OnCollectionReady -= HandleCollectionReady;
        }

        subscribedEquipment.Clear();
        ClearBubbles();
    }

    void Update()
    {
        SubscribeExistingEquipment();
        UpdateBubblePositions();
        CleanupOrphanBubbles();
    }

    void ResolveReferences()
    {
        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references != null && targetCanvas == null)
            targetCanvas = references.MainCanvas;

        if (targetCanvas == null)
            targetCanvas = GetComponentInParent<Canvas>();

        if (targetCanvas == null)
            targetCanvas = FindObjectOfType<Canvas>();

        if (targetCanvas != null)
        {
            canvasRect = targetCanvas.transform as RectTransform;
            if (collectionRoot == null)
                collectionRoot = canvasRect;
        }

        worldCamera = ResolveWorldCamera();

        if (centerPanelView == null)
            centerPanelView = FindObjectOfType<UICenterPanelView>(true);

#if UNITY_EDITOR
        if (defaultBubblePrefab == null)
            defaultBubblePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultBubblePrefabPath);
        if (defaultPopPrefab == null)
            defaultPopPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultPopPrefabPath);
#endif
    }

    void SubscribeExistingEquipment()
    {
        IReadOnlyList<Equipment> equipmentItems = EquipmentRegistry.GetRegisteredEquipment();
        for (int i = 0; i < equipmentItems.Count; i++)
            Subscribe(equipmentItems[i]);
    }

    void Subscribe(Equipment equipment)
    {
        if (equipment == null || subscribedEquipment.Contains(equipment))
            return;

        subscribedEquipment.Add(equipment);
        equipment.OnCollectionReady += HandleCollectionReady;

        if (equipment.HasPendingCollection)
            HandleCollectionReady(equipment);
    }

    void HandleCollectionReady(Equipment equipment)
    {
        ResolveReferences();

        if (equipment == null || !equipment.HasPendingCollection || activeBubbles.ContainsKey(equipment) || targetCanvas == null || collectionRoot == null)
            return;

        GameObject prefab = equipment.CollectionBubblePrefab != null ? equipment.CollectionBubblePrefab : defaultBubblePrefab;
        if (prefab == null)
        {
            Debug.LogWarning($"[EquipmentCollectionSystem] No collection bubble prefab configured for {equipment.name}.", equipment);
            return;
        }

        GameObject bubbleObject = Instantiate(prefab, collectionRoot, false);
        bubbleObject.name = $"{prefab.name}_{equipment.name}";
        RectTransform bubbleRect = bubbleObject.transform as RectTransform;
        UICollectionBubbleView bubbleView = bubbleObject.GetComponent<UICollectionBubbleView>();
        if (bubbleView == null)
            bubbleView = bubbleObject.AddComponent<UICollectionBubbleView>();

        Sprite icon = ResolvePrimaryIcon(equipment);
        bubbleView.Bind(icon, () => Collect(equipment));

        ActiveBubble active = new ActiveBubble(bubbleObject, bubbleRect);
        activeBubbles[equipment] = active;
        UpdateBubblePosition(equipment, active);
    }

    void Collect(Equipment equipment)
    {
        if (equipment == null)
            return;

        if (!equipment.TryBeginCollect(out ResourceAmount[] pendingOutputs))
            return;

        Vector2 startPosition = GetBubblePosition(equipment);
        DestroyBubble(equipment);

        GameObject prefab = equipment.CollectionPopPrefab != null ? equipment.CollectionPopPrefab : defaultPopPrefab;
        if (prefab == null)
        {
            Debug.LogWarning($"[EquipmentCollectionSystem] No collection pop prefab configured for {equipment.name}.", equipment);
            equipment.FinishCollect();
            return;
        }

        int pendingPopCount = CountPops(pendingOutputs);
        if (pendingPopCount <= 0)
        {
            equipment.FinishCollect();
            return;
        }

        int arrivedCount = 0;
        void HandlePopArrived(ResourceDefinition resource, float amount)
        {
            ResourceLedger.Instance?.Add(resource, amount);
            UIAudioRouter.Active?.PlayResourcePop();
            arrivedCount++;

            if (arrivedCount >= pendingPopCount)
                equipment.FinishCollect();
        }

        SpawnPops(equipment, pendingOutputs, startPosition, prefab, HandlePopArrived);
    }

    int CountPops(ResourceAmount[] outputs)
    {
        int count = 0;
        if (outputs == null)
            return 0;

        for (int i = 0; i < outputs.Length; i++)
            count += Mathf.Max(0, Mathf.CeilToInt(outputs[i].Amount));

        return count;
    }

    void SpawnPops(Equipment equipment, ResourceAmount[] outputs, Vector2 startPosition, GameObject prefab, System.Action<ResourceDefinition, float> onArrived)
    {
        if (outputs == null)
            return;

        for (int i = 0; i < outputs.Length; i++)
        {
            ResourceAmount output = outputs[i];
            if (output.Resource == null || output.Amount <= 0f)
                continue;

            int popCount = Mathf.CeilToInt(output.Amount);
            if (popCount <= 0)
                continue;

            float remaining = output.Amount;
            for (int popIndex = 0; popIndex < popCount; popIndex++)
            {
                float amount = popIndex == popCount - 1 ? remaining : Mathf.Min(1f, remaining);
                remaining -= amount;

                Vector2 targetPosition = ResolveTargetPosition(output.Resource);
                GameObject popObject = Instantiate(prefab, collectionRoot, false);
                popObject.name = $"{prefab.name}_{output.Resource.Id}_{popIndex}";
                UICollectionPopView popView = popObject.GetComponent<UICollectionPopView>();
                if (popView == null)
                    popView = popObject.AddComponent<UICollectionPopView>();

                ResourceDefinition capturedResource = output.Resource;
                float capturedAmount = amount;
                popView.Play(startPosition, targetPosition, output.Resource.Icon, () => onArrived?.Invoke(capturedResource, capturedAmount));
            }
        }
    }

    Vector2 GetBubblePosition(Equipment equipment)
    {
        if (activeBubbles.TryGetValue(equipment, out ActiveBubble active) && active.RectTransform != null)
            return active.RectTransform.anchoredPosition;

        if (TryWorldToCanvas(ResolveBubbleWorldPosition(equipment), out Vector2 localPosition))
            return localPosition;

        return Vector2.zero;
    }

    Vector2 ResolveTargetPosition(ResourceDefinition resource)
    {
        ResolveReferences();

        RectTransform target = null;
        if (centerPanelView != null)
            centerPanelView.TryGetResourceTarget(resource, out target);

        if (target == null && centerPanelView != null)
            target = centerPanelView.transform as RectTransform;

        if (target != null && TryCanvasTargetToCanvas(target, out Vector2 localPosition))
            return localPosition;

        return Vector2.zero;
    }

    void UpdateBubblePositions()
    {
        if (activeBubbles.Count == 0)
            return;

        List<Equipment> stale = null;
        foreach (KeyValuePair<Equipment, ActiveBubble> pair in activeBubbles)
        {
            if (pair.Key == null || pair.Value.GameObject == null)
            {
                if (stale == null)
                    stale = new List<Equipment>();
                stale.Add(pair.Key);
                continue;
            }

            if (!pair.Key.HasPendingCollection)
            {
                DestroyBubbleObject(pair.Value.GameObject);

                if (stale == null)
                    stale = new List<Equipment>();
                stale.Add(pair.Key);
                continue;
            }

            UpdateBubblePosition(pair.Key, pair.Value);
        }

        if (stale == null)
            return;

        for (int i = 0; i < stale.Count; i++)
            activeBubbles.Remove(stale[i]);
    }

    void UpdateBubblePosition(Equipment equipment, ActiveBubble active)
    {
        if (equipment == null || active.RectTransform == null)
            return;

        if (TryWorldToCanvas(ResolveBubbleWorldPosition(equipment), out Vector2 localPosition))
        {
            if (!active.GameObject.activeSelf)
                active.GameObject.SetActive(true);

            active.RectTransform.anchoredPosition = localPosition;
        }
        else if (active.GameObject.activeSelf)
        {
            active.GameObject.SetActive(false);
        }
    }

    Vector3 ResolveBubbleWorldPosition(Equipment equipment)
    {
        if (equipment == null)
            return bubbleWorldOffset;

        Transform anchor = FindChildRecursive(equipment.transform, collectionBubblePointName);
        return anchor != null ? anchor.position : equipment.transform.position + bubbleWorldOffset;
    }

    bool TryWorldToCanvas(Vector3 worldPosition, out Vector2 localPosition)
    {
        ResolveReferences();
        localPosition = Vector2.zero;

        if (canvasRect == null || targetCanvas == null || worldCamera == null)
            return false;

        Vector3 viewportPosition = worldCamera.WorldToViewportPoint(worldPosition);
        if (viewportPosition.z <= 0f)
            return false;

        Camera canvasCamera = GetCanvasEventCamera();
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(worldCamera, worldPosition);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, canvasCamera, out localPosition);
    }

    bool TryCanvasTargetToCanvas(RectTransform target, out Vector2 localPosition)
    {
        ResolveReferences();
        localPosition = Vector2.zero;

        if (canvasRect == null || targetCanvas == null || target == null)
            return false;

        Camera canvasCamera = targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : targetCanvas.worldCamera;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(canvasCamera, target.position);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, canvasCamera, out localPosition);
    }

    Camera GetCanvasEventCamera()
    {
        if (targetCanvas == null || targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return targetCanvas.worldCamera != null ? targetCanvas.worldCamera : worldCamera;
    }

    Camera ResolveWorldCamera()
    {
        if (TrainController.Instance != null)
        {
            CameraTrainFollow trainCamera = TrainController.Instance.GetCamera();
            if (trainCamera != null)
            {
                Camera renderCamera = trainCamera.GetRenderCamera();
                if (renderCamera != null)
                    return renderCamera;
            }
        }

        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references != null && references.CameraFollow != null)
        {
            Camera referenceCamera = references.CameraFollow.GetRenderCamera();
            if (referenceCamera != null)
                return referenceCamera;
        }

        if (targetCanvas != null && targetCanvas.worldCamera != null)
            return targetCanvas.worldCamera;

        if (Camera.main != null)
            return Camera.main;

        Camera[] cameras = Resources.FindObjectsOfTypeAll<Camera>();
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera candidate = cameras[i];
            if (candidate != null && candidate.gameObject.scene.IsValid() && candidate.enabled)
                return candidate;
        }

        return null;
    }

    Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    Sprite ResolvePrimaryIcon(Equipment equipment)
    {
        ResourceAmount[] outputs = equipment != null ? equipment.Outputs : null;
        if (outputs == null)
            return null;

        for (int i = 0; i < outputs.Length; i++)
        {
            if (outputs[i].Resource != null && outputs[i].Resource.Icon != null)
                return outputs[i].Resource.Icon;
        }

        return equipment != null ? equipment.Icon : null;
    }

    void DestroyBubble(Equipment equipment)
    {
        if (!activeBubbles.TryGetValue(equipment, out ActiveBubble active))
            return;

        DestroyBubbleObject(active.GameObject);

        activeBubbles.Remove(equipment);
    }

    void ClearBubbles()
    {
        foreach (KeyValuePair<Equipment, ActiveBubble> pair in activeBubbles)
        {
            DestroyBubbleObject(pair.Value.GameObject);
        }

        activeBubbles.Clear();
    }

    void CleanupOrphanBubbles()
    {
        if (collectionRoot == null)
            return;

        UICollectionBubbleView[] bubbleViews = collectionRoot.GetComponentsInChildren<UICollectionBubbleView>(true);
        for (int i = 0; i < bubbleViews.Length; i++)
        {
            UICollectionBubbleView bubbleView = bubbleViews[i];
            if (bubbleView == null || IsTrackedBubble(bubbleView.gameObject))
                continue;

            DestroyBubbleObject(bubbleView.gameObject);
        }
    }

    void DestroyBubbleObject(GameObject bubbleObject)
    {
        if (bubbleObject == null)
            return;

        if (Application.isPlaying)
            Destroy(bubbleObject);
        else
            DestroyImmediate(bubbleObject);
    }

    bool IsTrackedBubble(GameObject bubbleObject)
    {
        if (bubbleObject == null)
            return false;

        foreach (KeyValuePair<Equipment, ActiveBubble> pair in activeBubbles)
        {
            if (pair.Value.GameObject == bubbleObject)
                return true;
        }

        return false;
    }

    private readonly struct ActiveBubble
    {
        public readonly GameObject GameObject;
        public readonly RectTransform RectTransform;

        public ActiveBubble(GameObject gameObject, RectTransform rectTransform)
        {
            GameObject = gameObject;
            RectTransform = rectTransform;
        }
    }
}
