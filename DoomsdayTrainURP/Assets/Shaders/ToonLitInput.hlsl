#ifndef TOON_LIT_INPUT_INCLUDED
#define TOON_LIT_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

// SRP Batcher compatible CBUFFER — all passes must share the same layout
CBUFFER_START(UnityPerMaterial)
    // Standard properties (needed by ShadowCaster/DepthOnly/DepthNormals/Meta passes)
    float4 _BaseMap_ST;
    float4 _DetailAlbedoMap_ST;
    half4  _BaseColor;
    half4  _SpecColor;
    half4  _EmissionColor;
    half   _Cutoff;
    half   _Smoothness;
    half   _Metallic;
    half   _BumpScale;
    half   _Parallax;
    half   _OcclusionStrength;
    half   _ClearCoatMask;
    half   _ClearCoatSmoothness;
    half   _DetailAlbedoMapScale;
    half   _DetailNormalMapScale;
    half   _Surface;

    // Toon shading properties
    half4  _ShadowColor;
    half   _ShadowSmoothness;
    half   _ShadowThreshold;

    // Rim light properties
    half4  _RimColor;
    half   _RimPower;
    half   _RimThreshold;

    // Toon specular properties
    half   _SpecSize;
    half   _SpecSmoothness;
CBUFFER_END

// Textures (outside CBUFFER)
TEXTURE2D(_OcclusionMap);       SAMPLER(sampler_OcclusionMap);
TEXTURE2D(_MetallicGlossMap);   SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_SpecGlossMap);       SAMPLER(sampler_SpecGlossMap);
TEXTURE2D(_DetailMask);         SAMPLER(sampler_DetailMask);
TEXTURE2D(_DetailAlbedoMap);    SAMPLER(sampler_DetailAlbedoMap);
TEXTURE2D(_DetailNormalMap);    SAMPLER(sampler_DetailNormalMap);
TEXTURE2D(_ParallaxMap);        SAMPLER(sampler_ParallaxMap);
TEXTURE2D(_ClearCoatMap);       SAMPLER(sampler_ClearCoatMap);

// Required by ShadowCaster/DepthOnly passes that include SurfaceInput.hlsl
// They call SampleAlbedoAlpha and Alpha which reference _BaseMap, sampler_BaseMap
// These are already declared in SurfaceInput.hlsl

// Simplified surface data initialization for Meta pass compatibility
inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData outSurfaceData)
{
    half4 albedoAlpha = SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
    outSurfaceData.alpha = Alpha(albedoAlpha.a, _BaseColor, _Cutoff);

    outSurfaceData.albedo = albedoAlpha.rgb * _BaseColor.rgb;
    outSurfaceData.albedo = AlphaModulate(outSurfaceData.albedo, outSurfaceData.alpha);

    outSurfaceData.metallic = _Metallic;
    outSurfaceData.specular = half3(0.0, 0.0, 0.0);
    outSurfaceData.smoothness = _Smoothness;
    outSurfaceData.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
    outSurfaceData.occlusion = half(1.0);
    outSurfaceData.emission = SampleEmission(uv, _EmissionColor.rgb, TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap));
    outSurfaceData.clearCoatMask = half(0.0);
    outSurfaceData.clearCoatSmoothness = half(0.0);
}

#endif // TOON_LIT_INPUT_INCLUDED
