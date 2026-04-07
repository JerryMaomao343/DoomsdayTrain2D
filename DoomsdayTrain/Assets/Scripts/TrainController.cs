using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public class TrainController : MonoBehaviour
{
    public static TrainController Instance { get; private set; }

    [Header("引用")]
    [SerializeField] private GroundScroller groundScroller;
    [SerializeField] private CameraTrainFollow cameraFollow;
    [SerializeField] private Canvas uiCanvas;

    [Header("镜头")]
    [SerializeField] private float cameraSwitchDuration = 0.8f;

    [Header("刹车")]
    [SerializeField] private float brakeDuration = 2.5f;
    [SerializeField] private float resumeDuration = 1.5f;

    [Header("起步倒计时")]
    [SerializeField] private float countdownTime = 6f;

    private List<TrainCarShake> carShakes = new List<TrainCarShake>();
    private List<TrainCarObserver> carObservers = new List<TrainCarObserver>();
    private int currentCarIndex;
    private bool isBraked;
    private bool isDeparting;
    private bool isCountingDown;
    private float brakeProgress;
    private Tween brakeTween;
    private Tween countdownTween;

    // 倒计时 UI
    private GameObject countdownUI;
    private Image ringImage;
    private Text countdownText;

    void Awake()
    {
        Instance = this;

        foreach (Transform child in transform)
        {
            TrainCarShake shake = child.GetComponent<TrainCarShake>();
            if (shake != null)
            {
                carShakes.Add(shake);

                TrainCarObserver obs = child.GetComponent<TrainCarObserver>();
                if (obs == null)
                    obs = child.gameObject.AddComponent<TrainCarObserver>();
                carObservers.Add(obs);
            }
        }

        // 初始焦点设为第一节车厢
        if (carShakes.Count > 0)
            cameraFollow.SetFocus(carShakes[0].transform.position);
    }

    public int CurrentCarIndex => currentCarIndex;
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
        if (isCountingDown || isDeparting) return;

        isCountingDown = true;
        ShowCountdown();
    }

    void ShowCountdown()
    {
        CreateCountdownUI();
        countdownUI.SetActive(true);

        float remaining = countdownTime;
        ringImage.fillAmount = 1f;
        countdownText.text = Mathf.CeilToInt(remaining).ToString();

        countdownTween?.Kill();
        countdownTween = DOTween.To(() => remaining, x =>
        {
            remaining = x;
            ringImage.fillAmount = remaining / countdownTime;
            countdownText.text = Mathf.CeilToInt(Mathf.Max(remaining, 0f)).ToString();
        }, 0f, countdownTime)
        .SetEase(Ease.Linear)
        .OnComplete(() =>
        {
            countdownUI.SetActive(false);
            isCountingDown = false;
            DoResume();
        });
    }

    void DoResume()
    {
        isDeparting = true;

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

        // 火车启动 3s 后销毁所有敌人
        DOVirtual.DelayedCall(3f, () =>
        {
            foreach (var e in FindObjectsOfType<Enemy>())
                Destroy(e.gameObject);
            isDeparting = false;
        });
    }

    void CreateCountdownUI()
    {
        if (countdownUI != null) return;

        Canvas canvas = uiCanvas;
        if (canvas == null)
            canvas = FindObjectOfType<Canvas>();

        countdownUI = new GameObject("CountdownUI");
        countdownUI.transform.SetParent(canvas.transform, false);
        RectTransform root = countdownUI.AddComponent<RectTransform>();
        root.anchorMin = new Vector2(0.5f, 0.5f);
        root.anchorMax = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(160f, 160f);

        // 背景环（深色底）
        GameObject bgRing = new GameObject("BgRing");
        bgRing.transform.SetParent(countdownUI.transform, false);
        RectTransform bgRt = bgRing.AddComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        Image bgImg = bgRing.AddComponent<Image>();
        bgImg.sprite = CreateRingSprite();
        bgImg.type = Image.Type.Filled;
        bgImg.fillMethod = Image.FillMethod.Radial360;
        bgImg.fillOrigin = (int)Image.Origin360.Top;
        bgImg.fillClockwise = true;
        bgImg.fillAmount = 1f;
        bgImg.color = new Color(0.2f, 0.2f, 0.2f, 0.6f);

        // 前景环（进度）
        GameObject fgRing = new GameObject("FgRing");
        fgRing.transform.SetParent(countdownUI.transform, false);
        RectTransform fgRt = fgRing.AddComponent<RectTransform>();
        fgRt.anchorMin = Vector2.zero;
        fgRt.anchorMax = Vector2.one;
        fgRt.offsetMin = Vector2.zero;
        fgRt.offsetMax = Vector2.zero;
        ringImage = fgRing.AddComponent<Image>();
        ringImage.sprite = bgImg.sprite;
        ringImage.type = Image.Type.Filled;
        ringImage.fillMethod = Image.FillMethod.Radial360;
        ringImage.fillOrigin = (int)Image.Origin360.Top;
        ringImage.fillClockwise = false;
        ringImage.fillAmount = 1f;
        ringImage.color = new Color(0.3f, 0.9f, 1f, 0.9f);

        // 中间数字
        GameObject textGo = new GameObject("CountdownText");
        textGo.transform.SetParent(countdownUI.transform, false);
        RectTransform textRt = textGo.AddComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;
        countdownText = textGo.AddComponent<Text>();
        countdownText.text = "6";
        countdownText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        countdownText.fontSize = 52;
        countdownText.alignment = TextAnchor.MiddleCenter;
        countdownText.color = Color.white;

        countdownUI.SetActive(false);
    }

    Sprite CreateRingSprite()
    {
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size / 2f;
        float outerR = center;
        float innerR = center * 0.7f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                if (dist >= innerR && dist <= outerR)
                    tex.SetPixel(x, y, Color.white);
                else
                    tex.SetPixel(x, y, Color.clear);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    public int CarCount => carShakes.Count;

    public Vector3 GetNearestCarPosition(Vector3 from)
    {
        float best = float.MaxValue;
        Vector3 result = transform.position;
        for (int i = 0; i < carShakes.Count; i++)
        {
            float dist = Vector3.Distance(from, carShakes[i].transform.position);
            if (dist < best)
            {
                best = dist;
                result = carShakes[i].transform.position;
            }
        }
        return result;
    }

    public void SwitchCar(int index)
    {
        index = Mathf.Clamp(index, 0, carShakes.Count - 1);
        if (index == currentCarIndex) return;

        bool wasObserving = carObservers[currentCarIndex].IsTransparent;
        if (wasObserving)
            carObservers[currentCarIndex].SetOpaque();

        currentCarIndex = index;
        Vector3 focusPos = carShakes[index].transform.position;
        cameraFollow.MoveTo(focusPos, cameraSwitchDuration);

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
        countdownTween?.Kill();
    }
}
