Shader "Hidden/DoomsdayTrain/FrostLens"
{
    Properties
    {
        _FrostNormal ("Frost Normal", 2D) = "bump" {}
        _Intensity ("Intensity", Range(0, 1)) = 0.0
        _DistortionStrength ("Distortion Strength", Range(0, 0.15)) = 0.035
        _Tiling ("Tiling", Vector) = (2.0, 2.0, 0, 0)
        _ScrollSpeed ("Scroll Speed", Vector) = (0.003, 0.002, -0.002, 0.004)
        _TintColor ("Tint Color", Color) = (0.78, 0.88, 1.0, 0.25)
        _EdgeVignette ("Distortion Coverage", Range(0, 1)) = 0.5
        _EdgeSoftness ("Distortion Softness", Range(0.001, 1)) = 0.35
        _ColorCoverage ("Color Coverage", Range(0, 1)) = 0.5
        _ColorSoftness ("Color Softness", Range(0.001, 1)) = 0.35
        _CenterClarity ("Center Clarity", Range(0, 1)) = 0.35
        _Brightness ("Brightness", Range(0.5, 1.5)) = 0.95
        _Highlight ("Highlight", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "FrostLens"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_FrostNormal);
            SAMPLER(sampler_FrostNormal);

            float _Intensity;
            float _DistortionStrength;
            float4 _Tiling;
            float4 _ScrollSpeed;
            float4 _TintColor;
            float _EdgeVignette;
            float _EdgeSoftness;
            float _ColorCoverage;
            float _ColorSoftness;
            float _CenterClarity;
            float _Brightness;
            float _Highlight;

            float2 SampleFrostNormal(float2 uv, float2 tile, float2 scroll)
            {
                float2 tuv = uv * tile + scroll * _Time.y;
                float4 packed = SAMPLE_TEXTURE2D(_FrostNormal, sampler_FrostNormal, tuv);
                // Treat as normal map (DXT5nm or RGB). Decode xy with fallback.
                float2 n = packed.rg * 2.0 - 1.0;
                // Some normal textures store X in alpha channel.
                if (abs(packed.b - 1.0) < 0.02)
                    n = float2(packed.a * 2.0 - 1.0, packed.g * 2.0 - 1.0);
                return n;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 sceneColor = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, uv);

                if (_Intensity <= 0.0001)
                    return sceneColor;

                // Two-layer scroll for organic ice growth feel
                float2 n1 = SampleFrostNormal(uv, _Tiling.xy, _ScrollSpeed.xy);
                float2 n2 = SampleFrostNormal(uv, _Tiling.xy * 1.73, _ScrollSpeed.zw);
                float2 normal = (n1 + n2 * 0.6) / 1.6;

                // Intensity (0..1) scales both coverage and strength, so ice grows in from the edges
                // and recedes back out symmetrically when fading.
                float intensity = saturate(_Intensity);

                float2 centered = uv * 2.0 - 1.0;
                float ellipseDist = length(centered);

                float distCov = saturate(_EdgeVignette) * intensity;
                float distSoft = max(_EdgeSoftness, 0.001);
                float distInner = lerp(1.5, -distSoft, distCov);
                float distortMask = smoothstep(distInner, distInner + distSoft, ellipseDist);

                float colorCov = saturate(_ColorCoverage) * intensity;
                float colorSoft = max(_ColorSoftness, 0.001);
                float colorInner = lerp(1.5, -colorSoft, colorCov);
                float colorMask = smoothstep(colorInner, colorInner + colorSoft, ellipseDist);

                float distortStrength = saturate(distortMask * intensity);
                float colorStrength = saturate(colorMask * intensity);

                float2 distortion = normal * (_DistortionStrength * distortStrength);
                float2 refractedUv = saturate(uv + distortion);
                half4 refracted = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, refractedUv);

                // Chromatic split for icy fringing
                float2 caOffset = normal * (_DistortionStrength * 0.35 * distortStrength);
                half rCh = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, saturate(refractedUv + caOffset)).r;
                half bCh = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, saturate(refractedUv - caOffset)).b;
                half3 ice = half3(rCh, refracted.g, bCh) * _Brightness;

                // Translucent tint + specular highlight from normal.y, gated by color mask
                float highlight = saturate(pow(saturate(0.5 + normal.y * 0.9), 4.0)) * _Highlight;
                float3 tinted = lerp(ice, ice + _TintColor.rgb, _TintColor.a * colorStrength);
                tinted += highlight * colorStrength * float3(0.9, 0.95, 1.0);

                // Blend distorted/tinted result over scene using the broader of the two masks.
                float blend = max(distortStrength, colorStrength);
                float3 finalColor = lerp(sceneColor.rgb, tinted, blend);
                return half4(finalColor, sceneColor.a);
            }
            ENDHLSL
        }
    }
}
