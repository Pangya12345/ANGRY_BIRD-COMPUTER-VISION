// Unlit procedural VFX shapes for particles, trails and lines. Vertex colour tints, _Color may be HDR.
Shader "AnimeSlingshot/FX"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        // 0 glow, 1 star, 2 ring, 3 dots, 4 petal, 5 trail, 6 band, 7 shaft, 8 smoke, 9 fire, 10 scorch
        _Shape ("Shape Id", Float) = 0
        _Tiling ("Line Tiling", Float) = 1
        _Scroll ("Line Scroll", Float) = 0
        _DotAspect ("Dot Spacing / Width", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst Blend (One = additive)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha [_Dst]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Shape, _Tiling, _Scroll, _DotAspect, _Dst;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; o.col = i.col; return o; }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + 1), f.x), f.y);
            }

            half4 frag(V i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float r = length(p), a = 1, core = 0;
                if (_Shape < 0.5) { a = saturate(1 - r); a *= a; core = smoothstep(0.35, 0.2, r); }
                else if (_Shape < 1.5) // spiky comic star
                {
                    float ang = atan2(p.y, p.x);
                    float spike = abs(frac(ang * 8 / TWO_PI) - 0.5) * 2;
                    float alt = step(0.5, frac(ang * 4 / TWO_PI)) * 0.22;
                    float edge = lerp(0.34, 0.97 - alt, pow(spike, 1.6));
                    a = smoothstep(edge, edge - 0.03, r);
                    core = smoothstep(edge * 0.72, edge * 0.72 - 0.03, r);
                }
                else if (_Shape < 2.5) { a = smoothstep(0.74, 0.86, r) * smoothstep(0.98, 0.93, r); core = a * 0.4; }
                else if (_Shape < 3.5) // dots along a line
                {
                    float2 q = float2((frac(i.uv.x * _Tiling - _Time.y * _Scroll) * 2 - 1) * _DotAspect, p.y);
                    r = length(q);
                    a = smoothstep(0.9, 0.7, r);
                    core = smoothstep(0.6, 0.4, r);
                }
                else if (_Shape < 4.5) // sakura petal with a notch
                {
                    float2 q = p; q.x *= 1.5 + q.y * 0.5;
                    a = smoothstep(0.92, 0.86, length(q)) * smoothstep(0.0, 0.05, abs(p.x) + 0.78 - p.y);
                    core = saturate(p.y * 0.4);
                }
                else if (_Shape < 5.5) // energy ribbon
                {
                    float w = abs(p.y);
                    float streak = 0.75 + 0.25 * sin(i.uv.x * 40 - _Time.y * 30 + p.y * 6);
                    a = smoothstep(1, 0.25, w) * streak;
                    core = smoothstep(0.35, 0.12, w);
                }
                else if (_Shape > 9.5) // scorched ground: ragged soot with embers that cool as alpha falls
                {
                    float n = Noise(p * 3 + i.col.b * 20) * 0.6 + Noise(p * 9 + 4) * 0.4;
                    a = smoothstep(0.05, 0.6, (1 - r) * 1.3 + (n - 0.5) * 0.7) * smoothstep(1, 0.85, r) * smoothstep(0, 0.3, i.col.a) * 0.8;
                    float ember = smoothstep(0.55, 0.75, Noise(p * 14 + 2)) * smoothstep(0.55, 1, i.col.a) * smoothstep(0.8, 0.2, r);
                    return half4(half3(0.035, 0.026, 0.024) + half3(4, 0.9, 0.12) * ember, a);
                }
                else if (_Shape > 8.5) // fire: alpha is the life left, blue is a per-particle seed
                {
                    float life = i.col.a;
                    float2 q = p * 1.7 + i.col.b * 37;
                    float n = Noise(q + _Time.y * 0.7) * 0.5 + Noise(q * 2.3 - _Time.y * 1.1) * 0.3 + Noise(q * 5.1) * 0.2;
                    float body = saturate(1 - r) * 1.5 + (n - 0.5) * 1.5 - (1 - life) * 1.15;
                    a = smoothstep(0.08, 0.3, body) * smoothstep(1, 0.85, r);
                    float heat = saturate(body * 0.8) * lerp(0.35, 1.25, life);
                    half3 fire = lerp(half3(0.05, 0.03, 0.03), half3(1.3, 0.16, 0.03), smoothstep(0.08, 0.28, heat));
                    fire = lerp(fire, half3(3.4, 1.05, 0.14), smoothstep(0.24, 0.5, heat));
                    fire = lerp(fire, half3(6, 4.1, 1.7), smoothstep(0.5, 0.95, heat));
                    return half4(fire, a * 0.95);
                }
                else if (_Shape > 7.5) // billowing smoke, lit on one side
                {
                    float n = Noise(p * 2.2 + 7) * 0.55 + Noise(p * 4.7 + 3) * 0.3 + Noise(p * 10) * 0.15;
                    a = smoothstep(0.12, 0.75, saturate(1 - r) * 1.5 + (n - 0.5) * 1.1) * smoothstep(1, 0.8, r) * 0.72;
                    i.col.rgb *= lerp(0.62, 1.06, saturate(0.5 + p.y * 0.4 + (n - 0.5) * 1.4));
                }
                else if (_Shape > 6.5) // sun shaft: soft edges, fades toward the ground, slowly breathing
                {
                    a = smoothstep(1, 0.2, abs(p.x)) * smoothstep(0, 0.35, i.uv.y) * smoothstep(1, 0.75, i.uv.y);
                    a *= 0.75 + 0.25 * sin(_Time.y * 0.6 + i.col.r * 40);
                }
                else { a = smoothstep(1, 0.8, abs(p.y)); core = smoothstep(0.5, 0.2, abs(p.y)) * 0.4; }

                half4 c = _Color * i.col;
                c.rgb = lerp(c.rgb, max(c.rgb, Max3(c.r, c.g, c.b).xxx), core * 0.65);
                c.a = saturate(c.a * a);
                return c;
            }
            ENDHLSL
        }
    }
}
