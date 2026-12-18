using System;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using Random = UnityEngine.Random;

/// <summary>
/// A living target. The Animator plays its body language, Animation Rigging keeps its eyes on the bird,
/// and a hard hit, a fall or a throw turns it into a physics ragdoll.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Enemy : MonoBehaviour
{
    /// <summary>One ragdoll piece: a capsule from the bone to a point in the bone's bind-pose space.</summary>
    [Serializable]
    public struct Limb
    {
        public Transform bone;
        [Tooltip("Index of the piece this one hangs from; -1 for the trunk.")]
        public int parent;
        public Vector3 from, to;
        public float radius, mass;
    }

    static readonly string[] Words = { "BOOM!", "SMASH!", "CRASH!", "KAPOW!", "WHACK!" };
    static readonly int Speed = Animator.StringToHash("Speed"), Scared = Animator.StringToHash("Scared"), Wobble = Animator.StringToHash("Wobble"),
        Taunt = Animator.StringToHash("Taunt"), Laugh = Animator.StringToHash("Laugh"), Offset = Animator.StringToHash("Offset");

    [Header("Rig")]
    public Animator animator;
    public Transform look;
    public Rig gaze;
    public GameObject panicFace, koFace;
    [Tooltip("Bone of the sweat drop: grows while scared or wobbling.")]
    public Transform sweat;
    public Limb[] limbs;
    [Tooltip("Resting turn of the model, in degrees.")]
    public float facing;

    [Header("Rules")]
    public float knockoutImpulse = 14f;
    [Tooltip("Runs this far left and right of its start point (0 = stands still).")]
    public float patrolRange;

    public bool KnockedOut { get; private set; }

    const float PatrolRate = 1.1f;

    Rigidbody body;
    Vector3 home, glance, gazeAt;
    float phase, turn, reaction, nextGlance, nextMood, wobbleUntil, seenSince = -1f, laughAt = -1f, sweating;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        home = transform.position;
        phase = home.x * 2.3f + home.y;
        turn = facing;
        reaction = Random.Range(0.05f, 0.45f);
        nextMood = Random.Range(2f, 8f);
        koFace.SetActive(false);
        gazeAt = transform.position + new Vector3(0, 1.6f, -6f);
        look.position = gazeAt;
        animator.SetFloat(Offset, Random.value); // nobody breathes in step
        animator.speed = Random.Range(0.92f, 1.08f);
    }

    void Start()
    {
        GameHUD.Instance.RegisterTarget();
        if (patrolRange > 0) body.isKinematic = true;
        else body.Sleep();
    }

    void Update()
    {
        if (KnockedOut) return;
        bool settled = Time.timeSinceLevelLoad >= Destructible.SettleTime;
        React(settled);
        TurnAndLook();

        if (transform.position.y < -20f) { KnockOut(); return; } // fell off the world: it still counts
        if (patrolRange > 0) return;
        if (!settled) { home = transform.position; return; }
        if (transform.up.y < 0.6f || (transform.position - home).sqrMagnitude > 1.5f * 1.5f) KnockOut();
    }

    /// <summary>Chooses the mood: fear while a bird is coming, balance on a shaking floor, taunts when bored, laughter after a miss.</summary>
    void React(bool settled)
    {
        float now = Time.time;
        Bird bird = Bird.InFlight;
        if (bird)
        {
            if (seenSince < 0) seenSince = now;
            laughAt = -1f;
        }
        else if (seenSince >= 0)
        {
            seenSince = -1f;
            laughAt = now + Random.Range(1.1f, 2.2f); // still standing: that was a miss
            nextMood = now + Random.Range(4f, 9f);
        }
        bool afraid = bird && now - seenSince > reaction;
        animator.SetBool(Scared, afraid);

        if (settled && patrolRange <= 0 && (body.linearVelocity.sqrMagnitude > 0.25f || body.angularVelocity.sqrMagnitude > 0.5f)) wobbleUntil = now + 0.7f;
        bool wobbling = now < wobbleUntil;
        animator.SetBool(Wobble, wobbling);
        sweating = Mathf.MoveTowards(sweating, afraid || wobbling ? 1f : 0f, Time.deltaTime * 4f);
        if (afraid || wobbling || patrolRange > 0) return;

        if (laughAt > 0 && now > laughAt)
        {
            laughAt = -1f;
            if (Random.value < 0.7f) animator.SetTrigger(Laugh);
        }
        else if (now > nextMood)
        {
            nextMood = now + Random.Range(6f, 13f);
            animator.SetTrigger(Taunt);
        }
    }

    /// <summary>After the Animator has written its pose.</summary>
    void LateUpdate()
    {
        if (!KnockedOut) sweat.localScale = Vector3.one * (sweating * (1f + 0.12f * Mathf.Sin(Time.time * 14f)));
    }

    /// <summary>A blast too far away to knock it out: shoved and off balance.</summary>
    public void Stagger(Vector3 push)
    {
        if (KnockedOut) return;
        wobbleUntil = Time.time + 1.4f;
        if (!body.isKinematic) body.AddForce(push, ForceMode.VelocityChange);
    }

    void TurnAndLook()
    {
        float dt = Time.deltaTime;
        float velocity = patrolRange > 0 ? Mathf.Cos(Time.time * PatrolRate + phase) * patrolRange * PatrolRate : 0f;
        animator.SetFloat(Speed, Mathf.Abs(velocity));
        float travel = Mathf.Clamp01(Mathf.Abs(velocity) / 0.9f);
        float wanted = Mathf.Lerp(facing, velocity > 0 ? -72f : 72f, travel * travel);
        turn = Mathf.Lerp(turn, wanted, 1 - Mathf.Exp(-9f * dt));
        // Leans into starts and stops, as a runner's weight does.
        float push = patrolRange > 0 ? Mathf.Sin(Time.time * PatrolRate + phase) * patrolRange * PatrolRate * PatrolRate : 0f;
        animator.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(push * 2.2f, -7f, 7f)) * Quaternion.Euler(0, turn, 0);

        // Eyes: the bird if one is flying, otherwise the slingshot with a wandering glance now and then.
        if (Time.time > nextGlance)
        {
            nextGlance = Time.time + Random.Range(0.8f, 2.8f);
            glance = Random.value < 0.45f ? new Vector3(Random.Range(-9f, 9f), Random.Range(-2f, 4f), 18f) : Vector3.zero;
        }
        Bird bird = Bird.InFlight;
        bool watching = bird && Time.time - seenSince > reaction * 0.4f;
        Vector3 target = watching ? bird.transform.position : new Vector3(0, 2.2f, 0) + glance;
        gazeAt = Vector3.Lerp(gazeAt, target, 1 - Mathf.Exp((watching ? -16f : -5f) * dt));
        // A fixed distance keeps the neck calm when something passes very close.
        Vector3 eyes = transform.position + Vector3.up * 1.6f;
        look.position = eyes + (gazeAt - eyes).normalized * 6f;
        gaze.weight = Mathf.MoveTowards(gaze.weight, watching ? 1f : 0.75f, dt * 2f);
    }

    void FixedUpdate()
    {
        if (patrolRange <= 0 || KnockedOut) return;
        body.MovePosition(home + Vector3.right * (Mathf.Sin(Time.time * PatrolRate + phase) * patrolRange));
    }

    void OnCollisionEnter(Collision c)
    {
        if (KnockedOut || Time.timeSinceLevelLoad < Destructible.SettleTime) return;
        if (c.impulse.magnitude > knockoutImpulse) KnockOut(Vector3.ClampMagnitude(c.impulse / body.mass, 9f) * 0.6f);
    }

    public void KnockOut(Vector3 push = default)
    {
        if (KnockedOut) return;
        KnockedOut = true;
        panicFace.SetActive(false);
        koFace.SetActive(true);
        GoLimp(push + new Vector3(Random.Range(-1.5f, 1.5f), 4.5f, 2f));
        AnimeVFX.Instance.Impact(transform.position + Vector3.up * 1.2f, Vector3.up, 1.2f, true);
        GameHUD.Instance.Popup(Words[Random.Range(0, Words.Length)], transform.position + Vector3.up * 1.6f, 1f);
        GameHUD.Instance.TargetDown();
        Invoke(nameof(Vanish), 4.5f);
    }

    /// <summary>Hands the skeleton from the Animator to physics, keeping the pose of this frame.</summary>
    void GoLimp(Vector3 velocity)
    {
        Vector3 carried = body.isKinematic ? Vector3.zero : body.linearVelocity;
        animator.GetComponent<RigBuilder>().enabled = false;
        animator.enabled = false;
        GetComponent<Collider>().enabled = false;
        body.isKinematic = true;
        body.detectCollisions = false;

        var bodies = new Rigidbody[limbs.Length];
        var colliders = new Collider[limbs.Length];
        Vector3 spin = Random.onUnitSphere * 5f;
        for (int i = 0; i < limbs.Length; i++)
        {
            Limb limb = limbs[i];
            Vector3 along = limb.to - limb.from;
            var shape = new GameObject("Ragdoll Shape") { layer = gameObject.layer };
            shape.transform.SetParent(limb.bone, false);
            shape.transform.localPosition = (limb.from + limb.to) * 0.5f;
            if (along.sqrMagnitude > 1e-6f) shape.transform.localRotation = Quaternion.FromToRotation(Vector3.up, along);
            var capsule = shape.AddComponent<CapsuleCollider>();
            capsule.radius = limb.radius;
            capsule.height = along.magnitude + limb.radius * 2;
            colliders[i] = capsule;

            var rb = bodies[i] = limb.bone.gameObject.AddComponent<Rigidbody>();
            rb.mass = limb.mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.solverIterations = 14;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            for (int j = 0; j < i; j++) Physics.IgnoreCollision(capsule, colliders[j]);
            if (limb.parent < 0) continue;

            var joint = limb.bone.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = bodies[limb.parent];
            joint.axis = Vector3.right;
            joint.swingAxis = Vector3.forward;
            joint.lowTwistLimit = new SoftJointLimit { limit = -65f };
            joint.highTwistLimit = new SoftJointLimit { limit = 65f };
            joint.swing1Limit = new SoftJointLimit { limit = 45f };
            joint.swing2Limit = new SoftJointLimit { limit = 25f };
            joint.enableProjection = true;
            joint.enablePreprocessing = false;
        }
        foreach (var rb in bodies)
        {
            rb.linearVelocity = carried + velocity;
            rb.angularVelocity = spin;
        }
    }

    void Vanish()
    {
        AnimeVFX.Instance.Poof(limbs[0].bone.position, 1f);
        Destroy(gameObject);
    }
}
