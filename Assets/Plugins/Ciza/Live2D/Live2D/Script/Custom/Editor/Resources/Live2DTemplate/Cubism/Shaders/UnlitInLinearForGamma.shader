/**
 * Copyright(c) Live2D Inc. All rights reserved.
 *
 * Use of this source code is governed by the Live2D Open Software license
 * that can be found at https://www.live2d.com/eula/live2d-open-software-license-agreement_en.html.
 */


Shader "Live2D Cubism/Unlit In Linear For Gamma"
{
    Properties
    {
        // Texture and model opacity settings.
        [PerRendererData] _MainTex("Main Texture", 2D) = "white" {}
        [PerRendererData] cubism_ModelOpacity("Model Opacity", Float) = 1
        cubism_LinearForGammaAlphaPower("Linear For Gamma Alpha Power", Range(1.0, 2.2)) = 1.45

        // Extension Color settings.
        [PerRendererData] cubism_MultiplyColor("Multiply Color", Color) = (1.0, 1.0, 1.0, 1.0)
        [PerRendererData] cubism_ScreenColor("Screen Color", Color) = (0.0, 0.0, 0.0, 1.0)

        // Blend settings.
        _SrcColor("Source Color", Int) = 0
        _DstColor("Destination Color", Int) = 0
        _SrcAlpha("Source Alpha", Int) = 0
        _DstAlpha("Destination Alpha", Int) = 0


        // Culling setting.
        _Cull("Culling", Int) = 0


        // Mask settings.
        [Toggle(CUBISM_MASK_ON)] cubism_MaskOn("Mask?", Int) = 0
        [Toggle(CUBISM_INVERT_ON)] cubism_InvertOn("Inverted?", Int) = 0
        [PerRendererData] cubism_MaskTexture("cubism_Internal", 2D) = "white" {}
        [PerRendererData] cubism_MaskTile("cubism_Internal", Vector) = (0, 0, 0, 0)
        [PerRendererData] cubism_MaskTransform("cubism_Internal", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull     [_Cull]
        Lighting Off
        ZWrite   Off
        Blend    [_SrcColor][_DstColor], [_SrcAlpha][_DstAlpha]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ CUBISM_INVERT_ON
            #pragma multi_compile _ CUBISM_MASK_ON


            #include "UnityCG.cginc"
            #include "CubismCG.cginc"


            struct appdata
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };


            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO

                // Add Cubism specific vertex output data.
                CUBISM_VERTEX_OUTPUT
            };


            sampler2D _MainTex;
            fixed4 cubism_MultiplyColor;
            fixed4 cubism_ScreenColor;
            fixed cubism_LinearForGammaAlphaPower;


            // Include Cubism specific shader variables.
            CUBISM_SHADER_VARIABLES


            inline fixed3 CubismLinearToGamma(fixed3 color)
            {
            #if defined(UNITY_COLORSPACE_GAMMA)
                return color;
            #else
                return LinearToGammaSpace(color);
            #endif
            }


            inline fixed3 CubismGammaToLinear(fixed3 color)
            {
            #if defined(UNITY_COLORSPACE_GAMMA)
                return color;
            #else
                return GammaToLinearSpace(color);
            #endif
            }


            v2f vert (appdata IN)
            {
                v2f OUT;


                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);


                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color;


                // Initialize Cubism specific vertex output data.
                CUBISM_INITIALIZE_VERTEX_OUTPUT(IN, OUT);


                return OUT;
            }


            fixed4 frag (v2f IN) : SV_Target
            {
                fixed4 textureColor = tex2D(_MainTex, IN.texcoord);
                fixed4 multiplyColor = cubism_MultiplyColor;
                fixed4 screenColor = cubism_ScreenColor;
                fixed4 vertexColor = IN.color;

                textureColor.rgb = CubismLinearToGamma(textureColor.rgb);
                multiplyColor.rgb = CubismLinearToGamma(multiplyColor.rgb);
                screenColor.rgb = CubismLinearToGamma(screenColor.rgb);

                // Multiply
                textureColor.rgb *= multiplyColor.rgb;
                // Screen
                textureColor.rgb = (textureColor.rgb + screenColor.rgb) - (textureColor.rgb * screenColor.rgb);

                fixed4 OUT = textureColor * vertexColor;

                OUT.rgb = CubismGammaToLinear(OUT.rgb);

                OUT.rgb *= pow(saturate(OUT.a), cubism_LinearForGammaAlphaPower);
                CUBISM_APPLY_MASK(IN, OUT);
                OUT *= cubism_ModelOpacity;


                return OUT;
            }
            ENDCG
        }
    }
}
