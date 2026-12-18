using UnityEngine;

/// <summary>A bundle of dynamite, or a crate full of it. Any bird hit, hard knock or nearby blast sets it off; the crate also explodes when it falls to the ground.</summary>
[RequireComponent(typeof(Rigidbody))]
public class Tnt : MonoBehaviour
{
    public float reach = 2.7f;
    [Tooltip("Multiplies throw speed and how far out blocks shatter, compared with a bird's own blast.")]
    public float power = 1.05f;
    public float triggerImpulse = 14f;
    [Tooltip("Goes off on touching the ground, or on landing on anything after a fall.")]
    public bool explodesOnLanding;
    public int score = 500;
    public Transform visual;

    bool lit;
    float fuse;

    void Start() => GetComponent<Rigidbody>().Sleep();

    void OnCollisionEnter(Collision c)
    {
        if (Time.timeSinceLevelLoad < Destructible.SettleTime) return;
        Rigidbody other = c.rigidbody;
        bool bird = other && other.TryGetComponent(out Bird _);
        bool landed = explodesOnLanding && (!other || c.relativeVelocity.magnitude > 4.5f); // only the ground has no rigidbody
        if (bird || landed || c.impulse.magnitude > triggerImpulse) Light(0.03f);
    }

    /// <summary>Starts the (very short) fuse, so a chain of bombs ripples instead of going off in one frame.</summary>
    public void Light(float delay)
    {
        if (lit) return;
        lit = true;
        fuse = delay;
    }

    void Update()
    {
        if (!lit) return;
        visual.localScale = Vector3.one * (1.15f + 0.1f * Mathf.Sin(Time.time * 70f));
        if ((fuse -= Time.deltaTime) > 0) return;
        Vector3 center = transform.position + transform.up * 0.4f;
        enabled = false;
        GetComponent<Collider>().enabled = false;
        GameHUD.Instance.AddScore(score);
        GameHUD.Instance.Popup("TNT!  +" + score, center + Vector3.up * 2f, 1.2f);
        Bird.Blast(center, reach, GetComponent<Rigidbody>(), power);
        Destroy(gameObject);
    }
}
