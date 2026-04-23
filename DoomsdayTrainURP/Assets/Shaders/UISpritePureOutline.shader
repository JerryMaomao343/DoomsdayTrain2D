Shader "DoomsdayTrain/UI/Sprite Pure Outline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _OutlineColor ("Outline Color", Color) = (0,0,0,1)
        _OutlineThickness ("Outline Thickness", Float) = 2
        _AlphaThreshold ("Alpha Threshold", Range(0.001, 1)) = 0.05
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _OutlineColor;
            float _OutlineThickness;
            float _AlphaThreshold;
            float4 _MainTex_TexelSize;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.texcoord = v.texcoord;
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                fixed4 baseColor = tex2D(_MainTex, IN.texcoord) * IN.color;
                float centerAlpha = baseColor.a;

                float2 stepUv = _MainTex_TexelSize.xy * max(_OutlineThickness, 0.0);
                float outlineAlpha = 0.0;
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, IN.texcoord + float2( stepUv.x, 0)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, IN.texcoord + float2(-stepUv.x, 0)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, IN.texcoord + float2(0,  stepUv.y)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, IN.texcoord + float2(0, -stepUv.y)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, IN.texcoord + float2( stepUv.x,  stepUv.y)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, IN.texcoord + float2(-stepUv.x,  stepUv.y)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, IN.texcoord + float2( stepUv.x, -stepUv.y)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, IN.texcoord + float2(-stepUv.x, -stepUv.y)).a);

                float outside = 1.0 - step(_AlphaThreshold, centerAlpha);
                float outlineMask = step(_AlphaThreshold, outlineAlpha) * outside;
                fixed4 color = lerp(baseColor, _OutlineColor, outlineMask);
                color.a = max(baseColor.a, _OutlineColor.a * outlineMask);

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
