Shader "Anting Anting/Burning Ink"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _BurnStrength ("Crimson tint", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex InkVertex
            #pragma fragment InkFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct Attributes { COMMON_2D_INPUTS half4 color : COLOR; };
            struct Varyings { COMMON_2D_OUTPUTS half4 color : COLOR; };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _BurnStrength;
            CBUFFER_END
            float4 _MainTex_TexelSize;
            Varyings InkVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS=UnityFlipSprite(input.positionOS,unity_SpriteProps.xy);
                Varyings output=CommonUnlitVertex(input);
                output.color=input.color*unity_SpriteColor;
                return output;
            }
            half NeighborAlpha(float2 uv,float2 width)
            {
                float2 dx=float2(width.x,0), dy=float2(0,width.y);
                return min(min(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+dx).a,
                    SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-dx).a),
                    min(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+dy).a,
                    SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-dy).a));
            }
            half4 InkFragment(Varyings input) : SV_Target
            {
                half4 ink=CommonUnlitFragment(input,input.color);
                float3 paper=ink.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    paper=LinearToSRGB(paper);
                #endif
                float luminance=dot(paper,float3(.299,.587,.114));
                float3 crimson=lerp(float3(110,7,23),float3(255,101,87),luminance)/255.0;
                paper=lerp(saturate(paper*1.07+.038),crimson,saturate(_BurnStrength));
                // Shade the inside of the silhouette, so packed sprite frames need no added padding.
                float2 width=clamp(fwidth(input.uv)*1.6,_MainTex_TexelSize.xy,_MainTex_TexelSize.xy*6);
                float edge=saturate((ink.a-NeighborAlpha(input.uv,width*.45))*1.45);
                float rim=max(0,saturate((ink.a-NeighborAlpha(input.uv,width))*1.35)-edge);
                paper=lerp(paper,float3(1,.79,.53),rim*.52);
                paper=lerp(paper,float3(.08,.06,.10),edge*.87);
                #ifndef UNITY_COLORSPACE_GAMMA
                    paper=SRGBToLinear(paper);
                #endif
                half alpha=ink.a*(1.45-.45*ink.a);
                return half4(paper,alpha);
            }
            ENDHLSL
        }
    }
}
