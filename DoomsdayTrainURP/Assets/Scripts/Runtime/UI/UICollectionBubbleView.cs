using System;
using UnityEngine;
using UnityEngine.UI;

public class UICollectionBubbleView : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;

    private Action clickHandler;

    void Reset() { AutoBind(); }
    void OnValidate() { AutoBind(); }
    void Awake() { AutoBind(); }

    public void Bind(Sprite icon, Action onClicked)
    {
        AutoBind();
        clickHandler = onClicked;

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
        }

        if (button != null)
        {
            button.onClick.RemoveListener(HandleClicked);
            button.onClick.AddListener(HandleClicked);
            button.interactable = true;
        }
    }

    void AutoBind()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (button == null)
            button = gameObject.AddComponent<Button>();

        if (iconImage == null)
        {
            Transform icon = transform.Find("Icon");
            if (icon != null)
                iconImage = icon.GetComponent<Image>();
        }
    }

    void HandleClicked()
    {
        UIAudioRouter.Active?.PlayCollectionBubble();
        clickHandler?.Invoke();
    }

    void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(HandleClicked);

        clickHandler = null;
    }
}
