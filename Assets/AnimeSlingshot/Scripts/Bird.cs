using System.Collections.Generic;
using UnityEngine;

public enum BirdPower { None, Wind, Bomb, Triple, Rock }

[RequireComponent(typeof(Rigidbody))]
public class Bird : MonoBehaviour
{
    public const float Radius = 0.42f;

    [Header("Identity")]
    public string displayName;
    public string powerName;
    [TextArea] public string description;
    public Color color = Color.red;
    public Sprite portrait;
    public BirdPower power;

    [Header("Balance")]
    [Tooltip("Measured: targets one well-aimed shot knocks out, compared with the bird without a power. Strong birds come in smaller numbers.")]
    public float strength = 1f;
    [Tooltip("1 = normal. The rock bird is big from the start.")]
    public float baseSize = 1f;
    [Tooltip("The power fires by itself this long after launch; 0 = only when triggered.")]
    public float autoPower;

    [Header("Parts")]
    public Transform visual;
    public TrailRenderer[] trails;
    public Transform[] wings;
    [Tooltip("Burning end of the bomb's fuse; empty on the others.")]
    public Transform fuse;
    [Tooltip("Carried parts that leave the bird when its power fires: the riding chicks.")]
    public GameObject[] cargo;

    /// <summary>Sideways wind acceleration for the current shot; birds feel it until they hit something.</summary>
    public static Vector3 Wind;
    /// <summary>The launched bird until it hits something; the enemies watch it.</summary>
    public static Bird InFlight { get; private set; }

    public bool HasImpacted { get; private set; }
    public bool PowerReady => power != BirdPower.None && launched && !powerUsed && !isClone && !HasImpacted;
    public Vector3 Velocity => body.linearVelocity;
    public float Girth => Radius * size;

    /// <summary>How many of this bird a level hands out: its firepower divided by what one bird achieves.</summary>
    public int Quota(float firepower) => Mathf.Max(1, Mathf.RoundToInt(firepower / strength));

