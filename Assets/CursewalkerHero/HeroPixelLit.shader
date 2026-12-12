Shader "TCT/Cursewalker Pixel Lit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite texture", 2D) = "white" {}
        _CellSize ("Source texels per pixel", Range(1, 24)) = 12
        _AlphaCutoff ("Silhouette cutoff", Range(0, 1)) = 0.53
        [PerRendererData] _HitFlash ("Damage flash", Range(0, 1)) = 0
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex HeroVertex
            #pragma fragment HeroFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/CombinedShapeLightShared.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float _CellSize;
                half _AlphaCutoff;
                half4 _Color;
                half _HitFlash;
            CBUFFER_END

            Varyings HeroVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                o.positionCS = TransformObjectToHClip(UnityFlipSprite(input.positionOS, unity_SpriteProps.xy));
                o.uv = input.uv;
                o.lightingUV = ComputeScreenPos(o.positionCS / o.positionCS.w).xy;
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half3 HeroPalette(half3 linearColor)
            {
                half3 paint = LinearToSRGB(linearColor);
                half brightness = Luminance(paint);
                half3 toned = lerp(brightness.xxx, paint, 0.84h) * half3(0.94h, 0.92h, 0.99h);
                toned = floor(toned * 14.0h + 0.5h) / 14.0h;
                half3 ink = half3(0.073h, 0.061h, 0.10h);
                return SRGBToLinear(max(toned, ink));
            }

            half4 HeroFragment(Varyings input) : SV_Target
            {
                // Both the 512 and 1024 px frames share a density of 420 source texels per world unit.
                float2 cell = _MainTex_TexelSize.xy * _CellSize;
                float2 uv = (floor(input.uv / cell) + 0.5) * cell;
                half4 paint = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                clip(paint.a - _AlphaCutoff);

                SurfaceData2D surface;
                InputData2D lighting;
                half3 albedo = HeroPalette(paint.rgb) * input.color.rgb;
                half3 flashColor = SRGBToLinear(half3(1.0h, 0.88h, 0.24h));
                albedo = lerp(albedo, flashColor, saturate(_HitFlash));
                InitializeSurfaceData(albedo, input.color.a, surface);
                InitializeInputData(uv, input.lightingUV, lighting);
                return CombinedShapeLightShared(surface, lighting);
            }
            ENDHLSL
        }
    }
}
