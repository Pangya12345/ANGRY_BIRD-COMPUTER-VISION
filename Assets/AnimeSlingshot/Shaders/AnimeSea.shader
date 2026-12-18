// Tropical water: depth tint and shoreline foam from baked water depth (UV0.x), noise ripples,
// sky reflection and a glittering sun path. Haze matches AnimeSlingshot/Toon.
Shader "AnimeSlingshot/Sea"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.35,0.9,0.82,1)
        _MidWater ("Mid", Color) = (0.06,0.58,0.68,1)
        _Deep ("Deep", Color) = (0.02,0.2,0.42,1)
        [HDR] _Foam ("Foam", Color) = (1.15,1.15,1.1,1)
        [HDR] _Glitter ("Sun Glitter", Color) = (4,3.2,2.2,1)
        _SkyLow ("Sky Near Horizon", Color) = (0.75,0.88,0.95,1)
        _SkyHigh ("Sky Overhead", Color) = (0.2,0.5,0.85,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-50" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _MidWater, _Deep, _Foam, _Glitter, _SkyLow, _SkyHigh;
            CBUFFER_END
            float4 _SunHaze, _HazeSun, _Mist;

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float depth : TEXCOORD1; };

            float Swell(float2 p)
            {
                return sin(p.x * 0.16 + p.y * 0.23 + _Time.y * 0.9) * 0.5 + sin(p.x * -0.21 + p.y * 0.34 + _Time.y * 1.25) * 0.3 + sin(p.y * 0.62 + p.x * 0.1 + _Time.y * 1.7) * 0.2;
            }

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.pos.xyz);
                o.depth = i.uv.x;
                float near = saturate(1 - distance(o.ws, _WorldSpaceCameraPos) / 200);
                o.ws.y += Swell(o.ws.xz) * 0.11 * near * saturate(i.uv.x + 0.4);
                o.cs = TransformWorldToHClip(o.ws);
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + 1), f.x), f.y);
            }
            float Ripple(float2 p)
            {
                float t = _Time.y;
                return Noise(p * 0.55 + t * float2(0.25, 0.4)) * 0.5 + Noise(p * float2(1.1, 1.5) - t * float2(0.5, 0.3)) * 0.3 + Noise(p * 3.1 + t * float2(0.6, -0.7)) * 0.13 + Noise(p * 6.7 - t * 0.9) * 0.07;
            }
            // Web of light lines, as under shallow tropical water.
            float Caustic(float2 p)
            {
                float t = _Time.y * 0.6;
                float2 w = p + float2(Noise(p * 1.3 + t), Noise(p * 1.3 + 9 - t)) * 0.9;
                float a = abs(Noise(w * 1.4 + t * 0.5) - 0.5), b = abs(Noise(w * 2.1 - t * 0.6 + 5) - 0.5);
                return pow(saturate(1 - min(a, b) * 7), 3);
            }

            half4 frag(V i) : SV_Target
            {
                float3 toEye = _WorldSpaceCameraPos - i.ws;
                float dist = length(toEye);
                float3 v = toEye / dist;
                float2 p = i.ws.xz;
                float calm = 1 / (1 + dist * 0.03);

                const float E = 0.09;
                float h = Ripple(p);
                float3 n = normalize(float3(h - Ripple(p + float2(E, 0)), E / (1.0 * calm + 0.07), h - Ripple(p + float2(0, E))));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float shadow = lerp(0.6, 1, l.shadowAttenuation);

                float d = max(i.depth + (h - 0.5) * 0.25, 0);
                half3 water = lerp(_Shallow.rgb, _MidWater.rgb, smoothstep(0.15, 1.6, d));
                water = lerp(water, _Deep.rgb, smoothstep(1.6, 9, d + (Noise(p * 0.03) - 0.5) * 3));
                water *= lerp(0.9, 1.1, h) * shadow;
                water += Caustic(p) * 0.4 * _Shallow.rgb * smoothstep(0.1, 0.5, d) * smoothstep(3, 0.8, d) * saturate(1.4 - dist / 70);

                float fres = 0.03 + 0.97 * pow(1 - saturate(dot(n, v)), 5);
                float3 r = reflect(-v, n);
                half3 sky = lerp(_SkyLow.rgb, _SkyHigh.rgb, saturate(r.y * 1.6));
                half3 c = lerp(water, sky, saturate(fres) * 0.72);

                // Glitter path below the visible sun.
                float3 s = normalize(_HazeSun.xyz);
                float along = saturate(dot(normalize(float3(-v.x, 0, -v.z)), normalize(float3(s.x, 0, s.z))));
                float spark = smoothstep(0.62, 0.8, Noise(p * float2(3.2, 4.4) * lerp(0.35, 1, calm) + _Time.y * float2(1.3, 1.7)) * 0.6 + h * 0.5);
                c += _Glitter.rgb * (spark * pow(along, 60) * 0.9 + pow(along, 14) * 0.035) * saturate(d);
                c += _Glitter.rgb * 0.5 * spark * step(0.93, Hash(floor(p * 2.5) + floor(_Time.y * 3))) * calm * saturate(d);

                // Foam: a lapping edge, two travelling lines, and whitecaps further out.
                float wash = sin(_Time.y * 0.8 + Noise(p * 0.12) * 5) * 0.09;
                float lace = Noise(p * 2.3 + _Time.y * 0.2) * 0.55 + Noise(p * 5.1 - _Time.y * 0.3) * 0.45;
                float edge = smoothstep(0.3 + wash, 0.02, i.depth - (lace - 0.5) * 0.3);
                float roll = frac(i.depth * 0.75 + _Time.y * 0.12 + Noise(p * 0.2) * 0.5);
                float lines = smoothstep(0.80, 0.97, roll) * smoothstep(1.0, 0.985, roll) * smoothstep(2.2, 0.4, i.depth) * smoothstep(0.35, 0.6, lace);
                float caps = smoothstep(0.71, 0.8, Ripple(p * 0.35 + 20)) * smoothstep(0.45, 0.65, lace) * smoothstep(2, 5, i.depth) * saturate(1.2 - dist / 160) * 0.6;
                float foam = saturate(edge + lines * 0.85 + caps);
                c = lerp(c, _Foam.rgb * shadow, foam);

                float a = saturate(max(smoothstep(-0.02, 1.1, i.depth) * 0.9 + 0.28, foam)) * smoothstep(-0.12, 0.03, i.depth + wash * 0.5);
                a = max(a, fres);
                a *= smoothstep(-0.12, 0.03, i.depth + wash * 0.5);

                float3 ray = -toEye;
                float range = max(unity_FogParams.w / max(unity_FogParams.z * -1, 1e-5), 1);
                float far = 1 - exp(-pow(dist / (range * 0.62), 1.5));
                float mist = _Mist.x * exp(-max(i.ws.y - _Mist.y, 0) / max(_Mist.z, 0.01)) * (1 - exp(-max(dist - 26, 0) / 70));
                float amount = saturate(1 - (1 - far) * (1 - saturate(mist)));
                float sun = pow(saturate(dot(ray / dist, _HazeSun.xyz)), 7);
                c = lerp(c, lerp(unity_FogColor.rgb, _SunHaze.rgb, sun * _SunHaze.a), amount);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
