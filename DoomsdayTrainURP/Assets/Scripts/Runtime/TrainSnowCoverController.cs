using UnityEngine;

[DisallowMultipleComponent]
public sealed class TrainSnowCoverController : MonoBehaviour
{
    private static readonly int SnowCoverageId = Shader.PropertyToID("_SnowCoverage");
    private static readonly int SnowNoiseScaleId = Shader.PropertyToID("_SnowNoiseScale");
    private static readonly int SnowBlendSoftnessId = Shader.PropertyToID("_SnowBlendSoftness");

    [Header("References")]
    [SerializeField] private GroundBiomeTravelController biomeTravelController;
    [SerializeField] private Renderer[] snowRenderers;

    [Header("Biome Link")]
    [SerializeField] private bool followBiome = true;
    [SerializeField] private GroundBiome snowBiome = GroundBiome.Snow;

    [Header("Snow Amount")]
    [SerializeField, Range(0f, 1f)] private float normalCoverage = 0f;
    [SerializeField, Range(0f, 1f)] private float snowCoverage = 1f;
    [SerializeField] private float fadeInDuration = 5f;
    [SerializeField] private float fadeOutDuration = 6f;

    [Header("Snow Look")]
    [Tooltip("Larger values make snow grains/noise smaller and denser.")]
    [SerializeField] private float snowScale = 2.6f;
    [SerializeField, Range(0.01f, 0.5f)] private float blendSoftness = 0.18f;

    private MaterialPropertyBlock propertyBlock;
    private float currentCoverage;
    private float targetCoverage;
    private float coverageVelocity;

    public float CurrentCoverage => currentCoverage;

    private void Reset()
    {
        CacheReferences();
    }

    private void OnValidate()
    {
        fadeInDuration = Mathf.Max(0.0001f, fadeInDuration);
        fadeOutDuration = Mathf.Max(0.0001f, fadeOutDuration);
        snowScale = Mathf.Max(0.01f, snowScale);
        ApplyToRenderers();
    }

    private void Awake()
    {
        CacheReferences();
        propertyBlock = new MaterialPropertyBlock();
        currentCoverage = normalCoverage;
        targetCoverage = normalCoverage;
        SyncToBiome(true);
        ApplyToRenderers();
    }

    private void OnEnable()
    {
        CacheReferences();

        if (biomeTravelController != null)
            biomeTravelController.OnEffectiveBiomeChanged += HandleEffectiveBiomeChanged;

        SyncToBiome(true);
        ApplyToRenderers();
    }

    private void OnDisable()
    {
        if (biomeTravelController != null)
            biomeTravelController.OnEffectiveBiomeChanged -= HandleEffectiveBiomeChanged;
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            ApplyToRenderers();
            return;
        }

        float duration = targetCoverage > currentCoverage ? fadeInDuration : fadeOutDuration;
        currentCoverage = Mathf.SmoothDamp(currentCoverage, targetCoverage, ref coverageVelocity, duration);
        if (Mathf.Abs(currentCoverage - targetCoverage) < 0.0005f)
        {
            currentCoverage = targetCoverage;
            coverageVelocity = 0f;
        }

        ApplyToRenderers();
    }

    public void SetCoverage(float coverage, bool instant = false)
    {
        targetCoverage = Mathf.Clamp01(coverage);
        if (!instant)
            return;

        currentCoverage = targetCoverage;
        coverageVelocity = 0f;
        ApplyToRenderers();
    }

    public void SetSnowScale(float scale)
    {
        snowScale = Mathf.Max(0.01f, scale);
        ApplyToRenderers();
    }

    private void HandleEffectiveBiomeChanged()
    {
        SyncToBiome(false);
    }

    private void SyncToBiome(bool instant)
    {
        if (!followBiome)
            return;

        CacheReferences();
        GroundBiome effectiveBiome = biomeTravelController != null ? biomeTravelController.EffectiveBiome : GroundBiome.Grass;
        SetCoverage(effectiveBiome == snowBiome ? snowCoverage : normalCoverage, instant);
    }

    private void ApplyToRenderers()
    {
        if (snowRenderers == null || snowRenderers.Length == 0)
            return;

        if (propertyBlock == null)
            propertyBlock = new MaterialPropertyBlock();

        for (int i = 0; i < snowRenderers.Length; i++)
        {
            Renderer snowRenderer = snowRenderers[i];
            if (snowRenderer == null)
                continue;

            snowRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetFloat(SnowCoverageId, Mathf.Clamp01(currentCoverage));
            propertyBlock.SetFloat(SnowNoiseScaleId, snowScale);
            propertyBlock.SetFloat(SnowBlendSoftnessId, blendSoftness);
            snowRenderer.SetPropertyBlock(propertyBlock);
        }
    }

    private void CacheReferences()
    {
        if (biomeTravelController == null)
            biomeTravelController = DoomsdayTrainSceneReferences.Resolve(biomeTravelController, r => r.BiomeTravelController);
    }
}
