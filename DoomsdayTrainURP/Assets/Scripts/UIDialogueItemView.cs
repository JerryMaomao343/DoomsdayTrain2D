using UnityEngine;
using UnityEngine.UI;

public class UIDialogueItemView : MonoBehaviour
{
    [SerializeField] private Image contentImage;
    [SerializeField] private RectTransform headPoint;

    private RectTransform rootRect;

    void Awake()
    {
        CacheReferences();
    }

    void OnValidate()
    {
        CacheReferences();
    }

    public void Bind(Sprite expression)
    {
        CacheReferences();
        if (contentImage == null)
            return;

        contentImage.sprite = expression;
        contentImage.enabled = expression != null;
    }

    public void SetAnchoredPosition(Vector2 canvasPosition)
    {
        CacheReferences();
        if (rootRect == null)
            return;

        Vector2 headOffset = headPoint != null ? (Vector2)headPoint.localPosition : Vector2.zero;
        rootRect.anchoredPosition = canvasPosition - headOffset;
    }

    public void SetVisible(bool visible)
    {
        if (gameObject.activeSelf != visible)
            gameObject.SetActive(visible);
    }

    private void CacheReferences()
    {
        if (rootRect == null)
            rootRect = transform as RectTransform;

        if (contentImage == null)
        {
            Transform content = transform.Find("Content");
            if (content != null)
                contentImage = content.GetComponent<Image>();
        }

        if (headPoint == null)
        {
            Transform headPointTransform = transform.Find("HeadPoint");
            if (headPointTransform != null)
                headPoint = headPointTransform as RectTransform;
        }
    }
}
