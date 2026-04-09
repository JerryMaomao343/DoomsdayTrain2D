#ifndef TOON_LIT_FORWARD_PASS_INCLUDED
#define TOON_LIT_FORWARD_PASS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// ============================================================================
// Structs
// ============================================================================

struct Attributes
{
    float4 positionOS   : POSITION;
    float3 normalOS     : NORMAL;
    float4 tangentOS    : TANGENT;
    float2 texcoord     : TEXCOORD0;
    float2 staticLightmapUV   : TEXCOORD1;
    float2 dynamicLightmapUV  : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float2 uv                       : TEXCOORD0;
    float3 positionWS               : TEXCOORD1;
    float3 normalWS                 : TEXCOORD2;
#if defined(_NORMALMAP)
    half4  tangentWS                : TEXCOORD3;
#endif
    half   fogFactor                : TEXCOORD5;

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord              : TEXCOORD6;
#endif

    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);
#ifdef DYNAMICLIGHTMAP_ON
    float2 dynamicLightmapUV        : TEXCOORD9;
#endif

    float4 positionCS               : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

// ============================================================================
// Toon Lighting
// ============================================================================

half3 ToonDiffuse(half NdotL, half3 lightColor, half3 baseColor, half shadowAtten, half distAtten)
{
    // Half lambert from geometry normal only (no shadow map baked in)
    half d = NdotL * 0.5 + 0.5;

    // Smooth ramp on the geometric term
    half ramp = smoothstep(_ShadowThreshold - _ShadowSmoothness, _ShadowThreshold + _ShadowSmoothness, d);

    // Smooth the shadow map attenuation separately to remove hard edge
    half smoothShadow = smoothstep(0.0, 0.35, shadowAtten);

    // Combine: min keeps shadow wherever either says "dark"
    ramp = ramp * smoothShadow * distAtten;

    // Blend between shadow color and lit color
    half3 shadow = _ShadowColor.rgb * baseColor;
    half3 lit    = lightColor * baseColor * 0.3183; // 1/PI

    return lerp(shadow, lit, ramp);
}

half3 ToonSpecular(half3 normalWS, half3 lightDirWS, half3 viewDirWS, half3 specColor)
{
    half3 halfDir = SafeNormalize(lightDirWS + viewDirWS);
    half NdotH = saturate(dot(normalWS, halfDir));

    // Toon specular: soft circular highlight
    half spec = smoothstep(_SpecSize - 0.02, _SpecSize + 0.02, pow(NdotH, _SpecSmoothness));

    return spec * specColor;
}

half3 ToonRim(half3 normalWS, half3 viewDirWS, half NdotL, half3 rimColor)
{
    half rimDot = 1.0 - saturate(dot(normalWS, viewDirWS));
    rimDot = pow(rimDot, _RimPower);

    // Only show rim on lit side
    half litMask = smoothstep(0.0, 0.3, NdotL * 0.5 + 0.5);
    half rim = smoothstep(_RimThreshold - 0.02, _RimThreshold + 0.02, rimDot) * litMask;

    return rim * rimColor;
}

// ============================================================================
// Vertex
// ============================================================================

Varyings ToonLitPassVertex(Attributes input)
{
    Varyings output = (Varyings)0;

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    half fogFactor = 0;
    #if !defined(_FOG_FRAGMENT)
        fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
    #endif

    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
    output.normalWS = normalInput.normalWS;
    output.positionWS = vertexInput.positionWS;

#if defined(_NORMALMAP)
    real sign = input.tangentOS.w * GetOddNegativeScale();
    output.tangentWS = half4(normalInput.tangentWS.xyz, sign);
#endif

    OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
#ifdef DYNAMICLIGHTMAP_ON
    output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
#endif
    OUTPUT_SH(output.normalWS.xyz, output.vertexSH);

    output.fogFactor = fogFactor;

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = GetShadowCoord(vertexInput);
#endif

    output.positionCS = vertexInput.positionCS;

    return output;
}

// ============================================================================
// Fragment
// ============================================================================

void ToonLitPassFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out float4 outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    // Sample albedo
    half4 albedoAlpha = SampleAlbedoAlpha(input.uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
    half alpha = Alpha(albedoAlpha.a, _BaseColor, _Cutoff);
    half3 baseColor = albedoAlpha.rgb * _BaseColor.rgb;

    // Normal
    half3 normalWS;
#if defined(_NORMALMAP)
    half3 normalTS = SampleNormal(input.uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
    float sgn = input.tangentWS.w;
    float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz);
    normalWS = TransformTangentToWorld(normalTS, tangentToWorld);
#else
    normalWS = input.normalWS;
#endif
    normalWS = NormalizeNormalPerPixel(normalWS);

    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

    // Shadow coord
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#else
    float4 shadowCoord = float4(0, 0, 0, 0);
#endif

    // Ambient / GI
#if defined(DYNAMICLIGHTMAP_ON)
    half3 bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, normalWS);
#else
    half3 bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, normalWS);
#endif

    // SSAO
    half3 ambient = bakedGI * baseColor;

#if defined(_SCREEN_SPACE_OCCLUSION)
    float2 normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(normalizedScreenSpaceUV);
    ambient *= aoFactor.indirectAmbientOcclusion;
#endif

    // ---- Main Light ----
    Light mainLight = GetMainLight(shadowCoord);

    half NdotL = dot(normalWS, mainLight.direction);

    half3 diffuse = ToonDiffuse(NdotL, mainLight.color, baseColor, mainLight.shadowAttenuation, mainLight.distanceAttenuation);
    half3 specular = ToonSpecular(normalWS, mainLight.direction, viewDirWS, _SpecColor.rgb) * mainLight.shadowAttenuation;
    half3 rim = ToonRim(normalWS, viewDirWS, NdotL * mainLight.shadowAttenuation, _RimColor.rgb);

    half3 color = diffuse + specular + rim;

    // ---- Additional Lights ----
#ifdef _ADDITIONAL_LIGHTS
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light addLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1));

        half addNdotL = dot(normalWS, addLight.direction);
        half3 addDiffuse = ToonDiffuse(addNdotL, addLight.color, baseColor, addLight.shadowAttenuation, addLight.distanceAttenuation);
        half3 addSpecular = ToonSpecular(normalWS, addLight.direction, viewDirWS, _SpecColor.rgb) * addLight.shadowAttenuation * addLight.distanceAttenuation;

        color += addDiffuse + addSpecular;
    LIGHT_LOOP_END
#endif

    // Emission
    half3 emission = SampleEmission(input.uv, _EmissionColor.rgb, TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap));

    color += ambient + emission;

    // Fog
    color = MixFog(color, input.fogFactor);

    outColor = half4(color, alpha);

#ifdef _WRITE_RENDERING_LAYERS
    uint renderingLayers = GetMeshRenderingLayer();
    outRenderingLayers = float4(EncodeMeshRenderingLayer(renderingLayers), 0, 0, 0);
#endif
}

#endif // TOON_LIT_FORWARD_PASS_INCLUDED
