using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class ScreenRefractionCircleFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class CircleSettings
    {
        [Range(0f, 0.1f)] public float distortionStrength = 0.025f;
        [Range(1f, 100f)] public float pulseCount = 4f;
        [Range(0.2f, 4f)] public float spawnInterval = 1.1f;
        [Range(0.001f, 0.4f)] public float startRadius = 0.025f;
        [Range(0.02f, 1.2f)] public float endRadius = 0.26f;
        [Range(0.001f, 0.2f)] public float fadeSoftness = 0.025f;
        [Range(0.01f, 0.45f)] public float edgeBand = 0.18f;
        public Color maskColor = new Color(0.36f, 0.72f, 1f, 0.2f);
    }

    public CircleSettings settings = new CircleSettings();

    private ScreenRefractionCirclePass pass;
    private Material material;

    public override void Create()
    {
        Shader shader = Shader.Find("Hidden/DoomsdayTrain/ScreenRefractionCircle");
        if (shader == null)
        {
            Debug.LogWarning("ScreenRefractionCircleFeature: shader not found.");
            return;
        }

        material = CoreUtils.CreateEngineMaterial(shader);
        pass = new ScreenRefractionCirclePass(material);
        pass.renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (material == null || pass == null)
            return;

        if (renderingData.cameraData.cameraType == CameraType.Preview ||
            renderingData.cameraData.cameraType == CameraType.Reflection)
            return;

        pass.SetSettings(settings);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Dispose();
        CoreUtils.Destroy(material);
    }

    private class ScreenRefractionCirclePass : ScriptableRenderPass
    {
        private static readonly int BlitTextureId = Shader.PropertyToID("_BlitTexture");
        private static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
        private static readonly int DistortionStrengthId = Shader.PropertyToID("_DistortionStrength");
        private static readonly int PulseCountId = Shader.PropertyToID("_PulseCount");
        private static readonly int SpawnIntervalId = Shader.PropertyToID("_SpawnInterval");
        private static readonly int StartRadiusId = Shader.PropertyToID("_StartRadius");
        private static readonly int EndRadiusId = Shader.PropertyToID("_EndRadius");
        private static readonly int FadeSoftnessId = Shader.PropertyToID("_FadeSoftness");
        private static readonly int EdgeBandId = Shader.PropertyToID("_EdgeBand");
        private static readonly int MaskColorId = Shader.PropertyToID("_MaskColor");

        private static readonly MaterialPropertyBlock SharedPropertyBlock = new MaterialPropertyBlock();

        private readonly Material material;
        private RTHandle copiedColor;
        private CircleSettings settings;

        public ScreenRefractionCirclePass(Material material)
        {
            this.material = material;
            profilingSampler = new ProfilingSampler("ScreenRefractionCircle");
        }

        public void SetSettings(CircleSettings settings)
        {
            this.settings = settings;
        }

        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            ResetTarget();
            var descriptor = renderingData.cameraData.cameraTargetDescriptor;
            descriptor.msaaSamples = 1;
            descriptor.depthBufferBits = (int)DepthBits.None;
            RenderingUtils.ReAllocateIfNeeded(ref copiedColor, descriptor, name: "_ScreenRefractionCircleCopy");
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (material == null || settings == null)
                return;

            CommandBuffer cmd = CommandBufferPool.Get("ScreenRefractionCircle");

            using (new ProfilingScope(cmd, profilingSampler))
            {
                var cameraColorTarget = renderingData.cameraData.renderer.cameraColorTargetHandle;

                CoreUtils.SetRenderTarget(cmd, copiedColor);
                Blitter.BlitTexture(cmd, cameraColorTarget, new Vector4(1f, 1f, 0f, 0f), 0f, false);

                CoreUtils.SetRenderTarget(cmd, cameraColorTarget);

                SharedPropertyBlock.Clear();
                SharedPropertyBlock.SetTexture(BlitTextureId, copiedColor);
                SharedPropertyBlock.SetVector(BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                SharedPropertyBlock.SetFloat(DistortionStrengthId, settings.distortionStrength);
                SharedPropertyBlock.SetFloat(PulseCountId, settings.pulseCount);
                SharedPropertyBlock.SetFloat(SpawnIntervalId, settings.spawnInterval);
                SharedPropertyBlock.SetFloat(StartRadiusId, settings.startRadius);
                SharedPropertyBlock.SetFloat(EndRadiusId, settings.endRadius);
                SharedPropertyBlock.SetFloat(FadeSoftnessId, settings.fadeSoftness);
                SharedPropertyBlock.SetFloat(EdgeBandId, settings.edgeBand);
                SharedPropertyBlock.SetColor(MaskColorId, settings.maskColor);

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
