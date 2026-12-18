// Smooth random patterns shared by the Anime Slingshot shaders.
// Browsers look them up in a small table filled by NoiseVolume.cs, which is several times faster than computing them for every pixel.
#ifndef ANIME_NOISE
#define ANIME_NOISE

float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float Hash3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

#if defined(SHADER_API_GLES3)

Texture3D _NoiseVolume;
SamplerState sampler_NoiseVolume;

float Noise3(float3 p)
{
    float3 i = floor(p), f = p - i;
    return _NoiseVolume.SampleLevel(sampler_NoiseVolume, (i + f * f * (3 - 2 * f) + 0.5) / 64, 0).r;
}
float Noise(float2 p) { return Noise3(float3(p, 11)); }

#else

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + 1), f.x), f.y);
}
float Noise3(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1,0,0)), f.x), lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x), lerp(Hash3(i + float3(0,1,1)), Hash3(i + 1), f.x), f.y), f.z);
}

#endif
#endif
