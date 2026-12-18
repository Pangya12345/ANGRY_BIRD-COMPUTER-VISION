using UnityEngine;
using UnityEngine.Rendering;

/// <summary>One corner of a scenery mesh as the web version stores it. Written by MeshPacker, joined by SceneryMerger.</summary>
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct PackedVertex
{
    public Vector3 position;
    public short nx, ny, nz, nw;
    public sbyte tx, ty, tz, tw;
    public ushort r, g, b, a;
    public float u, v;
    public ushort x, y, z, w;

    public static readonly VertexAttributeDescriptor[] Layout =
    {
        new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
        new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4),
        new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
        new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float16, 4),
        new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float16, 4),
    };

    public static bool Uses(Mesh m) => m.GetVertexAttributeFormat(VertexAttribute.Normal) == VertexAttributeFormat.SNorm16;
}
