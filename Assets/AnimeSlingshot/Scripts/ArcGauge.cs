using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Bow-shaped tension gauge: an arc that fills bottom to top, with glow, ticks and a bowstring.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class ArcGauge : MaskableGraphic
{
    public float radius = 150f, thickness = 26f, arc = 130f;
    [Range(0, 1)] public float value;
    [Range(0, 1)] public float reachMark = 0.6f;

    bool holding;

    public void SetValue(float v, bool hold)
    {
        value = v;
        holding = hold;
        SetVerticesDirty();
    }

    Vector2 At(float t, float r)
    {
        float a = Mathf.LerpUnclamped(-arc, arc, t) * 0.5f * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a) * r - radius, Mathf.Sin(a) * r);
    }

    static Color Heat(float t) => t < 0.5f
        ? Color.Lerp(new Color(0.25f, 0.95f, 1f), new Color(1f, 0.88f, 0.25f), t * 2)
        : Color.Lerp(new Color(1f, 0.88f, 0.25f), new Color(1f, 0.25f, 0.2f), t * 2 - 1);

    void Band(VertexHelper vh, float from, float to, float inner, float outer, Func<float, Color> innerColor, Func<float, Color> outerColor)
    {
        const int Steps = 40;
        int start = vh.currentVertCount;
        for (int i = 0; i <= Steps; i++)
        {
            float t = Mathf.LerpUnclamped(from, to, i / (float)Steps);
            vh.AddVert(At(t, inner), innerColor(t), Vector2.zero);
            vh.AddVert(At(t, outer), outerColor(t), Vector2.zero);
            if (i == 0) continue;
            int b = start + i * 2;
            vh.AddTriangle(b - 2, b - 1, b + 1);
            vh.AddTriangle(b - 2, b + 1, b);
        }
    }

    static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color c)
    {
        Vector2 n = Vector2.Perpendicular((b - a).normalized) * width * 0.5f;
        int s = vh.currentVertCount;
        vh.AddVert(a - n, c, Vector2.zero);
        vh.AddVert(a + n, c, Vector2.zero);
        vh.AddVert(b + n, c, Vector2.zero);
        vh.AddVert(b - n, c, Vector2.zero);
        vh.AddTriangle(s, s + 1, s + 2);
        vh.AddTriangle(s, s + 2, s + 3);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float r0 = radius - thickness * 0.5f, r1 = radius + thickness * 0.5f;
        var ink = new Color(0.14f, 0.06f, 0.16f, 0.95f);

        if (value > 0.01f)
        {
            float pulse = holding ? 0.45f + 0.15f * Mathf.Sin(Time.unscaledTime * 14f) : 0.3f;
            Color glow = Heat(value), fade = glow;
            glow.a = pulse * value;
            fade.a = 0;
            Band(vh, 0, value, r1, r1 + 40, _ => glow, _ => fade);
            Band(vh, 0, value, r0 - 40, r0, _ => fade, _ => glow);
        }

        // The string bends back with the pull, like a drawn bow.
        Vector2 top = At(1, radius), bottom = At(0, radius), nock = new Vector2(top.x - 12 - value * 90, 0);
        Line(vh, top, nock, 9, ink);
        Line(vh, nock, bottom, 9, ink);
        Color cord = Color.Lerp(Color.white, Heat(value), value);
        Line(vh, top, nock, 4, cord);
        Line(vh, nock, bottom, 4, cord);

        Band(vh, -0.015f, 1.015f, r0 - 7, r1 + 7, _ => ink, _ => ink);
        Band(vh, 0, 1, r0, r1, _ => new Color(1, 1, 1, 0.16f), _ => new Color(1, 1, 1, 0.28f));
        if (value > 0.005f)
        {
            Band(vh, 0, value, r0, r1, Heat, Heat);
            var shine = new Color(1, 1, 1, 0.65f);
            Band(vh, 0, value, r1 - 9, r1 - 4, _ => shine, _ => shine);
        }
        for (int i = 1; i < 10; i++)
            Line(vh, At(i / 10f, r0), At(i / 10f, r0 + thickness * 0.4f), 3, ink);
        // From this line up the bird reaches the crosshair.
        var mark = new Color(1f, 0.85f, 0.25f);
        Line(vh, At(reachMark, r0 - 12), At(reachMark, r1 + 12), 9, ink);
        Line(vh, At(reachMark, r0 - 10), At(reachMark, r1 + 10), 4, mark);
    }
}
