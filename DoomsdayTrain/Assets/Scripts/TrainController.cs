using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class TrainController : MonoBehaviour
{
    public static TrainController Instance { get; private set; }

    [Header("References")]
    [SerializeField] private GroundScroller groundScroller;
    [SerializeField] private CameraTrainFollow cameraFollow;
    [SerializeField] private Canvas uiCanvas;
    [SerializeField] private GameObject countdownUIPrefab;

    [Header("Camera")]
    [SerializeField] private float cameraSwitchDuration = 0.8f;

    [Header("Train")]
    [SerializeField] private float brakeDuration = 2.5f;
    [SerializeField] private float resumeDuration = 1.5f;

    [Header("Countdown")]
    [SerializeField] private float countdownTime = 6f;
    [SerializeField] private float enemyCleanupDelay = 20f;

    private readonly List<TrainCarShake> carShakes = new List<TrainCarShake>();
    private readonly List<TrainCarObserver> carObservers = new List<TrainCarObserver>();
    private int currentCarIndex;
    private bool isBraked;
    private bool isDeparting;
    private bool isCountingDown;
    private float brakeProgress;
    private Tween brakeTween;
    private Tween enemyCleanupTween;

    private CountdownUI countdownUI;

    void Awake()
    {
        Instance = this;

        foreach (Transform child in transform)
        {
            TrainCarShake shake = child.GetComponent<TrainCarShake>();
            if (shake == null)
                continue;

            carShakes.Add(shake);

            TrainCarObserver observer = child.GetComponent<TrainCarObserver>();
            if (observer == null)
                observer = child.gameObject.AddComponent<TrainCarObserver>();

            carObservers.Add(observer);
        }

        if (carShakes.Count > 0 && cameraFollow != null)
            cameraFollow.SetFocus(carShakes[0].transform.position);
    }

    void Start()
    {
        isDeparting = groundScroller != null && groundScroller.scrollSpeed > 0.01f;
    }

    public int CurrentCarIndex => currentCarIndex;
    public int CarCount => carShakes.Count;
    public bool IsBraked => isBraked;
    public bool IsDeparting => isDeparting;
    public CameraTrainFollow GetCamera() => cameraFollow;

    public void Brake()
    {
        if (isBraked) return;

        brakeTween?.Kill();
        groundScroller.StartBrake(brakeDuration);

        brakeTween = DOTween.To(() => brakeProgress, x =>
        {
            brakeProgress = x;
            foreach (var shake in carShakes)
                shake.BrakeProgress = x;

            if (cameraFollow != null)
                cameraFollow.ShakeDampen = 1f - x;
        }, 1f, brakeDuration)
        .SetEase(Ease.InOutSine)
        .OnComplete(() =>
        {
            isBraked = true;
            isDeparting = false;
        });
    }

    public void Resume()
    {
        if (!isBraked && brakeProgress <= 0f) return;
        if (isCountingDown || isDeparting) return;

        isCountingDown = true;
        ShowCountdown();
    }

    void ShowCountdown()
    {
        EnsureCountdownUI();
        if (countdownUI == null)
        {
            isCountingDown = false;
            return;
        }

        if (!countdownUI.Play(countdownTime))
            isCountingDown = false;
    }

    void DoResume()
    {
        isDeparting = true;
        isBraked = false;

        brakeTween?.Kill();
        groundScroller.Resume(resumeDuration);

        brakeTween = DOTween.To(() => brakeProgress, x =>
        {
            brakeProgress = x;
            foreach (var shake in carShakes)
                shake.BrakeProgress = x;

            if (cameraFollow != null)
                cameraFollow.ShakeDampen = 1f - x;
        }, 0f, resumeDuration)
        .SetEase(Ease.InOutSine)
        .OnComplete(() => isBraked = false);

        enemyCleanupTween?.Kill();
        enemyCleanupTween = DOVirtual.DelayedCall(enemyCleanupDelay, ClearAllEnemies);
    }

    void ClearAllEnemies()
    {
        foreach (var enemy in FindObjectsOfType<Enemy>())
            Destroy(enemy.gameObject);
    }

    void EnsureCountdownUI()
    {
        if (countdownUI != null) return;

        Canvas canvas = uiCanvas;
        if (canvas == null)
            canvas = FindObjectOfType<Canvas>();

        if (countdownUIPrefab == null)
        {
            Debug.LogError("CountdownUI prefab is not assigned.", this);
            return;
        }

        if (canvas == null)
        {
            Debug.LogError("Canvas is missing.", this);
            return;
        }

        GameObject instance = Instantiate(countdownUIPrefab, canvas.transform, false);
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
        isCountingDown = false;
        DoResume();
    }

    public Vector3 GetNearestCarPosition(Vector3 from)
    {
        float bestDistance = float.MaxValue;
        Vector3 nearestPosition = transform.position;

        for (int i = 0; i < carShakes.Count; i++)
        {
            float distance = Vector3.Distance(from, carShakes[i].transform.position);
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            nearestPosition = carShakes[i].transform.position;
        }

        return nearestPosition;
    }

    public void SwitchCar(int index)
    {
        index = Mathf.Clamp(index, 0, carShakes.Count - 1);
        if (index == currentCarIndex) return;

        bool wasObserving = carObservers[currentCarIndex].IsTransparent;
        if (wasObserving)
            carObservers[currentCarIndex].SetOpaque();

        currentCarIndex = index;
        Vector3 focusPosition = carShakes[index].transform.position;
        cameraFollow.MoveTo(focusPosition, cameraSwitchDuration);

        if (wasObserving)
            carObservers[currentCarIndex].SetTransparent();
    }

    public void ToggleObservation()
    {
        if (currentCarIndex >= 0 && currentCarIndex < carObservers.Count)
            carObservers[currentCarIndex].ToggleTransparency();
    }

    void OnDestroy()
    {
        brakeTween?.Kill();
        enemyCleanupTween?.Kill();

        if (countdownUI != null)
            countdownUI.Completed -= HandleCountdownCompleted;
    }
}
