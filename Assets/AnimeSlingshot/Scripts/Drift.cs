using UnityEngine;

/// <summary>Gentle idle motion for scenery: bobbing, rocking and circling.</summary>
public class Drift : MonoBehaviour
{
    public float bob, rock, speed = 1f;
    [Tooltip("Circling radius in metres and degrees per second (gulls).")]
    public float circle, turn;

    Vector3 home;
    Quaternion pose;

    void Awake() { home = transform.localPosition; pose = transform.localRotation; }

    void Update()
    {
        float t = Time.time * speed + home.x;
        Vector3 p = home + Vector3.up * (Mathf.Sin(t) * bob);
        Quaternion r = pose * Quaternion.Euler(Mathf.Sin(t * 0.8f) * rock, 0, Mathf.Sin(t * 1.1f + 1) * rock);
        if (circle > 0)
        {
            float a = (Time.time * turn + home.x * 40) * Mathf.Deg2Rad;
            p += new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * circle;
            r = Quaternion.Euler(0, -a * Mathf.Rad2Deg, turn > 0 ? 16 : -16) * r;
        }
        transform.localPosition = p;
        transform.localRotation = r;
    }
}
