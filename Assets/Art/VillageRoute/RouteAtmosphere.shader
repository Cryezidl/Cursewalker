Shader "TCT/Route Atmosphere"
{
    Properties
    {
        _MainTex ("Silhouette", 2D) = "white" {}
        _Tint ("Tint and opacity", Color) = (1, 1, 1, 1)
        [Toggle(ROUTE_MIST)] _Mist ("Procedural mist", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ ROUTE_MIST
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Mist;
            CBUFFER_END

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                float low = lerp(Hash(cell), Hash(cell + float2(1.0, 0.0)), t.x);
                float high = lerp(Hash(cell + float2(0.0, 1.0)), Hash(cell + float2(1.0, 1.0)), t.x);
                return lerp(low, high, t.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(ROUTE_MIST)
                    float2 p = input.uv * float2(28.0, 1.65);
                    p.x += _Time.y * 0.095;
                    float clouds = 0.7 * Noise(p) + 0.3 * Noise(p * 2.68);
                    float band = smoothstep(0.0, 0.31, input.uv.y) * (1.0 - smoothstep(0.38, 1.0, input.uv.y));
                    return half4(_Tint.rgb, _Tint.a * band * smoothstep(0.12, 0.83, clouds));
                #else
                    float edge = smoothstep(0.0, 0.095, input.uv.x) * (1.0 - smoothstep(0.91, 1.0, input.uv.x));
                    half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Tint;
                    color.a *= edge;
                    return color;
                #endif
            }
            ENDHLSL
        }
    }
}
