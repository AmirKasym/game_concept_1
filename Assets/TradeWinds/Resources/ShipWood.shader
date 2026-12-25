// Timber, crates and canvas drawn without textures: grain, planks, seams and frames come from
// object-space metres, so they never swim while the ship moves.
Shader "TradeWinds/ShipWood"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.5, 0.35, 0.2, 1)
        _Grain ("Grain contrast", Range(0, 1)) = 0.5
        _Plank ("Plank width (metres, 0 = one piece)", Float) = 0
        _PlankOffset ("Plank offset", Float) = 0
        _Frame ("Crate frame width (metres)", Float) = 0
        _Axis ("Grain axis: 0 longest side, 1 X, 2 Y, 3 Z", Float) = 0
        _Cloth ("Canvas", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.22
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
            float _Grain, _Plank, _PlankOffset, _Frame, _Axis, _Cloth, _Smoothness, _Cull;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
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
                float3 metres : TEXCOORD2;
                nointerpolation float3 size : TEXCOORD3;
                float3 normalOS : TEXCOORD4;
                half fog : TEXCOORD5;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float4x4 m = GetObjectToWorldMatrix();
                o.size = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                o.metres = v.positionOS.xyz * o.size;
                o.normalOS = v.normalOS;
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

                // Which way the grain runs, and the direction across it on this face.
                float3 s = i.size + float3(0, 0, 0.001), a = abs(i.normalOS);
                int along = _Axis > 0.5 ? (int)round(_Axis) - 1 : s.x > s.y ? (s.x > s.z ? 0 : 2) : (s.y > s.z ? 1 : 2);
                int face = a.x > a.y ? (a.x > a.z ? 0 : 2) : (a.y > a.z ? 1 : 2);
                if (along == face) along = face == 2 ? 0 : face + 1; // End grain.
                int across = 3 - along - face;
                float u = i.metres[along], v = i.metres[across];
                float seed = dot(i.size, float3(3.1, 7.7, 5.3)) + face * 11;

                half3 color = _BaseColor.rgb; float seam = 0, bump = 0;
                float frame = 0;
                if (_Frame > 0)
                {
                    float2 edge = float2(s[along] * 0.5 - abs(u), s[across] * 0.5 - abs(v));
                    float inside = min(edge.x, edge.y);
                    frame = step(inside, _Frame);
                    seam = max(seam, 1 - smoothstep(0.004, 0.014, abs(inside - _Frame)));
                    if (frame > 0 && edge.x < edge.y) { float t = u; u = v; v = t; } // Upright boards of the frame.
                    seed += frame * 5;
                }
                float board = 0.5;
                if (_Plank > 0 && frame < 0.5)
                {
                    float row = (v + _PlankOffset) / _Plank, cell = floor(row), part = frac(row);
                    board = Hash(float2(cell, seed));
                    seam = max(seam, 1 - smoothstep(0.005, 0.016, min(part, 1 - part) * _Plank));
                    seed += cell * 3.7;
                }
                float width = max(fwidth(v) * 26, 1e-4);
                float streaks = Noise(float2(u * 0.9 + seed, v * 26 + Noise(float2(u * 0.6, seed)) * 3));
                float broad = Noise(float2(u * 0.35 + seed * 2, v * 6));
                float grain = lerp(broad, streaks * 0.6 + broad * 0.4, saturate(1.4 - width));
                if (_Cloth > 0.5)
                {
                    float panel = frac(i.metres.x / 0.9); seam = 1 - smoothstep(0.012, 0.03, min(panel, 1 - panel) * 0.9);
                    grain = Noise(i.metres.xy * 2.3) * 0.5 + Noise(i.metres.xy * 0.7) * 0.5;
                    color *= lerp(0.9, 1.06, grain) * (1 - seam * 0.16);
                }
                else
                {
                    color *= 1 + _Grain * ((grain - 0.5) * 0.75 + (board - 0.5) * 0.4);
                    color = lerp(color, color * half3(1.1, 0.98, 0.84), broad * _Grain * 0.6);
                    color *= 1 - frame * 0.14;
                    color *= 1 - seam * lerp(0.25, 0.62, near);
                }

                float4 screen = float4(GetNormalizedScreenSpaceUV(i.positionCS), 0, 1);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screen.xy);
                float facing = dot(n, sun.direction);
                half3 light = sun.color * sun.shadowAttenuation * saturate(facing) * ao.directAmbientOcclusion;
                half3 ambient = SampleSH(n) * ao.indirectAmbientOcclusion;
                // Sunlit timber below throws warm light onto the shaded sides.
                ambient += sun.color * half3(0.075, 0.055, 0.035) * saturate(0.6 - n.y * 0.5) * ao.indirectAmbientOcclusion;
                half3 lit = color * (light + ambient);
                lit += color * color * sun.color * saturate(-facing) * _Cloth * 0.55 * lerp(0.5, 1, sun.shadowAttenuation); // Canvas glows against the sun.
                float shine = exp2(4 + _Smoothness * 6);
                float spec = pow(saturate(dot(n, SafeNormalize(view + sun.direction))), shine) * _Smoothness * 0.3 * (0.5 + grain) * (1 - seam);
                lit += sun.color * sun.shadowAttenuation * spec * saturate(facing * 4) * (1 - _Cloth);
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