    Rigidbody body;
    SphereCollider hitbox;
    bool launched, powerUsed, isClone;
    float size = 1f, targetSize = 1f, stretch, stretchSpeed, airTime, nextSpark;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        hitbox = GetComponent<SphereCollider>();
        size = targetSize = baseSize;
        body.isKinematic = true;
        hitbox.enabled = false;
        foreach (var t in trails) t.emitting = false;
    }

    public void Launch(Vector3 velocity)
    {
        launched = true;
        if (!isClone) InFlight = this;
        hitbox.enabled = true;
        hitbox.radius = Radius * size;
        visual.localRotation = Quaternion.identity;
        stretchSpeed = 5f;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.position = transform.position;
        body.AddForce(velocity * body.mass, ForceMode.Impulse);
        foreach (var t in trails) { t.Clear(); t.emitting = true; }
    }

    void OnDestroy() { if (InFlight == this) InFlight = null; }

    // ---------------------------------------------------------------- powers

    /// <summary>Fires the one-shot power while flying. Returns false when it is not available.</summary>
    public bool TryUsePower()
    {
        if (!PowerReady) return false;
        powerUsed = true;
        Vector3 v = body.linearVelocity, dir = v.normalized;
        GameHUD.Instance.Popup(powerName + "!", transform.position + Vector3.up * 1.4f, 1f);
        AnimeVFX.Instance.PowerBurst(power, transform.position, dir, color);
        foreach (var c in cargo) c.SetActive(false);

        switch (power)
        {
            case BirdPower.Rock:
                targetSize = 1.5f;
                body.mass *= 1.3f; // velocity is kept, so the hit gets a third heavier
                break;
            case BirdPower.Triple:
                foreach (int s in new[] { -1, 1 })
                    SpawnClone(Quaternion.AngleAxis(s * 4f, Vector3.up) * v, s);
                break;
            case BirdPower.Bomb:
                Explode();
                break;
            case BirdPower.Wind:
                Whirlwind.Spawn(transform.position, v);
                body.linearVelocity = v * 0.35f;
                break;
        }
        return true;
    }

    void SpawnClone(Vector3 velocity, int side)
    {
        Bird clone = Instantiate(this, transform.position + transform.right * (side * Radius * 2.2f), transform.rotation);
        clone.isClone = true;
        clone.GetComponent<Rigidbody>().mass = body.mass;
        clone.size = clone.targetSize = clone.baseSize = 0.9f;
        clone.visual.localScale = Vector3.one * 0.9f;
        clone.Launch(velocity);
        Destroy(clone.gameObject, 3.5f);
    }

    void Explode()
    {
        HasImpacted = true;
        if (InFlight == this) InFlight = null;
        Blast(transform.position, 2.4f, body, 0.65f);
        visual.gameObject.SetActive(false);
        hitbox.enabled = false;
        body.isKinematic = true;
        foreach (var t in trails) t.emitting = false;
    }

    /// <summary>Stone, iron or a boulder in between takes the force out of a blast.</summary>
    static bool Covered(Vector3 from, Vector3 to)
    {
        foreach (RaycastHit hit in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to)))
        {
            Rigidbody rb = hit.rigidbody;
            if (!rb || rb.TryGetComponent(out Destructible block) && block.kind == Destructible.Kind.Stone || rb.isKinematic && !rb.TryGetComponent(out Enemy _) && !rb.TryGetComponent(out Bird _)) return true;
        }
        return false;
    }

    static readonly HashSet<Rigidbody> thrown = new HashSet<Rigidbody>();

    /// <summary>Explosion: throws bodies outward, shatters the closest blocks, and knocks out targets in its inner part.</summary>
    public static void Blast(Vector3 center, float reach, Rigidbody source, float power = 1f)
    {
        AnimeVFX.Instance.Detonation(center, reach / 4.5f);
        thrown.Clear(); // a roof has several colliders but must be pushed once
        foreach (Collider c in Physics.OverlapSphere(center, reach))
        {
            Rigidbody rb = c.attachedRigidbody;
            if (!rb || rb == source || rb.TryGetComponent(out Bird _) || !thrown.Add(rb)) continue;
            float near = 1 - Mathf.Clamp01(Vector3.Distance(c.ClosestPoint(center), center) / reach);
            if (rb.TryGetComponent(out Tnt tnt)) { tnt.Light(0.16f); continue; }
            Vector3 push = ((rb.worldCenterOfMass - center).normalized + Vector3.up * 0.5f) * ((4f + 14f * near) * power);
            if (rb.TryGetComponent(out Enemy enemy))
            {
                if (Covered(center, rb.worldCenterOfMass)) near *= 0.3f;
                if (near > 0.35f) enemy.KnockOut(push * 0.7f);
                else enemy.Stagger(push * 0.25f);
                continue;
            }
            if (near > 0.6f / power && rb.TryGetComponent(out Destructible block)) block.Break(center);
            rb.AddForce(push, ForceMode.VelocityChange);
        }
    }

    // ---------------------------------------------------------------- flight

    void Update()
    {
        // Idle wiggle in the sling, hard flapping in flight.
        float t = Time.time, flap = launched && !HasImpacted ? Mathf.Sin(t * 38f) * 42f : Mathf.Sin(t * 5f) * 7f;
        for (int i = 0; i < wings.Length; i++)
            wings[i].localRotation = Quaternion.Euler(0, 0, flap * (i == 0 ? -1 : 1));

        // Squash and stretch on a spring: long at speed, flat on a hit, breathing while it waits.
        float wanted = !launched ? Mathf.Sin(t * 3.2f) * 0.025f : HasImpacted ? 0f : Mathf.Clamp(body.linearVelocity.magnitude * 0.006f, 0f, 0.2f);
        float dt = Mathf.Min(Time.deltaTime, 0.033f);
        stretchSpeed += (wanted - stretch) * 260f * dt;
        stretchSpeed *= Mathf.Exp(-11f * dt);
        stretch = Mathf.Clamp(stretch + stretchSpeed * dt, -0.4f, 0.35f);
        if (!Mathf.Approximately(size, targetSize))
        {
            size = Mathf.MoveTowards(size, targetSize, Time.deltaTime * 6f);
            hitbox.radius = Radius * size;
        }
        visual.localScale = new Vector3(1 - stretch * 0.5f, 1 - stretch * 0.5f, 1 + stretch) * size;
        if (fuse && !HasImpacted)
        {
            fuse.localScale = Vector3.one * (1 + 0.35f * Mathf.Abs(Mathf.Sin(t * (launched ? 30f : 9f))));
            if (t > nextSpark) { nextSpark = t + (launched ? 0.02f : 0.07f); AnimeVFX.Instance.FuseSpark(fuse.position); }
        }
        if (launched) return;
        // Waiting in the sling it looks around and shuffles.
        visual.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.9f) * 3f, (Mathf.PerlinNoise(t * 0.5f, 3f) - 0.5f) * 26f, Mathf.Sin(t * 2.3f) * 4f);
    }

    void FixedUpdate()
    {
        if (!launched || HasImpacted) return;
        body.AddForce(Wind, ForceMode.Acceleration);
        airTime += Time.fixedDeltaTime;
        AnimeVFX.Instance.Flight(power, body.position, body.linearVelocity, size, color);
        if (autoPower > 0 && airTime >= autoPower) TryUsePower();
        if (body.linearVelocity.sqrMagnitude > 1f)
            body.MoveRotation(Quaternion.LookRotation(body.linearVelocity));
    }

    void OnCollisionEnter(Collision c)
    {
        if (!launched || c.rigidbody && c.rigidbody.TryGetComponent(out Bird _)) return;
        float impulse = c.impulse.magnitude;
        ContactPoint contact = c.GetContact(0);
        if (HasImpacted)
        {
            if (impulse > 18f) AnimeVFX.Instance.Impact(contact.point, contact.normal, 0.6f, false);
            return;
        }

        // Never wasted: an unused power goes off on contact.
        if (PowerReady) TryUsePower();
        HasImpacted = true;
        stretchSpeed = -9f;
        if (InFlight == this) InFlight = null;
        foreach (var t in trails) t.emitting = false;
        float force = Mathf.Clamp01(impulse / 90f);
        AnimeVFX.Instance.Impact(contact.point, contact.normal, Mathf.Lerp(0.5f, 1.5f, force), true);
        if (!c.collider.GetComponentInParent<Enemy>())
            GameHUD.Instance.Popup(force > 0.35f ? "WHAM!" : "BONK!", contact.point + Vector3.up, force);
        AnimeVFX.Instance.Hit(power, contact.point, contact.normal, color);
    }
}
