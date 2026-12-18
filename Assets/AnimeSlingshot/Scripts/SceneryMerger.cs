using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Joins scenery that never moves (trees, rocks, lanterns) into a few large meshes when a level opens.
/// It looks the same but takes a tenth of the draw calls, which is what slows a browser down most.
/// </summary>
public static class SceneryMerger
{
    const float Cell = 70f; // pieces of this size, so what is out of view is still skipped

    public static void Merge(GameObject root)
    {
        if (!root || !root.activeInHierarchy) return;
        var groups = new Dictionary<(Material, ShadowCastingMode, int, int), List<MeshFilter>>();
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.enabled || !r.TryGetComponent(out MeshFilter f) || !f.sharedMesh || !f.sharedMesh.isReadable) continue;
            Material m = r.sharedMaterial;
            // Other shaders may turn toward the camera around their own centre.
            if (!m || r.sharedMaterials.Length != 1 || f.sharedMesh.subMeshCount != 1 || m.shader.name != "AnimeSlingshot/Toon") continue;
            if (r.GetComponentInParent<MonoBehaviour>() || r.GetComponentInParent<Animator>() || r.GetComponentInParent<Rigidbody>()) continue; // it moves
            Vector3 at = r.bounds.center;
            var key = (m, r.shadowCastingMode, Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.z / Cell));
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<MeshFilter>();
            list.Add(f);
        }

        var parent = new GameObject("Merged " + root.name).transform;
        parent.SetParent(root.transform, false);
        parent.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var ((material, shadows, _, _), filters) in groups)
        {
            if (filters.Count < 2) continue;
            var parts = new CombineInstance[filters.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].mesh = filters[i].sharedMesh;
                parts[i].transform = filters[i].transform.localToWorldMatrix;
                filters[i].GetComponent<MeshRenderer>().enabled = false;
            }
            var mesh = new Mesh { name = "Merged", indexFormat = IndexFormat.UInt32 };
            if (parts.All(p => PackedVertex.Uses(p.mesh))) JoinPacked(mesh, parts);
            else mesh.CombineMeshes(parts, true, true, false);
            mesh.UploadMeshData(true);
            var go = new GameObject(material.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows;
        }
    }

    /// <summary>Like Mesh.CombineMeshes, which cannot read the small number formats of the web version and leaves the directions out.</summary>
    static void JoinPacked(Mesh target, CombineInstance[] parts)
    {
        using var sources = Mesh.AcquireReadOnlyMeshData(parts.Select(p => p.mesh).ToArray());
        int corners = 0, indices = 0;
        for (int i = 0; i < sources.Length; i++) { corners += sources[i].vertexCount; indices += sources[i].GetSubMesh(0).indexCount; }
        var all = new NativeArray<PackedVertex>(corners, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
        var order = new NativeArray<uint>(indices, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
        int at = 0, next = 0;
        for (int i = 0; i < sources.Length; i++)
        {
            Mesh.MeshData source = sources[i];
            Matrix4x4 to = parts[i].transform, turn = to.inverse.transpose;
            int start = at, count = source.GetSubMesh(0).indexCount;
            NativeArray<PackedVertex> from = source.GetVertexData<PackedVertex>();
            for (int k = 0; k < from.Length; k++)
            {
                PackedVertex c = from[k];
                c.position = to.MultiplyPoint3x4(c.position);
                Vector3 n = turn.MultiplyVector(new Vector3(c.nx, c.ny, c.nz)).normalized * 32767f;
                c.nx = (short)n.x; c.ny = (short)n.y; c.nz = (short)n.z;
                Vector3 t = turn.MultiplyVector(new Vector3(c.tx, c.ty, c.tz)).normalized * 127f;
                c.tx = (sbyte)t.x; c.ty = (sbyte)t.y; c.tz = (sbyte)t.z;
                all[at++] = c;
            }
            bool mirrored = to.determinant < 0;
            if (source.indexFormat == IndexFormat.UInt16) { var list = source.GetIndexData<ushort>(); for (int k = 0; k < count; k++) order[next + k] = (uint)(start + list[k]); }
            else { var list = source.GetIndexData<uint>(); for (int k = 0; k < count; k++) order[next + k] = (uint)start + list[k]; }
            if (mirrored) for (int k = 0; k < count; k += 3) (order[next + k + 1], order[next + k + 2]) = (order[next + k + 2], order[next + k + 1]);
            next += count;
        }
        target.SetVertexBufferParams(corners, PackedVertex.Layout);
        target.SetVertexBufferData(all, 0, 0, corners);
        target.SetIndexBufferParams(indices, IndexFormat.UInt32);
        target.SetIndexBufferData(order, 0, 0, indices);
        target.SetSubMesh(0, new SubMeshDescriptor(0, indices));
        target.RecalculateBounds();
    }
}
