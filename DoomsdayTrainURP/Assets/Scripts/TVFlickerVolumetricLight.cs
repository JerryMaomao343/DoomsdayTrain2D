using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class TVFlickerVolumetricLight : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private const string BeamShaderName = "DoomsdayTrain/FakeVolumetricLight";

    [Header("Beam Shape")]
    [SerializeField] private MeshRenderer[] beamRenderers;
    [SerializeField] private Mesh trapezoidMesh;
    [SerializeField, Range(0.02f, 1f)] private float nearWidth = 0.18f;
    [SerializeField, Range(0.2f, 3f)] private float farWidth = 1.35f;
    [SerializeField, Range(0.01f, 0.6f)] private float nearDepth = 0.04f;
    [SerializeField, Range(0.05f, 1.5f)] private float farDepth = 0.62f;
    [SerializeField, Range(8, 32)] private int radialSegments = 16;
    [SerializeField] private bool rebuildMeshOnValidate = true;

    [Header("Flicker")]
    [SerializeField] private float baseIntensity = 1.55f;
    [SerializeField] private float flickerAmount = 0.42f;
    [SerializeField] private float flickerSpeed = 15f;
    [SerializeField] private float pulseExpansion = 0.12f;
    [SerializeField] private float pulseSpeed = 2.2f;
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

    private readonly System.Collections.Generic.List<MeshFilter> beamFilters = new System.Collections.Generic.List<MeshFilter>();
    private readonly System.Collections.Generic.List<Vector3> baseScales = new System.Collections.Generic.List<Vector3>();
    private MaterialPropertyBlock propertyBlock;
    private Mesh generatedMesh;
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
        RebuildTrapezoidMesh();
        PickNextColor(true);
        ApplyVisuals(0f);
    }

    private void OnDisable()
    {
        if (generatedMesh == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(generatedMesh);
        }
        else
        {
            DestroyImmediate(generatedMesh);
        }

        generatedMesh = null;
    }

    private void OnValidate()
    {
        nearWidth = Mathf.Min(nearWidth, farWidth);
        nearDepth = Mathf.Min(nearDepth, farDepth);
        radialSegments = Mathf.Max(8, radialSegments);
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

        if (rebuildMeshOnValidate)
        {
            RebuildTrapezoidMesh();
        }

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

        beamFilters.Clear();
        baseScales.Clear();

        for (int i = 0; i < beamRenderers.Length; i++)
        {
            MeshRenderer beamRenderer = beamRenderers[i];
            if (beamRenderer == null)
            {
                continue;
            }

            MeshFilter meshFilter = beamRenderer.GetComponent<MeshFilter>();
            if (meshFilter == null)
            {
                continue;
            }

            beamFilters.Add(meshFilter);
            baseScales.Add(meshFilter.transform.localScale);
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

    private void RebuildTrapezoidMesh()
    {
        Mesh targetMesh = trapezoidMesh;

        if (targetMesh == null)
        {
            if (generatedMesh == null)
            {
                generatedMesh = new Mesh
                {
                    name = "Generated TV Trapezoid Beam",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            targetMesh = generatedMesh;
        }

        int segments = Mathf.Max(8, radialSegments);
        Vector3[] vertices = new Vector3[segments * 4];
        Vector2[] uvs = new Vector2[segments * 4];
        Vector3[] normals = new Vector3[segments * 4];
        int[] triangles = new int[segments * 6];

        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            float angle0 = (float)i / segments * Mathf.PI * 2f;
            float angle1 = (float)next / segments * Mathf.PI * 2f;
            float cos0 = Mathf.Cos(angle0);
            float sin0 = Mathf.Sin(angle0);
            float cos1 = Mathf.Cos(angle1);
            float sin1 = Mathf.Sin(angle1);

            int vertexIndex = i * 4;
            vertices[vertexIndex] = new Vector3(cos0 * nearWidth * 0.5f, -0.5f, sin0 * nearDepth * 0.5f);
            vertices[vertexIndex + 1] = new Vector3(cos1 * nearWidth * 0.5f, -0.5f, sin1 * nearDepth * 0.5f);
            vertices[vertexIndex + 2] = new Vector3(cos1 * farWidth * 0.5f, 0.5f, sin1 * farDepth * 0.5f);
            vertices[vertexIndex + 3] = new Vector3(cos0 * farWidth * 0.5f, 0.5f, sin0 * farDepth * 0.5f);

            float u0 = (float)i / segments;
            float u1 = (float)(i + 1) / segments;
            uvs[vertexIndex] = new Vector2(u0, 0f);
            uvs[vertexIndex + 1] = new Vector2(u1, 0f);
            uvs[vertexIndex + 2] = new Vector2(u1, 1f);
            uvs[vertexIndex + 3] = new Vector2(u0, 1f);

            normals[vertexIndex] = new Vector3(cos0, 0f, sin0).normalized;
            normals[vertexIndex + 1] = new Vector3(cos1, 0f, sin1).normalized;
            normals[vertexIndex + 2] = normals[vertexIndex + 1];
            normals[vertexIndex + 3] = normals[vertexIndex];

            int triangleIndex = i * 6;
            triangles[triangleIndex] = vertexIndex;
            triangles[triangleIndex + 1] = vertexIndex + 3;
            triangles[triangleIndex + 2] = vertexIndex + 1;
            triangles[triangleIndex + 3] = vertexIndex + 1;
            triangles[triangleIndex + 4] = vertexIndex + 3;
            triangles[triangleIndex + 5] = vertexIndex + 2;
        }

        targetMesh.Clear();
        targetMesh.vertices = vertices;
        targetMesh.uv = uvs;
        targetMesh.normals = normals;
        targetMesh.triangles = triangles;
        targetMesh.RecalculateBounds();

#if UNITY_EDITOR
        if (trapezoidMesh != null)
        {
            UnityEditor.EditorUtility.SetDirty(trapezoidMesh);
        }
#endif

        for (int i = 0; i < beamFilters.Count; i++)
        {
            beamFilters[i].sharedMesh = targetMesh;
        }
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
        float pulse = 1f + Mathf.Sin((time + randomSeed) * pulseSpeed) * pulseExpansion;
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

            if (i < baseScales.Count)
            {
                Vector3 scale = baseScales[i];
                scale.x *= pulse * (1f + i * 0.04f);
                scale.z *= pulse * (1f + i * 0.04f);
                beamRenderer.transform.localScale = scale;
            }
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

        if (rebuildMeshOnValidate)
        {
            RebuildTrapezoidMesh();
        }

        PickNextColor(true);
        ApplyVisuals(GetCurrentTime());
    }
#endif
}
