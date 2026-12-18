using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>For the time of a web build, moves the shapes out of their mesh assets into a MeshStore: far less to download, and levels 2 to 4 after the menu.</summary>
public static class MeshShipping
{
    const string Root = "Assets/AnimeSlingshot", StoreFolder = Root + "/Resources", StorePath = StoreFolder + "/MeshStore.asset", Backup = "Temp/MeshShipping";

    /// <summary>Files to put next to the web page, by name.</summary>
    public static Dictionary<string, byte[]> Pack(GameModes modes)
    {
        Directory.CreateDirectory(Backup);
        var need = new Dictionary<Mesh, int>();
        void Note(UnityEngine.Object[] from, int levels)
        {
            foreach (Mesh m in EditorUtility.CollectDependencies(from).OfType<Mesh>())
                if (AssetDatabase.IsMainAsset(m) && AssetDatabase.GetAssetPath(m).StartsWith(Root + "/Meshes/")) need[m] = need.TryGetValue(m, out int have) ? have | levels : levels;
        }
        var own = new HashSet<GameObject>();
        for (int i = 0; i < modes.modes.Length; i++)
        {
            var things = modes.modes[i].extras.Append(modes.modes[i].stage).ToArray();
            Note(things, 1 << i);
            own.UnionWith(things);
        }
        // Whatever hangs on something else (birds, slingshot, hills) is needed from the start.
        var shared = new List<UnityEngine.Object>();
        void Look(Transform t)
        {
            if (own.Contains(t.gameObject)) return;
            shared.AddRange(t.GetComponents<Component>().Where(c => c && !(c is Transform) && !(c is GameModes)));
            foreach (Transform child in t) Look(child);
        }
        foreach (GameObject r in modes.gameObject.scene.GetRootGameObjects()) Look(r.transform);
        // A script that points at a level would drag the whole level in, so those are followed by hand: prefabs and meshes only.
        var seen = new HashSet<UnityEngine.Object>();
        foreach (Component c in shared)
        {
            var property = new SerializedObject(c).GetIterator();
            while (property.Next(true))
                if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue && EditorUtility.IsPersistent(property.objectReferenceValue) && seen.Add(property.objectReferenceValue))
                    Note(new[] { property.objectReferenceValue }, 1);
        }

        var files = new Dictionary<string, byte[]>();
        var packs = new List<MeshStore.Pack>();
        foreach (var group in need.GroupBy(n => (n.Value & 1) != 0 || n.Key.vertexCount < 800 ? ~0 : n.Value).OrderBy(g => g.Key == ~0 ? 0 : g.Key))
        {
            Mesh[] meshes = group.Select(g => g.Key).OrderBy(m => m.name, StringComparer.Ordinal).ToArray();
            var raw = new MemoryStream();
            using (var to = new BinaryWriter(raw, System.Text.Encoding.UTF8, true)) foreach (Mesh m in meshes) MeshCodec.Write(to, m);
            var zipped = new MemoryStream();
            using (var zip = new DeflateStream(zipped, System.IO.Compression.CompressionLevel.Optimal, true)) raw.WriteTo(zip);
            byte[] data = zipped.ToArray();
            var pack = new MeshStore.Pack { levels = group.Key, meshes = meshes, file = "", data = raw.ToArray(), size = (int)raw.Length }; // the game's own file is squeezed as a whole later
            if (group.Key != ~0)
            {
                pack.file = "Levels/" + Hash128.Compute(data) + ".bin";
                if (!Inflate.Unpack(data, pack.size).SequenceEqual(raw.ToArray())) throw new InvalidDataException("Level file cannot be unpacked");
                files[pack.file] = data;
                pack.data = new byte[0];
            }
            packs.Add(pack);
            Debug.Log($"Meshes for levels {Convert.ToString(group.Key & 15, 2)}: {meshes.Length}, {meshes.Sum(m => m.vertexCount)} corners, {raw.Length / 1024} KB, zipped {data.Length / 1024} KB");
        }

        foreach (Mesh m in need.Keys)
        {
            string path = AssetDatabase.GetAssetPath(m);
            File.Copy(path, Backup + "/" + Path.GetFileName(path), true);
            m.Clear(false);
            EditorUtility.SetDirty(m);
        }
        Directory.CreateDirectory(StoreFolder);
        var store = ScriptableObject.CreateInstance<MeshStore>();
        store.packs = packs.ToArray();
        AssetDatabase.CreateAsset(store, StorePath);
        AssetDatabase.SaveAssets();
        return files;
    }

    /// <summary>Puts the project back as it was.</summary>
    public static void Restore()
    {
        AssetDatabase.DeleteAsset(StorePath);
        if (AssetDatabase.IsValidFolder(StoreFolder) && Directory.GetFileSystemEntries(StoreFolder).Length == 0) AssetDatabase.DeleteAsset(StoreFolder);
        if (!Directory.Exists(Backup)) return;
        foreach (string file in Directory.GetFiles(Backup)) File.Copy(file, Root + "/Meshes/" + Path.GetFileName(file), true);
        Directory.Delete(Backup, true);
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
    }
}
