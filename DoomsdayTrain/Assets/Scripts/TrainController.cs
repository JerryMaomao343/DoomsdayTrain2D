using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class TrainController : MonoBehaviour
{
    public static TrainController Instance { get; private set; }

    [Header("引用")]
    [SerializeField] private GroundScroller groundScroller;
    [SerializeField] private CameraTrainFollow cameraFollow;

    [Header("镜头")]
    [SerializeField] private Vector3 cameraOffset = new Vector3(30.6f, 27.5f, -33.5f);
    [SerializeField] private float cameraSwitchDuration = 0.8f;

    [Header("刹车")]
    [SerializeField] private float brakeDuration = 2.5f;
    [SerializeField] private float resumeDuration = 1.5f;

    private List<TrainCarShake> carShakes = new List<TrainCarShake>();
    private List<TrainCarObserver> carObservers = new List<TrainCarObserver>();
    private int currentCarIndex;
    private bool isBraked;
    private float brakeProgress;
    private Tween brakeTween;

    void Awake()
    {
        Instance = this;

        // 自动收集子物体上的车厢组件
        foreach (Transform child in transform)
        {
            TrainCarShake shake = child.GetComponent<TrainCarShake>();
            if (shake != null)
            {
                carShakes.Add(shake);

                // 确保有 Observer
                TrainCarObserver obs = child.GetComponent<TrainCarObserver>();
                if (obs == null)
                    obs = child.gameObject.AddComponent<TrainCarObserver>();
                carObservers.Add(obs);
            }
        }
    }

    public int CurrentCarIndex => currentCarIndex;
    public bool IsBraked => isBraked;

    public void Brake()
    {
        if (isBraked) return;

        brakeTween?.Kill();
        groundScroller.StartBrake(brakeDuration);

        brakeTween = DOTween.To(() => brakeProgress, x =>
        {
            brakeProgress = x;
            foreach (var s in carShakes)
                s.BrakeProgress = x;
            cameraFollow.ShakeDampen = 1f - x;
        }, 1f, brakeDuration)
        .SetEase(Ease.InOutSine)
        .OnComplete(() => isBraked = true);
    }

    public void Resume()
    {
        if (!isBraked && brakeProgress <= 0f) return;

        brakeTween?.Kill();
        groundScroller.Resume(resumeDuration);

        brakeTween = DOTween.To(() => brakeProgress, x =>
        {
            brakeProgress = x;
            foreach (var s in carShakes)
                s.BrakeProgress = x;
            cameraFollow.ShakeDampen = 1f - x;
        }, 0f, resumeDuration)
        .SetEase(Ease.InOutSine)
        .OnComplete(() => isBraked = false);
    }

    public int CarCount => carShakes.Count;

    public void SwitchCar(int index)
    {
        index = Mathf.Clamp(index, 0, carShakes.Count - 1);
        if (index == currentCarIndex) return;

        bool wasObserving = carObservers[currentCarIndex].IsTransparent;
        if (wasObserving)
            carObservers[currentCarIndex].SetOpaque();

        currentCarIndex = index;
        Vector3 targetPos = carShakes[index].transform.position + cameraOffset;
        cameraFollow.MoveTo(targetPos, cameraSwitchDuration);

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
    }
}
