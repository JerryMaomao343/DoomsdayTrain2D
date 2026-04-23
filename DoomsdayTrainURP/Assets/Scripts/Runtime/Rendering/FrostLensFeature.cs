using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class FrostLensFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class FrostSettings
    {
        public Texture2D frostNormal;
        [Range(0f, 1f)] public float intensity = 0f;
        [Range(0f, 0.15f)] public float distortionStrength = 0.04f;
        public Vector2 tiling = new Vector2(2.2f, 2.2f);
        public Vector4 scrollSpeed = new Vector4(0.004f, 0.003f, -0.003f, 0.005f);
        public Color tintColor = new Color(0.78f, 0.88f, 1f, 0.28f);
        [Range(0f, 1f)] public float edgeVignette = 0.7f;
        [Range(0.001f, 1f)] public float edgeSoftness = 0.45f;
        [Range(0f, 1f)] public float colorCoverage = 0.7f;
        [Range(0.001f, 1f)] public float colorSoftness = 0.45f;
        [Range(0f, 1f)] public float centerClarity = 0.3f;
        [Range(0.5f, 1.5f)] public float brightness = 0.95f;
        [Range(0f, 1f)] public float highlight = 0.4f;
    }

    public FrostSettings settings = new FrostSettings();

    private FrostLensPass pass;
    private Material material;

    private static float runtimeIntensity;
    public static void SetRuntimeIntensity(float value) { runtimeIntensity = Mathf.Clamp01(value); }
    public static float GetRuntimeIntensity() { return runtimeIntensity; }
    public static void ResetStaticState() { runtimeIntensity = 0f; }

    public override void Create()
    {
        Shader shader = Shader.Find("Hidden/DoomsdayTrain/FrostLens");
        if (shader == null)
        {
            Debug.LogWarning("FrostLensFeature: shader not found.");
            return;
        }

        material = CoreUtils.CreateEngineMaterial(shader);
        pass = new FrostLensPass(material);
        pass.renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (material == null || pass == null)
            return;

        if (renderingData.cameraData.cameraType == CameraType.Preview ||
            renderingData.cameraData.cameraType == CameraType.Reflection)
            return;

        float effective = Mathf.Max(settings.intensity, runtimeIntensity);
        if (effective <= 0.0001f)
            return;

        pass.SetSettings(settings, effective);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Dispose();
        CoreUtils.Destroy(material);
    }

    private class FrostLensPass : ScriptableRenderPass
    {
        private static readonly int BlitTextureId = Shader.PropertyToID("_BlitTexture");
        private static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
        private static readonly int FrostNormalId = Shader.PropertyToID("_FrostNormal");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int DistortionId = Shader.PropertyToID("_DistortionStrength");
        private static readonly int TilingId = Shader.PropertyToID("_Tiling");
        private static readonly int ScrollSpeedId = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
        private static readonly int EdgeVignetteId = Shader.PropertyToID("_EdgeVignette");
        private static readonly int EdgeSoftnessId = Shader.PropertyToID("_EdgeSoftness");
        private static readonly int ColorCoverageId = Shader.PropertyToID("_ColorCoverage");
        private static readonly int ColorSoftnessId = Shader.PropertyToID("_ColorSoftness");
        private static readonly int CenterClarityId = Shader.PropertyToID("_CenterClarity");
        private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
        private static readonly int HighlightId = Shader.PropertyToID("_Highlight");

        private static readonly MaterialPropertyBlock SharedPropertyBlock = new MaterialPropertyBlock();

        private readonly Material material;
        private RTHandle copiedColor;
        private FrostSettings settings;
        private float effectiveIntensity;

        public FrostLensPass(Material material)
        {
            this.material = material;
            profilingSampler = new ProfilingSampler("FrostLens");
        }

        public void SetSettings(FrostSettings settings, float intensity)
        {
            this.settings = settings;
            this.effectiveIntensity = intensity;
        }

        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            ResetTarget();
            var descriptor = renderingData.cameraData.cameraTargetDescriptor;
            descriptor.msaaSamples = 1;
            descriptor.depthBufferBits = (int)DepthBits.None;
            RenderingUtils.ReAllocateIfNeeded(ref copiedColor, descriptor, name: "_FrostLensCopy");
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (material == null || settings == null)
                return;

            CommandBuffer cmd = CommandBufferPool.Get("FrostLens");

            using (new ProfilingScope(cmd, profilingSampler))
            {
                var cameraColorTarget = renderingData.cameraData.renderer.cameraColorTargetHandle;

                CoreUtils.SetRenderTarget(cmd, copiedColor);
                Blitter.BlitTexture(cmd, cameraColorTarget, new Vector4(1f, 1f, 0f, 0f), 0f, false);

                CoreUtils.SetRenderTarget(cmd, cameraColorTarget);

                SharedPropertyBlock.Clear();
                SharedPropertyBlock.SetTexture(BlitTextureId, copiedColor);
                SharedPropertyBlock.SetVector(BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                if (settings.frostNormal != null)
                    SharedPropertyBlock.SetTexture(FrostNormalId, settings.frostNormal);
                SharedPropertyBlock.SetFloat(IntensityId, effectiveIntensity);
                SharedPropertyBlock.SetFloat(DistortionId, settings.distortionStrength);
                SharedPropertyBlock.SetVector(TilingId, new Vector4(settings.tiling.x, settings.tiling.y, 0f, 0f));
                SharedPropertyBlock.SetVector(ScrollSpeedId, settings.scrollSpeed);
                SharedPropertyBlock.SetColor(TintColorId, settings.tintColor);
                SharedPropertyBlock.SetFloat(EdgeVignetteId, settings.edgeVignette);
                SharedPropertyBlock.SetFloat(EdgeSoftnessId, settings.edgeSoftness);
                SharedPropertyBlock.SetFloat(ColorCoverageId, settings.colorCoverage);
                SharedPropertyBlock.SetFloat(ColorSoftnessId, settings.colorSoftness);
                SharedPropertyBlock.SetFloat(CenterClarityId, settings.centerClarity);
                SharedPropertyBlock.SetFloat(BrightnessId, settings.brightness);
                SharedPropertyBlock.SetFloat(HighlightId, settings.highlight);

                cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1, SharedPropertyBlock);
            }

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public void Dispose()
        {
            copiedColor?.Release();
        }
    }
}
