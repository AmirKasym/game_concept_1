Shader "TradeWinds/CoastalSky"
{
    Properties
    {
        _SkyTop ("Zenith", Color) = (0.13, 0.38, 0.62, 1)
        _Horizon ("Horizon", Color) = (0.69, 0.79, 0.78, 1)
        _SunDirection ("Sun direction", Vector) = (0.51, 0.45, -0.73, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _SkyTop, _Horizon;
                float4 _SunDirection;
            CBUFFER_END
            float _StormLevel, _FogLevel;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.direction = v.positionOS.xyz; return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            float Clouds(float2 p)
            {
                p += (float2(Noise(p * 1.7 + 9.2), Noise(p * 1.7 + 3.1)) - 0.5) * 0.2; // Curl the edges.
                return Noise(p) * 0.5 + Noise(p * 2.1 + 5.3) * 0.25 + Noise(p * 4.3 + 1.7) * 0.13 + Noise(p * 8.9) * 0.075 + Noise(p * 18.1) * 0.045;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                half3 color = lerp(_Horizon.rgb, _SkyTop.rgb, pow(saturate(d.y), 0.55));
                float sun = saturate(dot(d, normalize(_SunDirection.xyz)));
                color += half3(1, 0.66, 0.3) * pow(sun, 24) * 0.24;
                color = lerp(color, half3(2.6, 2.2, 1.5), smoothstep(0.9990, 0.9995, sun));
                // Haze glows below the sun.
                color += half3(1, 0.55, 0.25) * pow(sun, 6) * 0.1 * smoothstep(0, 0.12, d.y);
                float2 uv = d.xz / max(d.y + 0.16, 0.08) * 1.5 + _Time.y * float2(0.0035, 0.0018);
                float body = Clouds(uv);
                float cloud = smoothstep(0.5, 0.66, body) * smoothstep(0.015, 0.16, d.y);
                if (cloud > 0.001)
                {
                    // Less cloud in the direction of the sun means a brighter side.
                    float2 towards = normalize(_SunDirection.xz) * 0.13;
                    float lit = saturate(0.55 + (body - Clouds(uv + towards)) * 3.6);
                    half3 shaded = lerp(half3(0.56, 0.63, 0.7), _Horizon.rgb, 0.35);
                    half3 bright = half3(1.06, 1.0, 0.9) + half3(0.5, 0.3, 0.1) * pow(sun, 10);
                    color = lerp(color, lerp(shaded, bright, lit * (1 - smoothstep(0.66, 0.95, body) * 0.35)), cloud * 0.92);
                }
                half3 storm = lerp(half3(0.3, 0.36, 0.39), half3(0.16, 0.2, 0.24), saturate(d.y * 1.6 + cloud * 0.35));
                color = lerp(color, storm, saturate(_StormLevel) * 0.92);
                color = lerp(color, _Horizon.rgb * (1 - 0.12 * saturate(d.y)), saturate(_FogLevel)); // Fog hides the sky as well as the sea.
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
