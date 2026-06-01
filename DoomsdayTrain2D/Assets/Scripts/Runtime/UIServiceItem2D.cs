using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    /// <summary>
    /// Bound to UIServiceItem.prefab. Displays one ServiceDefinition (icon, name,
    /// description) and runs a punch-scale click animation. Forwards taps via the
    /// callback set in Bind() — actual gameplay action stays a no-op for now.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIServiceItem2D : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private Button button;

        [Header("Click Animation")]
        [SerializeField] private Vector3 clickPunchScale = new(0.08f, 0.08f, 0f);
        [SerializeField, Min(0.01f)] private float clickPunchDuration = 0.22f;
        [SerializeField, Min(1)] private int clickPunchVibrato = 6;
        [SerializeField, Range(0f, 1f)] private float clickPunchElasticity = 0.5f;

        private RectTransform rectTransform;
        private Action onClicked;
        private string boundServiceId;
        private Tween clickTween;

        public string ServiceId => boundServiceId;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
        }

        private void OnValidate()
        {
            AutoBind();
        }

        private void OnDestroy()
        {
            clickTween?.Kill();
            if (button != null) button.onClick.RemoveListener(HandleClicked);
        }

        public void Bind(ServiceDefinition definition, Sprite iconSprite, Action clickedCallback)
        {
            AutoBind();
            boundServiceId = definition?.Id ?? string.Empty;
            onClicked = clickedCallback;

            if (iconImage != null)
            {
                if (iconSprite != null)
                {
                    iconImage.sprite = iconSprite;
                    iconImage.enabled = true;
                }
                else
                {
                    iconImage.enabled = false;
                }
            }

            if (nameText != null) nameText.text = definition?.Name ?? string.Empty;
            if (infoText != null) infoText.text = definition?.Description ?? string.Empty;

            if (button != null)
            {
                button.onClick.RemoveListener(HandleClicked);
                button.onClick.AddListener(HandleClicked);
            }
        }

        private void HandleClicked()
        {
            if (rectTransform == null) rectTransform = transform as RectTransform;
            if (rectTransform != null)
            {
                clickTween?.Kill(true);
                rectTransform.localScale = Vector3.one;
                clickTween = rectTransform
                    .DOPunchScale(clickPunchScale, clickPunchDuration, clickPunchVibrato, clickPunchElasticity)
                    .SetUpdate(true)
                    .OnKill(() => clickTween = null);
            }

            RuntimeAudioSystem2D.PlayUiClick();
            onClicked?.Invoke();
        }

        private void AutoBind()
        {
            rectTransform ??= transform as RectTransform;
            if (button == null)
            {
                button = GetComponent<Button>();
                if (button == null) button = gameObject.AddComponent<Button>();
            }

            iconImage ??= FindChildImage("ServiceIcon");
            nameText ??= FindChildTMP("ServiceName");
            infoText ??= FindChildTMP("ServiceInfo");
        }

        private Image FindChildImage(string targetName)
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].name != targetName) continue;
                Image image = all[i].GetComponent<Image>();
                if (image != null) return image;
            }
            return null;
        }

        private TMP_Text FindChildTMP(string targetName)
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].name != targetName) continue;
                TMP_Text text = all[i].GetComponent<TMP_Text>();
                if (text != null) return text;
            }
            return null;
        }
    }
}
