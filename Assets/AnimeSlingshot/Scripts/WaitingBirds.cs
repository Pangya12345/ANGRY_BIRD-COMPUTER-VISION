using System.Collections.Generic;
using UnityEngine;

/// <summary>The birds still to come, waiting on the grass beside the slingshot: they hop, look around, duck, and cheer.</summary>
public class WaitingBirds : MonoBehaviour
{
    class Waiting
    {
        public Transform body, model;
        public Transform[] wings;
        public int kind;
        public Vector3 home;
        public float phase, hopAt, hop = -1f, height, turn, wantTurn, nextLook, arrive;
    }

    public static WaitingBirds Instance { get; private set; }

    [Tooltip("Where they stand, nearest to the slingshot first.")]
    public Vector3[] spots;
    public float size = 1.15f;

    readonly List<Waiting> birds = new List<Waiting>();
    Bird[] prefabs;
    bool cheering;

    void Awake() => Instance = this;

    /// <summary>Shows what is left besides the bird in the sling.</summary>
    public void Show(Bird[] kinds, int[] stock, int loaded)
    {
        prefabs = kinds;
        var wanted = new List<int>();
        for (int round = 0; wanted.Count < spots.Length && round < 12; round++) // one of each kind first, then the second ones
            for (int k = 0; k < stock.Length && wanted.Count < spots.Length; k++)
                if (stock[k] - (k == loaded ? 1 : 0) > round) wanted.Add(k);

        for (int i = birds.Count - 1; i >= 0; i--)
        {
            if (wanted.Remove(birds[i].kind)) continue;
            Destroy(birds[i].body.gameObject);
            birds.RemoveAt(i);
        }
        foreach (int kind in wanted) Add(kind);
    }

    void Add(int kind)
    {
        int spot = 0;
        while (spot < spots.Length && birds.Exists(b => b.home == Place(spot))) spot++;
        if (spot >= spots.Length) return;
        var go = new GameObject("Waiting " + prefabs[kind].displayName);
        go.transform.SetParent(transform, false);
        Transform model = Instantiate(prefabs[kind].visual, go.transform);
        model.localPosition = Vector3.zero;
        var w = new Waiting
        {
            body = go.transform, model = model, kind = kind, home = Place(spot), phase = Random.value * 10f,
            hopAt = Time.time + Random.Range(0.3f, 4f), arrive = Time.timeSinceLevelLoad < 1f ? 1f : 0f,
        };
        var wings = new List<Transform>();
        foreach (Transform t in model.GetComponentsInChildren<Transform>()) if (t.name == "Wing") wings.Add(t);
        w.wings = wings.ToArray();
        w.turn = w.wantTurn = Facing(w.home);
        birds.Add(w);
        Pose(w, 0);
    }

    Vector3 Place(int spot)
    {
        Vector3 p = spots[spot];
        p.y = AnimeLandscape.Height(p.x, p.z);
        return p;
    }

    /// <summary>Turned three quarters toward the player, so their faces show.</summary>
    static float Facing(Vector3 at) => at.x < 0 ? 128f : -128f;

    /// <summary>Where a bird of this kind jumps into the sling from; null if none is waiting.</summary>
    public Vector3? Take(int kind)
    {
        int best = -1;
        for (int i = 0; i < birds.Count; i++) if (birds[i].kind == kind) { best = i; break; }
        if (best < 0) return null;
        Vector3 at = birds[best].body.position;
        Destroy(birds[best].body.gameObject);
        birds.RemoveAt(best);
        return at;
    }

    public void Cheer() => cheering = true;

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0) return;
        foreach (var w in birds)
        {
            float now = Time.time;
            bool flying = Bird.InFlight;
            if (w.hop < 0 && now > w.hopAt && !flying || cheering && w.hop < 0)
            {
                w.hop = 0f;
                w.height = cheering ? Random.Range(0.7f, 1.25f) : Random.Range(0.14f, 0.4f);
            }
            if (w.hop >= 0)
            {
                w.hop += dt / Mathf.Lerp(0.34f, 0.62f, w.height);
                if (w.hop >= 1.35f) { w.hop = -1f; w.hopAt = now + (Random.value < 0.35f ? 0.05f : Random.Range(1f, 4.5f)); }
            }
            if (flying) w.wantTurn = w.home.x < 0 ? 14f : -14f; // everyone watches the shot
            else if (now > w.nextLook)
            {
                w.nextLook = now + Random.Range(0.8f, 3f);
                w.wantTurn = Random.value < 0.3f ? Random.Range(-40f, 40f) : Facing(w.home) + Random.Range(-32f, 32f);
            }
            w.turn = Mathf.LerpAngle(w.turn, w.wantTurn, 1 - Mathf.Exp(-7f * dt));
            w.arrive = Mathf.MoveTowards(w.arrive, 1f, dt * 3f);
            Pose(w, dt);
        }
    }

    void Pose(Waiting w, float dt)
    {
        float breath = Mathf.Sin(Time.time * 3f + w.phase) * 0.025f, lift = 0f, squash = breath;
        if (w.hop >= 0)
        {
            // Crouch, leap, land, settle.
            if (w.hop < 0.18f) squash = Mathf.Lerp(breath, -0.24f, w.hop / 0.18f);
            else if (w.hop < 1f) { float t = (w.hop - 0.18f) / 0.82f; lift = 4 * t * (1 - t) * w.height; squash = Mathf.Lerp(0.2f, 0.02f, Mathf.Abs(t - 0.5f) < 0.3f ? 1f : 0f) * (1 - Mathf.Abs(2 * t - 1) * 0.4f); }
            else squash = -0.22f * Mathf.Exp(-(w.hop - 1f) * 9f) * Mathf.Cos((w.hop - 1f) * 18f);
        }
        float grown = w.arrive * (2 - w.arrive) * size, radius = Bird.Radius * prefabs[w.kind].baseSize;
        w.body.SetPositionAndRotation(w.home + Vector3.up * (radius * grown * (1 + squash) * 0.93f + lift), Quaternion.Euler(Mathf.Sin(Time.time * 1.3f + w.phase) * 3f, w.turn, Mathf.Sin(Time.time * 1.7f + w.phase) * 3.5f));
        w.model.localScale = new Vector3(1 - squash * 0.5f, 1 + squash, 1 - squash * 0.5f) * (grown * prefabs[w.kind].baseSize);
        float flap = lift > 0.03f ? Mathf.Sin(Time.time * 34f) * 38f : Mathf.Sin(Time.time * 4f + w.phase) * 5f;
        for (int i = 0; i < w.wings.Length; i++) w.wings[i].localRotation = Quaternion.Euler(0, 0, flap * (i == 0 ? -1 : 1));
    }
}
