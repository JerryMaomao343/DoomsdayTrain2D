using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class TVFlickerVolumetricLight : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private const string BeamShaderName = "DoomsdayTrain/FakeVolumetricLight";

    [Header("Beam Targets")]
    [SerializeField] private MeshRenderer[] beamRenderers;

    [Header("Flicker")]
    [SerializeField] private float baseIntensity = 1.55f;
    [SerializeField] private float flickerAmount = 0.42f;
    [SerializeField] private float flickerSpeed = 15f;
    [SerializeField, Range(0f, 1f)] private float blackoutChance = 0.08f;
    [SerializeField] private float blackoutCutoff = 0.08f;

    [Header("Color Cycling")]
    [SerializeField] private float colorSwitchInterval = 0.7f;
    [SerializeField] private float colorBlendSpeed = 6f;
    [SerializeField] private Color[] palette =
    {
        new Color(0.35f, 0.85f, 1f, 0.46f),
        new Color(1f, 0.46f, 0.22f, 0.42f),
        new Color(0.55f, 1f, 0.45f, 0.38f),
        new Color(1f, 0.85f, 0.35f, 0.44f),
    };

    [Header("Preview")]
    [SerializeField] private bool animateInEditMode;

    private MaterialPropertyBlock propertyBlock;
    private float nextColorTime;
    private int colorIndex;
    private Color currentColor;
    private Color targetColor;
    private float randomSeed;
#if UNITY_EDITOR
    [System.NonSerialized] private bool editorRefreshQueued;
#endif

    private void OnEnable()
    {
        randomSeed = Random.value * 1000f;
        propertyBlock = new MaterialPropertyBlock();
        RefreshBeams();
        PickNextColor(true);
        ApplyVisuals(0f);
    }

    private void OnValidate()
    {
        baseIntensity = Mathf.Max(0f, baseIntensity);
        colorSwitchInterval = Mathf.Max(0.05f, colorSwitchInterval);
        colorBlendSpeed = Mathf.Max(0.01f, colorBlendSpeed);

        if (!isActiveAndEnabled)
        {
            return;
        }

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            QueueEditorRefresh();
            return;
        }
#endif

        RefreshBeams();
        PickNextColor(true);
        ApplyVisuals(0f);
    }

    private void Update()
    {
        if (!Application.isPlaying && !animateInEditMode)
        {
            return;
        }

        ApplyVisuals(GetCurrentTime());
    }

    private void RefreshBeams()
    {
        if (beamRenderers == null || beamRenderers.Length == 0)
        {
            beamRenderers = System.Array.FindAll(
                GetComponentsInChildren<MeshRenderer>(true),
                IsBeamRenderer);
        }

        for (int i = 0; i < beamRenderers.Length; i++)
        {
            if (beamRenderers[i] == null)
            {
                continue;
            }
        }
    }

    private bool IsBeamRenderer(MeshRenderer renderer)
    {
        if (renderer == null)
        {
            return false;
        }

        if (renderer.name.IndexOf("Beam", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        Material material = renderer.sharedMaterial;
        return material != null && material.shader != null && material.shader.name == BeamShaderName;
    }

    private void ApplyVisuals(float time)
    {
        if (beamRenderers == null || beamRenderers.Length == 0 || palette == null || palette.Length == 0)
        {
            return;
        }

        if (propertyBlock == null)
        {
            propertyBlock = new MaterialPropertyBlock();
        }

        if (time >= nextColorTime)
        {
            PickNextColor(false);
            nextColorTime = time + colorSwitchInterval;
        }

        float deltaTime = Application.isPlaying ? Time.deltaTime : 1f / 60f;
        currentColor = Color.Lerp(currentColor, targetColor, 1f - Mathf.Exp(-colorBlendSpeed * deltaTime));

        float noise = Mathf.PerlinNoise(randomSeed, time * flickerSpeed);
        float hardCut = noise < blackoutChance ? blackoutCutoff : 1f;
        float shimmer = 1f + (noise - 0.5f) * flickerAmount;
        float intensity = Mathf.Max(0f, baseIntensity * shimmer * hardCut);

        for (int i = 0; i < beamRenderers.Length; i++)
        {
            MeshRenderer beamRenderer = beamRenderers[i];
            if (beamRenderer == null)
            {
                continue;
            }

            Color beamColor = Color.Lerp(currentColor, palette[(colorIndex + i) % palette.Length], 0.35f);
            beamColor.a = Mathf.Clamp01(currentColor.a * Mathf.Lerp(0.75f, 1.2f, noise));

            beamRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorId, beamColor);
            propertyBlock.SetFloat(IntensityId, intensity);
            beamRenderer.SetPropertyBlock(propertyBlock);
        }
    }

    private void PickNextColor(bool instant)
    {
        if (palette == null || palette.Length == 0)
        {
            targetColor = Color.white;
            currentColor = Color.white;
            return;
        }

        colorIndex = (colorIndex + 1) % palette.Length;
        targetColor = palette[colorIndex];

        if (instant)
        {
            currentColor = targetColor;
        }
    }

    private float GetCurrentTime()
    {
        if (Application.isPlaying)
        {
            return Time.time;
        }

#if UNITY_EDITOR
        return (float)UnityEditor.EditorApplication.timeSinceStartup;
#else
        return 0f;
#endif
    }

#if UNITY_EDITOR
    private void QueueEditorRefresh()
    {
        if (editorRefreshQueued)
        {
            return;
        }

        editorRefreshQueued = true;
        UnityEditor.EditorApplication.delayCall += DelayedEditorRefresh;
    }

    private void DelayedEditorRefresh()
    {
        editorRefreshQueued = false;

        if (this == null || !isActiveAndEnabled)
        {
            return;
        }

        if (propertyBlock == null)
        {
            propertyBlock = new MaterialPropertyBlock();
        }

        RefreshBeams();
        PickNextColor(true);
        ApplyVisuals(GetCurrentTime());
    }
#endif
}
