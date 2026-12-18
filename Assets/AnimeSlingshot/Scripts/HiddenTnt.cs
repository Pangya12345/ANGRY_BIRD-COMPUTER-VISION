using System.Collections.Generic;
using UnityEngine;

/// <summary>Puts a few bombs inside the building, somewhere new every time the level opens, always where the player can see them from the slingshot.</summary>
public class HiddenTnt : MonoBehaviour
{
    public Tnt prefab;
    public int count = 2;
    [Tooltip("Heights of the floors a bomb can stand on.")]
    public float[] floors = { 0f, 3.42f, 6.72f };
    [Tooltip("Half the width and depth of the building.")]
    public Vector2 inside = new Vector2(3.6f, 1.9f);

    const int Tries = 500;
    const float WantedView = 0.6f, Apart = 1.6f;

    static readonly List<Vector3> previous = new List<Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => previous.Clear();

    void Start()
    {
        Physics.SyncTransforms();
        var chosen = Choose(AnimeCameraRig.Instance.aimPosition);
        previous.Clear();
        foreach (Vector3 spot in chosen)
        {
            Instantiate(prefab, transform.TransformPoint(spot), Quaternion.Euler(0, Random.Range(-35f, 35f), 0), transform);
            previous.Add(spot);
        }
        if (chosen.Count < count) Debug.LogWarning($"{name}: only {chosen.Count} of {count} bombs found a spot in view.");
    }

    /// <summary>Random free spots in plain view. The best seen ones fill in if too few are clear enough.</summary>
    public List<Vector3> Choose(Vector3 eye)
    {
        var chosen = new List<Vector3>();
        var spare = new List<(Vector3 spot, float view)>();
        for (int i = 0; i < Tries && chosen.Count < count; i++)
        {
            var spot = new Vector3(Random.Range(-inside.x, inside.x), floors[Random.Range(0, floors.Length)], Random.Range(-inside.y, inside.y));
            if (!Free(spot) || Hides(spot, chosen) || i < Tries / 2 && Near(spot, previous)) continue;
            float view = View(eye, transform.TransformPoint(spot));
            if (view >= WantedView) chosen.Add(spot);
            else if (view > 0.2f) spare.Add((spot, view));
        }
        spare.Sort((a, b) => b.view.CompareTo(a.view));
        foreach (var (spot, _) in spare)
            if (chosen.Count < count && !Hides(spot, chosen)) chosen.Add(spot);
        return chosen;
    }

    static bool Near(Vector3 spot, List<Vector3> others)
    {
        foreach (Vector3 o in others) if ((o - spot).sqrMagnitude < Apart * Apart) return true;
        return false;
    }

    /// <summary>Too close together, or one behind the other as the player sees it.</summary>
    static bool Hides(Vector3 spot, List<Vector3> others)
    {
        foreach (Vector3 o in others) if (o.y == spot.y && Mathf.Abs(o.x - spot.x) < 1.2f) return true;
        return Near(spot, others);
    }

    /// <summary>Room for a bomb at any angle, and floor under all of it.</summary>
    bool Free(Vector3 spot)
    {
        Vector3 at = transform.TransformPoint(spot);
        if (Physics.CheckBox(at + Vector3.up * 0.47f, new Vector3(0.46f, 0.42f, 0.46f))) return false;
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                if (!Physics.Raycast(at + new Vector3(x * 0.33f, 0.2f, z * 0.33f), Vector3.down, 0.25f)) return false;
        return true;
    }

    /// <summary>How much of a bomb at this place can be seen, from 0 to 1. Crystal windows are see-through.</summary>
    static float View(Vector3 eye, Vector3 at)
    {
        int seen = 0, all = 0;
        for (float x = -0.27f; x < 0.3f; x += 0.27f)
            for (float y = 0.1f; y < 0.8f; y += 0.3f)
            {
                Vector3 ray = at + new Vector3(x, y, -0.33f) - eye;
                all++;
                bool clear = true;
                foreach (RaycastHit hit in Physics.RaycastAll(eye, ray, ray.magnitude))
                    if (!hit.collider.TryGetComponent(out Destructible block) || block.kind != Destructible.Kind.Glass) { clear = false; break; }
                if (clear) seen++;
            }
        return (float)seen / all;
    }
}
