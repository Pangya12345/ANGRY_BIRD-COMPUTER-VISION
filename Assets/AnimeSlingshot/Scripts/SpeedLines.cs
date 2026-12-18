using UnityEngine;
using UnityEngine.UI;

/// <summary>Full-screen manga focus lines that flash on launch.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class SpeedLines : MaskableGraphic
{
    float strength, nextRedraw;

    public void Burst(float power) { strength = power; SetVerticesDirty(); }

    void Update()
    {
        if (strength <= 0) return;
        strength = Mathf.MoveTowards(strength, 0, Time.unscaledDeltaTime * 1.3f);
        if (Time.unscaledTime < nextRedraw && strength > 0) return;
        nextRedraw = Time.unscaledTime + 0.04f; // redraw "on twos" for a hand-drawn flicker
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (strength <= 0) return;
        float reach = rectTransform.rect.size.magnitude * 0.55f;
        for (int i = 0; i < 90; i++)
        {
            float a = (i + Random.value) / 90f * Mathf.PI * 2f;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 side = Vector2.Perpendicular(dir) * Random.Range(2f, 11f);
            float inner = reach * Random.Range(0.5f, 0.8f);
            Color tip = new Color(1, 1, 1, 0), edge = new Color(1, 1, 1, strength * Random.Range(0.3f, 0.8f));
            int s = vh.currentVertCount;
            vh.AddVert(dir * inner, tip, Vector2.zero);
            vh.AddVert(dir * reach + side, edge, Vector2.zero);
            vh.AddVert(dir * reach - side, edge, Vector2.zero);
            vh.AddTriangle(s, s + 1, s + 2);
        }
    }
}
