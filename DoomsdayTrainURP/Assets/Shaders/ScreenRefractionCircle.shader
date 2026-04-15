Shader "Hidden/DoomsdayTrain/ScreenRefractionCircle"
{
    Properties
    {
        _DistortionStrength ("Distortion Strength", Range(0, 0.1)) = 0.025
        _PulseCount ("Pulse Count", Range(1, 100)) = 4
        _SpawnInterval ("Spawn Interval", Range(0.2, 4)) = 1.1
        _StartRadius ("Start Radius", Range(0.001, 0.4)) = 0.025
        _EndRadius ("End Radius", Range(0.02, 1.2)) = 0.26
        _FadeSoftness ("Fade Softness", Range(0.001, 0.2)) = 0.025
        _EdgeBand ("Edge Band", Range(0.01, 0.45)) = 0.18
        _MaskColor ("Mask Color", Color) = (0.36, 0.72, 1.0, 0.2)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "ScreenRefractionCircle"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _DistortionStrength;
            float _PulseCount;
            float _SpawnInterval;
            float _StartRadius;
            float _EndRadius;
            float _FadeSoftness;
            float _EdgeBand;
            float4 _MaskColor;

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 EdgeDropletCenter(float pulseIndex)
            {
                float sidePick = Hash21(float2(pulseIndex * 1.37, 7.13));
                float span = Hash21(float2(pulseIndex * 2.71, 3.91));
                float edgeOffset = Hash21(float2(pulseIndex * 4.11, 8.21)) * _EdgeBand;

                if (sidePick < 0.25)
                    return float2(edgeOffset, span);
                if (sidePick < 0.5)
                    return float2(1.0 - edgeOffset, span);
                if (sidePick < 0.75)
                    return float2(span, edgeOffset);

                return float2(span, 1.0 - edgeOffset);
            }

            float DropletMask(float2 uv, float2 center, float radius)
            {
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 0.0001);
                float2 delta = uv - center;
                delta.x *= aspect;

                float distanceToCenter = length(delta);
                return 1.0 - smoothstep(radius - _FadeSoftness, radius + _FadeSoftness, distanceToCenter);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 sceneColor = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, uv);

                float dropletMask = 0.0;
                float2 bestCenter = float2(0.5, 0.5);
                float bestRadius = _EndRadius;

                [loop]
                for (int i = 0; i < 100; i++)
                {
                    if (i >= (int)_PulseCount)
                        break;

                    float pulseIndex = i + 1;
                    float localTime = frac((_Time.y / _SpawnInterval) + Hash21(float2(pulseIndex, pulseIndex * 2.3)));
                    float radius = lerp(_StartRadius, _EndRadius, localTime);
                    float envelope = sin(localTime * PI);
                    float2 center = EdgeDropletCenter(pulseIndex);
                    float mask = DropletMask(uv, center, radius) * envelope;

                    if (mask > dropletMask)
                    {
                        dropletMask = mask;
                        bestCenter = center;
                        bestRadius = radius;
                    }
                }

                if (dropletMask <= 0.0001)
                    return sceneColor;

                float aspect = _ScreenParams.x / max(_ScreenParams.y, 0.0001);
                float2 delta = uv - bestCenter;
                float2 aspectDelta = delta;
                aspectDelta.x *= aspect;

                float distance01 = saturate(length(aspectDelta) / max(bestRadius, 0.0001));
                float2 local = aspectDelta / max(bestRadius, 0.0001);
                local.x /= aspect;

                // Use smooth radial lens warping so the center stays round instead of collapsing into a sharp point.
                float bell = saturate(1.0 - distance01 * distance01);
                float lensWarp = bell * dropletMask;
                float2 distortion = local * (_DistortionStrength * lensWarp);
                float2 refractedUv = saturate(uv + distortion);
                half4 refractedColor = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, refractedUv);

                float maskBlend = saturate(_MaskColor.a * dropletMask);
                float3 maskedColor = lerp(refractedColor.rgb, refractedColor.rgb + _MaskColor.rgb * _MaskColor.a, maskBlend);
                return half4(lerp(sceneColor.rgb, maskedColor, saturate(dropletMask)), sceneColor.a);
            }
            ENDHLSL
        }
    }
}
