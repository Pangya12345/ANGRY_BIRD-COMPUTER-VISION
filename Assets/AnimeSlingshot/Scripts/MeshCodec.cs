using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Writes a mesh as small whole numbers, each stored as the difference from its neighbour. The web page's own compression then
/// shrinks that to about a quarter of what a normal mesh file takes. Used by MeshShipping (writes) and MeshStore (reads).
/// </summary>
public static class MeshCodec
{
    const int NormalSteps = 511, InkSteps = 63, ColorSteps = 512, RestSteps = 512, UvSteps = 2048;

    [System.Flags] enum Has { Packed = 1, Color = 2, Uv0 = 4, Uv1 = 8, Uv2 = 16, Bones = 32, Wide = 64, Tangent = 128 }

    public static void Write(BinaryWriter to, Mesh m)
    {
        int count = m.vertexCount;
        Vector3[] p = m.vertices, n = m.normals;
        Vector4[] t = m.tangents;
        Color[] c = m.colors;
        Vector2[] uv0 = m.uv, uv1 = m.uv2;
        var rest = new List<Vector3>();
        m.GetUVs(2, rest);
        BoneWeight[] bones = m.boneWeights;
        Has has = (PackedVertex.Uses(m) ? Has.Packed : 0) | (c.Length == count ? Has.Color : 0) | (uv0.Length == count ? Has.Uv0 : 0) | (uv1.Length == count ? Has.Uv1 : 0)
            | (rest.Count == count ? Has.Uv2 : 0) | (bones.Length == count ? Has.Bones : 0) | (m.indexFormat == IndexFormat.UInt32 ? Has.Wide : 0) | (t.Length == count ? Has.Tangent : 0);
        if (n.Length != count) throw new InvalidDataException(m.name + " has no normals");

        // Corners in the order the triangles first use them: neighbours end up next to each other.
        var place = new int[count];
        var order = new List<int>(count);
        for (int i = 0; i < count; i++) place[i] = -1;
        for (int s = 0; s < m.subMeshCount; s++) foreach (int k in m.GetIndices(s)) if (place[k] < 0) { place[k] = order.Count; order.Add(k); }
        count = order.Count;

        Bounds b = m.bounds;
        float reach = Mathf.Max(Mathf.Max(b.size.x, b.size.y), b.size.z), step = Mathf.Max(1f / 2048, reach / 60000f);
        to.Write(count); to.Write((int)has); to.Write(step);
        Put(to, b.center); Put(to, b.size);

        void Column(System.Func<int, int> value)
        {
            var list = new int[count];
            int before = 0;
            for (int i = 0; i < count; i++) { int v = value(order[i]); list[i] = v - before; before = v; }
            Numbers(to, list);
        }
        for (int a = 0; a < 3; a++) { int axis = a; Column(i => Mathf.RoundToInt(p[i][axis] / step)); }
        Vector2Int Fold(Vector3 d, int steps) // a direction as two numbers: the sphere folded onto a square
        {
            float sum = Mathf.Abs(d.x) + Mathf.Abs(d.y) + Mathf.Abs(d.z);
            if (sum < 1e-6f) return new Vector2Int(0, steps * 2); // no direction
            float x = d.x / sum, y = d.y / sum;
            if (d.z < 0) (x, y) = ((1 - Mathf.Abs(y)) * (x < 0 ? -1 : 1), (1 - Mathf.Abs(x)) * (y < 0 ? -1 : 1));
            return new Vector2Int(Mathf.RoundToInt(x * steps), Mathf.RoundToInt(y * steps));
        }
        Column(i => Fold(n[i], NormalSteps).x); Column(i => Fold(n[i], NormalSteps).y);
        if ((has & Has.Tangent) != 0) { Column(i => Fold(t[i], InkSteps).x); Column(i => Fold(t[i], InkSteps).y); Column(i => t[i].w < 0 ? -1 : 1); }
        if ((has & Has.Color) != 0) for (int a = 0; a < 4; a++) { int axis = a; Column(i => Mathf.RoundToInt(c[i][axis] * ColorSteps)); }
        if ((has & Has.Uv0) != 0) for (int a = 0; a < 2; a++) { int axis = a; Column(i => Mathf.RoundToInt(uv0[i][axis] * UvSteps)); }
        if ((has & Has.Uv1) != 0) for (int a = 0; a < 2; a++) { int axis = a; Column(i => Mathf.RoundToInt(uv1[i][axis])); }
        if ((has & Has.Uv2) != 0) for (int a = 0; a < 3; a++) { int axis = a; Column(i => Mathf.RoundToInt((rest[i][axis] - Mathf.RoundToInt(p[i][axis] / step) * step) * RestSteps)); }
        if ((has & Has.Bones) != 0)
        {
            Column(i => bones[i].boneIndex0); Column(i => bones[i].boneIndex1); Column(i => Mathf.RoundToInt(bones[i].weight0 * 255));
            Matrix4x4[] poses = m.bindposes;
            to.Write(poses.Length);
            foreach (Matrix4x4 pose in poses) for (int k = 0; k < 16; k++) to.Write(pose[k]);
        }
        to.Write(m.subMeshCount);
        int seen = 0;
        for (int s = 0; s < m.subMeshCount; s++)
        {
            if (m.GetTopology(s) != MeshTopology.Triangles) throw new InvalidDataException(m.name + " is not made of triangles");
            int[] list = m.GetIndices(s);
            for (int k = 0; k < list.Length; k++) { int v = place[list[k]]; list[k] = seen - v; if (v == seen) seen++; } // 0: the next new corner
            Numbers(to, list);
        }
    }

