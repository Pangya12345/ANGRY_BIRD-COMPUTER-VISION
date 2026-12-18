using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The cast is modelled in many small parts with a material each. Drawn like that, one character costs a hundred draw calls.
/// Here the plain materials become columns of one small table, every corner of a mesh remembers its column, and a whole
/// character or bird is drawn with a single material that looks the same.
/// </summary>
public static partial class AnimeSceneBuilder
{
    const int PaletteRows = 6; // read in AnimeToon.shader

    static Material cast;
    static readonly List<Material> palette = new List<Material>();

    static void StartPalette()
    {
        palette.Clear();
        cast = Toon("BirdCast", Color.white, 2f, m => m.EnableKeyword("_PALETTE")); // the name keeps its outline on
    }

    /// <summary>One flat colour, solid, seen from outside only, not swaying: everything that fits in a column of the table.</summary>
    static bool IsPlain(Material m) => m.shader == toon && m.GetFloat("_Pattern") == 0 && m.GetFloat("_Wind") == 0 && m.GetFloat("_DstBlend") == 0 && m.GetFloat("_Cull") == 2 && m.GetFloat("_ZWrite") == 1;

    static int Column(Material m)
    {
        int at = palette.IndexOf(m);
        if (at < 0) { at = palette.Count; palette.Add(m); }
        return at;
    }

    static void SavePalette()
    {
        string path = $"{Root}/Materials/CastPalette.asset";
        var table = new Texture2D(Mathf.Max(1, palette.Count), PaletteRows, TextureFormat.RGBAHalf, false, true)
        {
            name = "CastPalette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
        };
        for (int x = 0; x < palette.Count; x++)
        {
            Material m = palette[x];
            void Put(int row, Color c, float extra) => table.SetPixel(x, row, new Color(c.r, c.g, c.b, extra));
            // Ordinary colours reach a shader in linear light; the glowing (HDR) ones are stored that way already.
            Put(0, m.GetColor("_BaseColor").linear, m.GetFloat("_Threshold"));
            Put(1, m.GetColor("_ShadowColor").linear, m.GetFloat("_Softness"));
            Put(2, m.GetColor("_DeepShadowColor").linear, m.GetFloat("_SpecStrength"));
            Put(3, m.GetColor("_RimColor") * m.GetFloat("_RimStrength"), m.GetFloat("_SpecSize"));
            Put(4, m.GetColor("_EmissionColor"), 0);
            Put(5, m.GetColor("_OutlineColor").linear, m.GetShaderPassEnabled("SRPDefaultUnlit") ? m.GetFloat("_OutlineWidth") : 0);
        }
        table.Apply(false, false);
        cast.SetTexture("_Palette", Save(table, path));
        EditorUtility.SetDirty(cast);
    }

    /// <summary>Triangles per material for a mesh under construction; plain materials share one list.</summary>
    class Painter
    {
        public readonly Dictionary<Material, List<int>> triangles = new Dictionary<Material, List<int>>();
        public readonly List<Vector2> columns = new List<Vector2>();

        public void Add(Material m, int[] t, int start, int corners, bool mirrored)
        {
            bool plain = IsPlain(m);
            var column = new Vector2(plain ? Column(m) : 0, 0);
            for (int i = 0; i < corners; i++) columns.Add(column);
            Material key = plain ? cast : m;
            if (!triangles.TryGetValue(key, out var list)) triangles[key] = list = new List<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                list.Add(start + t[i]);
                list.Add(start + t[mirrored ? i + 2 : i + 1]);
                list.Add(start + t[mirrored ? i + 1 : i + 2]);
            }
        }

        public void Finish(Mesh mesh)
        {
            mesh.SetUVs(1, columns);
            mesh.subMeshCount = triangles.Count;
            int sub = 0;
            foreach (var list in triangles.Values) mesh.SetTriangles(list, sub++);
            mesh.RecalculateBounds();
        }
    }

    /// <summary>Joins the parts below each joint into one mesh. Joints are the pieces that move or disappear on their own.</summary>
    static void Join(string key, Transform root, params Transform[] joints)
    {
        var all = joints.Where(j => j).Append(root).Distinct().ToArray();
        var parts = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.sharedMaterials.Length == 1 && r.sharedMaterial.shader == toon).ToList();
        for (int n = 0; n < all.Length; n++)
        {
            Transform joint = all[n];
            var mine = parts.Where(r => r && r.transform.GetComponentsInParent<Transform>(true).First(t => all.Contains(t)) == joint).ToArray();
            if (mine.Length < 2) continue;
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var smooth = new List<Vector4>();
            var uvs = new List<Vector2>(); var rests = new List<Vector3>(); var colors = new List<Color>();
            var painter = new Painter();
            foreach (MeshRenderer r in mine)
            {
                Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
                Matrix4x4 to = joint.worldToLocalMatrix * r.transform.localToWorldMatrix, turn = to.inverse.transpose;
                var mv = m.vertices; var mn = m.normals; var mt = m.tangents; var mu = m.uv; var mc = m.colors;
                var mr = new List<Vector3>();
                m.GetUVs(2, mr);
                painter.Add(r.sharedMaterial, m.triangles, verts.Count, mv.Length, to.determinant < 0);
                for (int i = 0; i < mv.Length; i++)
                {
                    verts.Add(to.MultiplyPoint3x4(mv[i]));
                    normals.Add(turn.MultiplyVector(mn[i]).normalized);
                    smooth.Add(turn.MultiplyVector(mt[i]).normalized);
                    uvs.Add(mu[i]);
                    rests.Add(mr[i]);
                    colors.Add(mc[i]);
                }
            }
            var mesh = new Mesh { name = key + n, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTangents(smooth);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(2, rests);
            mesh.SetColors(colors);
            painter.Finish(mesh);
            ShadowCastingMode shadows = mine[0].shadowCastingMode;
            foreach (MeshRenderer r in mine) // an empty part goes; one that others hang on only loses its looks
            {
                if (r.transform.childCount == 0 && !all.Contains(r.transform) && r.GetComponents<Component>().Length == 3) { Object.DestroyImmediate(r.gameObject); continue; }
                Object.DestroyImmediate(r.GetComponent<MeshFilter>());
                Object.DestroyImmediate(r);
            }
            var joined = Empty("Joined", joint);
            joined.AddComponent<MeshFilter>().sharedMesh = Save(mesh, $"{Root}/Meshes/{key}{n}.asset");
            var renderer = joined.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = painter.triangles.Keys.ToArray();
            renderer.shadowCastingMode = shadows;
        }
    }
}
