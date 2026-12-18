// Painterly skybox: gradient, sun glow, and two cloud layers lit from the sun with silver linings.
Shader "AnimeSlingshot/Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.05,0.25,0.72,1)
        _Mid ("Mid", Color) = (0.14,0.56,0.92,1)
        _Low ("Low", Color) = (0.42,0.85,0.93,1)
        _Horizon ("Horizon", Color) = (0.96,0.93,0.88,1)
        [HDR] _SunColor ("Sun", Color) = (3,2.5,1.7,1)
        _SunDir ("Sun Direction", Vector) = (-0.55,0.5,0.7,0)
        _Disc ("Disc Edge (cosine)", Range(0.99,1)) = 0.9995
        _Stars ("Stars", Range(0,1)) = 0
        [HDR] _Aurora ("Aurora", Color) = (0,0,0,0)
        [HDR] _CloudColor ("Cloud Lit", Color) = (1,0.99,0.97,1)
        _CloudDark ("Cloud Shade", Color) = (0.6,0.65,0.8,1)
        _Cover ("Cloud Cover", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Mid, _Low, _Horizon, _SunColor, _CloudColor, _CloudDark, _Aurora;
                float4 _SunDir;
                float _Disc, _Stars, _Cover;
            CBUFFER_END

            struct V { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.cs = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + 1), f.x), f.y);
            }
            float Fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 5; k++) { s += a * Noise(p); p = p * 2.07 + 13.1; a *= 0.5; } return s; }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = saturate(d.y);
                half3 c = lerp(_Horizon.rgb, _Low.rgb, smoothstep(0.0, 0.12, y));
                c = lerp(c, _Mid.rgb, smoothstep(0.08, 0.34, y));
                c = lerp(c, _Zenith.rgb, smoothstep(0.30, 0.85, y));

                float s = saturate(dot(d, normalize(_SunDir.xyz)));
                if (_Stars > 0)
                {
                    float2 g = float2(atan2(d.x, d.z) * 60, d.y * 75), cell = floor(g);
                    float seed = Hash(cell);
                    float2 at = frac(g) - 0.5 - (float2(Hash(cell + 7), Hash(cell + 19)) - 0.5) * 0.6;
                    float twinkle = 0.65 + 0.35 * sin(_Time.y * 2.5 + seed * 90);
                    c += step(0.86, seed) * smoothstep(0.16, 0.04, length(at)) * twinkle * _Stars * smoothstep(0.02, 0.2, y) * 1.6;
                }
                if (_Aurora.a > 0)
                {
                    // Two waving curtains: bright lower hem, long soft rays above.
                    float ang = atan2(d.x, d.z);
                    for (int k = 0; k < 2; k++)
                    {
                        float hem = 0.2 + k * 0.1 + 0.06 * sin(ang * 3.1 + k * 2 + _Time.y * 0.12) + 0.03 * sin(ang * 8.3 - _Time.y * 0.2);
                        float h = (d.y - hem) / (0.34 - k * 0.08);
                        float rays = 0.45 + 0.55 * Noise(float2(ang * 34 + k * 9 + _Time.y * 0.25, 2));
                        float veil = smoothstep(-0.04, 0.05, h) * exp(-max(h, 0) * 3.2) * rays * (0.4 + 0.6 * Noise(float2(ang * 2.4 + k * 5 - _Time.y * 0.05, 8)));
                        c += lerp(_Aurora.rgb, _Aurora.brg, saturate(h * 1.3)) * veil * _Aurora.a;
                    }
                }
                c += _SunColor.rgb * (smoothstep(_Disc, _Disc + 0.0002, s) * 1.2 + pow(s, 90) * 0.22 + pow(s, 9) * 0.09);

                // Clouds on a flat ceiling. Density is sampled again toward the sun to find the lit side.
                float2 uv = d.xz / (y + 0.16) * 1.15 + float2(_Time.y * 0.004, 3.7);
                float2 toSun = normalize(_SunDir.xz) * 0.16;
                float2 curl = float2(Fbm(uv * 1.7), Fbm(uv * 1.7 + 31)) * 0.45;
                float edge = 1 - _Cover;
                float here = Fbm(uv * float2(1, 1.25) + curl), there = Fbm((uv + toSun) * float2(1, 1.25) + curl);
                float dens = smoothstep(edge, edge + 0.2, here);
                float light = saturate(0.5 + (here - there) * 3.4) * lerp(1, 0.55, smoothstep(edge + 0.1, edge + 0.42, here));
                float lining = pow(s, 6) * (1 - dens) * 1.6 + pow(s, 24) * 0.8;
                half3 cloud = lerp(_CloudDark.rgb, _CloudColor.rgb, light) + _SunColor.rgb * lining * 0.22;
                cloud = lerp(_Low.rgb, cloud, smoothstep(0.02, 0.2, y)); // distant clouds sink into the haze
                c = lerp(c, cloud, dens * smoothstep(0.015, 0.1, y) * 0.94);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