    static void Put(BinaryWriter to, Vector3 v) { to.Write(v.x); to.Write(v.y); to.Write(v.z); }

    /// <summary>All lowest bytes, then all second bytes and so on; the higher ones are nearly always zero and cost nothing.</summary>
    static void Numbers(BinaryWriter to, int[] list)
    {
        uint all = 0;
        var zig = new uint[list.Length];
        for (int i = 0; i < list.Length; i++) { zig[i] = (uint)(list[i] << 1 ^ list[i] >> 31); all |= zig[i]; }
        int bytes = all == 0 ? 0 : all < 1 << 8 ? 1 : all < 1 << 16 ? 2 : all < 1 << 24 ? 3 : 4;
        to.Write(list.Length);
        to.Write((byte)bytes);
        for (int b = 0; b < bytes; b++) foreach (uint z in zig) to.Write((byte)(z >> 8 * b));
    }

    /// <summary>Reads what Write wrote.</summary>
    public class Reader
    {
        readonly byte[] data;
        int at;
        public Reader(byte[] bytes) { data = bytes; }

        int Int() { int v = System.BitConverter.ToInt32(data, at); at += 4; return v; }
        float Float() { float v = System.BitConverter.ToSingle(data, at); at += 4; return v; }
        Vector3 Vector() => new Vector3(Float(), Float(), Float());

        int[] Numbers()
        {
            int count = Int(), bytes = data[at++];
            var list = new int[count];
            for (int b = 0; b < bytes; b++) for (int i = 0, shift = 8 * b; i < count; i++) list[i] |= data[at++] << shift;
            for (int i = 0; i < count; i++) list[i] = (int)((uint)list[i] >> 1) ^ -(list[i] & 1);
            return list;
        }

        int[] Column()
        {
            int[] list = Numbers();
            for (int i = 1; i < list.Length; i++) list[i] += list[i - 1];
            return list;
        }

        static Vector3 Unfold(int a, int b, int steps)
        {
            if (b > steps) return Vector3.zero;
            float x = (float)a / steps, y = (float)b / steps, z = 1 - Mathf.Abs(x) - Mathf.Abs(y);
            if (z < 0) (x, y) = ((1 - Mathf.Abs(y)) * (x < 0 ? -1 : 1), (1 - Mathf.Abs(x)) * (y < 0 ? -1 : 1));
            float size = 1 / Mathf.Sqrt(x * x + y * y + z * z);
            return new Vector3(x * size, y * size, z * size);
        }

