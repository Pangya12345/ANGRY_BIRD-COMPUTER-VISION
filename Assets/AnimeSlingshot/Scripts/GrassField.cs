using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Generates wind-swept grass blades and flowers in chunks; nothing is stored in the scene file.</summary>
[ExecuteAlways]
public class GrassField : MonoBehaviour
{
    public Material material;
    public Rect area = new Rect(-34, -9, 68, 66);
    public float chunkSize = 11f;
    public float bladesPerSquareMeter = 14f;
    [Range(0, 0.2f)] public float flowers = 0.05f;
    public Color tip = new Color(1.35f, 1.22f, 0.85f), root = new Color(0.6f, 0.66f, 0.62f);

    static readonly Color[] Petals = { new Color(3.1f, 1.1f, 3.2f, 0.3f), new Color(3.2f, 1.3f, 1.1f, 0.3f), new Color(4f, 1.5f, 8f, 0.3f), new Color(4f, 1.6f, 9f, 0.3f) };

    readonly List<Object> generated = new List<Object>();
    readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
    readonly List<Color> colors = new List<Color>();
    readonly List<int> triangles = new List<int>();

    void OnEnable() => Build();
    void OnDisable() => Clear();

    void Clear()
    {
        foreach (var o in generated)
        {
            if (!o) continue;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
        generated.Clear();
    }

    public void SetMaterial(Material m)
    {
        if (m == material) return;
        material = m;
        if (isActiveAndEnabled) Build();
    }

    void Build()
    {
        Clear();
        if (!material) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        const float share = 0.6f; // browsers draw slower
        float chunk = chunkSize * 2;
#else
        const float share = 1f;
        float chunk = chunkSize;
#endif
        var rng = new System.Random(7);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        for (float cx = area.xMin; cx < area.xMax; cx += chunk)
        for (float cz = area.yMin; cz < area.yMax; cz += chunk)
        {
            vertices.Clear(); normals.Clear(); colors.Clear(); triangles.Clear();
            float density = bladesPerSquareMeter * Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(5f, 45f, cz));
            int count = Mathf.RoundToInt(chunk * chunk * density * share);
            for (int i = 0; i < count; i++)
            {
                float x = cx + R(0, chunk), z = cz + R(0, chunk);
                if (AnimeLandscape.Dirt(x, z) > R(0.15f, 0.5f)) continue;
                var p = new Vector3(x, AnimeLandscape.Height(x, z) - 0.03f, z);
                float clump = Mathf.PerlinNoise(x * 0.4f, z * 0.4f);
                float h = R(0.16f, 0.36f) * (0.55f + clump);
                float ang = R(0, Mathf.PI * 2);
                var side = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * R(0.025f, 0.05f);
                var lean = new Vector3(R(-0.5f, 0.5f), 0, R(-0.5f, 0.5f)) * h;

                Color r = root, tp = tip * R(0.9f, 1.1f);
                r.a = 1;
                tp.a = 0.2f; // alpha is stiffness in the toon shader
                Triangle(p - side, p + lean + Vector3.up * h, p + side, r, tp, r);
                if (clump < 0.42f || rng.NextDouble() > flowers) continue;

                // Petal rosette above the blade, over-bright to survive the green base tint.
                Vector3 top = p + lean + Vector3.up * (h + 0.04f);
                Color petal = Petals[rng.Next(Petals.Length)];
                float petalSize = R(0.09f, 0.15f);
                for (int k = 0; k < 5; k++)
                {
                    float a0 = k * Mathf.PI * 0.4f, a1 = a0 + 0.95f;
                    Triangle(top, top + new Vector3(Mathf.Cos(a1) * petalSize, 0.035f, Mathf.Sin(a1) * petalSize),
                        top + new Vector3(Mathf.Cos(a0) * petalSize, 0.035f, Mathf.Sin(a0) * petalSize), petal, petal, petal);
                }
            }
            if (vertices.Count > 0) AddChunk();
        }
    }

    void Triangle(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
    {
        int s = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        colors.Add(ca); colors.Add(cb); colors.Add(cc);
        for (int i = 0; i < 3; i++) { normals.Add(Vector3.up); triangles.Add(s + i); } // lit like the ground
    }

    void AddChunk()
    {
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave, name = "GrassChunk" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        var go = new GameObject("GrassChunk") { hideFlags = HideFlags.HideAndDontSave };
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        generated.Add(go);
        generated.Add(mesh);
    }
}
