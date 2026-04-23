using System;
using UnityEngine;

public class Equipment : MonoBehaviour
{
    public enum State
    {
        Idle,
        Reserved,
        Working,
        ReadyToCollect,
        Collecting
    }

    [Header("Job")]
    [SerializeField] private string displayName;
    [SerializeField] private Sprite icon;
    [SerializeField] private ResourceAmount[] outputs;

    [Header("Work")]
    [SerializeField] private Transform workPoint;
    [SerializeField] private float powerCostPerCycle = 0f;
    [SerializeField] private float powerGenerationPerCycle = 0f;
    [SerializeField] private float workDurationSeconds = 10f;

    [Header("Collection")]
    [SerializeField] private bool requiresManualCollection;
    [SerializeField] private GameObject collectionBubblePrefab;
    [SerializeField] private GameObject collectionPopPrefab;

    [Header("Optional Template")]
    [SerializeField] private EquipmentDefinition definition;

    private State currentState = State.Idle;
    private float progress01;
    private ICharacterWorker currentWorker;
    private ResourceAmount[] pendingOutputs = Array.Empty<ResourceAmount>();

    public EquipmentDefinition Definition => definition;
    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(displayName))
                return displayName;

            return definition != null ? definition.DisplayName : "Equipment";
        }
    }
    public Sprite Icon => icon != null ? icon : definition != null ? definition.Icon : null;
    public ResourceAmount[] Outputs => HasOutputs(outputs) ? outputs : definition != null ? definition.Outputs : null;
    public Transform WorkPoint => ResolveWorkPoint();
    public State CurrentState => currentState;
    public float Progress01 => progress01;
    public float PowerCostPerCycle => definition != null ? definition.PowerCostPerCycle : Mathf.Max(0f, powerCostPerCycle);
    public float PowerGenerationPerCycle => definition != null ? definition.PowerGenerationPerCycle : Mathf.Max(0f, powerGenerationPerCycle);
    public float WorkDurationSeconds => definition != null ? definition.WorkDurationSeconds : Mathf.Max(0.01f, workDurationSeconds);
    public float ProgressPerSecond => 1f / WorkDurationSeconds;
    public bool RequiresManualCollection => definition != null ? definition.RequiresManualCollection : requiresManualCollection;
    public GameObject CollectionBubblePrefab => collectionBubblePrefab != null ? collectionBubblePrefab : definition != null ? definition.CollectionBubblePrefab : null;
    public GameObject CollectionPopPrefab => collectionPopPrefab != null ? collectionPopPrefab : definition != null ? definition.CollectionPopPrefab : null;
    public bool HasPendingCollection => currentState == State.ReadyToCollect && pendingOutputs != null && pendingOutputs.Length > 0;
    public bool IsJobConfigured => definition != null || !string.IsNullOrWhiteSpace(displayName) || HasOutputs(outputs);
    public bool IsAvailable => currentState == State.Idle && IsJobConfigured;

    public event Action<Equipment> OnProgressChanged;
    public event Action<Equipment> OnStateChanged;
    public event Action<Equipment> OnCompleted;
    public event Action<Equipment> OnCollectionReady;
    public event Action<Equipment> OnCollectionFinished;

    void Awake()
    {
        ResolveWorkPoint();
    }

    void OnEnable()
    {
        EquipmentRegistry.Register(this);
    }

    void OnDisable()
    {
        EquipmentRegistry.Unregister(this);
        if (currentWorker != null)
            ForceRelease();
    }

    public bool TryAssign(ICharacterWorker worker)
    {
        if (worker == null || !IsJobConfigured)
            return false;

        if (currentState != State.Idle)
            return false;

        currentWorker = worker;
        SetState(State.Reserved);
        return true;
    }

    public void NotifyWorkerArrived()
    {
        if (currentState != State.Reserved || currentWorker == null)
            return;

        SetState(State.Working);
    }

    public void ForceRelease()
    {
        currentWorker = null;
        progress01 = 0f;
        pendingOutputs = Array.Empty<ResourceAmount>();
        SetState(State.Idle);
    }

    public bool TryBeginCollect(out ResourceAmount[] outputsToCollect)
    {
        outputsToCollect = pendingOutputs;
        if (!HasPendingCollection)
            return false;

        SetState(State.Collecting);
        return true;
    }

    public void FinishCollect()
    {
        if (currentState != State.Collecting)
            return;

        pendingOutputs = Array.Empty<ResourceAmount>();
        SetState(State.Idle);
        OnCollectionFinished?.Invoke(this);
    }

    void Update()
    {
        if (currentState != State.Working || !IsJobConfigured)
            return;

        float deltaProgress = Time.deltaTime * ProgressPerSecond;
        if (deltaProgress <= 0f)
            return;

        float powerCost = PowerCostPerCycle * deltaProgress;
        float generatedPower = PowerGenerationPerCycle * deltaProgress;

        PowerGrid powerGrid = PowerGrid.Instance;
        if (powerCost > 0f && powerGrid != null && !powerGrid.TryConsumeForWork(powerCost))
            return;

        if (generatedPower > 0f && powerGrid != null)
            powerGrid.AddGeneratedPower(generatedPower);

        progress01 = Mathf.Clamp01(progress01 + deltaProgress);
        OnProgressChanged?.Invoke(this);

        if (progress01 >= 1f)
            CompleteCycle();
    }

    void CompleteCycle()
    {
        ResourceAmount[] resolvedOutputs = Outputs;
        OnCompleted?.Invoke(this);

        ICharacterWorker worker = currentWorker;
        currentWorker = null;
        progress01 = 0f;

        if (RequiresManualCollection && HasOutputs(resolvedOutputs))
        {
            pendingOutputs = CopyValidOutputs(resolvedOutputs);
            SetState(State.ReadyToCollect);
            worker?.OnWorkCompleted(this);
            OnCollectionReady?.Invoke(this);
            return;
        }

        AddOutputsToLedger(resolvedOutputs);
        SetState(State.Idle);
        worker?.OnWorkCompleted(this);
    }

    void SetState(State next)
    {
        if (currentState == next)
            return;

        currentState = next;
        OnStateChanged?.Invoke(this);
    }

    Transform ResolveWorkPoint()
    {
        if (workPoint == null)
            workPoint = transform.Find("WorkPoint");

        return workPoint != null ? workPoint : transform;
    }

    static bool HasOutputs(ResourceAmount[] values)
    {
        if (values == null || values.Length == 0)
            return false;

        for (int i = 0; i < values.Length; i++)
        {
            if (values[i].Resource != null && values[i].Amount > 0f)
                return true;
        }

        return false;
    }

    static ResourceAmount[] CopyValidOutputs(ResourceAmount[] values)
    {
        if (values == null)
            return Array.Empty<ResourceAmount>();

        int count = 0;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i].Resource != null && values[i].Amount > 0f)
                count++;
        }

        if (count == 0)
            return Array.Empty<ResourceAmount>();

        ResourceAmount[] copy = new ResourceAmount[count];
        int index = 0;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i].Resource != null && values[i].Amount > 0f)
                copy[index++] = values[i];
        }

        return copy;
    }

    static void AddOutputsToLedger(ResourceAmount[] values)
    {
        if (ResourceLedger.Instance == null || values == null)
            return;

        for (int i = 0; i < values.Length; i++)
        {
            ResourceAmount output = values[i];
            if (output.Resource == null || output.Amount <= 0f)
                continue;

            ResourceLedger.Instance.Add(output.Resource, output.Amount);
        }
    }
}
