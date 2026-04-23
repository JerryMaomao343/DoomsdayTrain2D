using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Graphic))]
[AddComponentMenu("UI/Effects/UI Sprite Outline")]
public sealed class UISpriteOutline : MonoBehaviour, IMaterialModifier
{
    private const string ShaderName = "DoomsdayTrain/UI/Sprite Pure Outline";
    private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
    private static readonly int OutlineThicknessId = Shader.PropertyToID("_OutlineThickness");
    private static readonly int AlphaThresholdId = Shader.PropertyToID("_AlphaThreshold");

    [SerializeField] private Color outlineColor = Color.black;
    [SerializeField, Min(0f)] private float thickness = 2f;
    [SerializeField, Range(0.001f, 1f)] private float alphaThreshold = 0.05f;

    private Graphic graphic;
    private Material runtimeMaterial;

    public Color OutlineColor
    {
        get => outlineColor;
        set
        {
            outlineColor = value;
            SetMaterialDirty();
        }
    }

    public float Thickness
    {
        get => thickness;
        set
        {
            thickness = Mathf.Max(0f, value);
            SetMaterialDirty();
        }
    }

    private void OnEnable()
    {
        graphic = GetComponent<Graphic>();
        SetMaterialDirty();
    }

    private void OnValidate()
    {
        thickness = Mathf.Max(0f, thickness);
        alphaThreshold = Mathf.Clamp(alphaThreshold, 0.001f, 1f);
        SetMaterialDirty();
    }

    private void OnDisable()
    {
        SetMaterialDirty();
    }

    private void OnDestroy()
    {
        if (runtimeMaterial != null)
            DestroyImmediate(runtimeMaterial);
    }

    public Material GetModifiedMaterial(Material baseMaterial)
    {
        if (!isActiveAndEnabled || thickness <= 0f)
            return baseMaterial;

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
            return baseMaterial;

        if (runtimeMaterial == null || runtimeMaterial.shader != shader)
            runtimeMaterial = new Material(shader) { name = "Runtime UISpriteOutline Material" };

        runtimeMaterial.CopyPropertiesFromMaterial(baseMaterial);
        runtimeMaterial.SetColor(OutlineColorId, outlineColor);
        runtimeMaterial.SetFloat(OutlineThicknessId, thickness);
        runtimeMaterial.SetFloat(AlphaThresholdId, alphaThreshold);
        return runtimeMaterial;
    }

    private void SetMaterialDirty()
    {
        if (graphic == null)
            graphic = GetComponent<Graphic>();
        if (graphic != null)
            graphic.SetMaterialDirty();
    }
}
