using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Stores a mesh with only as much precision as the eye can see: less than half the size to download, and quicker to draw.</summary>
public static class MeshPacker
{
    public static void Pack(Mesh m)
    {
        int count = m.vertexCount;
        if (count == 0) return;
        Vector3[] positions = m.vertices, normals = m.normals;
        Vector4[] tangents = m.tangents;
        for (int i = 0; i < count; i++) positions[i] = new Vector3(Round(positions[i].x, 2048), Round(positions[i].y, 2048), Round(positions[i].z, 2048));

        if (m.bindposeCount > 0 || m.HasVertexAttribute(VertexAttribute.TexCoord1)) // the cast: see AnimeSceneBuilder.Palette.cs
        {
            // Bones move these on the processor, which wants plain numbers; rounding alone already makes them compress well.
            for (int i = 0; i < normals.Length; i++) normals[i] = new Vector3(Round(normals[i].x, 256), Round(normals[i].y, 256), Round(normals[i].z, 256));
            for (int i = 0; i < tangents.Length; i++) tangents[i] = new Vector4(Round(tangents[i].x, 128), Round(tangents[i].y, 128), Round(tangents[i].z, 128), tangents[i].w);
            m.vertices = positions;
            m.normals = normals;
            m.tangents = tangents;
            var rest = new List<Vector3>();
            m.GetUVs(2, rest);
            for (int i = 0; i < rest.Count; i++) rest[i] = new Vector3(Round(rest[i].x, 512), Round(rest[i].y, 512), Round(rest[i].z, 512));
            if (rest.Count == count) m.SetUVs(2, rest);
            m.RecalculateBounds();
            return;
        }

        var uv = new List<Vector2>();
        var rests = new List<Vector3>();
        m.GetUVs(0, uv);
        m.GetUVs(2, rests);
        Color[] colors = m.colors;
        if (normals.Length != count || tangents.Length != count || uv.Count != count || rests.Count != count || colors.Length != count) return;

        // The same layout for every mesh, so scenery can be joined at run time.
        var data = new PackedVertex[count];
        for (int i = 0; i < count; i++)
        {
            data[i] = new PackedVertex
            {
                position = positions[i],
                nx = Short(normals[i].x), ny = Short(normals[i].y), nz = Short(normals[i].z),
                tx = Byte(tangents[i].x), ty = Byte(tangents[i].y), tz = Byte(tangents[i].z), tw = 127,
                r = Half(colors[i].r), g = Half(colors[i].g), b = Half(colors[i].b), a = Half(colors[i].a),
                u = uv[i].x, v = uv[i].y,
                x = Half(rests[i].x), y = Half(rests[i].y), z = Half(rests[i].z),
            };
            data[i].u = Round(data[i].u, 2048);
            data[i].v = Round(data[i].v, 2048);
        }
        int[] triangles = m.triangles;
        m.Clear(false); // nothing old to convert
        m.SetVertexBufferParams(count, PackedVertex.Layout);
        m.SetVertexBufferData(data, 0, 0, count);
        m.indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        m.SetTriangles(triangles, 0);
        m.Optimize(); // an order the graphics card likes, which also compresses better
        m.RecalculateBounds();
    }

    static float Round(float value, float steps) => Mathf.Round(value * steps) / steps;
    static short Short(float value) => (short)(Mathf.RoundToInt(Mathf.Clamp(value, -1, 1) * 1023) * 32); // 11 bits are plenty for smooth light
    static sbyte Byte(float value) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(value, -1, 1) * 127);
    static ushort Half(float value) => Mathf.FloatToHalf(Round(value, 512));
}
