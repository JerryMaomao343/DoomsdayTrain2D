Shader "DoomsdayTrain/CenterRadialEmission"
{
    Properties
    {
        [HDR]_EmissionColor("Emission Color", Color) = (4,4,4,1)
        _Intensity("Emission Intensity", Range(0, 10)) = 1
        _Radius("Core Radius", Range(0.001, 1)) = 0.2
        _Softness("Edge Softness", Range(0.001, 1)) = 0.35
        _Opacity("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _EmissionColor;
                half _Intensity;
                half _Radius;
                half _Softness;
                half _Opacity;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 centeredUv = input.uv - 0.5;
                float distanceToCenter = length(centeredUv) * 2.0;
                float edgeStart = saturate(_Radius);
                float edgeEnd = edgeStart + max(_Softness, 0.001);
                float radialMask = 1.0 - smoothstep(edgeStart, edgeEnd, distanceToCenter);
                half3 emission = _EmissionColor.rgb * (_Intensity * radialMask);
                half alpha = saturate(radialMask * _Opacity);
                return half4(emission, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
