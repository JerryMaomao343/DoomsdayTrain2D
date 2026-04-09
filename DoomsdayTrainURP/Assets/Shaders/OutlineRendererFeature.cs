using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class OutlineRendererFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class OutlineSettings
    {
        public Color outlineColor = new Color(0.15f, 0.1f, 0.1f, 1f);

        [Range(0.1f, 5.0f)]
        public float outlineWidth = 1.0f;

        [Range(0.01f, 1.0f)]
        public float depthThreshold = 0.1f;

        [Range(0.01f, 2.0f)]
        public float normalThreshold = 0.4f;
    }

    public OutlineSettings settings = new OutlineSettings();

    private OutlineRenderPass m_OutlinePass;
    private Material m_Material;

    public override void Create()
    {
        var shader = Shader.Find("Hidden/ScreenSpaceOutline");
        if (shader == null)
        {
            Debug.LogWarning("OutlineRendererFeature: Cannot find Hidden/ScreenSpaceOutline shader.");
            return;
        }

        m_Material = CoreUtils.CreateEngineMaterial(shader);
        m_OutlinePass = new OutlineRenderPass(m_Material);
        m_OutlinePass.renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (m_Material == null || m_OutlinePass == null)
            return;

        if (renderingData.cameraData.cameraType == CameraType.Preview ||
            renderingData.cameraData.cameraType == CameraType.Reflection)
            return;

        m_OutlinePass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
        m_OutlinePass.SetSettings(settings);
        renderer.EnqueuePass(m_OutlinePass);
    }

    protected override void Dispose(bool disposing)
    {
        m_OutlinePass?.Dispose();
        CoreUtils.Destroy(m_Material);
    }

    class OutlineRenderPass : ScriptableRenderPass
    {
        private Material m_Material;
        private RTHandle m_CopiedColor;
        private OutlineSettings m_Settings;

        private static readonly int s_OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int s_OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        private static readonly int s_DepthThresholdId = Shader.PropertyToID("_DepthThreshold");
        private static readonly int s_NormalThresholdId = Shader.PropertyToID("_NormalThreshold");

        private static MaterialPropertyBlock s_PropertyBlock = new MaterialPropertyBlock();

        public OutlineRenderPass(Material material)
        {
            m_Material = material;
            profilingSampler = new ProfilingSampler("ScreenSpaceOutline");
        }

        public void SetSettings(OutlineSettings settings)
        {
            m_Settings = settings;
        }

        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            ResetTarget();
            var desc = renderingData.cameraData.cameraTargetDescriptor;
            desc.msaaSamples = 1;
            desc.depthBufferBits = (int)DepthBits.None;
            RenderingUtils.ReAllocateIfNeeded(ref m_CopiedColor, desc, name: "_OutlineColorCopy");
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (m_Material == null || m_Settings == null)
                return;

            var cmd = CommandBufferPool.Get("ScreenSpaceOutline");

            using (new ProfilingScope(cmd, profilingSampler))
            {
                var cameraColorTarget = renderingData.cameraData.renderer.cameraColorTargetHandle;

                // Copy current color to temp RT
                CoreUtils.SetRenderTarget(cmd, m_CopiedColor);
                Blitter.BlitTexture(cmd, cameraColorTarget, new Vector4(1, 1, 0, 0), 0.0f, false);

                // Set render target back to camera color
                CoreUtils.SetRenderTarget(cmd, cameraColorTarget);

                // Set shader properties
                s_PropertyBlock.Clear();
                s_PropertyBlock.SetTexture(Shader.PropertyToID("_BlitTexture"), m_CopiedColor);
                s_PropertyBlock.SetVector(Shader.PropertyToID("_BlitScaleBias"), new Vector4(1, 1, 0, 0));
                s_PropertyBlock.SetColor(s_OutlineColorId, m_Settings.outlineColor);
                s_PropertyBlock.SetFloat(s_OutlineWidthId, m_Settings.outlineWidth);
                s_PropertyBlock.SetFloat(s_DepthThresholdId, m_Settings.depthThreshold);
                s_PropertyBlock.SetFloat(s_NormalThresholdId, m_Settings.normalThreshold);

                // Draw fullscreen triangle
                cmd.DrawProcedural(Matrix4x4.identity, m_Material, 0, MeshTopology.Triangles, 3, 1, s_PropertyBlock);
            }

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public void Dispose()
        {
            m_CopiedColor?.Release();
        }
    }
}
