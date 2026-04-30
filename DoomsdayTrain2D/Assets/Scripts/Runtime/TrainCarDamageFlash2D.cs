using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TrainCarHealth2D))]
    public sealed class TrainCarDamageFlash2D : MonoBehaviour
    {
        [SerializeField] private TrainCarHealth2D health;
        [SerializeField] private SpriteRenderer[] renderers;
        [SerializeField] private Color flashColor = Color.white;
        [SerializeField, Min(1)] private int flashCount = 2;
        [SerializeField, Min(0.01f)] private float flashOnDuration = 0.05f;
        [SerializeField, Min(0.01f)] private float flashOffDuration = 0.06f;

        private readonly List<Color> originalColors = new();
        private readonly List<Material> originalMaterials = new();
        private Material flashMaterial;
        private TrainCarHealth2D subscribedHealth;
        private Coroutine flashRoutine;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
            CacheOriginalColors();
            CacheOriginalMaterials();
        }

        private void OnEnable()
        {
            AutoBind();
            CacheOriginalColors();
            CacheOriginalMaterials();
            if (health != null)
            {
                health.Damaged -= HandleDamaged;
                health.Damaged += HandleDamaged;
                subscribedHealth = health;
            }
        }

        private void OnDisable()
        {
            if (subscribedHealth != null)
            {
                subscribedHealth.Damaged -= HandleDamaged;
                subscribedHealth = null;
            }

            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
                flashRoutine = null;
            }

            RestoreOriginalColors();
            RestoreOriginalMaterials();
        }

        private void OnDestroy()
        {
            if (flashMaterial != null)
            {
                Destroy(flashMaterial);
            }
        }

        private void OnValidate()
        {
            AutoBind();
            flashCount = Mathf.Max(1, flashCount);
            flashOnDuration = Mathf.Max(0.01f, flashOnDuration);
            flashOffDuration = Mathf.Max(0.01f, flashOffDuration);
        }

        private void HandleDamaged(TrainCarHealth2D _, int damage)
        {
            if (damage <= 0 || renderers == null || renderers.Length == 0)
            {
                return;
            }

            CacheOriginalColors();
            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
            }

            flashRoutine = StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            for (int i = 0; i < flashCount; i++)
            {
                ApplyFlashMaterials();
                yield return new WaitForSeconds(flashOnDuration);

                RestoreOriginalColors();
                RestoreOriginalMaterials();
                if (i < flashCount - 1)
                {
                    yield return new WaitForSeconds(flashOffDuration);
                }
            }

            RestoreOriginalColors();
            RestoreOriginalMaterials();
            flashRoutine = null;
        }

        private void ApplyFlashMaterials()
        {
            Material material = GetFlashMaterial();
            if (material == null || renderers == null)
            {
                ApplyFlashBlend(1f);
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer spriteRenderer = renderers[i];
                if (spriteRenderer == null)
                {
                    continue;
                }

                spriteRenderer.sharedMaterial = material;
                spriteRenderer.color = Color.white;
            }
        }

        private Material GetFlashMaterial()
        {
            if (flashMaterial != null)
            {
                flashMaterial.SetColor("_FlashColor", flashColor);
                return flashMaterial;
            }

            Shader shader = Shader.Find("DoomsdayTrain2D/Sprite Hit Flash White");
            if (shader == null)
            {
                return null;
            }

            flashMaterial = new Material(shader)
            {
                name = "TrainCar_RuntimeWhiteFlash"
            };
            flashMaterial.SetColor("_FlashColor", flashColor);
            return flashMaterial;
        }

        private void ApplyFlashBlend(float blend)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer spriteRenderer = renderers[i];
                if (spriteRenderer == null || i >= originalColors.Count)
                {
                    continue;
                }

                spriteRenderer.color = Color.Lerp(originalColors[i], flashColor, blend);
            }
        }

        private void AutoBind()
        {
            health = GetComponent<TrainCarHealth2D>();
            if (renderers == null || renderers.Length == 0)
            {
                renderers = ResolveBodyRenderers();
            }
        }

        private SpriteRenderer[] ResolveBodyRenderers()
        {
            SpriteRenderer[] allRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            List<SpriteRenderer> matches = new();
            for (int i = 0; i < allRenderers.Length; i++)
            {
                SpriteRenderer spriteRenderer = allRenderers[i];
                if (spriteRenderer == null)
                {
                    continue;
                }

                string objectName = spriteRenderer.gameObject.name;
                if (objectName.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0
                    || objectName.IndexOf("Turret", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                if (objectName.Equals("Train_Head", StringComparison.OrdinalIgnoreCase)
                    || objectName.Equals("Train_Carriage", StringComparison.OrdinalIgnoreCase)
                    || objectName.Equals("Train_Base", StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(spriteRenderer);
                }
            }

            return matches.Count > 0 ? matches.ToArray() : Array.Empty<SpriteRenderer>();
        }

        private void CacheOriginalColors()
        {
            originalColors.Clear();
            if (renderers == null)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer spriteRenderer = renderers[i];
                originalColors.Add(spriteRenderer != null ? spriteRenderer.color : Color.white);
            }
        }

        private void CacheOriginalMaterials()
        {
            originalMaterials.Clear();
            if (renderers == null)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer spriteRenderer = renderers[i];
                originalMaterials.Add(spriteRenderer != null ? spriteRenderer.sharedMaterial : null);
            }
        }

        private void RestoreOriginalColors()
        {
            if (renderers == null)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && i < originalColors.Count)
                {
                    renderers[i].color = originalColors[i];
                }
            }
        }

        private void RestoreOriginalMaterials()
        {
            if (renderers == null)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && i < originalMaterials.Count)
                {
                    renderers[i].sharedMaterial = originalMaterials[i];
                }
            }
        }
    }
}
