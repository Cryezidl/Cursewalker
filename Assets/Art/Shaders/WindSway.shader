Shader "Cursewalker/WindSway"
{
    // Unlit sprite that sways in the wind by bending its texture lookup, so it works on
    // 4-vertex FullRect sprites. The bend grows with distance from _Anchor (texture UV),
    // so the attached end stays put. Needs transparent padding to move into.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite texture", 2D) = "white" {}
        _Anchor ("Fixed point (UV)", Vector) = (0.5, 0, 0, 0)
        _Reach ("Distance of full bend (UV)", Float) = 1
        _Power ("Bend falloff", Float) = 2
        _Amp ("Amplitude XY (UV)", Vector) = (0.01, 0.004, 0, 0)
        _Speed ("Speed", Float) = 1.5
        _Ripple ("Ripple along length", Float) = 6
        _Phase ("Phase", Float) = 0
        _Gust ("Gust strength", Range(0, 1)) = 0.5
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        float4 _Anchor, _Amp;
        float _Reach, _Power, _Speed, _Ripple, _Phase, _Gust;
        half4 _Color;

        Varyings Vert(Attributes input)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(input.positionOS);
            o.uv = input.uv;
            o.color = input.color * _Color;
            return o;
        }

        half4 Frag(Varyings input) : SV_Target
        {
            float2 d = input.uv - _Anchor.xy;
            float r = length(d);
            float w = pow(saturate(r / _Reach), _Power);
            float t = _Time.y * _Speed + _Phase;
            // Slow gusts modulate a two-frequency flutter travelling along the length.
            float gust = 1.0 - _Gust + _Gust * (0.5 + 0.5 * sin(_Time.y * 0.41 + _Phase) * sin(_Time.y * 0.23 + 1.7));
            float wave = sin(t - r * _Ripple) + 0.45 * sin(t * 2.13 - r * _Ripple * 1.7 + 1.3);
            float lift = cos(t * 0.9 - r * _Ripple * 0.8);
            float2 offset = float2(wave * _Amp.x, lift * _Amp.y) * w * gust;
            half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - offset) * input.color;
            return c;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
