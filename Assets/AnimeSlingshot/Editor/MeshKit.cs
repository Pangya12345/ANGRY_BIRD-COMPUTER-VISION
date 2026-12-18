using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Procedural mesh builder. UVs are in metres so painted patterns keep a constant size, and
/// position-averaged normals go into the tangents so inverted-hull outlines stay closed at hard edges.
/// </summary>
public class MeshKit
{
    readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<Color> c = new List<Color>();
    readonly List<int> t = new List<int>();

    public int Count => v.Count;

    public int Vert(Vector3 p, Vector3 normal, Vector2 u, Color? color = null)
    {
        v.Add(p); n.Add(normal.normalized); uv.Add(u); c.Add(color ?? Color.white);
        return v.Count - 1;
    }

    /// <summary>Adds a triangle wound to face the same way as its vertex normals.</summary>
    public void Tri(int a, int b, int d)
    {
        Vector3 face = Vector3.Cross(v[b] - v[a], v[d] - v[a]);
        if (face.sqrMagnitude < 1e-14f) return;
        bool flip = Vector3.Dot(face, n[a] + n[b] + n[d]) < 0;
        t.Add(a); t.Add(flip ? d : b); t.Add(flip ? b : d);
    }

    public void Quad(int a, int b, int d, int e) { Tri(a, b, d); Tri(a, d, e); }

    /// <summary>Appends another kit, transformed.</summary>
    public MeshKit Add(MeshKit o, Vector3 pos, Quaternion? rot = null, Vector3? scale = null)
    {
        var m = Matrix4x4.TRS(pos, rot ?? Quaternion.identity, scale ?? Vector3.one);
        var nm = m.inverse.transpose;
        int s = v.Count;
        for (int i = 0; i < o.v.Count; i++) Vert(m.MultiplyPoint3x4(o.v[i]), nm.MultiplyVector(o.n[i]), o.uv[i], o.c[i]);
        foreach (int i in o.t) t.Add(s + i);
        return this;
    }

    /// <summary>Colours every vertex from its position.</summary>
    public MeshKit Tint(System.Func<Vector3, Color> color)
    {
        for (int i = 0; i < v.Count; i++) c[i] = color(v[i]);
        return this;
    }

