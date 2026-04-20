#ifndef TOON_LIT_SNOW_INPUT_INCLUDED
#define TOON_LIT_SNOW_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/ParallaxMapping.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"

#if defined(_DETAIL_MULX2) || defined(_DETAIL_SCALED)
    #define _DETAIL
#endif

CBUFFER_START(UnityPerMaterial)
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
    half   _WorkflowMode;

    half   _SnowCoverage;
    half   _SnowCoverageStart;
    half   _SnowCoverageEnd;
    half4  _SnowTint;
    half4  _SnowShadowColor;
    half   _SnowNoiseScale;
    half   _SnowBlendSoftness;
    half   _SnowTextureInfluence;
    half   _SnowSparkleAmount;
    half   _SnowSparkleDensity;
    half   _SnowSparkleSpeed;
    half   _SnowWindSpeed;
    half   _SnowWindStrength;
    half2  _SnowWindDir;
    half   _SnowSmoothnessBoost;
CBUFFER_END

TEXTURE2D(_OcclusionMap);       SAMPLER(sampler_OcclusionMap);
TEXTURE2D(_MetallicGlossMap);   SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_SpecGlossMap);       SAMPLER(sampler_SpecGlossMap);
TEXTURE2D(_DetailMask);         SAMPLER(sampler_DetailMask);
TEXTURE2D(_DetailAlbedoMap);    SAMPLER(sampler_DetailAlbedoMap);
TEXTURE2D(_DetailNormalMap);    SAMPLER(sampler_DetailNormalMap);
TEXTURE2D(_ParallaxMap);        SAMPLER(sampler_ParallaxMap);
TEXTURE2D(_ClearCoatMap);       SAMPLER(sampler_ClearCoatMap);

inline half4 SampleBaseAlbedo(float2 uv)
{
    return SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
}

inline half ComputeSnowMask(float2 uv)
{
    half coverageFromGradient = lerp(_SnowCoverageStart, _SnowCoverageEnd, saturate(uv.y));
    half coverage = saturate(max(_SnowCoverage, coverageFromGradient));
    half2 snowUv = uv * max(_SnowNoiseScale, 0.01h);
    half noise = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, snowUv).g;
    half threshold = lerp(1.1h, -0.1h, coverage);
    half softness = max(_SnowBlendSoftness, 0.01h);
    return smoothstep(threshold - softness, threshold + softness, noise);
}

inline half2 SnowHash22(half2 p)
{
    p = half2(dot(p, half2(127.1h, 311.7h)), dot(p, half2(269.5h, 183.3h)));
    return frac(sin(p) * 43758.5453h);
}

inline half SnowValueNoise(half2 p)
{
    half2 i = floor(p);
    half2 f = frac(p);
    half2 u = f * f * (3.0h - 2.0h * f);
    half a = SnowHash22(i).x;
    half b = SnowHash22(i + half2(1.0h, 0.0h)).x;
    half c = SnowHash22(i + half2(0.0h, 1.0h)).x;
    half d = SnowHash22(i + half2(1.0h, 1.0h)).x;
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Animated sparkle: per-cell hash drives phase + position offset, time fades each speck in/out.
inline half SnowSparkleField(half2 uv, half time, half density, half speed)
{
    half cellScale = max(density, 1.0h);
    half2 cellUv = uv * cellScale;
    half2 cell = floor(cellUv);
    half2 frac01 = frac(cellUv);

    half2 hash = SnowHash22(cell);
    half phase = hash.x * 6.2831853h + time * speed;
    half twinkle = saturate(sin(phase) * 0.5h + 0.5h);
    twinkle = pow(twinkle, 8.0h);

    // Tiny dot inside the cell at hashed offset
    half2 dotPos = hash;
    half d = distance(frac01, dotPos);
    half dot = smoothstep(0.06h, 0.0h, d);

    return dot * twinkle;
}

inline half3 ApplySnowToAlbedo(half3 baseColor, float2 uv, out half snowMask)
{
    snowMask = ComputeSnowMask(uv);

    half baseLuma = dot(baseColor, half3(0.299h, 0.587h, 0.114h));
    half3 snowBase = lerp(_SnowTint.rgb, saturate(_SnowTint.rgb * (0.82h + baseLuma * 0.35h)), saturate(_SnowTextureInfluence));

    // Low-frequency mottling: drift-like variation across the surface
    half2 mottleUv = uv * max(_SnowNoiseScale, 0.01h) * 0.5h;
    half mottle = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, mottleUv).r;
    half mottleShade = lerp(0.88h, 1.05h, mottle);
    snowBase *= mottleShade;

    // Shadow tint in crevices (where mottle is dark) for cool translucent depth
    snowBase = lerp(_SnowShadowColor.rgb, snowBase, saturate(mottle * 1.2h));

    // Wind drift: slow scrolling value-noise streak that lightens snow in passing bands.
    half2 windDir = normalize(half2(_SnowWindDir.x + 0.0001h, _SnowWindDir.y));
    half2 windUv = uv * max(_SnowNoiseScale, 0.01h) * 1.4h - windDir * (_Time.y * max(_SnowWindSpeed, 0.0h));
    half windNoise = SnowValueNoise(windUv);
    half windBand = smoothstep(0.55h, 0.85h, windNoise) * saturate(_SnowWindStrength);
    snowBase += windBand.xxx * 0.18h;

    // Animated sparkle: tiny twinkling ice crystals
    half2 sparkleUv = uv * max(_SnowNoiseScale, 0.01h);
    half sparkle = SnowSparkleField(sparkleUv, _Time.y, max(_SnowSparkleDensity, 1.0h), max(_SnowSparkleSpeed, 0.0h)) * _SnowSparkleAmount;
    snowBase += sparkle.xxx;

    return lerp(baseColor, snowBase, snowMask);
}

