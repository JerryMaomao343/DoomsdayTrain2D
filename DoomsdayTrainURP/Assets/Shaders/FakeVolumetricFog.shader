Shader "DoomsdayTrain/FakeVolumetricFog"
{
    Properties
    {
        _BaseColor ("Fog Color", Color) = (0.0, 0.0, 0.0, 0.45)
        _Density ("Density", Range(0.0, 4.0)) = 1.0
        _Radius ("Radius", Range(0.01, 1.5)) = 0.72
        _Softness ("Softness", Range(0.001, 1.0)) = 0.28
        _RadialPower ("Radial Power", Range(0.1, 8.0)) = 1.8
        _ViewBoost ("View Boost", Range(0.0, 4.0)) = 1.1
        _NoiseScale ("Noise Scale", Range(0.0, 12.0)) = 3.5
        _NoiseSpeed ("Noise Speed", Range(0.0, 4.0)) = 0.45
        _NoiseStrength ("Noise Strength", Range(0.0, 1.0)) = 0.18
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

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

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
                half _Density;
                half _Radius;
                half _Softness;
                half _RadialPower;
                half _ViewBoost;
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
                float2 uv = input.uv;

                float2 centeredUv = uv * 2.0 - 1.0;
                float radialDistance = length(centeredUv);
                float radialMask = 1.0 - smoothstep(_Radius - _Softness, _Radius, radialDistance);
                radialMask = pow(saturate(radialMask), _RadialPower);

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);
                float viewMask = 0.35 + pow(1.0 - saturate(abs(dot(normalWS, viewDirWS))), 1.6) * _ViewBoost;

                float2 noiseUV = input.positionWS.xz * _NoiseScale + float2(_Time.y * _NoiseSpeed, _Time.y * (_NoiseSpeed * 0.73));
                float noise = lerp(1.0, 0.65 + Noise(noiseUV) * 0.7, _NoiseStrength);

                float alpha = radialMask * viewMask * noise * _BaseColor.a;
                alpha *= _Density;
                alpha = saturate(alpha);

                return half4(_BaseColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
