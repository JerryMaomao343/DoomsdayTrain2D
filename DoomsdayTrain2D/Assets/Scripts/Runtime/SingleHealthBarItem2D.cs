using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [Obsolete("Replaced by UITrainEnergyBar2D. Retained for legacy scenes only.")]
    [DisallowMultipleComponent]
    public sealed class SingleHealthBarItem2D : MonoBehaviour
    {
        [SerializeField] private Image fillImage;
        [SerializeField] private TMP_Text valueText;
        [SerializeField] private RectTransform trainPivot;

        private TrainCarHealth2D boundHealth;
        private RectTransform rectTransform;

        public Vector2 TrainPivotOffset
        {
            get
            {
                if (trainPivot == null)
                {
                    return Vector2.zero;
                }

                return trainPivot.anchoredPosition;
            }
        }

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
            Unbind();
        }

        public void Bind(TrainCarHealth2D carHealth)
        {
            if (boundHealth == carHealth)
            {
                Refresh();
                return;
            }

            Unbind();
            boundHealth = carHealth;
            if (boundHealth != null)
            {
                boundHealth.HealthChanged += HandleHealthChanged;
            }

            Refresh();
        }

        public void SetValue(int currentHealth, int maxHealth)
        {
            maxHealth = Mathf.Max(1, maxHealth);
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

            if (fillImage != null)
            {
                fillImage.fillAmount = (float)currentHealth / maxHealth;
            }

            if (valueText != null)
            {
                valueText.text = currentHealth.ToString();
            }
        }

        private void Refresh()
        {
            if (boundHealth != null)
            {
                SetValue(boundHealth.CurrentHealth, boundHealth.MaxHealth);
            }
            else
            {
                SetValue(0, 1);
            }
        }

        private void HandleHealthChanged(TrainCarHealth2D carHealth)
        {
            SetValue(carHealth.CurrentHealth, carHealth.MaxHealth);
        }

        private void Unbind()
        {
            if (boundHealth != null)
            {
                boundHealth.HealthChanged -= HandleHealthChanged;
                boundHealth = null;
            }
        }

        private void AutoBind()
        {
            fillImage ??= transform.Find("HealthInner")?.GetComponent<Image>();
            valueText ??= GetComponentInChildren<TMP_Text>(true);
            trainPivot ??= transform.Find("TrainPivot") as RectTransform;
            rectTransform ??= transform as RectTransform;
        }
    }
}
