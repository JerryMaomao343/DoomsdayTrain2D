Shader "DoomsdayTrain/TrapezoidBeam"
{
    Properties
    {
        [HDR]_BaseColor ("Base Color", Color) = (1, 0.86, 0.62, 1)
        _Intensity ("Intensity", Range(0, 16)) = 1.5
        _EmissionStrength ("Emission Strength", Range(0, 16)) = 1.0
        _TopScale ("Top Width Scale", Range(0, 4)) = 1.0
        _BottomScale ("Bottom Width Scale", Range(0, 4)) = 1.0
        _EdgeSoftness ("Edge Softness", Range(0.001, 1)) = 0.35
        _LengthSoftness ("Length Softness", Range(0.001, 1)) = 0.25
        _AlphaScale ("Alpha Scale", Range(0, 4)) = 1.0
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
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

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
                half4 _BaseColor;
                half _Intensity;
                half _EmissionStrength;
                half _TopScale;
                half _BottomScale;
                half _EdgeSoftness;
                half _LengthSoftness;
                half _AlphaScale;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;

                // uv.y: 0 = bottom, 1 = top
                float t = input.uv.y;
                float widthScale = lerp(_BottomScale, _TopScale, t);

                float3 posOS = input.positionOS.xyz;
                posOS.x *= widthScale;

                VertexPositionInputs posn = GetVertexPositionInputs(posOS);
                output.positionHCS = posn.positionCS;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                float edgeDist = 1.0 - abs(uv.x * 2.0 - 1.0);
                float widthMask = smoothstep(0.0, _EdgeSoftness, edgeDist);

                float topDist = 1.0 - uv.y;
                float botDist = uv.y;
                float lengthMask = smoothstep(0.0, _LengthSoftness, topDist) * smoothstep(0.0, _LengthSoftness, botDist);

                float mask = widthMask * lengthMask;

                float alpha = saturate(mask * _BaseColor.a * _AlphaScale * _Intensity);
                float3 color = _BaseColor.rgb * _EmissionStrength * mask * _Intensity;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
