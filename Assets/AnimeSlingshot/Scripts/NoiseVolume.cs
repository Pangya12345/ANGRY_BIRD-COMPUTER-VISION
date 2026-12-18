using UnityEngine;

/// <summary>The table behind the painted patterns in browsers, see AnimeNoise.hlsl.</summary>
public static class NoiseVolume
{
#if UNITY_WEBGL && !UNITY_EDITOR
    const int Size = 64;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Make()
    {
        var table = new byte[Size * Size * Size];
        int at = 0;
        for (int z = 0; z < Size; z++)
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++) table[at++] = (byte)(Hash(x, y, z) * 255.99f);
        var volume = new Texture3D(Size, Size, Size, TextureFormat.R8, false) { name = "Noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        volume.SetPixelData(table, 0);
        volume.Apply(false, true);
        Shader.SetGlobalTexture("_NoiseVolume", volume);
    }

    /// <summary>As in the shader.</summary>
    static float Hash(float x, float y, float z)
    {
        x = Mathf.Repeat(x * 0.3183099f + 0.1f, 1) * 17;
        y = Mathf.Repeat(y * 0.3183099f + 0.1f, 1) * 17;
        z = Mathf.Repeat(z * 0.3183099f + 0.1f, 1) * 17;
        return Mathf.Repeat(x * y * z * (x + y + z), 1);
    }
#endif
}
