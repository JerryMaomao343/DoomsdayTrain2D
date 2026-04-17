#ifndef TOON_LIT_SNOW_FORWARD_PASS_INCLUDED
#define TOON_LIT_SNOW_FORWARD_PASS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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

half3 ToonDiffuse(half NdotL, half3 lightColor, half3 baseColor, half3 shadowColor, half shadowAtten, half distAtten)
{
    half d = NdotL * 0.5 + 0.5;
    half ramp = smoothstep(_ShadowThreshold - _ShadowSmoothness, _ShadowThreshold + _ShadowSmoothness, d);
    half smoothShadow = smoothstep(0.0, 0.35, shadowAtten);
    ramp = ramp * smoothShadow * distAtten;

    half3 shadow = shadowColor * baseColor;
    half3 lit = lightColor * baseColor * 0.3183;
    return lerp(shadow, lit, ramp);
}

half3 ToonSpecular(half3 normalWS, half3 lightDirWS, half3 viewDirWS, half3 specColor, half snowMask)
{
    half3 halfDir = SafeNormalize(lightDirWS + viewDirWS);
    half NdotH = saturate(dot(normalWS, halfDir));
    half spec = smoothstep(_SpecSize - 0.02, _SpecSize + 0.02, pow(NdotH, _SpecSmoothness));
    half3 resolvedSpecColor = lerp(specColor, specColor * 1.2h, snowMask);
    return spec * resolvedSpecColor;
}

half3 ToonRim(half3 normalWS, half3 viewDirWS, half NdotL, half3 rimColor, half snowMask)
{
    half rimDot = 1.0 - saturate(dot(normalWS, viewDirWS));
    rimDot = pow(rimDot, _RimPower);
    half litMask = smoothstep(0.0, 0.3, NdotL * 0.5 + 0.5);
    half rim = smoothstep(_RimThreshold - 0.02, _RimThreshold + 0.02, rimDot) * litMask;
    half3 resolvedRimColor = lerp(rimColor, rimColor + _SnowTint.rgb * 0.15h, snowMask);
    return rim * resolvedRimColor;
}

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

    half4 albedoAlpha = SampleBaseAlbedo(input.uv);
    half alpha = Alpha(albedoAlpha.a, _BaseColor, _Cutoff);
    half3 baseColor = albedoAlpha.rgb * _BaseColor.rgb;
    half snowMask;
    half3 resolvedBaseColor = ApplySnowToAlbedo(baseColor, input.uv, snowMask);
    half3 resolvedShadowColor = BlendShadowColorWithSnow(_ShadowColor.rgb, snowMask);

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

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#else
    float4 shadowCoord = float4(0, 0, 0, 0);
#endif

#if defined(DYNAMICLIGHTMAP_ON)
    half3 bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, normalWS);
#else
    half3 bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, normalWS);
#endif

    half3 ambient = bakedGI * resolvedBaseColor;

#if defined(_SCREEN_SPACE_OCCLUSION)
    float2 normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(normalizedScreenSpaceUV);
    ambient *= aoFactor.indirectAmbientOcclusion;
#endif

    Light mainLight = GetMainLight(shadowCoord);
    half NdotL = dot(normalWS, mainLight.direction);

    half3 diffuse = ToonDiffuse(NdotL, mainLight.color, resolvedBaseColor, resolvedShadowColor, mainLight.shadowAttenuation, mainLight.distanceAttenuation);
    half3 specular = ToonSpecular(normalWS, mainLight.direction, viewDirWS, _SpecColor.rgb, snowMask) * mainLight.shadowAttenuation;
    half3 rim = ToonRim(normalWS, viewDirWS, NdotL * mainLight.shadowAttenuation, _RimColor.rgb, snowMask);

    half3 color = diffuse + specular + rim;

#ifdef _ADDITIONAL_LIGHTS
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light addLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1));
        half addNdotL = dot(normalWS, addLight.direction);
        half3 addDiffuse = ToonDiffuse(addNdotL, addLight.color, resolvedBaseColor, resolvedShadowColor, addLight.shadowAttenuation, addLight.distanceAttenuation);
        half3 addSpecular = ToonSpecular(normalWS, addLight.direction, viewDirWS, _SpecColor.rgb, snowMask) * addLight.shadowAttenuation * addLight.distanceAttenuation;
        color += addDiffuse + addSpecular;
    LIGHT_LOOP_END
#endif

    half3 emission = SampleEmission(input.uv, _EmissionColor.rgb, TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap));
    color += ambient + emission;
    color = MixFog(color, input.fogFactor);

    outColor = half4(color, alpha);

#ifdef _WRITE_RENDERING_LAYERS
    uint renderingLayers = GetMeshRenderingLayer();
    outRenderingLayers = float4(EncodeMeshRenderingLayer(renderingLayers), 0, 0, 0);
#endif
}

#endif