half4 SampleMetallicSpecGloss(float2 uv, half albedoAlpha)
{
    half4 specGloss;

#ifdef _METALLICSPECGLOSSMAP
    #ifdef _SPECULAR_SETUP
        specGloss = half4(SAMPLE_TEXTURE2D(_SpecGlossMap, sampler_SpecGlossMap, uv));
    #else
        specGloss = half4(SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv));
    #endif

    #ifdef _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
        specGloss.a = albedoAlpha * _Smoothness;
    #else
        specGloss.a *= _Smoothness;
    #endif
#else
    #if _SPECULAR_SETUP
        specGloss.rgb = _SpecColor.rgb;
    #else
        specGloss.rgb = _Metallic.rrr;
    #endif

    #ifdef _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
        specGloss.a = albedoAlpha * _Smoothness;
    #else
        specGloss.a = _Smoothness;
    #endif
#endif

    return specGloss;
}

half SampleOcclusion(float2 uv)
{
#ifdef _OCCLUSIONMAP
    half occ = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uv).g;
    return LerpWhiteTo(occ, _OcclusionStrength);
#else
    return half(1.0);
#endif
}

half2 SampleClearCoat(float2 uv)
{
    return half2(0.0, 1.0);
}

void ApplyPerPixelDisplacement(half3 viewDirTS, inout float2 uv)
{
#if defined(_PARALLAXMAP)
    uv += ParallaxMapping(TEXTURE2D_ARGS(_ParallaxMap, sampler_ParallaxMap), viewDirTS, _Parallax, uv);
#endif
}

half3 ScaleDetailAlbedo(half3 detailAlbedo, half scale)
{
    return half(2.0) * detailAlbedo * scale - scale + half(1.0);
}

half3 ApplyDetailAlbedo(float2 detailUv, half3 albedo, half detailMask)
{
#if defined(_DETAIL)
    half3 detailAlbedo = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, detailUv).rgb;

    #if defined(_DETAIL_SCALED)
        detailAlbedo = ScaleDetailAlbedo(detailAlbedo, _DetailAlbedoMapScale);
    #else
        detailAlbedo = half(2.0) * detailAlbedo;
    #endif

    return albedo * LerpWhiteTo(detailAlbedo, detailMask);
#else
    return albedo;
#endif
}

half3 ApplyDetailNormal(float2 detailUv, half3 normalTS, half detailMask)
{
#if defined(_DETAIL)
    #if BUMP_SCALE_NOT_SUPPORTED
        half3 detailNormalTS = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, detailUv));
    #else
        half3 detailNormalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, detailUv), _DetailNormalMapScale);
    #endif

    detailNormalTS = normalize(detailNormalTS);
    return lerp(normalTS, BlendNormalRNM(normalTS, detailNormalTS), detailMask);
#else
    return normalTS;
#endif
}

inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData outSurfaceData)
{
    half4 albedoAlpha = SampleBaseAlbedo(uv);
    half alpha = Alpha(albedoAlpha.a, _BaseColor, _Cutoff);
    half3 baseColor = albedoAlpha.rgb * _BaseColor.rgb;

    half snowMask;
    outSurfaceData.albedo = ApplySnowToAlbedo(baseColor, uv, snowMask);
    outSurfaceData.albedo = AlphaModulate(outSurfaceData.albedo, alpha);
    outSurfaceData.alpha = alpha;

    half4 specGloss = SampleMetallicSpecGloss(uv, albedoAlpha.a);

#if _SPECULAR_SETUP
    outSurfaceData.metallic = half(1.0);
    outSurfaceData.specular = specGloss.rgb;
#else
    outSurfaceData.metallic = specGloss.r;
    outSurfaceData.specular = half3(0.0, 0.0, 0.0);
#endif

    outSurfaceData.smoothness = specGloss.a;
    outSurfaceData.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
    outSurfaceData.occlusion = SampleOcclusion(uv);
    outSurfaceData.emission = SampleEmission(uv, _EmissionColor.rgb, TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap));
    half detailMask = SAMPLE_TEXTURE2D(_DetailMask, sampler_DetailMask, uv).a;
    outSurfaceData.albedo = ApplyDetailAlbedo(uv, outSurfaceData.albedo, detailMask);
    outSurfaceData.normalTS = ApplyDetailNormal(uv, outSurfaceData.normalTS, detailMask);
    half2 clearCoat = SampleClearCoat(uv);
    outSurfaceData.clearCoatMask = clearCoat.r;
    outSurfaceData.clearCoatSmoothness = clearCoat.g;
}

#endif
