Shader "TradeWinds/SprayDrop"
{
    Properties { _BaseMap ("Shape", 2D) = "white" {} _BaseColor ("Colour", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; half fog : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o; float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p); o.uv = v.uv; o.color = v.color * _BaseColor; o.fog = ComputeFogFactor(o.positionCS.z);
                o.color.a *= saturate((distance(p, _WorldSpaceCameraPos) - 0.4) / 1.6); // Never a wall of water across the lens.
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = i.color; c.a *= SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a;
                return half4(MixFog(c.rgb, i.fog), c.a);
            }
            ENDHLSL
        }
    }
}
