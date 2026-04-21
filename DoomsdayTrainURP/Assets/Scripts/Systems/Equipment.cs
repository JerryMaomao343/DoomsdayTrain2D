using System;
using UnityEngine;

public class Equipment : MonoBehaviour
{
    public enum State
    {
        Idle,
        Reserved,
        Working
    }

    [SerializeField] private EquipmentDefinition definition;
    [SerializeField] private Transform workPoint;

    private State currentState = State.Idle;
    private float progress01;
    private ICharacterWorker currentWorker;

    public EquipmentDefinition Definition => definition;
    public Transform WorkPoint => workPoint;
    public State CurrentState => currentState;
    public float Progress01 => progress01;
    public float ProgressPerSecond => definition == null ? 0f : Mathf.Max(0.0001f, GameTimeScale.Current) / definition.WorkDurationSeconds;
    public bool IsAvailable => currentState == State.Idle && definition != null;

    public event Action<Equipment> OnProgressChanged;
    public event Action<Equipment> OnStateChanged;
    public event Action<Equipment> OnCompleted;

    void Awake()
    {
        if (workPoint == null)
            workPoint = transform.Find("WorkPoint");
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
        if (worker == null || definition == null)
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
        SetState(State.Idle);
    }

    void Update()
    {
        if (currentState != State.Working || definition == null)
            return;

        float deltaProgress = Time.deltaTime * Mathf.Max(0.0001f, GameTimeScale.Current) / definition.WorkDurationSeconds;
        if (deltaProgress <= 0f)
            return;

        float powerCost = definition.PowerCostPerCycle * deltaProgress;
        float generatedPower = definition.PowerGenerationPerCycle * deltaProgress;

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
        if (ResourceLedger.Instance != null && definition.Outputs != null)
        {
            for (int i = 0; i < definition.Outputs.Length; i++)
            {
                ResourceAmount output = definition.Outputs[i];
                if (output.Resource == null || output.Amount <= 0f)
                    continue;

                ResourceLedger.Instance.Add(output.Resource, output.Amount);
            }
        }

        OnCompleted?.Invoke(this);

        ICharacterWorker worker = currentWorker;
        currentWorker = null;
        progress01 = 0f;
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
}