    /// <summary>Coconut palm crown: arching fronds of drooping leaflets, centred on the top of the trunk.</summary>
    public static MeshKit Palm(int seed, int fronds)
    {
        var rng = new System.Random(seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var k = new MeshKit();
        for (int f = 0; f < fronds; f++)
        {
            float tier = f % 3 / 2f, length = R(2.5f, 3.3f), lift = Mathf.Lerp(1.15f, 0.1f, tier) + R(-0.15f, 0.15f), droop = Mathf.Lerp(0.42f, 0.5f, tier);
            var yaw = Quaternion.Euler(0, f * 137.5f + R(-14, 14), 0);
            float shade = R(0.78f, 1.16f);
            Vector3 Spine(float t) => yaw * new Vector3(0, lift * t * length * 0.62f - droop * t * t * length, t * length * (1 - 0.16f * t));
            Vector3 side = yaw * Vector3.right;
            const int Leaflets = 30;
            for (int i = 0; i < Leaflets; i++)
            {
                float t = 0.09f + 0.91f * i / (Leaflets - 1f);
                Vector3 at = Spine(t), along = (Spine(t + 0.03f) - Spine(t - 0.03f)).normalized, up = Vector3.Cross(along, side).normalized;
                if (up.y < 0) up = -up;
                float size = 0.95f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.12f + t * 0.8f)), 0.7f) * R(0.88f, 1.1f);
                var root = new Color(shade * 0.82f, shade * 0.86f, shade * 0.8f, 1 - t * 0.5f);
                var tip = new Color(shade * 1.18f, shade * 1.12f, shade * 0.9f, 0.75f - t * 0.55f);
                foreach (int s in new[] { -1, 1 })
                {
                    Vector3 dir = (side * s + along * 0.75f).normalized, half = along * 0.055f;
                    Vector3 mid = at + dir * size * 0.5f + up * (0.07f * size), end = at + dir * size - up * (size * R(0.32f, 0.5f));
                    Vector3 normal = (up + side * s * 0.35f).normalized;
                    int a = k.Vert(at - half * 0.6f, normal, new Vector2(0, 0), root), b = k.Vert(at + half * 0.6f, normal, new Vector2(0, 0), root);
                    int c0 = k.Vert(mid - half, normal, new Vector2(0, 0), Color.Lerp(root, tip, 0.5f)), c1 = k.Vert(mid + half, normal, new Vector2(0, 0), Color.Lerp(root, tip, 0.5f));
                    int e = k.Vert(end, normal, new Vector2(0, 0), tip);
                    k.Quad(a, b, c1, c0);
                    k.Tri(c0, c1, e);
                }
            }
            var path = new Vector3[5];
            for (int i = 0; i < 5; i++) path[i] = Spine(i / 4f);
            int start = k.Count;
            k.Add(Tube(path, new[] { 0.055f, 0.045f, 0.032f, 0.02f, 0.008f }, 5, 3), Vector3.zero);
            for (int i = start; i < k.Count; i++) k.c[i] = new Color(shade * 1.35f, shade * 1.2f, shade * 0.75f, 1 - (i - start) / (float)(k.Count - start) * 0.5f);
        }
        return k;
    }

    /// <summary>Sea surface, dense near the beach and stretching to the horizon. UV.x is the water depth.</summary>
    public static MeshKit Sea(Vector2 center, System.Func<float, float, float> depth)
    {
        const int N = 220;
        var k = new MeshKit();
        float At(int i) { float u = i / (float)N * 2 - 1; return 75 * u + 1325 * Mathf.Pow(u, 9); }
        for (int j = 0; j <= N; j++)
            for (int i = 0; i <= N; i++)
            {
                float x = center.x + At(i), z = center.y + At(j);
                k.Vert(new Vector3(x, 0, z), Vector3.up, new Vector2(depth(x, z), 0));
            }
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                int a = j * (N + 1) + i;
                k.Quad(a, a + 1, a + N + 2, a + N + 1);
            }
        return k;
    }

    /// <summary>Bends every vertex through a function; normals follow through its numeric Jacobian.</summary>
    public MeshKit Warp(System.Func<Vector3, Vector3> f)
    {
        const float E = 0.004f;
        for (int i = 0; i < v.Count; i++)
        {
            Vector3 p = v[i], m = n[i];
            Vector3 dx = f(p + Vector3.right * E) - f(p - Vector3.right * E), dy = f(p + Vector3.up * E) - f(p - Vector3.up * E), dz = f(p + Vector3.forward * E) - f(p - Vector3.forward * E);
            n[i] = (Vector3.Cross(dy, dz) * m.x * 1e4f + Vector3.Cross(dz, dx) * m.y * 1e4f + Vector3.Cross(dx, dy) * m.z * 1e4f).normalized;
            v[i] = f(p);
        }
        return this;
    }

    /// <summary>Flat plate in the XY plane between two edges with equal point counts, e.g. a wing, petal or lightning bolt.</summary>
    public static MeshKit Blade(Vector2[] a, Vector2[] b, float thickness)
    {
        var k = new MeshKit();
        int last = a.Length - 1;
        float h = thickness * 0.5f, turn = 0;
        Vector2 Left(Vector2 d) => new Vector2(-d.y, d.x).normalized;
        for (int i = 0; i < last; i++) turn += Vector2.Dot(Left((a[i + 1] + b[i + 1]) - (a[i] + b[i])), a[i] + a[i + 1] - b[i] - b[i + 1]);
        float sign = Mathf.Sign(turn); // +1 when edge a lies to the left of the direction of travel
        int V(Vector2 p, float z, Vector3 normal) => k.Vert(new Vector3(p.x, p.y, z), normal, p);
        void Wall(Vector2 p, Vector2 q, Vector2 normal)
        {
            if ((p - q).sqrMagnitude < 1e-8f) return;
            k.Quad(V(p, -h, normal), V(q, -h, normal), V(q, h, normal), V(p, h, normal));
        }
        for (int i = 0; i < last; i++)
        {
            foreach (int z in new[] { -1, 1 })
            {
                Vector3 normal = Vector3.forward * z;
                k.Quad(V(a[i], z * h, normal), V(a[i + 1], z * h, normal), V(b[i + 1], z * h, normal), V(b[i], z * h, normal));
            }
            Wall(a[i], a[i + 1], Left(a[i + 1] - a[i]) * sign);
            Wall(b[i], b[i + 1], -Left(b[i + 1] - b[i]) * sign);
        }
        Wall(a[0], b[0], (a[0] + b[0] - a[1] - b[1]).normalized);
        Wall(a[last], b[last], (a[last] + b[last] - a[last - 1] - b[last - 1]).normalized);
        return k;
    }

    /// <summary>Box with rounded edges; U runs along the longest side so wood grain follows the plank.</summary>
    public static MeshKit Box(Vector3 size, float bevel = 0.04f)
    {
        var k = new MeshKit();
        Vector3 h = size * 0.5f;
        bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.6f);
        int grain = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
        var id = new int[8, 3];
        for (int corner = 0; corner < 8; corner++)
        for (int axis = 0; axis < 3; axis++)
        {
            var sign = new Vector3((corner & 1) * 2 - 1, (corner >> 1 & 1) * 2 - 1, (corner >> 2 & 1) * 2 - 1);
            Vector3 p = Vector3.Scale(sign, h);
            var normal = Vector3.zero;
            normal[axis] = sign[axis];
            for (int i = 0; i < 3; i++) if (i != axis) p[i] -= sign[i] * bevel;
            int along = axis == grain ? (grain + 1) % 3 : grain;
            int across = 3 - axis - along;
            id[corner, axis] = k.Vert(p, normal, new Vector2(p[along] + axis * 3.7f, p[across] + axis * 1.3f + size.x * 0.7f));
        }
        for (int axis = 0; axis < 3; axis++)
        {
            int a = 1 << (axis + 1) % 3, b = 1 << (axis + 2) % 3, s = 1 << axis;
            for (int side = 0; side < 2; side++) // faces
            {
                int o = side * s;
                k.Quad(id[o, axis], id[o | a, axis], id[o | a | b, axis], id[o | b, axis]);
            }
            int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
            for (int e = 0; e < 4; e++) // edges running along this axis
            {
                int o = (e & 1) * a | (e >> 1) * b;
                k.Quad(id[o, a1], id[o | s, a1], id[o | s, a2], id[o, a2]);
            }
        }
        for (int corner = 0; corner < 8; corner++) k.Tri(id[corner, 0], id[corner, 1], id[corner, 2]);
        return k;
    }

    /// <summary>Revolves (radius, y) points, listed bottom to top. Repeat a point for a hard edge.</summary>
    public static MeshKit Lathe(int segments, params Vector2[] p)
    {
        var k = new MeshKit();
        float run = 0;
        for (int i = 0; i < p.Length; i++)
        {
            Vector2 before = i > 0 ? p[i] - p[i - 1] : Vector2.zero, after = i < p.Length - 1 ? p[i + 1] - p[i] : Vector2.zero;
            Vector2 tangent = before.normalized + after.normalized;
            run += before.magnitude;
            for (int s = 0; s <= segments; s++)
            {
                float a = s / (float)segments * Mathf.PI * 2;
                var radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                k.Vert(radial * p[i].x + Vector3.up * p[i].y, radial * tangent.y - Vector3.up * tangent.x,
                    new Vector2(run, s / (float)segments * Mathf.PI * 2 * 0.4f));
            }
        }
        int ring = segments + 1;
        for (int i = 0; i < p.Length - 1; i++)
            for (int s = 0; s < segments; s++)
                k.Quad(i * ring + s, i * ring + s + 1, (i + 1) * ring + s + 1, (i + 1) * ring + s);
        return k;
    }

    public static MeshKit Sphere(float r = 1f, int segments = 20, int rings = 12)
    {
        var p = new Vector2[rings + 1];
        for (int i = 0; i <= rings; i++)
        {
            float a = Mathf.PI * i / rings;
            p[i] = new Vector2(Mathf.Sin(a) * r, -Mathf.Cos(a) * r);
        }
        return Lathe(segments, p);
    }

    /// <summary>Cylinder or cone frustum along Y from y=0, with softened rims.</summary>
    public static MeshKit Cylinder(float bottom, float top, float height, int segments = 16, float bevel = 0.02f)
    {
        float bb = Mathf.Min(bevel, bottom * 0.5f), tb = Mathf.Min(bevel, top * 0.5f);
        return Lathe(segments,
            new Vector2(0, 0), new Vector2(bottom - bb, 0), new Vector2(bottom - bb, 0), new Vector2(bottom, bb), new Vector2(bottom, bb),
            new Vector2(top, height - tb), new Vector2(top, height - tb), new Vector2(top - tb, height), new Vector2(top - tb, height), new Vector2(0, height));
    }

    /// <summary>Round tube through a Catmull-Rom spline, closed at both ends.</summary>
    public static MeshKit Tube(Vector3[] path, float[] radii, int segments = 12, int steps = 6)
    {
        var centers = new List<Vector3>();
        var rs = new List<float>();
        int last = path.Length - 1;
        for (int i = 0; i < last; i++)
            for (int s = 0; s < steps + (i == last - 1 ? 1 : 0); s++)
            {
                float f = s / (float)steps;
                Vector3 p0 = path[Mathf.Max(i - 1, 0)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(i + 2, last)];
                centers.Add(0.5f * (2 * p1 + (p2 - p0) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * f * f + (3 * p1 - p0 - 3 * p2 + p3) * f * f * f));
                rs.Add(Mathf.Lerp(radii[i], radii[i + 1], f));
            }

        var k = new MeshKit();
        Vector3 side = Vector3.zero;
        float run = 0;
        int count = centers.Count, ring = segments + 1;
        for (int i = 0; i < count; i++)
        {
            Vector3 dir = (centers[Mathf.Min(i + 1, count - 1)] - centers[Mathf.Max(i - 1, 0)]).normalized;
            if (i == 0) side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up);
            side = Vector3.ProjectOnPlane(side, dir).normalized;
            Vector3 up = Vector3.Cross(dir, side);
            if (i > 0) run += (centers[i] - centers[i - 1]).magnitude;
            for (int s = 0; s <= segments; s++)
            {
                float a = s / (float)segments * Mathf.PI * 2;
                Vector3 r = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                k.Vert(centers[i] + r * rs[i], r, new Vector2(run, s / (float)segments * 0.9f));
            }
            if (i == 0) continue;
            for (int s = 0; s < segments; s++)
                k.Quad((i - 1) * ring + s, (i - 1) * ring + s + 1, i * ring + s + 1, i * ring + s);
        }
        Vector3 d0 = (centers[0] - centers[1]).normalized, d1 = (centers[count - 1] - centers[count - 2]).normalized;
        int c0 = k.Vert(centers[0] + d0 * rs[0] * 0.5f, d0, Vector2.zero), c1 = k.Vert(centers[count - 1] + d1 * rs[count - 1] * 0.5f, d1, Vector2.zero);
        for (int s = 0; s < segments; s++)
        {
            k.Tri(c0, s, s + 1);
            k.Tri(c1, (count - 1) * ring + s, (count - 1) * ring + s + 1);
        }
        return k;
    }

    /// <summary>
    /// Billowy cluster for foliage, clouds and smoke. Normals lean toward the cluster's own shape so
    /// the light bands read as one mass instead of many balls.
    /// </summary>
    public static MeshKit Puffs(int seed, int count, Vector3 spread, float minR, float maxR, float unify = 0.5f, int segments = 14, float stiffness = 1f, float flatBase = -99f)
    {
        var rng = new System.Random(seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var k = new MeshKit();
        for (int i = 0; i < count; i++)
        {
            float y = count == 1 ? 0 : 1 - 2f * (i + 0.5f) / count, a = i * 2.39996f + R(-0.3f, 0.3f), q = Mathf.Sqrt(1 - y * y);
            var center = Vector3.Scale(new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q) * R(0.55f, 1f), spread);
            if (i == 0 && count > 1) center = Vector3.zero;
            float r = i == 0 ? maxR * 1.15f : R(minR, maxR);
            int start = k.Count;
            k.Add(Sphere(1, segments, segments * 2 / 3), center, Quaternion.Euler(0, R(0, 360), 0), new Vector3(r, r * 0.92f, r));
            for (int j = start; j < k.Count; j++)
            {
                Vector3 p = k.v[j];
                float bump = Mathf.PerlinNoise(p.x * 1.9f / maxR + 31 + i, p.y * 1.9f / maxR + p.z * 1.3f / maxR + 17) - 0.5f;
                p += k.n[j] * bump * r * 0.3f;
                if (p.y < flatBase) p.y = flatBase + (p.y - flatBase) * 0.08f;
                k.v[j] = p;
                k.n[j] = Vector3.Lerp(k.n[j], p.normalized, unify).normalized;
                k.c[j] = new Color(1, 1, 1, stiffness);
            }
        }
        return k;
    }

    /// <summary>Boulder or spire chipped by random planes, then roughened. Unit size, centred.</summary>
    public static MeshKit Crag(int seed, int planes, Vector3 size, float rough = 0.06f, int detail = 40)
    {
        var rng = new System.Random(seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var cut = new Vector4[planes];
        for (int i = 0; i < planes; i++)
        {
            float y = 1 - 2f * (i + 0.5f) / planes, a = i * 2.39996f + R(-0.5f, 0.5f), q = Mathf.Sqrt(1 - y * y);
            cut[i] = new Vector4(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q, R(0.68f, 0.95f));
        }
        float off = seed * 3.7f;
        return Sphere(1, detail, detail * 3 / 4).Warp(p =>
        {
            Vector3 dir = p.normalized;
            float reach = 1.15f;
            foreach (Vector4 c in cut)
            {
                float along = dir.x * c.x + dir.y * c.y + dir.z * c.z;
                if (along > 0.05f) reach = Mathf.Min(reach, c.w / along);
            }
            Vector3 w = Vector3.Scale(dir * reach, size);
            float ledge = Mathf.PerlinNoise(w.y * 2.3f + off, Mathf.Atan2(dir.z, dir.x) * 0.6f + off) - 0.5f;
            float chips = Mathf.PerlinNoise(w.x * 2.1f + w.y * 0.7f + off, w.z * 2.1f - w.y * 0.5f + 50) - 0.5f;
            return w + new Vector3(dir.x * size.x, dir.y * size.y * 0.3f, dir.z * size.z) * ((ledge + chips) * rough * 2);
        });
    }

    /// <summary>Crown of small leaves scattered over overlapping lobes; normals follow the lobes so light reads softly.</summary>
    public static MeshKit Leaves(int seed, int lobes, Vector3 spread, float minR, float maxR, int leavesPerLobe, float leaf)
    {
        var rng = new System.Random(seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var k = new MeshKit();
        for (int i = 0; i < lobes; i++)
        {
            float y = 1 - 2f * (i + 0.5f) / lobes, a = i * 2.39996f + R(-0.4f, 0.4f), q = Mathf.Sqrt(1 - y * y), r = R(minR, maxR);
            var center = Vector3.Scale(new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q) * R(0.6f, 1f), spread);
            int start = k.Count;
            k.Add(Sphere(1, 10, 7), center, null, Vector3.one * (r * 0.62f));
            for (int j = start; j < k.Count; j++) k.c[j] = new Color(0.62f, 0.62f, 0.68f, 0.75f); // dark interior
            for (int n = 0; n < leavesPerLobe; n++)
            {
                float v = R(-1, 1), b = R(0, Mathf.PI * 2), h = Mathf.Sqrt(1 - v * v);
                var dir = new Vector3(Mathf.Cos(b) * h, v, Mathf.Sin(b) * h);
                Vector3 p = center + dir * (r * R(0.6f, 1.14f));
                Vector3 normal = (Vector3.Lerp(dir, (p + Vector3.up * 0.4f).normalized, 0.4f) + Random(rng) * 0.7f).normalized;
                var turn = Quaternion.LookRotation(dir * 0.6f + Random(rng) * 2f, Random(rng));
                float s = leaf * R(0.7f, 1.35f), shade = R(0.68f, 1.25f);
                var col = new Color(shade, shade, shade, R(0.45f, 0.75f));
                k.Quad(k.Vert(p - turn * Vector3.right * s * 0.5f, normal, Vector2.zero, col), k.Vert(p + turn * Vector3.up * s, normal, Vector2.zero, col),
                    k.Vert(p + turn * Vector3.right * s * 0.5f, normal, Vector2.zero, col), k.Vert(p - turn * Vector3.up * s, normal, Vector2.zero, col));
            }
        }
        return k;
    }

    static Vector3 Random(System.Random rng) => new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f);

    /// <summary>Conifer needles on drooping boughs; the snow version covers only the tops.</summary>
    public static MeshKit Conifer(int seed, bool snow)
    {
        var rng = new System.Random(seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var k = new MeshKit();
        const int Boughs = 120;
        for (int i = 0; i < Boughs; i++)
        {
            float t = i / (float)Boughs, y = 0.7f + 3.9f * t, reach = Mathf.Lerp(1.55f, 0.12f, Mathf.Pow(t, 0.85f)) * R(0.8f, 1.12f), a = i * 2.39996f;
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var side = new Vector3(-dir.z, 0, dir.x);
            int sprigs = 7;
            for (int n = 0; n < sprigs; n++)
            {
                float f = (n + 0.6f) / sprigs;
                Vector3 p = new Vector3(0, y, 0) + dir * (reach * f) + Vector3.down * (reach * f * f * 0.42f);
                float w = 0.34f * (1.15f - f * 0.6f) * Mathf.Lerp(1.1f, 0.6f, t);
                Vector3 normal = (dir * 0.5f + Vector3.up * (snow ? 1.4f : 0.6f)).normalized;
                if (snow) { if (rng.NextDouble() < 0.3) continue; p += Vector3.up * 0.045f; w *= 0.72f; }
                float shade = snow ? 1 : Mathf.Lerp(0.55f, 1.1f, f) * R(0.9f, 1.1f);
                var col = new Color(shade, shade, shade, snow ? 1 : 0.9f);
                Vector3 tip = p + dir * w * 0.95f + Vector3.down * (w * (snow ? 0.3f : 0.5f)), back = p - dir * w * 0.4f;
                k.Quad(k.Vert(back, normal, Vector2.zero, col), k.Vert(p + side * w + Vector3.down * w * 0.35f, normal, Vector2.zero, col),
                    k.Vert(tip, normal, Vector2.zero, col), k.Vert(p - side * w + Vector3.down * w * 0.35f, normal, Vector2.zero, col));
            }
        }
        return k;
    }

    /// <summary>Four-sided pagoda roof with a concave slope and upswept eaves; y=0 is the flat underside.</summary>
    public static MeshKit Pagoda(Vector2 baseHalf, Vector2 topHalf, float height, float lift)
    {
        const int Across = 12, Up = 8;
        var k = new MeshKit();
        for (int side = 0; side < 4; side++)
        {
            Quaternion turn = Quaternion.Euler(0, side * 90, 0);
            bool swap = side % 2 == 1;
            Vector2 b = swap ? new Vector2(baseHalf.y, baseHalf.x) : baseHalf, tp = swap ? new Vector2(topHalf.y, topHalf.x) : topHalf;
            Vector3 P(float u, float w)
            {
                float hx = Mathf.Lerp(b.x, tp.x, w), hz = Mathf.Lerp(b.y, tp.y, w);
                float corner = Mathf.Pow(Mathf.Abs(u), 4) * (1 - w) * (1 - w) * lift;
                return turn * new Vector3(hx * u, 0.14f + (height - 0.14f) * Mathf.Pow(w, 1.45f) + corner, -hz);
            }
            int start = k.Count;
            for (int j = 0; j <= Up; j++)
                for (int i = 0; i <= Across; i++)
                {
                    float u = i / (float)Across * 2 - 1, w = j / (float)Up;
                    Vector3 du = P(u + 0.01f, w) - P(u - 0.01f, w), dw = P(u, Mathf.Min(w + 0.01f, 1)) - P(u, Mathf.Max(w - 0.01f, 0));
                    Vector3 normal = Vector3.Cross(dw, du);
                    if (normal.y < 0) normal = -normal;
                    k.Vert(P(u, w), normal, new Vector2(Mathf.Lerp(b.x, tp.x, w) * u, w * height * 1.6f));
                }
            // Eave fascia and sloping underside, tucked in to the flat seat.
            int lower = k.Count;
            for (int i = 0; i <= Across; i++)
            {
                float u = i / (float)Across * 2 - 1;
                Vector3 eave = P(u, 0), outward = turn * Vector3.back;
                k.Vert(eave, outward, new Vector2(0.23f, 0.1f));
                k.Vert(eave - Vector3.up * 0.12f, outward, new Vector2(0.23f, 0.12f));
                k.Vert(eave - Vector3.up * 0.12f, Vector3.down, new Vector2(0.23f, 0.12f));
                k.Vert(turn * new Vector3(b.x * 0.8f * u, 0, -b.y * 0.8f), Vector3.down, new Vector2(0.23f, 0.12f));
                k.Vert(Vector3.zero, Vector3.down, new Vector2(0.23f, 0.12f));
            }
            for (int i = 0; i < Across; i++)
            {
                for (int j = 0; j < Up; j++)
                {
                    int a = start + j * (Across + 1) + i;
                    k.Quad(a, a + 1, a + Across + 2, a + Across + 1);
                }
                int f = lower + i * 5;
                k.Quad(f, f + 5, f + 6, f + 1);
                k.Quad(f + 2, f + 7, f + 8, f + 3);
                k.Tri(f + 3, f + 8, f + 4);
            }
        }
        int cap = k.Vert(new Vector3(-topHalf.x, height, -topHalf.y), Vector3.up, Vector2.zero);
        k.Vert(new Vector3(topHalf.x, height, -topHalf.y), Vector3.up, Vector2.zero);
        k.Vert(new Vector3(topHalf.x, height, topHalf.y), Vector3.up, Vector2.zero);
        k.Vert(new Vector3(-topHalf.x, height, topHalf.y), Vector3.up, Vector2.zero);
        k.Quad(cap, cap + 1, cap + 2, cap + 3);
        return k;
    }

    /// <summary>Grid surface y = f(x, z). UV.x carries a mask for the ground shader.</summary>
    public static MeshKit Surface(Rect area, int nx, int nz, System.Func<float, float, float> height, System.Func<float, float, float> mask)
    {
        var k = new MeshKit();
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = Mathf.Lerp(area.xMin, area.xMax, i / (float)nx), z = Mathf.Lerp(area.yMin, area.yMax, j / (float)nz);
                const float E = 0.6f;
                var normal = new Vector3(height(x - E, z) - height(x + E, z), 2 * E, height(x, z - E) - height(x, z + E));
                k.Vert(new Vector3(x, height(x, z), z), normal, new Vector2(mask(x, z), 0));
            }
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i;
                k.Quad(a, a + 1, a + nx + 2, a + nx + 1);
            }
        return k;
    }

    public Mesh ToMesh(string name)
    {
        var sum = new Dictionary<Vector3Int, Vector3>();
        Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 2000f);
        for (int i = 0; i < v.Count; i++)
        {
            sum.TryGetValue(Key(v[i]), out Vector3 s);
            sum[Key(v[i])] = s + n[i];
        }
        var smooth = new List<Vector3>(v.Count);
        for (int i = 0; i < v.Count; i++)
        {
            Vector3 s = sum[Key(v[i])];
            smooth.Add(s.sqrMagnitude > 1e-4f ? s.normalized : n[i]);
        }
        var m = new Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.SetUVs(2, v); // rest position for painted patterns
        m.SetTangents(smooth.ConvertAll(s => new Vector4(s.x, s.y, s.z, 1)));
        m.SetColors(c);
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }
}
