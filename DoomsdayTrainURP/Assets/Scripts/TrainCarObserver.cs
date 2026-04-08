using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

public class TrainCarObserver : MonoBehaviour
{
    private static readonly string[] LegacySuggestedFadeNames = { "top", "left", "front" };
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private const float TransparentAlpha = 0f;
    private const float OpaqueAlpha = 1f;
    private const float FadeDuration = 0.25f;

    [SerializeField, FormerlySerializedAs("faceRenderers")] private Renderer[] fadeRenderers;
    [SerializeField] private GameObject[] hideObjects;
    [SerializeField] private Material transparentMaterialOverride;

    private readonly List<Material> runtimeFallbackMaterials = new List<Material>();
    private readonly List<Material[]> runtimeTransparentMaterials = new List<Material[]>();
    private readonly List<Material[]> originalSharedMaterials = new List<Material[]>();
    private readonly List<MaterialPropertyBlock> propertyBlocks = new List<MaterialPropertyBlock>();
    private readonly List<Color> originalColors = new List<Color>();
    private readonly List<bool> originalHideStates = new List<bool>();

    private bool isTransparent;
    private float currentAlpha = OpaqueAlpha;
    private bool hasLoggedMissingTargets;

    public bool IsTransparent => isTransparent;

    void Reset()
    {
        SuggestLegacyFadeRenderers();
    }

    void OnValidate()
    {
        SuggestLegacyFadeRenderers();
    }

    void Awake()
    {
        CacheObservedState();
        RestoreHiddenObjects();
        ApplyAlpha(currentAlpha);
    }

    [ContextMenu("Suggest Legacy Fade Renderers")]
    void SuggestLegacyFadeRenderers()
    {
        if (fadeRenderers != null && fadeRenderers.Length > 0)
            return;

        List<Renderer> renderers = new List<Renderer>();
        for (int i = 0; i < LegacySuggestedFadeNames.Length; i++)
        {
            Transform child = transform.Find(LegacySuggestedFadeNames[i]);
            if (child == null)
                continue;

            Renderer renderer = child.GetComponent<Renderer>();
            if (renderer != null)
                renderers.Add(renderer);
        }

        fadeRenderers = renderers.ToArray();
    }

    public void ToggleTransparency()
    {
        if (isTransparent)
            SetOpaque();
        else
            SetTransparent();
    }

    public void SetTransparent()
    {
        if (isTransparent)
            return;

        if (!ValidateTargets())
            return;

        isTransparent = true;
        SetHiddenObjectsActive(false);
        PrepareTransparentMaterials();
        TweenAlpha(TransparentAlpha);
    }

    public void SetOpaque()
    {
        if (!isTransparent)
            return;

        isTransparent = false;
        RestoreHiddenObjects();
        TweenAlpha(OpaqueAlpha, RestoreOriginalMaterialsIfNeeded);
    }

    bool ValidateTargets()
    {
        bool hasFadeTargets = fadeRenderers != null && fadeRenderers.Length > 0;
        bool hasHideTargets = hideObjects != null && hideObjects.Length > 0;
        if (hasFadeTargets || hasHideTargets)
            return true;

        if (!hasLoggedMissingTargets)
        {
            Debug.LogWarning("TrainCarObserver has no fade or hide targets configured.", this);
            hasLoggedMissingTargets = true;
        }

        return false;
    }

    void TweenAlpha(float targetAlpha, TweenCallback onComplete = null)
    {
        DOTween.Kill(this);
        DOTween.To(() => currentAlpha, value =>
        {
            currentAlpha = value;
            ApplyAlpha(currentAlpha);
        }, targetAlpha, FadeDuration)
        .SetEase(Ease.InOutSine)
        .SetTarget(this)
        .OnComplete(onComplete);
    }

    void ApplyAlpha(float alpha)
    {
        if (fadeRenderers == null)
            return;

        for (int i = 0; i < fadeRenderers.Length; i++)
        {
            Renderer renderer = fadeRenderers[i];
            if (renderer == null)
                continue;

            Material material = renderer.sharedMaterial;
            MaterialPropertyBlock block = propertyBlocks[i];
            renderer.GetPropertyBlock(block);

            if (material != null && material.HasProperty(BaseColorId))
            {
                Color color = originalColors[i];
                color.a = alpha;
                block.SetColor(BaseColorId, color);
            }
            else if (material != null && material.HasProperty(ColorId))
            {
                Color color = originalColors[i];
                color.a = alpha;
                block.SetColor(ColorId, color);
            }

            renderer.SetPropertyBlock(block);
        }
    }

