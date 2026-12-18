using UnityEngine;

/// <summary>Analytic height and dirt mask shared by the terrain mesh, grass field and prop placement.</summary>
public static class AnimeLandscape
{
    public const float FortZ = 32f;

    static float Ease(float a, float b, float x)
    {
        x = Mathf.Clamp01((x - a) / (b - a));
        return x * x * (3 - 2 * x);
    }

    public static float Height(float x, float z)
    {
        // A flat play corridor, with hills rising at the sides and behind the fort.
        float hill = Mathf.Max(Ease(13f, 46f, Mathf.Abs(x)), Ease(FortZ + 12f, FortZ + 60f, z));
        float rolling = Mathf.PerlinNoise(x * 0.035f + 40f, z * 0.035f + 12f) * 11f + Mathf.PerlinNoise(x * 0.012f + 5f, z * 0.012f + 90f) * 12f;
        return hill * rolling + Mathf.Clamp01(hill * 6f) * Mathf.PerlinNoise(x * 0.13f, z * 0.13f) * 0.7f;
    }

    public const float SeaLevel = -0.5f;

    /// <summary>Metres inland from the waterline; negative is under water. The sea lies behind and right of the fort.</summary>
    public static float Shore(float x, float z)
    {
        float right = 15.5f + Mathf.Sin(z * 0.11f + 1f) * 2.2f + Mathf.PerlinNoise(z * 0.09f, 3f) * 2f - x;
        float back = FortZ + 12f + Mathf.Sin(x * 0.13f) * 2f + Mathf.PerlinNoise(x * 0.07f, 8f) * 3f - Mathf.Max(0, -x - 14f) * 0.25f - z;
        float h = Mathf.Clamp01(0.5f + (back - right) / 10f); // rounded headland where the two coasts meet
        return Mathf.Lerp(back, right, h) - 10f * 0.5f * h * (1 - h);
    }

    public static float BeachHeight(float x, float z)
    {
        float shore = Shore(x, z);
        float sand = Mathf.Lerp(-0.5f, 0, Ease(0, 2.8f, shore)) + Mathf.Min(0, shore) * 0.13f;
        float dune = Ease(12f, 34f, -x) * Ease(1, 14, shore) * (1.5f + Mathf.PerlinNoise(x * 0.06f + 4, z * 0.06f) * 6f);
        float ripples = Ease(12f, 16f, Mathf.Abs(x)) * (Mathf.PerlinNoise(x * 0.3f, z * 0.3f) - 0.5f) * 0.3f * Ease(2, 6, shore);
        return Mathf.Max(sand + dune + ripples, -9f);
    }

    /// <summary>1 = dirt: launch pad, winding path, and the fort yard.</summary>
    public static float Dirt(float x, float z)
    {
        float pad = 1 - Ease(2.6f, 5.2f, new Vector2(x, (z + 0.8f) * 0.9f).magnitude);
        float yard = 1 - Ease(5.2f, 8f, new Vector2(x * 0.85f, (z - FortZ) * 1.2f).magnitude);
        float center = Mathf.Sin(z * 0.17f) * 2.2f;
        float path = z > 0 && z < FortZ ? 1 - Ease(0.9f, 2.3f, Mathf.Abs(x - center)) : 0;
        return Mathf.Max(pad, Mathf.Max(yard, path));
    }
}
