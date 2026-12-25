Shader "TradeWinds/CoastalSea"
{
    Properties
    {
        _DeepColor ("Deep water", Color) = (0.025, 0.19, 0.26, 1)
        _CrestColor ("Wave crests", Color) = (0.16, 0.48, 0.48, 1)
        _HighlightColor ("Soft highlight", Color) = (0.65, 0.84, 0.83, 1)
        _Opacity ("Surface opacity", Range(0.5, 1)) = 0.82
        _FacetStrength ("Flat face normals", Range(0, 1)) = 0.7
        _FacetContrast ("Facet color contrast", Range(0, 8)) = 2.5
        _HighlightStrength ("Highlight strength", Range(0, 1)) = 0.3
        _OpaqueDistance ("Opaque distance (metres)", Range(20, 500)) = 160
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Name "CoastalWater"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _CrestColor;
                half4 _HighlightColor;
                half _Opacity;
                half _FacetStrength;
                half _FacetContrast;
                half _HighlightStrength;
                float _OpaqueDistance;
            CBUFFER_END
            float _VoyageTime;
            float _SeaStrength, _StormLevel, _FogLevel;
            float _SeaDetail; // 1 when the depth texture is available.
            float4 _WakePose, _WakeMotion; // Ship x, z and heading (sin, cos); speed and path curvature.
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half fog : TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                // Same two waves as ShipSimulation.WaveHeight, using the voyage clock.
                float a = p.x * 0.075 + p.z * 0.12 + _VoyageTime * 0.9;
                float b = p.x * -0.16 + p.z * 0.05 + _VoyageTime * 1.3;
                float sa, ca, sb, cb;
                sincos(a, sa, ca); sincos(b, sb, cb);
                p.y += _SeaStrength * (sa * 0.32 + sb * 0.18);
                float dx = _SeaStrength * (ca * 0.024 - cb * 0.0288);
                float dz = _SeaStrength * (ca * 0.0384 + cb * 0.009);
                output.positionWS = p;
                output.normalWS = normalize(float3(-dx, 1, -dz));
                output.positionCS = TransformWorldToHClip(p);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            // Height of the small ripples that the mesh is too coarse to carry.
            float Ripples(float2 p)
            {
                float t = _VoyageTime;
                return Noise(p * 0.55 + float2(t * 0.32, t * 0.2)) + Noise(p * 1.25 + float2(-t * 0.42, t * 0.3)) * 0.5 + Noise(p * 2.9 + float2(t * 0.5, -t * 0.62)) * 0.22;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float2 offset = p.xz - _WorldSpaceCameraPos.xz;
                float away = length(offset);
                // Geometric faces retain the low-poly surface; ripples on top catch the light.
                float3 face = cross(ddy(p), ddx(p));
                face *= rsqrt(max(dot(face, face), 1e-12));
                face *= face.y < 0 ? -1 : 1;
                float3 n = normalize(lerp(input.normalWS, face, _FacetStrength * 0.6));
                float rough = lerp(0.9, 1.5, saturate(_SeaStrength - 0.6)) * exp(-away / 90);
                float h = Ripples(p.xz), step = 0.12 + away * 0.004;
                float2 slope = float2(Ripples(p.xz + float2(step, 0)) - h, Ripples(p.xz + float2(0, step)) - h) / step;
                n = normalize(n + float3(-slope.x, 0, -slope.y) * 0.2 * rough);
                float3 view = GetWorldSpaceNormalizeViewDir(p);
                float facing = saturate(dot(n, view));
                float fresnel = 0.02 + 0.98 * pow(1 - facing, 5);

                Light sun = GetMainLight(TransformWorldToShadowCoord(p), p, half4(1, 1, 1, 1));
                float shade = lerp(1, sun.shadowAttenuation, 0.75);
                half facet = saturate(0.4 + (n.x + n.z) * _FacetContrast * 0.6);
                half3 color = lerp(_DeepColor.rgb, _CrestColor.rgb, facet * 0.6);
                // Thin crests let the light through.
                float crest = saturate((p.y / max(_SeaStrength, 0.2) + 0.1) * 1.4);
                color += _CrestColor.rgb * crest * 0.28 * saturate(0.4 + dot(view, -sun.direction));
                color *= 0.55 + sun.color * saturate(dot(n, sun.direction)) * 0.5 * shade;

                // Depth under the surface: shallows brighten, edges foam.
                float edge = 100, under = 100;
                if (_SeaDetail > 0.5)
                {
                    float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                    float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), own = LinearEyeDepth(p, GetWorldToViewMatrix());
                    float3 bottom = _WorldSpaceCameraPos + (p - _WorldSpaceCameraPos) * (scene / max(own, 0.01));
                    edge = max(distance(bottom, p) * saturate(scene - own > -0.05), 0); under = p.y - bottom.y;
                }
                float shallow = exp(-max(under, 0) * 0.75);
                color = lerp(color, half3(0.2, 0.62, 0.56) * (0.5 + 0.5 * sun.color * shade), shallow * 0.7);

                // Reflected sky: the fog colour at the horizon, deeper blue above.
                float3 bounce = reflect(-view, n); bounce.y = abs(bounce.y);
                half3 zenith = lerp(half3(0.2, 0.42, 0.62), half3(0.17, 0.21, 0.25), saturate(_StormLevel));
                half3 sky = lerp(unity_FogColor.rgb, lerp(zenith, unity_FogColor.rgb, saturate(_FogLevel)), pow(saturate(bounce.y), 0.5));
                color = lerp(color, sky, fresnel * 0.8);

                // Foam: around hulls and rocks, on storm crests, and in the wake.
                float lace = Noise(p.xz * 2.1 + _VoyageTime * 0.25) * 0.6 + Noise(p.xz * 5.3 - _VoyageTime * 0.35) * 0.4;
                float swash = 0.55 + 0.3 * sin(_VoyageTime * 1.4 + p.x * 0.35 + p.z * 0.3);
                float foam = (1 - smoothstep(0, 0.35 + swash, edge)) * smoothstep(0.25, 0.6, lace + 0.25);
                float gale = saturate((_SeaStrength - 1.05) * 1.6);
                foam = max(foam, smoothstep(0.62, 0.95, p.y / max(_SeaStrength * 0.5, 0.1) + lace * 0.35 - 0.12) * smoothstep(0.42, 0.62, lace) * gale);
                float2 local = float2(dot(p.xz - _WakePose.xy, float2(_WakePose.w, -_WakePose.z)), dot(p.xz - _WakePose.xy, _WakePose.zw));
                float behind = -local.y + 6.5, rush = saturate(_WakeMotion.x / 7);
                if (behind > 0 && behind < 75 && rush > 0.05)
                {
                    float side = abs(local.x - clamp(_WakeMotion.y * behind * behind * 0.5, -behind, behind)); // The trail follows the turn just made.
                    float spread = 1.6 + behind * 0.09, fade = exp(-behind / (10 + 22 * rush)) * rush;
                    float churn = (1 - smoothstep(spread * 0.4, spread, side)) * smoothstep(0.62 - fade * 0.3, 0.86 - fade * 0.24, lace + 0.08);
                    float arms = 1 - smoothstep(0.1, 0.55 + behind * 0.012, abs(side - 2.6 - behind * 0.24));
                    foam = max(foam, max(churn, arms * smoothstep(0.5, 0.78, lace + fade * 0.12) * 0.55) * saturate(fade * 1.7));
                }
                float bow = 9 - local.y;
                if (bow > 0 && bow < 16 && rush > 0.05) // Two curling lines thrown aside by the stem.
                {
                    float line1 = abs(abs(local.x) - (0.4 + min(bow, 5) * 0.62 + bow * 0.14));
                    foam = max(foam, (1 - smoothstep(0.05, 0.45, line1)) * smoothstep(0.42, 0.72, lace + 0.08) * (1 - bow / 16) * rush);
                }
                foam *= exp(-away / 170);
                color = lerp(color, half3(0.86, 0.92, 0.91) * (0.45 + 0.42 * sun.color * shade), saturate(foam) * 0.9);

                // Sun: a broad path towards it and separate sparks close by.
                float glint = saturate(dot(reflect(-view, n), sun.direction));
                float calm = 1 - saturate(_FogLevel);
                color += sun.color * shade * calm * (pow(glint, 60) * 0.12 + pow(glint, 700) * 1.6) * (_HighlightStrength * 2.2) * (1 - saturate(foam));

                half distanceFade = saturate(dot(offset, offset) / max(_OpaqueDistance * _OpaqueDistance, 1));
                half opacity = lerp(_Opacity, 1, max(max(fresnel, distanceFade), max(saturate(foam), 1 - shallow)));
                return half4(MixFog(color, input.fog), opacity);
            }
            ENDHLSL
        }
    }
}
