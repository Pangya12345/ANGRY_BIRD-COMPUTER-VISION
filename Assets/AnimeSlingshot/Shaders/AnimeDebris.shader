// Lit chips and splinters for mesh particles. Kept apart from the toon shader, whose extra vertex
// channels the particle system does not supply.
Shader "AnimeSlingshot/Debris"
{
    Properties { [HDR] _BaseColor ("Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            float4 _StageTint;
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target
            {
                Light l = GetMainLight();
                float h = dot(normalize(i.n), l.direction) * 0.5 + 0.5;
                return half4(_BaseColor.rgb * _StageTint.rgb * lerp(half3(0.45, 0.43, 0.52), l.color, smoothstep(0.2, 0.85, h)), 1);
            }
            ENDHLSL
        }
    }
}
