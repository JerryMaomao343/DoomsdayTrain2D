using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

public class TrainController : MonoSingleton<TrainController>
{

    [Header("References")]
    [SerializeField] private GroundScroller groundScroller;
    [SerializeField] private CameraTrainFollow cameraFollow;
    [SerializeField] private RectTransform countdownUIParent;
    [SerializeField] private GameObject countdownUIPrefab;

    [Header("Camera")]
    [SerializeField] private float cameraSwitchDuration = 0.8f;

    [Header("Observe Mode")]
    [SerializeField] private float carPanLength = 20f;

    public float CarPanLength => carPanLength;

    [Header("Train")]
    [SerializeField] private float brakeDuration = 2.5f;
    [SerializeField] private float resumeDuration = 10f;

    [Header("Countdown")]
    [SerializeField] private float countdownTime = 6f;
    [SerializeField] private float enemyCleanupDelay = 20f;

    private readonly List<TrainCarShake> carShakes = new List<TrainCarShake>();
    private readonly List<TrainCarObserver> carObservers = new List<TrainCarObserver>();
    private readonly List<TrainCarStats> carStats = new List<TrainCarStats>();

    private int currentCarIndex;
    private int observeOriginCarIndex;
    private float observeOriginForwardCoord;
    private float brakeProgress;
    private bool isObserving;
    private float panValue;
    private Tween brakeTween;
    private Tween enemyCleanupTween;
    private CountdownUI countdownUI;
    private TrainCycleStateMachine stateMachine;

    public event Action<TrainCycleState, TrainCycleState> OnStateChanged;
    public event Action OnEnemyCleanupRequested;
    public event Action<int> OnCurrentCarChanged;

    public int CurrentCarIndex => currentCarIndex;
    public int CarCount
    {
        get
        {
            EnsureCarsCached();
            return carShakes.Count;
        }
    }
    public bool IsBraked => CurrentState == TrainCycleState.Stopped || CurrentState == TrainCycleState.Countdown;
    public bool IsDeparting => CurrentState == TrainCycleState.Departing || CurrentState == TrainCycleState.Moving || CurrentState == TrainCycleState.CleanupPending;
    public TrainCycleState CurrentState => stateMachine != null ? stateMachine.CurrentState : TrainCycleState.Moving;
    public GroundScroller GroundScroller => groundScroller;
    public CameraTrainFollow GetCamera() => cameraFollow;
    public bool IsObserving => isObserving;
    public bool IsCharacterFocusActive => cameraFollow != null && cameraFollow.IsCharacterFocusActive;
    public Transform CurrentCarRoot
    {
        get
        {
            EnsureCarsCached();
            if (currentCarIndex < 0 || currentCarIndex >= carShakes.Count)
                return null;

            return carShakes[currentCarIndex].transform;
        }
    }
    public Vector3 FirstCarPosition
    {
        get
        {
            EnsureCarsCached();
            return carShakes.Count > 0 ? carShakes[0].Center : transform.position;
        }
    }

    public Vector3 LastCarPosition
    {
        get
        {
            EnsureCarsCached();
            return carShakes.Count > 0 ? carShakes[carShakes.Count - 1].Center : transform.position;
        }
    }

    void Reset()
    {
        ApplySceneReferences();
    }

    void OnValidate()
    {
        ApplySceneReferences();
    }

    protected override void OnSingletonAwake()
    {
        ApplySceneReferences();
        CacheCars();
        CacheStateMachine();
        ValidateConfiguration();

        if (carShakes.Count > 0 && cameraFollow != null)
            cameraFollow.SetFocus(carShakes[0].Center);
    }

    void Start()
    {
        ApplySceneReferences();
        CacheCars();
        ApplyBrakeProgress(CurrentState == TrainCycleState.Moving ? 0f : 1f);
    }

    void ApplySceneReferences()
    {
        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references == null)
            return;

        if (groundScroller == null)
            groundScroller = references.GroundScroller;

        if (cameraFollow == null)
            cameraFollow = references.CameraFollow;

