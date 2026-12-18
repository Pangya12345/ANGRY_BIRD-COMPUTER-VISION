using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Vertical two-colour fill for title lettering. Must sit above Outline and Shadow on the object.</summary>
[RequireComponent(typeof(Text))]
public class TextGradient : BaseMeshEffect
{
    public Color top = Color.white, bottom = Color.gray;

    readonly List<UIVertex> verts = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        verts.Clear();
        vh.GetUIVertexStream(verts);
        float low = float.MaxValue, high = float.MinValue;
        foreach (UIVertex v in verts) { low = Mathf.Min(low, v.position.y); high = Mathf.Max(high, v.position.y); }
        for (int i = 0; i < verts.Count; i++)
        {
            UIVertex v = verts[i];
            v.color = Color.Lerp(bottom, top, Mathf.InverseLerp(low, high, v.position.y));
            verts[i] = v;
        }
        vh.Clear();
        vh.AddUIVertexTriangleStream(verts);
    }
}
