using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Paints the festival-themed UI sprites from signed distance fields: glossy lacquer buttons with a gold
/// rim, round mode medals with ribbon banners, and icons. Everything is original and generated here.
/// </summary>
public static class UiArt
{
    const string Folder = "Assets/AnimeSlingshot/UI";
    static readonly Color Ink = new Color(0.17f, 0.07f, 0.16f), GoldLight = new Color(1f, 0.93f, 0.62f), GoldDark = new Color(0.83f, 0.52f, 0.16f);

    // ---------------------------------------------------------------- distance fields (pixels, y up)

    static float Box(Vector2 p, Vector2 half, float r)
    {
        var q = new Vector2(Mathf.Abs(p.x) - half.x + r, Mathf.Abs(p.y) - half.y + r);
        return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
    }

    static float Segment(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        Vector2 ab = b - a;
        return (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude - r;
    }

    static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float Side(Vector2 s, Vector2 e) { Vector2 d = (e - s).normalized; return Vector2.Dot(p - s, new Vector2(-d.y, d.x)); }
        float sign = Mathf.Sign((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
        return -Mathf.Min(Side(a, b) * sign, Mathf.Min(Side(b, c) * sign, Side(c, a) * sign));
    }

    static float Cover(float d) => Mathf.Clamp01(0.5f - d);

    static Color Over(Color under, Color top, float a)
    {
        a *= top.a;
        float outA = a + under.a * (1 - a);
        if (outA <= 0) return Color.clear;
        Color c = (top * a + under * (under.a * (1 - a))) / outA;
        c.a = outA;
        return c;
    }

    static Sprite Paint(string name, int w, int h, Vector4 border, Func<Vector2, Color> pixel)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/AnimeSlingshot", "UI");
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, pixel(new Vector2(x + 0.5f - w * 0.5f, y + 0.5f - h * 0.5f)));
        string path = $"{Folder}/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        if (settings.textureType != TextureImporterType.Sprite || settings.spriteBorder != border)
        {
            settings.ApplyTextureType(TextureImporterType.Sprite);
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = border;
            settings.alphaIsTransparency = true;
            settings.mipmapEnabled = true;
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ---------------------------------------------------------------- shapes

    /// <summary>Lacquer surface: shadow, ink line, gold bevel, coloured dome, gloss and bottom glow.</summary>
    static Color Lacquer(Func<Vector2, float> shape, Vector2 p, float halfHeight, Color top, Color bottom, float rim)
    {
        float d = shape(p), v = Mathf.Clamp01(p.y / halfHeight * 0.5f + 0.5f);
        Color c = Color.clear;
        c = Over(c, new Color(0.1f, 0.03f, 0.12f, 0.5f), Mathf.Clamp01(0.5f - (shape(p + Vector2.up * 7) - 1) / 7f)); // soft drop shadow
        c = Over(c, Ink, Cover(d));
        c = Over(c, Color.Lerp(GoldDark, GoldLight, Mathf.SmoothStep(0, 1, v)), Cover(d + 5));
        c = Over(c, Color.Lerp(GoldLight, GoldDark, Mathf.SmoothStep(0, 1, v)), Cover(d + 5 + rim * 0.62f)); // inner bevel is lit the other way
        c = Over(c, Ink, Cover(d + 5 + rim));
        float inner = d + 8 + rim;
        c = Over(c, Color.Lerp(bottom, top, Mathf.SmoothStep(0, 1, v)), Cover(inner));
        c = Over(c, Color.Lerp(bottom, Color.white, 0.45f), Cover(inner) * Mathf.Clamp01(1 + inner / 16f) * (1 - v) * 0.7f); // bounce light
        float gloss = Mathf.Max(inner + 6, -(p.y - halfHeight * 0.08f - p.x * p.x * 0.0006f));
        c = Over(c, Color.white, Cover(gloss) * Mathf.Lerp(0.1f, 0.5f, v));
        return c;
    }

    public static Sprite Round(string name, Color top, Color bottom) =>
        Paint("Round" + name, 160, 160, Vector4.zero, p => Lacquer(q => (q - Vector2.up * 4).magnitude - 70, p, 70, top, bottom, 8));

    public static Sprite Pill(string name, Color top, Color bottom) =>
        Paint("Pill" + name, 200, 130, new Vector4(64, 60, 64, 60), p => Lacquer(q => Box(q - Vector2.up * 4, new Vector2(92, 54), 46), p, 54, top, bottom, 7));

    public static Sprite Frame(string name, Color top, Color bottom) =>
        Paint("Frame" + name, 200, 200, new Vector4(60, 60, 60, 60), p =>
        {
            float Shape(Vector2 q) => Box(q - Vector2.up * 4, new Vector2(92, 90), 34);
            float d = Shape(p), v = Mathf.Clamp01(p.y / 180f + 0.5f);
            Color c = Over(Color.clear, new Color(0.1f, 0.03f, 0.12f, 0.5f), Mathf.Clamp01(0.5f - Shape(p + Vector2.up * 7) / 7f));
            c = Over(c, Ink, Cover(d));
            c = Over(c, Color.Lerp(GoldDark, GoldLight, v), Cover(d + 5));
            c = Over(c, Ink, Cover(d + 14));
            return Over(c, Color.Lerp(bottom, top, v), Cover(d + 17));
        });

    /// <summary>Big gold-rimmed medal; the photo is laid over the dark centre.</summary>
    public static Sprite Medal(string name, Color accent) => Paint("Medal" + name, 440, 440, Vector4.zero, p =>
    {
        Vector2 q = p - Vector2.up * 6;
        float d = q.magnitude - 205, v = Mathf.Clamp01(q.y / 410 + 0.5f), angle = Mathf.Atan2(q.y, q.x);
        Color c = Over(Color.clear, new Color(0.1f, 0.03f, 0.12f, 0.55f), Mathf.Clamp01(0.5f - ((q + Vector2.up * 12).magnitude - 205) / 12f));
        c = Over(c, Ink, Cover(d));
        c = Over(c, Color.Lerp(GoldDark, GoldLight, Mathf.SmoothStep(0, 1, v)), Cover(d + 6));
        c = Over(c, Color.Lerp(accent, Color.black, 0.45f), Cover(d + 15));
        c = Over(c, Color.Lerp(Color.Lerp(accent, Color.black, 0.2f), Color.Lerp(accent, Color.white, 0.35f), v), Cover(d + 18));
        float step = Mathf.PI * 2 / 24, near = Mathf.Round(angle / step) * step; // gold studs around the coloured band
        c = Over(c, GoldLight, Cover((q - new Vector2(Mathf.Cos(near), Mathf.Sin(near)) * 177).magnitude - 4.5f));
        c = Over(c, Color.Lerp(GoldLight, GoldDark, Mathf.SmoothStep(0, 1, v)), Cover(d + 37));
        return Over(c, Ink, Cover(d + 45));
    });

    /// <summary>Festival ribbon with folded swallow tails.</summary>
    public static Sprite Ribbon(string name, Color color) => Paint("Ribbon" + name, 480, 130, Vector4.zero, p =>
    {
        float Arc(float x) => -x * x * 0.00032f + 8; // gentle smile
        Vector2 q = new Vector2(p.x, p.y - Arc(p.x) - 6), m = new Vector2(Mathf.Abs(q.x), q.y);
        float band = Box(q, new Vector2(176, 37), 7);
        Vector2 u = m - new Vector2(190, -19);
        float tail = Mathf.Max(Box(u, new Vector2(42, 31), 3), u.x - 16 - Mathf.Abs(u.y) * 0.8f);
        Color c = Over(Color.clear, new Color(0.1f, 0.03f, 0.12f, 0.5f), Mathf.Clamp01(0.5f - Mathf.Min(band, tail) / 7f) * 0.8f);
        c = Over(c, Ink, Cover(tail - 4));
        c = Over(c, Color.Lerp(color, Color.black, m.x < 188 ? 0.62f : 0.3f), Cover(tail));
        c = Over(c, Ink, Cover(band - 4));
        c = Over(c, Color.Lerp(Color.Lerp(color, Color.black, 0.22f), Color.Lerp(color, Color.white, 0.28f), q.y / 74f + 0.5f), Cover(band));
        c = Over(c, GoldLight, Cover(Mathf.Abs(Mathf.Abs(q.y) - 30) - 1.4f) * Cover(band + 2));
        return Over(c, Color.white, Cover(Mathf.Max(band + 9, -q.y + 4)) * 0.16f);
    });

    /// <summary>Puffy gold star, or an empty socket.</summary>
    public static Sprite Star(bool on) => Paint(on ? "StarOn" : "StarOff", 96, 96, Vector4.zero, p =>
    {
        float a = Mathf.Repeat(Mathf.Atan2(p.x, p.y), Mathf.PI * 0.4f) - Mathf.PI * 0.2f; // five-fold fold, tip at the edges
        var q = new Vector2(Mathf.Abs(Mathf.Sin(Mathf.PI * 0.2f - Mathf.Abs(a))), Mathf.Cos(Mathf.PI * 0.2f - Mathf.Abs(a))) * p.magnitude;
        Vector2 tip = new Vector2(0, 36), inner = new Vector2(Mathf.Sin(Mathf.PI * 0.2f), Mathf.Cos(Mathf.PI * 0.2f)) * 19, e = (inner - tip).normalized;
        float d = Vector2.Dot(q - tip, new Vector2(-e.y, e.x)) - 3;
        Color c = Over(Color.clear, Ink, Cover(d - 5));
        Color fill = on ? Color.Lerp(new Color(1f, 0.62f, 0.1f), new Color(1f, 0.95f, 0.45f), p.y / 60f + 0.5f) : new Color(0.28f, 0.22f, 0.42f);
        c = Over(c, fill, Cover(d));
        return on ? Over(c, Color.white, Cover(Mathf.Max(d + 7, -p.y + 4)) * 0.35f) : c;
    });

    /// <summary>Soft diagonal streak used by JuicyButton.</summary>
    public static Sprite Glint() => Paint("Glint", 64, 128, Vector4.zero, p =>
        new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(p.x - p.y * 0.2f) / 16f), 2) * 0.65f));

    /// <summary>Crosshair: "Ring" has four gaps and turns, "Cross" is the centre dot with four ticks. White, tinted in play.</summary>
    public static Sprite Reticle(bool ring) => Paint(ring ? "ReticleRing" : "ReticleCross", 160, 160, Vector4.zero, p =>
    {
        float a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg, 90) - 45);
        var m = new Vector2(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)), Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(p.y)));
        float d = ring ? Mathf.Max(Mathf.Abs(p.magnitude - 60) - 4.5f, (a - 33) * 1.05f) : Mathf.Min(p.magnitude - 5.5f, Segment(m, new Vector2(24, 0), new Vector2(40, 0), 3));
        return Over(Over(Color.clear, new Color(0.1f, 0.03f, 0.12f, 0.85f), Cover(d - 4)), Color.white, Cover(d));
    });

    /// <summary>White icons with an ink outline: restart, map, next, close.</summary>
    public static Sprite Icon(string name)
    {
        Func<Vector2, float> shape = name switch
        {
            "Restart" => p =>
            {
                float angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
                float ring = Mathf.Abs(p.magnitude - 26) - 6.5f;
                if (angle > 12 && angle < 62) ring = Mathf.Max(ring, 8);
                return Mathf.Min(ring, Triangle(p, new Vector2(8, 6), new Vector2(44, 8), new Vector2(27, 34)) - 2);
            },
            "Map" => p => Mathf.Min(Triangle(p, new Vector2(-40, -26), new Vector2(14, -26), new Vector2(-13, 26)), Mathf.Min(Triangle(p, new Vector2(-4, -26), new Vector2(42, -26), new Vector2(20, 10)), (p - new Vector2(25, 26)).magnitude - 9)) - 3,
            "Play" => p => Triangle(p, new Vector2(-22, -32), new Vector2(34, 0), new Vector2(-22, 32)) - 6,
            "Next" => p => Mathf.Min(Triangle(p, new Vector2(-32, -26), new Vector2(0, 0), new Vector2(-32, 26)), Triangle(p, new Vector2(2, -26), new Vector2(36, 0), new Vector2(2, 26))) - 4,
            _ => p => Mathf.Min(Segment(p, new Vector2(-22, -22), new Vector2(22, 22), 8), Segment(p, new Vector2(-22, 22), new Vector2(22, -22), 8)),
        };
        return Paint("Icon" + name, 128, 128, Vector4.zero, p =>
        {
            Color c = Over(Color.clear, Ink, Cover(shape(p + Vector2.up * 4) - 5));
            c = Over(c, Ink, Cover(shape(p) - 5));
            return Over(c, Color.Lerp(new Color(0.85f, 0.88f, 1f), Color.white, p.y / 60f + 0.5f), Cover(shape(p)));
        });
    }

    public static Sprite SavePhoto(string name, Texture2D photo, int corner)
    {
        int w = photo.width, h = photo.height;
        Color[] src = photo.GetPixels();
        return Paint(name, w, h, Vector4.zero, p =>
        {
            Color c = src[Mathf.Clamp((int)(p.y + h * 0.5f), 0, h - 1) * w + Mathf.Clamp((int)(p.x + w * 0.5f), 0, w - 1)];
            c.a = Cover(Box(p, new Vector2(w * 0.5f, h * 0.5f), corner));
            return c;
        });
    }
}