        if (countdownUIParent == null && references.MainCanvas != null)
        {
            countdownUIParent = references.MainCanvas.transform as RectTransform;
        }
    }

    public void Brake()
    {
        if (stateMachine == null)
            return;

        if (!stateMachine.TryBeginBraking(out TrainCycleState previousState))
            return;

        TransitionTo(TrainCycleState.Braking, previousState);

        countdownUI?.HideImmediate();
        enemyCleanupTween?.Kill();
        brakeTween?.Kill();

        if (groundScroller != null)
            groundScroller.StartBrake(brakeDuration);

        brakeTween = DOTween.To(() => brakeProgress, ApplyBrakeProgress, 1f, brakeDuration)
            .SetEase(Ease.InOutSine)
            .OnComplete(() =>
            {
                if (!stateMachine.TryMarkStopped(out TrainCycleState stoppedFrom))
                    return;

                TransitionTo(TrainCycleState.Stopped, stoppedFrom);
            });
    }

    public void Resume()
    {
        if (stateMachine == null)
            return;

        if (!stateMachine.TryBeginCountdown(out TrainCycleState previousState))
            return;

        TransitionTo(TrainCycleState.Countdown, previousState);
        ShowCountdown();
    }

    void ShowCountdown()
    {
        EnsureCountdownUI();
        if (countdownUI == null)
        {
            CancelCountdown();
            return;
        }

        if (!countdownUI.Play(countdownTime))
            CancelCountdown();
    }

    void CancelCountdown()
    {
        if (stateMachine == null)
            return;

        if (!stateMachine.TryCancelCountdown(out TrainCycleState previousState))
            return;

        TransitionTo(TrainCycleState.Stopped, previousState);
    }

    void BeginDeparture()
    {
        if (stateMachine == null)
            return;

        if (!stateMachine.TryBeginDeparture(out TrainCycleState previousState))
            return;

        TransitionTo(TrainCycleState.Departing, previousState);

        brakeTween?.Kill();
        enemyCleanupTween?.Kill();

        if (groundScroller != null)
            groundScroller.Resume(resumeDuration);

        brakeTween = DOTween.To(() => brakeProgress, ApplyBrakeProgress, 0f, resumeDuration)
            .SetEase(Ease.InOutSine)
            .OnComplete(() =>
            {
                if (!stateMachine.TryMarkMoving(out TrainCycleState movingFrom))
                    return;

                TransitionTo(TrainCycleState.Moving, movingFrom);
            });

        enemyCleanupTween = DOVirtual.DelayedCall(enemyCleanupDelay, RequestEnemyCleanup);
    }

    void RequestEnemyCleanup()
    {
        if (stateMachine == null)
            return;

        if (!stateMachine.TryBeginCleanup(out TrainCycleState previousState))
            return;

        TransitionTo(TrainCycleState.CleanupPending, previousState);
        OnEnemyCleanupRequested?.Invoke();

        if (stateMachine.TryMarkMoving(out TrainCycleState movingFrom))
            TransitionTo(TrainCycleState.Moving, movingFrom);
    }

    void EnsureCountdownUI()
    {
        if (countdownUI != null)
            return;

        if (countdownUIPrefab == null)
        {
            Debug.LogError("CountdownUI prefab is not assigned.", this);
            return;
        }

        if (countdownUIParent == null)
        {
            Debug.LogError("Countdown UI parent is not assigned.", this);
            return;
        }

        GameObject instance = Instantiate(countdownUIPrefab, countdownUIParent, false);
        instance.name = countdownUIPrefab.name;

        countdownUI = instance.GetComponent<CountdownUI>();
        if (countdownUI == null)
        {
            Debug.LogError("CountdownUI prefab is missing the CountdownUI component.", instance);
            Destroy(instance);
            return;
        }

        countdownUI.Completed -= HandleCountdownCompleted;
        countdownUI.Completed += HandleCountdownCompleted;
        countdownUI.HideImmediate();
    }

    void HandleCountdownCompleted()
    {
        BeginDeparture();
    }

    public Vector3 GetNearestCarPosition(Vector3 from)
    {
        if (carShakes.Count == 0)
            return transform.position;

        float bestDistance = float.MaxValue;
        Vector3 nearestPosition = transform.position;

        for (int i = 0; i < carShakes.Count; i++)
        {
            float distance = Vector3.Distance(from, carShakes[i].Center);
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            nearestPosition = carShakes[i].Center;
        }

        return nearestPosition;
    }

    public Vector3 GetEnemyTargetPosition()
    {
        return FirstCarPosition;
    }

    public void SwitchCar(int index)
    {
        if (IsCharacterFocusActive)
            return;

        EnsureCarsCached();
        if (carShakes.Count == 0 || carObservers.Count == 0)
            return;

        index = Mathf.Clamp(index, 0, carShakes.Count - 1);
        if (index == currentCarIndex)
            return;

        bool wasObserving = carObservers[currentCarIndex].IsTransparent;
        if (wasObserving)
            carObservers[currentCarIndex].SetOpaque();

        currentCarIndex = index;
        Vector3 focusPosition = carShakes[index].Center;
        if (cameraFollow != null)
            cameraFollow.MoveTo(focusPosition, cameraSwitchDuration);

        if (isObserving)
        {
            observeOriginCarIndex = currentCarIndex;
            observeOriginForwardCoord = GetCarForwardCoordinate(currentCarIndex);
            panValue = 0f;
            if (cameraFollow != null)
                cameraFollow.SetPanOffset(Vector3.zero);
        }

        if (wasObserving)
            carObservers[currentCarIndex].SetTransparent();

        OnCurrentCarChanged?.Invoke(currentCarIndex);
    }

    public void ToggleObservation()
    {
        if (IsCharacterFocusActive)
            return;

        EnsureCarsCached();
        if (currentCarIndex < 0 || currentCarIndex >= carObservers.Count)
            return;

        if (!isObserving)
        {
            isObserving = true;
            observeOriginCarIndex = currentCarIndex;
            observeOriginForwardCoord = GetCarForwardCoordinate(currentCarIndex);
            panValue = 0f;
            carObservers[currentCarIndex].SetTransparent();
            if (cameraFollow != null)
            {
                cameraFollow.SetPanOffset(Vector3.zero);
                cameraFollow.EnterObserveMode();
            }
        }
        else
        {
            isObserving = false;
            panValue = 0f;
            carObservers[currentCarIndex].SetOpaque();
            if (cameraFollow != null)
                cameraFollow.ExitObserveMode();
        }
    }

    public bool PanObserve(float delta)
    {
        if (!isObserving || cameraFollow == null || IsCharacterFocusActive)
            return false;

        EnsureCarsCached();
        if (!TryGetObservePanRange(out float minPan, out float maxPan))
            return false;

        float prev = panValue;
        panValue = Mathf.Clamp(panValue + delta, minPan, maxPan);

        Vector3 worldOffset = transform.forward * panValue;
        cameraFollow.SetPanOffset(worldOffset);
        RefreshObservedCarFromFocus();

        bool clamped = Mathf.Abs(panValue - prev - delta) > 0.001f;
        return clamped;
    }

    bool TryGetObservePanRange(out float minPan, out float maxPan)
    {
        minPan = 0f;
        maxPan = 0f;

        EnsureCarsCached();
        if (carShakes.Count == 0 || currentCarIndex < 0 || currentCarIndex >= carShakes.Count)
            return false;

        minPan = 0f;
        maxPan = 0f;

        for (int i = 0; i < carShakes.Count; i++)
        {
            TrainCarShake car = carShakes[i];
            if (car == null)
                continue;

            float carCoord = GetCarForwardCoordinate(i);
            float carMin = carCoord - car.ResolvedPanBackward(carPanLength);
            float carMax = carCoord + car.ResolvedPanForward(carPanLength);

            minPan = Mathf.Min(minPan, carMin - observeOriginForwardCoord);
            maxPan = Mathf.Max(maxPan, carMax - observeOriginForwardCoord);
        }

        return true;
    }

    float GetCarForwardCoordinate(int index)
    {
        if (index < 0 || index >= carShakes.Count || carShakes[index] == null)
            return 0f;

        return Vector3.Dot(carShakes[index].Center - transform.position, transform.forward);
    }

    void RefreshObservedCarFromFocus()
    {
        if (!isObserving || carShakes.Count == 0 || carObservers.Count == 0)
            return;

        int nearestIndex = FindNearestCarIndexAtPan();
        if (nearestIndex == currentCarIndex || nearestIndex < 0 || nearestIndex >= carObservers.Count)
            return;

        SetObservedCarIndex(nearestIndex);
    }

    int FindNearestCarIndexAtPan()
    {
        if (observeOriginCarIndex < 0 || observeOriginCarIndex >= carShakes.Count)
            return -1;

        float focusCoord = observeOriginForwardCoord + panValue;
        float bestDistance = float.PositiveInfinity;
        int bestIndex = observeOriginCarIndex;

        for (int i = 0; i < carShakes.Count; i++)
        {
            float distance = Mathf.Abs(GetCarForwardCoordinate(i) - focusCoord);
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            bestIndex = i;
        }

        return bestIndex;
    }

    void SetObservedCarIndex(int nextIndex)
    {
        if (nextIndex < 0 || nextIndex >= carObservers.Count || nextIndex == currentCarIndex)
            return;

        if (currentCarIndex >= 0 && currentCarIndex < carObservers.Count)
            carObservers[currentCarIndex].SetOpaque();

        currentCarIndex = nextIndex;
        carObservers[currentCarIndex].SetTransparent();

        OnCurrentCarChanged?.Invoke(currentCarIndex);
    }

    public void FocusOnCharacter(CharacterSelection character, Vector2? viewportPosition = null)
    {
        if (character == null || cameraFollow == null)
            return;

        Vector2 targetViewport = viewportPosition ?? new Vector2(0.2f, 0.5f);
        if (cameraFollow.IsCharacterFocusActive)
            cameraFollow.RetargetCharacterFocus(character.FocusTarget, character.CameraFocusOffset, cameraSwitchDuration, targetViewport.x, targetViewport.y);
        else
            cameraFollow.EnterCharacterFocus(character.FocusTarget, character.CameraFocusOffset, cameraSwitchDuration, targetViewport.x, targetViewport.y);
    }

    public void ClearCharacterFocus()
    {
        if (cameraFollow == null)
            return;

        cameraFollow.ExitCharacterFocus(cameraSwitchDuration);
    }

    void CacheCars()
    {
        carShakes.Clear();
        carObservers.Clear();
        carStats.Clear();

        foreach (Transform child in transform)
        {
            TrainCarShake shake = child.GetComponent<TrainCarShake>();
            if (shake == null)
                continue;

            carShakes.Add(shake);

            TrainCarObserver observer = child.GetComponent<TrainCarObserver>();
            if (observer == null)
            {
                Debug.LogError($"Train car '{child.name}' is missing TrainCarObserver.", child);
                continue;
            }

            carObservers.Add(observer);

            TrainCarStats stats = child.GetComponent<TrainCarStats>();
            if (stats == null)
                stats = child.gameObject.AddComponent<TrainCarStats>();
            carStats.Add(stats);
        }
    }

    public Transform GetCarRoot(int index)
    {
        EnsureCarsCached();
        if (index < 0 || index >= carShakes.Count)
            return null;
        return carShakes[index].transform;
    }

    public TrainCarStats GetCarStats(int index)
    {
        EnsureCarsCached();
        if (index < 0 || index >= carStats.Count)
            return null;
        return carStats[index];
    }

    void EnsureCarsCached()
    {
        if (carShakes.Count == 0 && transform.childCount > 0)
            CacheCars();
    }

    void CacheStateMachine()
    {
        bool startsMoving = groundScroller != null && groundScroller.IsScrolling;
        stateMachine = new TrainCycleStateMachine(startsMoving);
    }

    void ValidateConfiguration()
    {
        if (groundScroller == null)
            Debug.LogError("GroundScroller reference is missing.", this);

        if (cameraFollow == null)
            Debug.LogError("CameraTrainFollow reference is missing.", this);

        if (countdownUIParent == null)
            Debug.LogError("Countdown UI parent is missing.", this);

        if (countdownUIPrefab == null)
            Debug.LogError("CountdownUI prefab is not assigned.", this);
    }

    void ApplyBrakeProgress(float value)
    {
        brakeProgress = Mathf.Clamp01(value);

        for (int i = 0; i < carShakes.Count; i++)
            carShakes[i].BrakeProgress = brakeProgress;

        if (cameraFollow != null)
            cameraFollow.ShakeDampen = 1f - brakeProgress;
    }

    void TransitionTo(TrainCycleState nextState, TrainCycleState previousState)
    {
        OnStateChanged?.Invoke(previousState, nextState);
    }

    void OnTransformChildrenChanged()
    {
        CacheCars();
    }

    protected override void OnSingletonDestroy()
    {
        brakeTween?.Kill();
        enemyCleanupTween?.Kill();

        if (countdownUI != null)
            countdownUI.Completed -= HandleCountdownCompleted;
    }
}
