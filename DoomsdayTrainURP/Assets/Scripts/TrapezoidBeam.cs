using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(MeshRenderer))]
public class TrapezoidBeam : MonoBehaviour
{
    public enum BillboardAxis { None, Y, X, Z }

    [Header("Billboard")]
    [SerializeField] private BillboardAxis billboardAxis = BillboardAxis.Y;
    [SerializeField] private bool useMainCamera = true;
    [SerializeField] private Transform targetCamera;
    [Tooltip("用此 Transform 的位置代替自身位置去算朝向(同一锚点下的多个 beam 会朝同一方向,不会发散)。留空则用 parent。")]
    [SerializeField] private Transform billboardAnchor;
    [Tooltip("勾选后用 billboardAnchor(或 parent)位置做 billboard,使同组 beam 平行。")]
    [SerializeField] private bool useAnchorPosition = false;

    [Header("Color")]
    [ColorUsage(true, true)]
    [SerializeField] private Color baseColor = new Color(1f, 0.86f, 0.62f, 1f);
    [SerializeField, Range(0f, 16f)] private float intensity = 1.5f;
    [SerializeField, Range(0f, 16f)] private float emissionStrength = 1f;
    [SerializeField, Range(0f, 4f)] private float alphaScale = 1f;

    [Header("Trapezoid Shape")]
    [SerializeField, Range(0f, 4f)] private float topScale = 1f;
    [SerializeField, Range(0f, 4f)] private float bottomScale = 1f;
    [SerializeField, Range(0.001f, 1f)] private float edgeSoftness = 0.35f;
    [SerializeField, Range(0.001f, 1f)] private float lengthSoftness = 0.25f;

    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock mpb;

    static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int IdIntensity = Shader.PropertyToID("_Intensity");
    static readonly int IdEmission = Shader.PropertyToID("_EmissionStrength");
    static readonly int IdAlphaScale = Shader.PropertyToID("_AlphaScale");
    static readonly int IdTopScale = Shader.PropertyToID("_TopScale");
    static readonly int IdBottomScale = Shader.PropertyToID("_BottomScale");
    static readonly int IdEdgeSoft = Shader.PropertyToID("_EdgeSoftness");
    static readonly int IdLengthSoft = Shader.PropertyToID("_LengthSoftness");

    public Color BaseColor { get => baseColor; set { baseColor = value; ApplyProperties(); } }
    public float Intensity { get => intensity; set { intensity = value; ApplyProperties(); } }
    public float EmissionStrength { get => emissionStrength; set { emissionStrength = value; ApplyProperties(); } }
    public float TopScale { get => topScale; set { topScale = value; ApplyProperties(); } }
    public float BottomScale { get => bottomScale; set { bottomScale = value; ApplyProperties(); } }
    public float EdgeSoftness { get => edgeSoftness; set { edgeSoftness = value; ApplyProperties(); } }
    public float LengthSoftness { get => lengthSoftness; set { lengthSoftness = value; ApplyProperties(); } }

    void OnEnable()
    {
        EnsureRefs();
        ApplyProperties();
    }

    void OnValidate()
    {
        EnsureRefs();
        ApplyProperties();
    }

    void EnsureRefs()
    {
        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
        if (mpb == null) mpb = new MaterialPropertyBlock();
    }

    void LateUpdate()
    {
        UpdateBillboard();
    }

    void UpdateBillboard()
    {
        if (billboardAxis == BillboardAxis.None) return;

        Transform cam = targetCamera;
        if (cam == null && useMainCamera && Camera.main != null) cam = Camera.main.transform;
        if (cam == null) return;

        Transform parent = transform.parent;
        Vector3 axis;
        switch (billboardAxis)
        {
            case BillboardAxis.Y: axis = parent != null ? parent.up : Vector3.up; break;
            case BillboardAxis.X: axis = parent != null ? parent.right : Vector3.right; break;
            case BillboardAxis.Z: axis = parent != null ? parent.forward : Vector3.forward; break;
            default: return;
        }
        axis.Normalize();
        if (axis.sqrMagnitude < 1e-6f) return;

        Vector3 selfPos = transform.position;
        if (useAnchorPosition)
        {
            Transform anchor = billboardAnchor != null ? billboardAnchor : parent;
            if (anchor != null) selfPos = anchor.position;
        }
        Vector3 toCamera = cam.position - selfPos;
        Vector3 projected = Vector3.ProjectOnPlane(toCamera, axis);
        if (projected.sqrMagnitude < 1e-6f) return;
        projected.Normalize();

        Quaternion worldRot = Quaternion.LookRotation(-projected, axis);
        if (parent != null)
            transform.localRotation = Quaternion.Inverse(parent.rotation) * worldRot;
        else
            transform.rotation = worldRot;
    }

    public void ApplyProperties()
    {
        if (meshRenderer == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();

        meshRenderer.GetPropertyBlock(mpb);
        mpb.SetColor(IdBaseColor, baseColor);
        mpb.SetFloat(IdIntensity, intensity);
        mpb.SetFloat(IdEmission, emissionStrength);
        mpb.SetFloat(IdAlphaScale, alphaScale);
        mpb.SetFloat(IdTopScale, topScale);
        mpb.SetFloat(IdBottomScale, bottomScale);
        mpb.SetFloat(IdEdgeSoft, edgeSoftness);
        mpb.SetFloat(IdLengthSoft, lengthSoftness);
        meshRenderer.SetPropertyBlock(mpb);
    }
}