    void PrepareTransparentMaterials()
    {
        if (fadeRenderers == null)
            return;

        if (runtimeTransparentMaterials.Count > 0)
        {
            for (int i = 0; i < fadeRenderers.Length; i++)
            {
                Renderer renderer = fadeRenderers[i];
                if (renderer == null)
                    continue;

                renderer.sharedMaterials = runtimeTransparentMaterials[i];
            }
            return;
        }

        for (int i = 0; i < fadeRenderers.Length; i++)
        {
            Renderer renderer = fadeRenderers[i];
            if (renderer == null)
            {
                runtimeTransparentMaterials.Add(new Material[0]);
                continue;
            }

            Material[] sourceMaterials = renderer.sharedMaterials;
            Material[] transparentMaterials = new Material[sourceMaterials.Length];

            for (int j = 0; j < sourceMaterials.Length; j++)
            {
                Material transparentMaterial;
                if (transparentMaterialOverride != null)
                {
                    transparentMaterial = new Material(transparentMaterialOverride);
                }
                else
                {
                    transparentMaterial = new Material(sourceMaterials[j]);
                    ConfigureFadeMaterial(transparentMaterial);
                }

                runtimeFallbackMaterials.Add(transparentMaterial);
                transparentMaterials[j] = transparentMaterial;
            }

            runtimeTransparentMaterials.Add(transparentMaterials);
            renderer.sharedMaterials = transparentMaterials;
        }
    }

    void RestoreOriginalMaterialsIfNeeded()
    {
        if (fadeRenderers == null)
            return;

        for (int i = 0; i < fadeRenderers.Length; i++)
        {
            Renderer renderer = fadeRenderers[i];
            if (renderer == null)
                continue;

            renderer.sharedMaterials = originalSharedMaterials[i];
        }
    }

    void CacheObservedState()
    {
        originalSharedMaterials.Clear();
        propertyBlocks.Clear();
        originalColors.Clear();
        originalHideStates.Clear();

        int fadeCount = fadeRenderers != null ? fadeRenderers.Length : 0;
        for (int i = 0; i < fadeCount; i++)
        {
            Renderer renderer = fadeRenderers[i];
            if (renderer == null)
            {
                originalSharedMaterials.Add(new Material[0]);
                propertyBlocks.Add(new MaterialPropertyBlock());
                originalColors.Add(Color.white);
                continue;
            }

            originalSharedMaterials.Add(renderer.sharedMaterials);
            propertyBlocks.Add(new MaterialPropertyBlock());
            originalColors.Add(GetRendererColor(renderer));
        }

        int hideCount = hideObjects != null ? hideObjects.Length : 0;
        for (int i = 0; i < hideCount; i++)
        {
            GameObject hideObject = hideObjects[i];
            originalHideStates.Add(hideObject != null && hideObject.activeSelf);
        }
    }

    void RestoreHiddenObjects()
    {
        if (hideObjects == null)
            return;

        for (int i = 0; i < hideObjects.Length; i++)
        {
            GameObject hideObject = hideObjects[i];
            if (hideObject == null)
                continue;

            bool shouldBeActive = i < originalHideStates.Count && originalHideStates[i];
            hideObject.SetActive(shouldBeActive);
        }
    }

    void SetHiddenObjectsActive(bool isActive)
    {
        if (hideObjects == null)
            return;

        for (int i = 0; i < hideObjects.Length; i++)
        {
            if (hideObjects[i] != null)
                hideObjects[i].SetActive(isActive);
        }
    }

    Color GetRendererColor(Renderer renderer)
    {
        Material material = renderer.sharedMaterial;
        if (material == null)
            return Color.white;

        if (material.HasProperty(BaseColorId))
            return material.GetColor(BaseColorId);

        if (material.HasProperty(ColorId))
            return material.GetColor(ColorId);

        return Color.white;
    }

    void ConfigureFadeMaterial(Material material)
    {
        if (material == null)
            return;

        if (material.HasProperty("_Mode"))
            material.SetFloat("_Mode", 2f);

        if (material.HasProperty("_Surface"))
            material.SetFloat("_Surface", 1f);

        if (material.HasProperty("_Blend"))
            material.SetFloat("_Blend", 0f);

        if (material.HasProperty("_AlphaClip"))
            material.SetFloat("_AlphaClip", 0f);

        if (material.HasProperty("_SrcBlend"))
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);

        if (material.HasProperty("_DstBlend"))
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);

        if (material.HasProperty("_ZWrite"))
            material.SetInt("_ZWrite", 0);

        material.DisableKeyword("_ALPHATEST_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
    }

    void OnDestroy()
    {
        DOTween.Kill(this);

        for (int i = 0; i < runtimeFallbackMaterials.Count; i++)
        {
            if (runtimeFallbackMaterials[i] != null)
                Destroy(runtimeFallbackMaterials[i]);
        }
    }
}