        public void Read(Mesh into)
        {
            int count = Int();
            var has = (Has)Int();
            float step = Float();
            var bounds = new Bounds(Vector(), Vector());
            bool Got(Has what) => (has & what) != 0;
            int[] none = null;
            int[] px = Column(), py = Column(), pz = Column(), na = Column(), nb = Column();
            int[] ta = none, tb = none, tw = none, r = none, g = none, b = none, a = none, u = none, v = none, u1 = none, v1 = none, x = none, y = none, z = none;
            if (Got(Has.Tangent)) { ta = Column(); tb = Column(); tw = Column(); }
            if (Got(Has.Color)) { r = Column(); g = Column(); b = Column(); a = Column(); }
            if (Got(Has.Uv0)) { u = Column(); v = Column(); }
            if (Got(Has.Uv1)) { u1 = Column(); v1 = Column(); }
            if (Got(Has.Uv2)) { x = Column(); y = Column(); z = Column(); }

            into.Clear(false);
            into.indexFormat = Got(Has.Wide) ? IndexFormat.UInt32 : IndexFormat.UInt16;
            Vector3 Rest(int i) => new Vector3(px[i] * step + (float)x[i] / RestSteps, py[i] * step + (float)y[i] / RestSteps, pz[i] * step + (float)z[i] / RestSteps);
            if (Got(Has.Packed))
            {
                var all = new PackedVertex[count];
                for (int i = 0; i < count; i++)
                {
                    Vector3 n = Unfold(na[i], nb[i], NormalSteps), t = Unfold(ta[i], tb[i], InkSteps), rest = Rest(i);
                    all[i] = new PackedVertex
                    {
                        position = new Vector3(px[i] * step, py[i] * step, pz[i] * step),
                        nx = (short)(n.x * 32767), ny = (short)(n.y * 32767), nz = (short)(n.z * 32767),
                        tx = (sbyte)(t.x * 127), ty = (sbyte)(t.y * 127), tz = (sbyte)(t.z * 127), tw = 127,
                        r = Half(r, i), g = Half(g, i), b = Half(b, i), a = Half(a, i),
                        u = (float)u[i] / UvSteps, v = (float)v[i] / UvSteps,
                        x = Mathf.FloatToHalf(rest.x), y = Mathf.FloatToHalf(rest.y), z = Mathf.FloatToHalf(rest.z),
                    };
                }
                into.SetVertexBufferParams(count, PackedVertex.Layout);
                into.SetVertexBufferData(all, 0, 0, count);
            }
            else
            {
                var positions = new Vector3[count]; var normals = new Vector3[count];
                for (int i = 0; i < count; i++) { positions[i] = new Vector3(px[i] * step, py[i] * step, pz[i] * step); normals[i] = Unfold(na[i], nb[i], NormalSteps); }
                into.SetVertices(positions);
                into.SetNormals(normals);
                if (ta != null) { var list = new Vector4[count]; for (int i = 0; i < count; i++) { list[i] = Unfold(ta[i], tb[i], InkSteps); list[i].w = tw[i]; } into.SetTangents(list); }
                if (r != null) { var list = new Color[count]; for (int i = 0; i < count; i++) list[i] = new Color((float)r[i] / ColorSteps, (float)g[i] / ColorSteps, (float)b[i] / ColorSteps, (float)a[i] / ColorSteps); into.SetColors(list); }
                if (u != null) { var list = new Vector2[count]; for (int i = 0; i < count; i++) list[i] = new Vector2((float)u[i] / UvSteps, (float)v[i] / UvSteps); into.SetUVs(0, list); }
                if (u1 != null) { var list = new Vector2[count]; for (int i = 0; i < count; i++) list[i] = new Vector2(u1[i], v1[i]); into.SetUVs(1, list); }
                if (x != null) { var list = new Vector3[count]; for (int i = 0; i < count; i++) list[i] = Rest(i); into.SetUVs(2, list); }
            }
            if (Got(Has.Bones))
            {
                int[] first = Column(), second = Column(), share = Column();
                var weights = new BoneWeight[count];
                for (int i = 0; i < count; i++) weights[i] = new BoneWeight { boneIndex0 = first[i], boneIndex1 = second[i], weight0 = share[i] / 255f, weight1 = 1 - share[i] / 255f };
                into.boneWeights = weights;
                var poses = new Matrix4x4[Int()];
                for (int i = 0; i < poses.Length; i++) for (int k = 0; k < 16; k++) poses[i][k] = Float();
                into.bindposes = poses;
            }
            into.subMeshCount = Int();
            int seen = 0;
            for (int s = 0; s < into.subMeshCount; s++)
            {
                int[] list = Numbers();
                for (int k = 0; k < list.Length; k++) { list[k] = seen - list[k]; if (list[k] == seen) seen++; }
                into.SetTriangles(list, s, false);
            }
            into.bounds = bounds;
        }

        static readonly Dictionary<int, ushort> halves = new Dictionary<int, ushort>();
        static ushort Half(int[] list, int i)
        {
            if (list == null) return Mathf.FloatToHalf(1);
            if (!halves.TryGetValue(list[i], out ushort half)) halves[list[i]] = half = Mathf.FloatToHalf((float)list[i] / ColorSteps);
            return half;
        }
    }
}
