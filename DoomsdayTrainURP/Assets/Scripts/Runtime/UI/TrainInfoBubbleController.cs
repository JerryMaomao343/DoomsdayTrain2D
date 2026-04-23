using System.Collections.Generic;
using UnityEngine;

public class TrainInfoBubbleController : MonoBehaviour
{
    [SerializeField] private GameObject trainInfoBubblePrefab;
    [SerializeField] private RectTransform bubbleRoot;

    private readonly List<UITrainInfoView> activeBubbles = new List<UITrainInfoView>();
    private Canvas ownerCanvas;
    private TrainController trackedTrain;

    public bool IsVisible { get; private set; }

    public void Configure(GameObject prefab, RectTransform root, Canvas canvas)
    {
        if (prefab != null) trainInfoBubblePrefab = prefab;
        if (root != null) bubbleRoot = root;
        ownerCanvas = canvas;
    }

    public void Toggle()
    {
        if (IsVisible) Hide();
        else Show();
    }

    public void Show()
    {
        if (trainInfoBubblePrefab == null)
        {
            Debug.LogError("TrainInfoBubbleController.trainInfoBubblePrefab is not assigned.", this);
            return;
        }

        TrainController train = TrainController.Instance;
        if (train == null) return;

        RectTransform parent = bubbleRoot != null
            ? bubbleRoot
            : (ownerCanvas != null ? ownerCanvas.transform as RectTransform : transform as RectTransform);
        Camera worldCamera = train.GetCamera() != null ? train.GetCamera().GetRenderCamera() : Camera.main;

        Clear();

        int count = train.CarCount;
        for (int i = 0; i < count; i++)
        {
            Transform anchor = train.GetCarRoot(i);
            TrainCarStats stats = train.GetCarStats(i);
            if (anchor == null || stats == null) continue;

            GameObject bubbleObj = Instantiate(trainInfoBubblePrefab, parent, false);
            bubbleObj.name = $"{trainInfoBubblePrefab.name}_{i}";
            UITrainInfoView view = bubbleObj.GetComponent<UITrainInfoView>();
            if (view == null)
                view = bubbleObj.AddComponent<UITrainInfoView>();

            view.Bind(stats, anchor, ownerCanvas, worldCamera, i);
            view.SetActiveCar(i == train.CurrentCarIndex);
            view.PlayOpen();
            activeBubbles.Add(view);
        }

        IsVisible = true;
        trackedTrain = train;
        train.OnCurrentCarChanged -= HandleCurrentCarChanged;
        train.OnCurrentCarChanged += HandleCurrentCarChanged;
    }

    public void Hide()
    {
        IsVisible = false;
        if (trackedTrain != null)
        {
            trackedTrain.OnCurrentCarChanged -= HandleCurrentCarChanged;
            trackedTrain = null;
        }

        for (int i = activeBubbles.Count - 1; i >= 0; i--)
        {
            UITrainInfoView view = activeBubbles[i];
            if (view == null) continue;
            view.PlayClose(() =>
            {
                if (view != null) Destroy(view.gameObject);
            });
        }
        activeBubbles.Clear();
    }

    void Clear()
    {
        for (int i = 0; i < activeBubbles.Count; i++)
        {
            if (activeBubbles[i] != null)
                Destroy(activeBubbles[i].gameObject);
        }
        activeBubbles.Clear();
    }

    void HandleCurrentCarChanged(int index)
    {
        for (int i = 0; i < activeBubbles.Count; i++)
        {
            if (activeBubbles[i] != null)
                activeBubbles[i].SetActiveCar(i == index);
        }
    }

    void OnDestroy()
    {
        if (trackedTrain != null)
            trackedTrain.OnCurrentCarChanged -= HandleCurrentCarChanged;
    }
}
