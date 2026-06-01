using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    /// <summary>
    /// Feeds HDR pixels to URP Bloom for a single UGUI Graphic through
    /// IMaterialModifier, without overwriting the Graphic's serialized material.
    /// Optional source-color override happens inside the shader path, so the
    /// Graphic/Image component itself stays untouched.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Graphic))]
    [ExecuteAlways]
    public sealed class UIBloom2D : MonoBehaviour, IMaterialModifier
    {
        [SerializeField, ColorUsage(true, true)] private Color hdrColor = Color.white;
        [SerializeField, Min(0f)] private float intensity = 2f;
        [Tooltip("When off, the shader passes the sprite through with neutral bloom settings.")]
        [SerializeField] private bool emit = true;
        [Tooltip("Seconds to fade between emit on and off. 0 = snap.")]
        [SerializeField, Min(0f)] private float fadeDuration = 0.2f;
        [Tooltip("Optional: while emitting, override the visible source color used by the shader.")]
        [SerializeField] private bool overrideGraphicColorOnEmit;
        [SerializeField] private Color emitGraphicColor = Color.white;

        [Tooltip("Auto-filled with DoomsdayTrain2D/UI Bloom Image. Serialized so the shader ships in builds.")]
        [SerializeField] private Shader bloomShader;

        private const string ShaderName = "DoomsdayTrain2D/UI Bloom Image";
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int GraphicColorId = Shader.PropertyToID("_GraphicColor");
        private static readonly int GraphicOverrideWeightId = Shader.PropertyToID("_GraphicOverrideWeight");
        private static readonly int StencilId = Shader.PropertyToID("_Stencil");
        private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
        private static readonly int StencilOpId = Shader.PropertyToID("_StencilOp");
        private static readonly int StencilReadId = Shader.PropertyToID("_StencilReadMask");
        private static readonly int StencilWriteId = Shader.PropertyToID("_StencilWriteMask");
        private static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");

        private Graphic graphic;
        private Material runtimeMat;
        private float emitWeight;

        public Color HdrColor { get => hdrColor; set { hdrColor = value; SetDirty(); } }
        public float Intensity { get => intensity; set { intensity = Mathf.Max(0f, value); SetDirty(); } }
        public bool OverrideGraphicColorOnEmit { get => overrideGraphicColorOnEmit; set { overrideGraphicColorOnEmit = value; SetDirty(); } }
        public Color EmitGraphicColor { get => emitGraphicColor; set { emitGraphicColor = value; SetDirty(); } }
        public float FadeDuration { get => fadeDuration; set { fadeDuration = Mathf.Max(0f, value); SetDirty(); } }
        public bool Emit
        {
            get => emit;
            set
            {
                if (emit == value)
                {
                    return;
                }

                emit = value;
                if (fadeDuration <= 0f)
                {
                    emitWeight = emit ? 1f : 0f;
                }

                SetDirty();
            }
        }

        public void SetEmit(bool on) => Emit = on;

        public Material GetModifiedMaterial(Material baseMaterial)
        {
            if (!isActiveAndEnabled)
            {
                return baseMaterial;
            }

            Shader shader = bloomShader != null ? bloomShader : Shader.Find(ShaderName);
            if (shader == null)
            {
                return baseMaterial;
            }

            if (runtimeMat == null)
            {
                runtimeMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            else if (runtimeMat.shader != shader)
            {
                runtimeMat.shader = shader;
            }

            Color tint = Color.Lerp(Color.white, hdrColor, emitWeight);
            float lerpedIntensity = Mathf.Lerp(1f, intensity, emitWeight);
            runtimeMat.SetColor(ColorId, tint);
            runtimeMat.SetFloat(IntensityId, lerpedIntensity);
            runtimeMat.SetColor(GraphicColorId, emitGraphicColor);
            runtimeMat.SetFloat(GraphicOverrideWeightId, overrideGraphicColorOnEmit ? emitWeight : 0f);
            CopyStencilFrom(baseMaterial, runtimeMat);
            return runtimeMat;
        }

        private void OnEnable()
        {
            graphic = GetComponent<Graphic>();
#if UNITY_EDITOR
            CleanupResidualMaterial();
#endif
            emitWeight = emit ? 1f : 0f;
            SetDirty();
        }

        private void OnDisable()
        {
            DestroyRuntime();
            if (graphic != null)
            {
                graphic.SetMaterialDirty();
            }
        }

        private void Update()
        {
            float target = emit ? 1f : 0f;
            if (Mathf.Approximately(emitWeight, target))
            {
                return;
            }

            if (fadeDuration <= 0f)
            {
                emitWeight = target;
            }
            else
            {
                float step = Time.unscaledDeltaTime / fadeDuration;
                emitWeight = Mathf.MoveTowards(emitWeight, target, step);
            }

            SetDirty();
        }

        private void OnDidApplyAnimationProperties() => SetDirty();

#if UNITY_EDITOR
        private void Reset()
        {
            bloomShader = Shader.Find(ShaderName);
        }

        private void OnValidate()
        {
            if (bloomShader == null)
            {
                bloomShader = Shader.Find(ShaderName);
            }

            UnityEditor.EditorApplication.delayCall += DelayedDirty;
        }

        private void DelayedDirty()
        {
            if (this == null)
            {
                return;
            }

            if (graphic == null)
            {
                graphic = GetComponent<Graphic>();
            }

            if (graphic != null)
            {
                graphic.SetMaterialDirty();
            }
        }

        // Older iterations could leave a temporary material assigned on the Graphic.
        // Clear any non-asset material reference so prefab apply and serialization stay stable.
        private void CleanupResidualMaterial()
        {
            if (graphic == null)
            {
                return;
            }

            using (var so = new UnityEditor.SerializedObject(graphic))
            {
                var prop = so.FindProperty("m_Material");
                if (prop == null)
                {
                    return;
                }

                Material material = prop.objectReferenceValue as Material;
                if (material == null)
                {
                    return;
                }

                bool isAsset = UnityEditor.AssetDatabase.Contains(material);
                bool isOrphan = !isAsset || (material.hideFlags & HideFlags.DontSave) != 0;
                if (!isOrphan)
                {
                    return;
                }

                prop.objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
#endif

        private void SetDirty()
        {
            if (graphic == null)
            {
                graphic = GetComponent<Graphic>();
            }

            if (graphic != null)
            {
                graphic.SetMaterialDirty();
            }
        }

        private void DestroyRuntime()
        {
            if (runtimeMat == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(runtimeMat);
            }
            else
            {
                DestroyImmediate(runtimeMat);
            }

            runtimeMat = null;
        }

        private static void CopyStencilFrom(Material src, Material dst)
        {
            if (src == null)
            {
                return;
            }

            if (src.HasProperty(StencilId)) dst.SetFloat(StencilId, src.GetFloat(StencilId));
            if (src.HasProperty(StencilCompId)) dst.SetFloat(StencilCompId, src.GetFloat(StencilCompId));
            if (src.HasProperty(StencilOpId)) dst.SetFloat(StencilOpId, src.GetFloat(StencilOpId));
            if (src.HasProperty(StencilReadId)) dst.SetFloat(StencilReadId, src.GetFloat(StencilReadId));
            if (src.HasProperty(StencilWriteId)) dst.SetFloat(StencilWriteId, src.GetFloat(StencilWriteId));
            if (src.HasProperty(ColorMaskId)) dst.SetFloat(ColorMaskId, src.GetFloat(ColorMaskId));
        }
    }
}
