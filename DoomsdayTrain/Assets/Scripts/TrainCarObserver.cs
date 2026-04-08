using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

public class TrainCarObserver : MonoBehaviour
{
    private static readonly string[] DefaultFaceNames = { "top", "left", "front" };
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private const float TransparentAlpha = 0f;
    private const float OpaqueAlpha = 1f;
    private const float FadeDuration = 0.25f;

    [SerializeField] private Renderer[] faceRenderers;
    [SerializeField] private Material transparentMaterialOverride;

    private readonly List<Material> runtimeFallbackMaterials = new List<Material>();
    private readonly List<Material[]> originalSharedMaterials = new List<Material[]>();
    private readonly List<MaterialPropertyBlock> propertyBlocks = new List<MaterialPropertyBlock>();
    private readonly List<Color> originalColors = new List<Color>();

    private bool isTransparent;
    private float currentAlpha = OpaqueAlpha;

    public bool IsTransparent => isTransparent;

    void Reset()
    {
        AutoBindRenderers();
    }

    void OnValidate()
    {
        AutoBindRenderers();
    }

    void Awake()
    {
        EnableObservedFaces();
        AutoBindRenderers();
        CacheRendererState();
        ApplyAlpha(currentAlpha);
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

        isTransparent = true;
        PrepareTransparentMaterials();
        TweenAlpha(TransparentAlpha);
    }

    public void SetOpaque()
    {
        if (!isTransparent)
            return;

        isTransparent = false;
        TweenAlpha(OpaqueAlpha, RestoreOriginalMaterialsIfNeeded);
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
        for (int i = 0; i < faceRenderers.Length; i++)
        {
            Renderer renderer = faceRenderers[i];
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
        if (transparentMaterialOverride != null)
        {
            for (int i = 0; i < faceRenderers.Length; i++)
            {
                Renderer renderer = faceRenderers[i];
                if (renderer == null)
                    continue;

                Material[] sharedMaterials = renderer.sharedMaterials;
                for (int j = 0; j < sharedMaterials.Length; j++)
                    sharedMaterials[j] = transparentMaterialOverride;

                renderer.sharedMaterials = sharedMaterials;
            }

            return;
        }

        if (runtimeFallbackMaterials.Count > 0)
            return;

        for (int i = 0; i < faceRenderers.Length; i++)
        {
            Renderer renderer = faceRenderers[i];
            if (renderer == null)
                continue;

            Material[] runtimeMaterials = renderer.materials;
            for (int j = 0; j < runtimeMaterials.Length; j++)
            {
                ConfigureFadeMaterial(runtimeMaterials[j]);
                runtimeFallbackMaterials.Add(runtimeMaterials[j]);
            }
        }
    }

    void RestoreOriginalMaterialsIfNeeded()
    {
        if (transparentMaterialOverride == null)
            return;

        for (int i = 0; i < faceRenderers.Length; i++)
        {
            Renderer renderer = faceRenderers[i];
            if (renderer == null)
                continue;

            renderer.sharedMaterials = originalSharedMaterials[i];
        }
    }

    void AutoBindRenderers()
    {
        if (faceRenderers != null && faceRenderers.Length > 0)
            return;

        List<Renderer> renderers = new List<Renderer>();
        for (int i = 0; i < DefaultFaceNames.Length; i++)
        {
            Transform child = transform.Find(DefaultFaceNames[i]);
            if (child == null)
                continue;

            Renderer renderer = child.GetComponent<Renderer>();
            if (renderer != null)
                renderers.Add(renderer);
        }

        faceRenderers = renderers.ToArray();
    }

    void EnableObservedFaces()
    {
        for (int i = 0; i < DefaultFaceNames.Length; i++)
        {
            Transform child = transform.Find(DefaultFaceNames[i]);
            if (child != null)
                child.gameObject.SetActive(true);
        }
    }

    void CacheRendererState()
    {
        originalSharedMaterials.Clear();
        propertyBlocks.Clear();
        originalColors.Clear();

        for (int i = 0; i < faceRenderers.Length; i++)
        {
            Renderer renderer = faceRenderers[i];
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
        if (material == null || !material.HasProperty("_Mode"))
            return;

        material.SetFloat("_Mode", 2f);
        material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.DisableKeyword("_ALPHATEST_ON");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = 3000;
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
