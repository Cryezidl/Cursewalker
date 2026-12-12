Shader "Hidden/Cursewalker/CurseNodeHover"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _UnscaledTime ("Unscaled Time", Float) = 0
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "Embers"
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Fragment
            #pragma target 3.0
            #include "UnityCG.cginc"

            float _UnscaledTime;

            float Hash(float seed)
            {
                return frac(sin(seed * 71.53) * 43758.5453);
            }

            half4 Fragment(v2f_img input) : SV_Target
            {
                float2 offset = input.uv - 0.5;
                float radius = length(offset);
                float pulse = 0.85 + 0.15 * sin(_UnscaledTime * 5.0);
                float ring = 1.0 - smoothstep(0.0, 0.19, abs(radius - 0.27));
                float glow = ring * ring * 0.36 * pulse;
                float embers = 0.0;

                [unroll]
                for (int i = 1; i <= 16; i++)
                {
                    float seed = i;
                    float life = frac(_UnscaledTime * (0.45 + 0.30 * Hash(seed + 13.1)) + Hash(seed + 2.8));
                    float angle = seed * 2.39996 + life * (Hash(seed + 4.7) - 0.5) * 0.9;
                    float reach = 0.24 + 0.10 * Hash(seed + 7.3) + life * 0.10;
                    float2 position = float2(cos(angle), sin(angle)) * reach;
                    position.y += life * 0.10;
                    float size = lerp(0.012, 0.029, Hash(seed + 47.6)) * (1.0 - life * 0.45);
                    float2 sparkOffset = (offset - position) * float2(1.0, 0.70);
                    float spark = 1.0 - smoothstep(size * 0.34, size, length(sparkOffset));
                    float visibility = smoothstep(0.0, 0.11, life) * (1.0 - smoothstep(0.38, 1.0, life));
                    embers = max(embers, spark * visibility);
                }

                float edge = 1.0 - smoothstep(0.43, 0.50, max(abs(offset.x), abs(offset.y)));
                half3 red = lerp(half3(0.54, 0.012, 0.037), half3(0.98, 0.105, 0.12), embers);
                return half4(red, saturate(glow + embers * 0.91) * edge);
            }
            ENDCG
        }

    }

    Fallback Off
}
