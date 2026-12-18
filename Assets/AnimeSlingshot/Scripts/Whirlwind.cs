using System.Collections.Generic;
using UnityEngine;

/// <summary>Gale's whirlwind: rolls along the flight path, parks at the first structure, and lifts what it catches.</summary>
public class Whirlwind : MonoBehaviour
{
    const float Life = 1.15f, Reach = 1.7f, Height = 3.8f, Strength = 3.5f;

    Vector3 travel;
    float age;
    readonly Collider[] hits = new Collider[128];
    readonly HashSet<Rigidbody> caughtNow = new HashSet<Rigidbody>();

    public static void Spawn(Vector3 position, Vector3 velocity)
    {
        var w = new GameObject("Whirlwind").AddComponent<Whirlwind>();
        position.y = Mathf.Max(GameModes.Instance.Current.stage.transform.position.y, position.y - 1.8f); // works on the floor the bird reached
        w.transform.position = position;
        velocity.y = 0;
        w.travel = velocity.normalized * Mathf.Clamp(velocity.magnitude, 8f, 24f);
    }

    void FixedUpdate()
    {
        age += Time.fixedDeltaTime;
        if (age > Life) { Destroy(gameObject); return; }

        Vector3 center = transform.position;
        int count = Physics.OverlapCapsuleNonAlloc(center, center + Vector3.up * Height, Reach, hits);
        bool caught = false;
        caughtNow.Clear(); // a roof has several colliders but must be pulled once
        for (int i = 0; i < count; i++)
        {
            Rigidbody rb = hits[i].attachedRigidbody;
            if (!rb || !caughtNow.Add(rb)) continue;
            if (rb.isKinematic && rb.TryGetComponent(out Enemy patrol)) patrol.KnockOut(Vector3.up * 3f);
            if (rb.isKinematic) continue;
            Vector3 inward = center - rb.worldCenterOfMass;
            inward.y = 0;
            if (!rb.TryGetComponent(out Bird _) && inward.magnitude < 1.8f) caught = true;
            Vector3 swirl = Vector3.Cross(Vector3.up, inward.normalized);
            float lift = rb.worldCenterOfMass.y < center.y + Height ? 14f : 0f;
            rb.AddForce((swirl * 9f + inward.normalized * 6f + Vector3.up * lift) * Mathf.Clamp01(Strength / rb.mass), ForceMode.Acceleration);
        }
        if (caught) travel = Vector3.Lerp(travel, Vector3.zero, 0.2f);
        transform.position += travel * Time.fixedDeltaTime;
        AnimeVFX.Instance.Twister(center, age, Height);
    }
}
