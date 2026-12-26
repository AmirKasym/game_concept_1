// Stone, tiles, planks, sand and grass of the harbour towns, drawn without textures. The builder stores
// metres across each face in uv.xy and a random number per part in uv.z.
Shader "TradeWinds/Masonry"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.6, 0.55, 0.5, 1)
        _Pattern ("0 plain, 1 stone blocks, 2 roof tiles, 3 cobbles, 4 grass, 5 planks, 6 sand, 7 glass", Float) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Pattern, _Smoothness, _Cull;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 uv : TEXCOORD0; };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                nointerpolation float part : TEXCOORD3; // Interpolated, it would shift and the hashes would flicker.
                half fog : TEXCOORD5;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.uv = v.uv.xy; o.part = v.uv.z;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS); if (!front) n = -n;
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float near = saturate(1 - distance(i.positionWS, _WorldSpaceCameraPos) / 45); // Fine lines fade before they shimmer.

                float2 p = i.uv; float part = i.part; half3 color = _BaseColor.rgb; float seam = 0, tone = 0.5, contrast = 0.12;
                float broad = Noise(p * 0.55 + part * 17), fine = Noise(p * 7 + part * 5);
                if (_Pattern < 0.5) { tone = broad * 0.6 + fine * 0.4; contrast = 0.14; }
                else if (_Pattern < 1.5 || (_Pattern > 1.5 && _Pattern < 3.5)) // Rows of pieces, every other row shifted.
                {
                    float2 piece = _Pattern < 1.5 ? float2(0.82, 0.42) : _Pattern < 2.5 ? float2(0.34, 0.3) : float2(0.42, 0.42);
                    float2 grid = p / piece; float row = floor(grid.y); grid.x += frac(row * 0.5) + (_Pattern > 2.5 ? Hash(float2(row, 3)) : 0);
                    float2 cell = floor(grid), inner = frac(grid), edge = min(inner, 1 - inner) * piece;
                    float gap = _Pattern < 1.5 ? 0.012 : _Pattern < 2.5 ? 0.014 : 0.026;
                    if (_Pattern > 1.5 && _Pattern < 2.5) { seam = max(1 - smoothstep(gap * 0.4, gap, edge.x), 1 - smoothstep(0, 0.05, inner.y * piece.y)); }
                    else { float corner = min(edge.x, edge.y); seam = 1 - smoothstep(gap * 0.5, gap * 1.4, corner); }
                    tone = Hash(cell + part * 7) * 0.7 + fine * 0.3; contrast = _Pattern < 1.5 ? 0.24 : 0.36;
                }
                else if (_Pattern < 4.5) { tone = broad * 0.45 + Noise(p * 2.1) * 0.3 + Noise(p * 13) * 0.25 * near; contrast = 0.42; color = lerp(color, color * half3(1.16, 1.06, 0.72), Noise(p * 0.21 + 9)); }
                else if (_Pattern < 5.5)
                {
                    float row = p.y / 0.24, cell = floor(row), inner = frac(row); seam = 1 - smoothstep(0.004, 0.014, min(inner, 1 - inner) * 0.24);
                    tone = Hash(float2(cell, part * 31)) * 0.45 + Noise(float2(p.x * 0.9 + cell * 3.7 + part * 9, p.y * 24)) * 0.55; contrast = 0.42;
                }
                else if (_Pattern < 6.5) { float ripple = sin(p.y * 5 + Noise(p * 0.7) * 6) * 0.5 + 0.5; tone = broad * 0.5 + ripple * 0.18 + fine * 0.32; contrast = 0.2; }
                else tone = saturate(broad + p.y * 0.1);
                color *= 1 + contrast * (tone - 0.5) * 2;
                color *= 1 - seam * lerp(0.12, 0.42, near);
                if (_Pattern < 6.5) { float damp = saturate(1 - (i.positionWS.y - 0.05) / 0.5); color *= lerp(1, 0.62, damp); } // Wet band at the waterline.

                float4 screen = float4(GetNormalizedScreenSpaceUV(i.positionCS), 0, 1);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screen.xy);
                float facing = dot(n, sun.direction);
                half3 light = sun.color * sun.shadowAttenuation * saturate(facing) * ao.directAmbientOcclusion;
                half3 ambient = SampleSH(n) * ao.indirectAmbientOcclusion;
                // Sunlit ground throws warm light onto the shaded sides.
                ambient += sun.color * half3(0.075, 0.055, 0.035) * saturate(0.6 - n.y * 0.5) * ao.indirectAmbientOcclusion;
                half3 lit = color * (light + ambient);
                float shine = exp2(4 + _Smoothness * 6);
                float spec = pow(saturate(dot(n, SafeNormalize(view + sun.direction))), shine) * _Smoothness * 0.3 * (1 - seam);
                lit += sun.color * sun.shadowAttenuation * spec * saturate(facing * 4);
                return half4(MixFog(lit, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Vert(Attributes v) : SV_POSITION
            {
                float4 p = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS), _LightDirection));
                return ApplyShadowClamping(p);
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(Attributes v) : SV_POSITION { return TransformObjectToHClip(v.positionOS.xyz); }
            half Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target { return half4(normalize(i.normalWS) * (front ? 1 : -1), 0); }
            ENDHLSL
        }
    }
}
