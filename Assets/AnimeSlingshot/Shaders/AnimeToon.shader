// Stylised cinematic shader for URP: soft wrapped light, sky/ground ambient, procedural surface detail,
// backlit foliage, sun-tinted haze with valley mist, and an optional ink outline (smooth normals in the tangent).
Shader "AnimeSlingshot/Toon"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1,1,1,1)
        _ShadowColor ("Shadow Tint", Color) = (0.62,0.59,0.66,1)
        _DeepShadowColor ("Deep Shadow Tint", Color) = (0.46,0.43,0.53,1)
        _Threshold ("Shadow Threshold", Range(0,1)) = 0.5
        _Softness ("Band Softness", Range(0.001,0.3)) = 0.02
        [HDR] _RimColor ("Rim Color", Color) = (1,0.95,0.8,1)
        _RimSize ("Rim Size", Range(0,1)) = 0.3
        _RimStrength ("Rim Strength", Range(0,2)) = 0.5
        _SpecSize ("Specular Size", Range(0,1)) = 0.1
        _SpecStrength ("Specular Strength", Range(0,2)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,0)
        // 0 none, 1 wood, 2 stone, 3 ground, 4 cloth, 5 tiles, 6 crystal, 7 foliage, 8 mountain
        _Pattern ("Pattern Id", Float) = 0
        _PatternColor ("Pattern Color", Color) = (0.5,0.3,0.2,1)
        _PatternColor2 ("Pattern Color 2", Color) = (0.4,0.6,0.3,1)
        _PatternScale ("Pattern Scale", Float) = 1
        _SnowBias ("Moss / Snow Bias", Range(-0.5,0.5)) = 0
        _OutlineColor ("Outline Color", Color) = (0.13,0.07,0.12,1)
        _OutlineWidth ("Outline Width", Range(0,8)) = 2
        _Wind ("Wind Strength", Float) = 0
        _FogAmount ("Haze Amount", Range(0,1)) = 1
        [NoScaleOffset] _Palette ("Cast Palette", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _ShadowColor, _DeepShadowColor, _RimColor, _EmissionColor;
            half4 _PatternColor, _PatternColor2, _OutlineColor;
            float _Threshold, _Softness, _RimSize, _RimStrength, _SpecSize, _SpecStrength;
            float _Pattern, _PatternScale, _OutlineWidth, _Wind, _FogAmount, _SnowBias;
            float _SrcBlend, _DstBlend, _ZWrite, _Cull;
        CBUFFER_END

        // With _PALETTE one material draws a whole character: each corner names a column of this table, made by AnimeSceneBuilder.Palette.cs.
        Texture2D<float4> _Palette;
        float4 FromPalette(float column, int row) { return _Palette.Load(int3(column + 0.5, row, 0)); }

        // Set by GameModes for the whole scene; unset (0) means no tint.
        float4 _StageTint;
        half3 StageTint() { return dot(_StageTint.rgb, 1) > 0 ? _StageTint.rgb : 1; }
        float4 _AmbientSky, _AmbientGround, _SunHaze, _HazeSun, _Mist; // _Mist: density, base height, falloff height
        float4 _BlastAt, _BlastColor; // set by AnimeVFX while an explosion lights the scene; w = reach

        #include "AnimeNoise.hlsl"
        float Fbm(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.1 + 7.3) * 0.3 + Noise(p * 4.3 + 1.7) * 0.15; }

        // Vertex colour alpha is "stiffness": 1 = rigid, 0 = sways fully.
        float3 ApplyWind(float3 ws, float stiffness)
        {
            float w = (1 - stiffness) * _Wind;
            float gust = sin(_Time.y * 1.7 + ws.x * 0.35 + ws.z * 0.22) + 0.4 * sin(_Time.y * 4.1 + ws.x * 1.3);
            ws.x += gust * w;
            ws.z += gust * w * 0.4;
            return ws;
        }

        float Fbm3(float3 p) { return Noise3(p) * 0.5 + Noise3(p * 2.03 + 5) * 0.28 + Noise3(p * 4.1 + 11) * 0.15 + Noise3(p * 8.3 + 3) * 0.07; }

        #if defined(SHADER_API_GLES3) // browsers: the two broad layers carry the relief, the fine ones cost as much again
        float ReliefNoise(float3 p) { return Noise3(p) * 0.6 + Noise3(p * 2.03 + 5) * 0.4; }
        #else
        float ReliefNoise(float3 p) { return Fbm3(p); }
        #endif

        // Distance haze plus mist pooling in low ground; both glow toward the sun.
        half3 ApplyHaze(half3 c, float3 ws)
        {
            float3 ray = ws - _WorldSpaceCameraPos;
            float d = length(ray);
            float range = max(unity_FogParams.w / max(unity_FogParams.z * -1, 1e-5), 1); // linear fog end distance
            float far = 1 - exp(-pow(d / (range * 0.62), 1.5));
            float mist = _Mist.x * exp(-max(ws.y - _Mist.y, 0) / max(_Mist.z, 0.01)) * (1 - exp(-max(d - 26, 0) / 70));
            float amount = saturate(1 - (1 - far) * (1 - saturate(mist))) * _FogAmount;
            float sun = pow(saturate(dot(ray / max(d, 0.001), _HazeSun.xyz)), 7);
            return lerp(c, lerp(unity_FogColor.rgb, _SunHaze.rgb, sun * _SunHaze.a), amount);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma shader_feature_local _PALETTE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A
            {
                float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float3 rest : TEXCOORD2; half4 col : COLOR;
                #if _PALETTE
                float2 column : TEXCOORD1;
                #endif
            };
            struct V
            {
                float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float3 os : TEXCOORD3; half4 col : COLOR;
                #if _PALETTE
                nointerpolation float4 paint0 : TEXCOORD4; nointerpolation float4 paint1 : TEXCOORD5; nointerpolation float4 paint2 : TEXCOORD6;
                nointerpolation float4 paint3 : TEXCOORD7; nointerpolation float4 paint4 : TEXCOORD8;
                #endif
            };

            V vert(A i)
            {
                V o;
                o.os = i.rest; // unposed position, so patterns do not swim on skinned meshes
                o.ws = ApplyWind(TransformObjectToWorld(i.pos.xyz), i.col.a);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n);
                o.uv = i.uv;
                o.col = i.col;
                #if _PALETTE
                o.paint0 = FromPalette(i.column.x, 0);
                o.paint1 = FromPalette(i.column.x, 1);
                o.paint2 = FromPalette(i.column.x, 2);
                o.paint3 = FromPalette(i.column.x, 3);
                o.paint4 = FromPalette(i.column.x, 4);
                #endif
                return o;
            }

            // Surface relief from 3D noise, so light catches grain, chips and pebbles.
            float3 Relief(float3 n, float3 os, float3 ws, float dist)
            {
                float amp = 0, scale = 1;
                float3 p = os;
                if (_Pattern > 0.5 && _Pattern < 1.5) { amp = 0.16; scale = 9; }
                else if (_Pattern > 1.5 && _Pattern < 2.5) { amp = 0.55; scale = 4.5 * _PatternScale; }
                else if (_Pattern > 2.5 && _Pattern < 3.5) { amp = 0.22; scale = 2.2; p = ws; }
                else if (_Pattern > 7.5) { amp = 1.1; scale = 0.11 * _PatternScale; p = ws; dist = 0; }
                amp *= saturate(1.2 - dist / 70);
                if (amp < 0.01) return n;
                p *= scale;
                const float e = 0.12;
                float h = ReliefNoise(p);
                float3 g = float3(ReliefNoise(p + float3(e,0,0)), ReliefNoise(p + float3(0,e,0)), ReliefNoise(p + float3(0,0,e))) - h;
                if (_Pattern < 2.5) g = TransformObjectToWorldDir(g, false);
                return normalize(n - (g - n * dot(g, n)) / e * amp);
            }

            half3 Paint(half3 c, float2 uv, float3 ws, float3 os, float3 n)
            {
                if (_Pattern < 0.5) return c;
                float2 p = uv * _PatternScale;
                if (_Pattern < 1.5) // wood: wavy grain lines along U, plus broad brush variation
                {
                    float warp = Noise(p * float2(1.2, 3)) * 1.6;
                    float lines = frac(p.y * 5 + warp);
                    float g = smoothstep(0.80, 0.86, lines) * smoothstep(0.25, 0.45, Noise(p * float2(2.5, 9) + 3));
                    c *= 0.86 + 0.3 * Noise(p * float2(0.8, 6) + 11);
                    return lerp(c, _PatternColor.rgb, g * 0.75);
                }
                if (_Pattern < 2.5) // stone: blotches, cracks, moss creeping over upward faces
                {
                    c *= 0.68 + 0.62 * Fbm3(os * _PatternScale * 2.6);
                    float crack = abs(Fbm3(os * _PatternScale * 1.3 + 4) - 0.5);
                    c = lerp(lerp(_PatternColor.rgb, c, 0.35), c, smoothstep(0.0, 0.014, crack));
                    float moss = n.y * 0.62 + Fbm3(os * _PatternScale * 2 + 20) * 0.75 + _SnowBias;
                    return lerp(c, _PatternColor2.rgb * (0.8 + 0.4 * Noise3(os * 9)), smoothstep(0.80, 0.98, moss) * 0.9);
                }
                if (_Pattern < 3.5) // ground: painted grass bands, uv.x is the dirt mask
                {
                    float2 w = ws.xz;
                    float big = Fbm(w * 0.07);
                    c = lerp(c, _PatternColor2.rgb, smoothstep(0.32, 0.62, big) * 0.8);
                    c *= 0.82 + 0.36 * Fbm(w * 0.5 + 30);
                    c *= 0.9 + 0.2 * Noise(w * 6);
                    c = lerp(c, _PatternColor.rgb * 0.82, smoothstep(0.93, 0.8, n.y)); // bare earth on slopes
                    float edge = uv.x + (Fbm(w * 1.3) - 0.5) * 0.55;
                    half3 dirt = _PatternColor.rgb;
                    dirt *= 0.78 + 0.4 * Fbm(w * 1.7 + 5);
                    dirt *= 0.92 + 0.16 * Noise(w * 13);
                    return lerp(c, dirt, smoothstep(0.40, 0.62, edge));
                }
                if (_Pattern < 4.5) // cloth: diagonal wrap bands
                {
                    float s = frac(p.y * 6 + p.x * 2);
                    c = lerp(c, c * 0.86, step(0.5, Noise(p * 22)) * 0.6);
                    return lerp(c, _PatternColor.rgb, step(0.84, s));
                }
                if (_Pattern < 5.5) // roof tiles: ribs down the slope and stepped rows
                {
                    float rib = abs(frac(p.x * 2.2) - 0.5) * 2;
                    float row = frac(p.y * 2.6);
                    c = lerp(c, c * 1.18, step(0.62, rib));
                    c = lerp(c, _PatternColor.rgb, step(rib, 0.16));
                    return lerp(c, _PatternColor.rgb, step(row, 0.12) * 0.8);
                }
                if (_Pattern < 6.5) // crystal: bright diagonal reflection streaks
                {
                    float s = frac((p.x + p.y) * 0.7 + 0.15);
                    float streak = step(0.55, s) * step(s, 0.68) + step(0.73, s) * step(s, 0.77);
                    return lerp(c, _PatternColor.rgb, streak * 0.8);
                }
                if (_Pattern > 7.5) // mountain: strata, scree and snow on the gentler faces
                {
                    float3 q = ws * 0.045 * _PatternScale;
                    c *= 0.62 + 0.7 * Fbm3(q * float3(1, 2.6, 1));
                    float cover = n.y * 0.9 + Fbm3(q * 2.2 + 9) * 0.5 + saturate((ws.y - _PatternColor.a * 100) * 0.02) * 0.35;
                    return lerp(c, _PatternColor2.rgb, smoothstep(0.88, 1.0, cover) * _PatternColor2.a);
                }
                float leaf = Fbm3(ws * 1.1); // foliage: broad drifts of lighter and darker leaves
                c = lerp(c, _PatternColor2.rgb, smoothstep(0.48, 0.68, leaf) * 0.6);
                return lerp(c, _PatternColor.rgb, smoothstep(0.50, 0.32, leaf) * 0.6);
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 toEye = _WorldSpaceCameraPos - i.ws;
                float dist = length(toEye);
                float3 v = toEye / max(dist, 0.001);
                float4 shadowAt = TransformWorldToShadowCoord(i.ws);
                Light l = GetMainLight(shadowAt);

                #if _PALETTE
                half3 albedo = i.paint0.rgb * i.col.rgb, shadowTint = i.paint1.rgb, deepTint = i.paint2.rgb, rimTint = i.paint3.rgb, glow = i.paint4.rgb;
                float threshold = i.paint0.a, softness = i.paint1.a, specStrength = i.paint2.a, specSize = i.paint3.a;
                #else
                half3 albedo = Paint(_BaseColor.rgb, i.uv, i.ws, i.os, n) * i.col.rgb;
                half3 shadowTint = _ShadowColor.rgb, deepTint = _DeepShadowColor.rgb, rimTint = _RimColor.rgb * _RimStrength, glow = _EmissionColor.rgb;
                float threshold = _Threshold, softness = _Softness, specStrength = _SpecStrength, specSize = _SpecSize;
                n = Relief(n, i.os, i.ws, dist);
                #endif

                // Wrapped light with a soft shoulder instead of hard bands.
                float soft = max(softness, 0.24);
                float h = dot(n, l.direction) * 0.5 + 0.5;
                float lit = smoothstep(threshold - soft, threshold + soft, h) * l.shadowAttenuation;
                float deep = smoothstep(0.05, 0.55, h);

                half3 sky = dot(_AmbientSky.rgb, 1) > 0 ? _AmbientSky.rgb : 1, earth = dot(_AmbientGround.rgb, 1) > 0 ? _AmbientGround.rgb : 1;
                half3 shade = albedo * lerp(deepTint, shadowTint, deep) * lerp(earth, sky, n.y * 0.5 + 0.5);
                half3 c = lerp(shade, albedo * l.color, lit);

                // Sunlight glowing through leaves and grass when looking toward the sun.
                float through = pow(saturate(dot(-v, l.direction) * 0.5 + 0.5), 3) * saturate(_Wind * 10);
                c += albedo * l.color * through * 0.55 * lerp(0.25, 1, l.shadowAttenuation);

                float fres = pow(1 - saturate(dot(n, v)), 4);
                float rim = fres * lerp(0.3, 1, lit);
                c += lerp(albedo, 1, 0.25) * rimTint * sky * rim * 0.55;

                float nh = saturate(dot(n, normalize(l.direction + v)));
                float gloss = lerp(220, 14, specSize);
                c += l.color * (pow(nh, gloss) * (gloss + 8) * 0.02 * specStrength * lit);

                float3 toBlast = _BlastAt.xyz - i.ws;
                float flash = saturate(1 - dot(toBlast, toBlast) / max(_BlastAt.w * _BlastAt.w, 0.01));
                half3 blast = albedo * _BlastColor.rgb * (flash * flash * saturate(dot(n, normalize(toBlast + 1e-4)) * 0.7 + 0.45));

                c = c * StageTint() + blast + glow * (1 + rim);
                half a = saturate(_BaseColor.a + (_DstBlend > 0.5 ? rim * 0.45 : 0));
                return half4(ApplyHaze(c, i.ws), a);
            }
            ENDHLSL
        }

        Pass
        {
            // URP draws SRPDefaultUnlit passes together with the forward pass, so no renderer feature is needed.
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _PALETTE

            struct A
            {
                float4 pos : POSITION; float3 n : NORMAL; float3 smoothN : TANGENT; half4 col : COLOR;
                #if _PALETTE
                float2 column : TEXCOORD1;
                #endif
            };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; nointerpolation half3 ink : TEXCOORD1; };

            V vert(A i)
            {
                V o;
                float3 n = dot(i.smoothN, i.smoothN) > 0.01 ? i.smoothN : i.n;
                float width = _OutlineWidth;
                o.ink = _OutlineColor.rgb;
                #if _PALETTE
                float4 pen = FromPalette(i.column.x, 5);
                o.ink = pen.rgb;
                width = pen.a;
                #endif
                o.ws = ApplyWind(TransformObjectToWorld(i.pos.xyz), i.col.a);
                float3 wn = TransformObjectToWorldNormal(n);
                float dist = distance(o.ws, _WorldSpaceCameraPos);
                // Roughly constant pixel width up close, thinning out with distance.
                o.ws += wn * width * 0.00115 * min(dist, 8 + dist * 0.35);
                o.cs = width > 0 ? TransformWorldToHClip(o.ws) : float4(0, 0, -10, 1); // parts without ink: out of the picture
                return o;
            }
            half4 frag(V i) : SV_Target { return half4(ApplyHaze(i.ink, i.ws), 1); }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; };
            float4 vert(A i) : SV_POSITION
            {
                float3 ws = ApplyWind(TransformObjectToWorld(i.pos.xyz), i.col.a);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, TransformObjectToWorldNormal(i.n), _LightDirection));
                return ApplyShadowClamping(cs);
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float4 pos : POSITION; half4 col : COLOR; };
            float4 vert(A i) : SV_POSITION { return TransformWorldToHClip(ApplyWind(TransformObjectToWorld(i.pos.xyz), i.col.a)); }
            half4 frag(float4 cs : SV_POSITION) : SV_Target { return cs.z; }
            ENDHLSL
        }
    }
}
