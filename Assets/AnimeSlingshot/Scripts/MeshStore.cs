using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// The shapes of the web version, see MeshCodec. Those for the title and the first level come with the game and are unpacked before
/// the scene opens. The other levels arrive in packs of their own while the player is still in the menu.
/// Only web builds contain a store; everywhere else the meshes are complete from the start and every level is ready.
/// </summary>
public class MeshStore : ScriptableObject
{
    [Serializable]
    public class Pack
    {
        [Tooltip("Next to the web page. Empty: inside the game, in data.")]
        public string file;
        [Tooltip("One bit for each level that needs it.")]
        public int levels;
        public Mesh[] meshes;
        public byte[] data;
        [Tooltip("Size of the file once unpacked.")]
        public int size;
        [NonSerialized] public bool ready;
    }

    public Pack[] packs;

    static MeshStore store;
    static int wanted;

    /// <summary>Has everything for this level arrived? Asking also moves it to the front of the queue.</summary>
    public static bool Ready(int level)
    {
        wanted = level;
        if (store) foreach (Pack p in store.packs) if (!p.ready && (p.levels >> level & 1) != 0) return false;
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Open()
    {
        store = Resources.Load<MeshStore>("MeshStore");
        if (!store) return;
        foreach (Pack p in store.packs)
            if (p.file.Length == 0) { foreach (var _ in Unpack(p, p.data)) { } p.data = null; }
        var host = new GameObject("Mesh Store");
        DontDestroyOnLoad(host);
        host.AddComponent<Courier>();
    }

    /// <summary>Stops after every mesh, so the caller can spread the work over several pictures.</summary>
    static IEnumerable<int> Unpack(Pack p, byte[] data)
    {
        var reader = new MeshCodec.Reader(data);
        for (int i = 0; i < p.meshes.Length; i++) { reader.Read(p.meshes[i]); yield return i; }
        p.ready = true;
    }

    /// <summary>Fetches the packs one by one.</summary>
    class Courier : MonoBehaviour
    {
        IEnumerator Start()
        {
            string page = Application.absoluteURL;
            int end = page.IndexOfAny(new[] { '?', '#' });
            if (end >= 0) page = page.Substring(0, end);
            page = page.Substring(0, page.LastIndexOf('/') + 1);
            yield return null; // the title first
            while (true)
            {
                Pack next = null;
                foreach (Pack p in store.packs)
                    if (!p.ready && (next == null || (p.levels >> wanted & 1) != 0 && (next.levels >> wanted & 1) == 0)) next = p;
                if (next == null) break;
                using UnityWebRequest get = UnityWebRequest.Get(page + next.file);
                yield return get.SendWebRequest();
                if (get.result != UnityWebRequest.Result.Success) { yield return new WaitForSecondsRealtime(1.5f); continue; } // the connection may come back
                float start = Time.realtimeSinceStartup;
                foreach (var _ in Unpack(next, Inflate.Unpack(get.downloadHandler.data, next.size)))
                    if (Time.realtimeSinceStartup - start > 0.006f) { yield return null; start = Time.realtimeSinceStartup; }
            }
            Destroy(gameObject);
        }
    }
}
