Shader "Hidden/ScreenSpaceOutline"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100
        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "ScreenSpaceOutline"

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4  _OutlineColor;
            float  _OutlineWidth;
            float  _DepthThreshold;
            float  _NormalThreshold;
            float4 _CameraDepthTexture_TexelSize;

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 texelSize = _CameraDepthTexture_TexelSize.xy * _OutlineWidth;

                // Roberts Cross sampling offsets
                float2 uv0 = uv;                                      // top-left
                float2 uv1 = uv + float2(texelSize.x, texelSize.y);   // bottom-right
                float2 uv2 = uv + float2(texelSize.x, 0);             // top-right
                float2 uv3 = uv + float2(0, texelSize.y);             // bottom-left

                // ---- Depth Edge Detection ----
                float d0 = LinearEyeDepth(SampleSceneDepth(uv0), _ZBufferParams);
                float d1 = LinearEyeDepth(SampleSceneDepth(uv1), _ZBufferParams);
                float d2 = LinearEyeDepth(SampleSceneDepth(uv2), _ZBufferParams);
                float d3 = LinearEyeDepth(SampleSceneDepth(uv3), _ZBufferParams);

                // Roberts Cross difference (scale by inverse of depth for distance independence)
                float depthEdge = abs(d0 - d1) + abs(d2 - d3);
                // Normalize by average depth so distant edges are still detected
                float avgDepth = max((d0 + d1 + d2 + d3) * 0.25, 0.001);
                depthEdge = depthEdge / avgDepth;
                depthEdge = step(_DepthThreshold, depthEdge);

                // ---- Normal Edge Detection ----
                float3 n0 = SampleSceneNormals(uv0);
                float3 n1 = SampleSceneNormals(uv1);
                float3 n2 = SampleSceneNormals(uv2);
                float3 n3 = SampleSceneNormals(uv3);

                float normalEdge = length(n0 - n1) + length(n2 - n3);
                normalEdge = step(_NormalThreshold, normalEdge);

                // ---- Combine ----
                float edge = saturate(depthEdge + normalEdge);

                // Sample scene color
                half4 sceneColor = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, uv);

                // Blend outline
                half3 result = lerp(sceneColor.rgb, _OutlineColor.rgb, edge * _OutlineColor.a);

                return half4(result, sceneColor.a);
            }
            ENDHLSL
        }
    }
}
