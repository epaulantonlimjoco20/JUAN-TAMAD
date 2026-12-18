Shader "Anting Anting/Scenery"
{
    Properties
    {
        [PerRendererData] _MainTex ("Painting", 2D) = "white" {}
        [NoScaleOffset] _ForestTrail ("Cleared forest trail", 2D) = "black" {}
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
            #pragma vertex SceneryVertex
            #pragma fragment SceneryFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ FOREST_TRAIL
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            struct Attributes { COMMON_2D_INPUTS half4 color : COLOR; };
            struct Varyings { COMMON_2D_OUTPUTS half4 color : COLOR; };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
            float4 _MainTex_TexelSize;
            #if defined(FOREST_TRAIL)
                TEXTURE2D(_ForestTrail);
                SAMPLER(sampler_ForestTrail);
            #endif

            Varyings SceneryVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings output = CommonUnlitVertex(input);
                output.color = input.color * unity_SpriteColor;
                return output;
            }

            half4 Paint(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
            }

            half3 ToPaint(half3 rgb)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                    return rgb;
                #else
                    return sqrt(max(rgb, 0.0));
                #endif
            }

            half3 FromPaint(half3 rgb)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                    return rgb;
                #else
                    return rgb * rgb;
                #endif
            }

            half4 SceneryFragment(Varyings input) : SV_Target
            {
                // Keep the painted texel centres fixed while tightening the transition
                // between adjacent colours during magnification.
                float2 texel = _MainTex_TexelSize.xy;
                float2 uv = input.uv;
                float2 footprint = fwidth(uv) / texel;
                float zoom = saturate((1.16 - max(footprint.x, footprint.y)) * 1.32);
                float2 pos = uv / texel - 0.5;
                float2 f = frac(pos);
                uv += (f * f * (3.0 - 2.0 * f) - f) * texel * (.32 * zoom);
                float2 dx = float2(texel.x,0.0), dy = float2(0.0,texel.y);
                half4 c = Paint(uv);
                half4 a = Paint(uv - dx), b = Paint(uv + dx);
                half4 d = Paint(uv - dy), e = Paint(uv + dy);
                half4 p = Paint(uv - 2.5 * dx - 2.5 * dy);
                half4 q = Paint(uv + 2.5 * dx - 2.5 * dy);
                half4 r = Paint(uv - 2.5 * dx + 2.5 * dy);
                half4 s = Paint(uv + 2.5 * dx + 2.5 * dy);
                // Work in a perceptual space so deep blue shadows retain detail.
                half3 base = ToPaint(c.rgb);
                half3 nearMean = ToPaint((a.rgb*a.a+b.rgb*b.a+d.rgb*d.a+e.rgb*e.a+c.rgb) /
                    (a.a+b.a+d.a+e.a+1.0));
                half3 farMean = ToPaint((p.rgb*p.a+q.rgb*q.a+r.rgb*r.a+s.rgb*s.a+c.rgb) /
                    (p.a+q.a+r.a+s.a+1.0));
                half3 luma = half3(.27,.60,.13);
                half fine = dot(base-nearMean,luma);
                half broad = dot(base-farMean,luma);
                half light = dot(base,luma);
                half detail = smoothstep(.006,.050,abs(fine)+.34*abs(broad));
                half strength = (.50+.50*zoom)*(.44+.56*detail);
                half delta = clamp(1.40*fine+.39*broad,-.115,.107)*strength;
                half ink = smoothstep(.012,.092,-fine-.30*broad)*strength;
                half3 color = base + delta + .11*(base-farMean)*strength;
                color = lerp(color,half3(.105,.064,.136),.35*ink);
                color += half3(.032,.013,-.006)*smoothstep(.025,.12,fine+.28*broad)*strength;
                color += (base-light)*.055 + half3(.020,.012,.014)*smoothstep(.04,.44,light);
                #if defined(FOREST_TRAIL)
                    half4 trail = SAMPLE_TEXTURE2D(_ForestTrail, sampler_ForestTrail, uv);
                    color = lerp(color, ToPaint(trail.rgb), trail.a);
                #endif
                c.rgb = FromPaint(saturate(color));
                return c * input.color;
            }
            ENDHLSL
        }
    }
}
