using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class TVFlickerVolumetricLight : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    [Header("Target")]
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private Transform billboardTarget;

    [Header("Look")]
    [SerializeField, ColorUsage(true, true)] private Color lightColor = new Color(0.35f, 0.85f, 1f, 0.28f);
    [SerializeField, Min(0f)] private float intensity = 1f;
    [SerializeField] private bool faceCameraInPlayMode = true;
    [SerializeField] private bool faceCameraInEditMode = true;
    [SerializeField] private bool lockRoll = true;

    [Header("Scale")]
    [SerializeField] private Vector2 planeSize = new Vector2(1.4f, 3.6f);

    private MaterialPropertyBlock propertyBlock;
    private Transform cachedTransform;
    private Transform targetTransform;

    public Color LightColor
    {
        get => lightColor;
        set
        {
            lightColor = value;
            ApplyVisuals();
        }
    }

    public float Intensity
    {
        get => intensity;
        set
        {
            intensity = Mathf.Max(0f, value);
            ApplyVisuals();
        }
    }

    private void Reset()
    {
        cachedTransform = transform;
        AutoAssignRenderer();
        ApplyScale();
        ApplyVisuals();
    }

    private void Awake()
    {
        cachedTransform = transform;
        EnsurePropertyBlock();
        AutoAssignRenderer();
        ApplyScale();
        ApplyVisuals();
    }

    private void OnEnable()
    {
        cachedTransform = transform;
        EnsurePropertyBlock();
        AutoAssignRenderer();
        ApplyScale();
        ApplyVisuals();
        UpdateBillboard();
    }

    private void OnValidate()
    {
        intensity = Mathf.Max(0f, intensity);
        planeSize.x = Mathf.Max(0.01f, planeSize.x);
        planeSize.y = Mathf.Max(0.01f, planeSize.y);

        cachedTransform = transform;
        EnsurePropertyBlock();
        AutoAssignRenderer();
        ApplyScale();
        ApplyVisuals();
        UpdateBillboard();
    }

    private void LateUpdate()
    {
        UpdateBillboard();
    }

    private void AutoAssignRenderer()
    {
        if (targetRenderer == null)
        {
            targetRenderer = GetComponentInChildren<Renderer>(true);
        }

        targetTransform = targetRenderer != null ? targetRenderer.transform : null;
    }

    private void EnsurePropertyBlock()
    {
        if (propertyBlock == null)
        {
            propertyBlock = new MaterialPropertyBlock();
        }
    }

    private void ApplyScale()
    {
        if (targetTransform == null)
        {
            return;
        }

        Vector3 localScale = targetTransform.localScale;
        localScale.x = planeSize.x;
        localScale.y = planeSize.y;
        localScale.z = 1f;
        targetTransform.localScale = localScale;
    }

    private void ApplyVisuals()
    {
        if (targetRenderer == null)
        {
            return;
        }

        EnsurePropertyBlock();

        targetRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorId, lightColor);
        propertyBlock.SetFloat(IntensityId, intensity);
        targetRenderer.SetPropertyBlock(propertyBlock);
    }

    private void UpdateBillboard()
    {
        bool shouldFaceCamera = Application.isPlaying ? faceCameraInPlayMode : faceCameraInEditMode;
        if (!shouldFaceCamera)
        {
            return;
        }

        if (cachedTransform == null)
        {
            cachedTransform = transform;
        }

        Transform target = ResolveBillboardTarget();
        if (target == null)
        {
            return;
        }

        Vector3 toCamera = cachedTransform.position - target.position;
        if (toCamera.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Quaternion rotation = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
        if (lockRoll)
        {
            Vector3 euler = rotation.eulerAngles;
            euler.z = 0f;
            rotation = Quaternion.Euler(euler);
        }

        cachedTransform.rotation = rotation;
    }

    private Transform ResolveBillboardTarget()
    {
        if (billboardTarget != null)
        {
            return billboardTarget;
        }

        Camera camera = Camera.main;
        if (camera != null)
        {
            return camera.transform;
        }

        if (Camera.current != null)
        {
            return Camera.current.transform;
        }

        return null;
    }
}
