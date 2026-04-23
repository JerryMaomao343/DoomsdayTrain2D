using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class UICollectionPopView : MonoBehaviour
{
    [SerializeField] private Image iconImage;
    [SerializeField] private RectTransform rectTransform;

    [Header("Motion")]
    [SerializeField] private float burstRadius = 150f;
    [SerializeField] private float burstDuration = 0.18f;
    [SerializeField] private float flyDuration = 0.55f;

    private Sequence sequence;

    void Reset() { AutoBind(); }
    void OnValidate() { AutoBind(); }
    void Awake() { AutoBind(); }

    public void Play(Vector2 startPosition, Vector2 targetPosition, Sprite icon, Action onArrived)
    {
        AutoBind();

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
        }

        rectTransform.anchoredPosition = startPosition;
        rectTransform.localScale = Vector3.one;

        Vector2 burstOffset = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(burstRadius * 0.35f, burstRadius);
        if (burstOffset.sqrMagnitude <= 0.001f)
            burstOffset = Vector2.up * burstRadius * 0.5f;

        Vector2 burstPosition = startPosition + burstOffset;
        float delay = UnityEngine.Random.Range(0f, 0.08f);

        sequence?.Kill();
        sequence = DOTween.Sequence()
            .SetUpdate(true)
            .AppendInterval(delay)
            .Append(rectTransform.DOAnchorPos(burstPosition, burstDuration).SetEase(Ease.OutQuad))
            .Append(rectTransform.DOAnchorPos(targetPosition, flyDuration).SetEase(Ease.InQuad))
            .Join(rectTransform.DOScale(Vector3.one * 0.55f, flyDuration).SetEase(Ease.InQuad))
            .OnComplete(() =>
            {
                onArrived?.Invoke();
                Destroy(gameObject);
            });
    }

    void AutoBind()
    {
        if (rectTransform == null)
            rectTransform = transform as RectTransform;

        if (iconImage == null)
        {
            Transform icon = transform.Find("Icon");
            if (icon != null)
                iconImage = icon.GetComponent<Image>();
        }

        if (iconImage == null)
            iconImage = GetComponentInChildren<Image>(true);
    }

    void OnDestroy()
    {
        sequence?.Kill();
    }
}
