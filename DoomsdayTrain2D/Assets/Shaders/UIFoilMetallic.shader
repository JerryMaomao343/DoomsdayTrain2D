Shader "DoomsdayTrain2D/UI Foil Metallic"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _BaseTint        ("Base Tint", Color)              = (1, 0.2, 0.2, 1)

        _SweepColor      ("Sweep Color", Color)            = (1, 1, 1, 1)
        _SweepAngle      ("Sweep Angle (deg)", Range(0, 180)) = 70
        _SweepSpacing    ("Sweep Spacing (screen px)", Range(50, 1200)) = 320
        _SweepWidth      ("Sweep Width (0..1 of spacing)", Range(0.05, 0.6)) = 0.25
        _SweepStrength   ("Sweep Strength", Range(0, 1.5)) = 0.7
        _FoilDefaultOn   ("Default Intensity (no driver)", Range(0, 1)) = 1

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
            "Queue"           = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType"      = "Transparent"
            "PreviewType"     = "Plane"
            "CanUseSpriteAtlas" = "True"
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
            Name "FoilSweep"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4    _MainTex_ST;

            fixed4 _BaseTint;
            fixed4 _SweepColor;
            float  _SweepAngle;
            float  _SweepSpacing;
            float  _SweepWidth;
            float  _SweepStrength;

            // Globals shared by every foil instance so the sheen lines up across the whole board.
            float  _FoilSheenCenter;     // pixel-space scalar position of the bright band's centre
            float  _FoilSheenIntensity;  // 0..1, lets driver fade the effect
            float  _FoilDefaultOn;       // shader-side floor so the foil reads as metallic without a driver

            float4 _ClipRect;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                fixed4 color  : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                float2 uv       : TEXCOORD0;
                float4 worldPos : TEXCOORD1;
                fixed4 color    : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPos = v.vertex;
                o.vertex   = UnityObjectToClipPos(v.vertex);
                o.uv       = TRANSFORM_TEX(v.uv, _MainTex);
                o.color    = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                float3 baseCol = tex.rgb * _BaseTint.rgb * i.color.rgb;

                // i.vertex.xy in the fragment stage carries screen-pixel coordinates (SV_POSITION).
                // We project onto the sweep axis in raw pixel space; periodic frac(...) means every
                // foil on screen sees a band, and all bands share the same phase so they line up
                // edge-to-edge across cells like one continuous metallic sheet.
                float r = radians(_SweepAngle);
                float projected = i.vertex.x * cos(r) - i.vertex.y * sin(r);

                float spacing = max(_SweepSpacing, 1.0);
                float phase = frac((projected - _FoilSheenCenter) / spacing);
                float distFromBand = min(phase, 1.0 - phase);
                float sheen = smoothstep(_SweepWidth * 0.5, 0.0, distFromBand);

                // Default intensity is 1 so the foil reads as metallic even before the driver
                // pushes a value; the driver can override the global to fade it out.
                float driverIntensity = max(_FoilSheenIntensity, _FoilDefaultOn);
                sheen *= saturate(driverIntensity);

                float3 col = baseCol + _SweepColor.rgb * sheen * _SweepStrength;

                float alpha = tex.a * _BaseTint.a * i.color.a;
                fixed4 outCol = fixed4(saturate(col), alpha);

                #ifdef UNITY_UI_CLIP_RECT
                outCol.a *= UnityGet2DClipping(i.worldPos.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(outCol.a - 0.001);
                #endif

                return outCol;
            }
            ENDCG
        }
    }
}
