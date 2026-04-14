Shader "DoomsdayTrain/TVSoftVolumetricLight"
{
    Properties
    {
        [HDR]_BaseColor ("Base Color", Color) = (0.35, 0.85, 1.0, 0.32)
        _Intensity ("Intensity", Range(0.0, 8.0)) = 1.5
        _LengthPower ("Length Power", Range(0.2, 6.0)) = 1.2
        _FarFadeStart ("Far Fade Start", Range(0.0, 1.0)) = 0.58
        _NearFadeEnd ("Near Fade End", Range(0.0, 0.4)) = 0.08
        _ViewSoftness ("View Softness", Range(0.0, 1.0)) = 0.45
        _NoiseScale ("Noise Scale", Range(0.0, 24.0)) = 5.5
        _NoiseSpeed ("Noise Speed", Range(0.0, 4.0)) = 0.38
        _NoiseStrength ("Noise Strength", Range(0.0, 1.0)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            Cull Back
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 viewDirWS : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Intensity;
                half _LengthPower;
                half _FarFadeStart;
                half _NearFadeEnd;
                half _ViewSoftness;
                half _NoiseScale;
                half _NoiseSpeed;
                half _NoiseStrength;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 345.45));
                p += dot(p, p + 34.345);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;

                VertexPositionInputs posn = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs norms = GetVertexNormalInputs(input.normalOS);

                output.positionHCS = posn.positionCS;
                output.positionWS = posn.positionWS;
                output.normalWS = normalize(norms.normalWS);
                output.viewDirWS = GetWorldSpaceViewDir(posn.positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float distance01 = saturate(input.uv.y);
                float nearFade = smoothstep(0.0, max(0.001, _NearFadeEnd), distance01);
                float farFade = 1.0 - smoothstep(_FarFadeStart, 1.0, distance01);
                float lengthMask = pow(saturate(nearFade * farFade), _LengthPower);

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);
                float facing = saturate(abs(dot(normalWS, viewDirWS)));
                float viewMask = lerp(0.08, 1.0, smoothstep(0.0, 0.85, facing));
                viewMask = lerp(1.0, viewMask, _ViewSoftness);

                float2 noiseUV = input.positionWS.xz * _NoiseScale + float2(_Time.y * _NoiseSpeed, _Time.y * (_NoiseSpeed * 0.61));
                float noise = lerp(1.0, 0.8 + Noise(noiseUV) * 0.35, _NoiseStrength);

                float alpha = lengthMask * viewMask * noise * _BaseColor.a * _Intensity;
                alpha = saturate(alpha);

                float3 color = _BaseColor.rgb * alpha;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
