using UnityEngine;

/// <summary>A fort block. Shatters when hit harder than breakImpulse (0 = unbreakable).</summary>
[RequireComponent(typeof(Rigidbody))]
public class Destructible : MonoBehaviour
{
    public enum Kind { Wood, Glass, Stone }

    /// <summary>Ignore contacts while the fort settles after loading.</summary>
    public const float SettleTime = 1.5f;

    public Kind kind;
    public float breakImpulse = 60f;
    public int score = 50;

    bool broken;

    // Asleep until something touches it, so the stack cannot creep or topple on its own.
    void Start() => GetComponent<Rigidbody>().Sleep();

    void OnCollisionEnter(Collision c)
    {
        if (broken || Time.timeSinceLevelLoad < SettleTime) return;
        float impulse = c.impulse.magnitude;
        ContactPoint contact = c.GetContact(0);

        if (breakImpulse > 0 && impulse > breakImpulse)
            Break(contact.point);
        else if (impulse > 25f)
            AnimeVFX.Instance.Impact(contact.point, contact.normal, 0.55f, false);
    }

    public void Break(Vector3 point)
    {
        if (broken || breakImpulse <= 0) return;
        broken = true;
        AnimeVFX.Instance.Shatter(transform.position, GetComponent<Collider>().bounds.extents, kind);
        GameHUD.Instance.AddScore(score);
        if (kind == Kind.Wood) GameHUD.Instance.Popup("SMASH!", point, 0.3f);
        Destroy(gameObject);
    }
}
