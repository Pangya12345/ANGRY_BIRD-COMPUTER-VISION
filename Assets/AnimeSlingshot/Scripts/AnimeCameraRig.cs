using UnityEngine;

/// <summary>Over-the-shoulder aim camera, bird chase camera, shake, FOV punch and hitstop.</summary>
[RequireComponent(typeof(Camera))]
public class AnimeCameraRig : MonoBehaviour
{
    public static AnimeCameraRig Instance { get; private set; }

    public Vector3 aimPosition = new Vector3(1f, 3.6f, -6.6f);
    public Vector3 aimLookAt = new Vector3(0f, 2.9f, 26f);
    public float baseFov = 46f;

    Camera cam;
    Bird target;
    Vector3 position, look, positionVelocity, lookVelocity, impactPoint, impactView;
    Vector2 aim;
    float pull, trauma, fovPunch, hitstopUntil, smooth = 0.15f;
    bool following, impacted, titled;
    float intro = -1f, party = -1f, slowUntil;

    const float IntroTime = 2.8f;

    /// <summary>True while the camera flies from the fort back to the slingshot.</summary>
    public bool InIntro => intro >= 0f;

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        position = aimPosition;
        look = aimLookAt;
    }

    void OnDestroy() => Time.timeScale = 1f;

    public void SetAim(Vector2 a, float p) { aim = a; pull = p; }
    public void Shake(float amount) => trauma = Mathf.Clamp01(trauma + amount);

    public void Hitstop(float seconds = 0.04f)
    {
        if (GameModes.Instance.Paused) return;
        hitstopUntil = Time.unscaledTime + seconds;
        Time.timeScale = 0.05f;
    }

    public void Punch(float degrees) => fovPunch += degrees;

    /// <summary>Opening shot of a level: past the creatures, then back to the slingshot.</summary>
    public void Intro() => intro = 0f;
    public void SkipIntro() { if (intro >= 0f) { intro = -1f; smooth = 0.3f; } }

    /// <summary>Slow motion for the winning hit.</summary>
    public void SlowMotion(float seconds)
    {
        slowUntil = Time.unscaledTime + seconds;
        if (!GameModes.Instance.Paused && Time.timeScale > 0.3f) Time.timeScale = 0.3f;
    }

    /// <summary>Circles the beaten fort until the next level loads.</summary>
    public void Celebrate()
    {
        following = false;
        party = 0f;
    }

    float Clock => Time.unscaledTime < slowUntil ? 0.3f : 1f;

    public void Follow(Bird bird, float power)
    {
        target = bird;
        following = true;
        impacted = false;
        smooth = 0.12f;
        fovPunch = Mathf.Lerp(10f, 26f, power);
        Shake(0.25f * power);
    }

    public void ReturnToAim()
    {
        following = false;
        target = null;
        smooth = 0.35f;
    }

    void LateUpdate()
    {
        if (hitstopUntil > 0 && Time.unscaledTime >= hitstopUntil) { hitstopUntil = 0; Time.timeScale = GameModes.Instance.Paused ? 0f : Clock; }
        if (slowUntil > 0 && Time.unscaledTime >= slowUntil) { slowUntil = 0; if (!GameModes.Instance.Paused && hitstopUntil == 0) Time.timeScale = 1f; }

        Vector3 wantPos, wantLook;
        if (GameModes.Instance.TitleOpen)
        {
            // Title screen: drift slowly past the fort and its residents.
            float t = Time.unscaledTime * 0.13f, floor = GameModes.Instance.Current.stage.transform.position.y;
            wantPos = new Vector3(Mathf.Sin(t) * 7f, floor + 4.2f + Mathf.Sin(t * 1.7f) * 0.8f, 14f);
            wantLook = new Vector3(Mathf.Sin(t) * 1.5f - 3.6f, floor + 4.9f, 31f); // the fort sits right of the menu
            if (!titled) { titled = true; position = wantPos; look = wantLook; }
            smooth = 0.9f;
        }
        else if (party >= 0f)
        {
            party += Time.unscaledDeltaTime;
            float floor = GameModes.Instance.Current.stage.transform.position.y, a = party * 0.32f - 0.35f;
            wantPos = new Vector3(Mathf.Sin(a) * 17f, floor + 6.5f + party * 0.5f, 30f - Mathf.Cos(a) * 19f);
            wantLook = new Vector3(0, floor + 6.2f, 31f);
            smooth = 0.8f;
        }
        else if (intro >= 0f && !GameModes.Instance.MenuOpen)
        {
            float floor = GameModes.Instance.Current.stage.transform.position.y, t = Mathf.Clamp01(intro / IntroTime), k = t * t * (3 - 2 * t);
            Vector3 a = new Vector3(-9.5f, floor + 3.2f, 20.5f), b = new Vector3(7f, floor + 8.5f, 12f);
            wantPos = Vector3.Lerp(Vector3.Lerp(a, b, k), Vector3.Lerp(b, aimPosition, k), k);
            wantLook = Vector3.Lerp(new Vector3(1.5f, floor + 3.4f, 31f), aimLookAt, k);
            if (intro == 0f) { position = wantPos; look = wantLook; positionVelocity = lookVelocity = Vector3.zero; }
            smooth = 0.12f;
            intro += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (intro >= IntroTime) SkipIntro();
        }
        else if (following && target)
        {
            if (!impacted && target.HasImpacted)
            {
                impacted = true;
                smooth = 0.4f;
                impactPoint = target.transform.position;
                // Stay back and above so the whole collapse is in frame.
                impactView = new Vector3(impactPoint.x * 0.5f + 5f, Mathf.Max(impactPoint.y + 2.5f, 5f), impactPoint.z - 13f);
            }
            if (impacted) { wantPos = impactView; wantLook = impactPoint; }
            else
            {
                Vector3 dir = target.Velocity.sqrMagnitude > 1 ? target.Velocity.normalized : target.transform.forward;
                wantPos = target.transform.position - dir * 5.5f + Vector3.up * 1.3f;
                wantPos.y = Mathf.Max(wantPos.y, 1.2f);
                wantLook = target.transform.position + dir * 6f;
            }
        }
        else
        {
            wantPos = aimPosition + new Vector3(aim.x * 0.7f, aim.y * 0.25f, -pull * 1.5f);
            wantLook = aimLookAt + new Vector3(aim.x * 5f, aim.y * 1.8f, 0);
            smooth = Mathf.MoveTowards(smooth, 0.15f, Time.deltaTime * 0.35f);
        }

        float dt = Mathf.Max(GameModes.Instance.MenuOpen ? Time.unscaledDeltaTime : Time.deltaTime, 0.0001f);
        position = Vector3.SmoothDamp(position, wantPos, ref positionVelocity, smooth, Mathf.Infinity, dt);
        look = Vector3.SmoothDamp(look, wantLook, ref lookVelocity, smooth * 0.8f, Mathf.Infinity, dt);

        trauma = Mathf.MoveTowards(trauma, 0, Time.unscaledDeltaTime * 1.6f);
        float s = trauma * trauma, n = Time.unscaledTime * 28f;
        Quaternion aimRotation = Quaternion.LookRotation(look - position);
        var offset = new Vector3(Mathf.PerlinNoise(n, 0) - 0.5f, Mathf.PerlinNoise(0, n) - 0.5f, 0) * (s * 1.4f);
        transform.SetPositionAndRotation(
            position + aimRotation * offset,
            aimRotation * Quaternion.Euler(0, 0, (Mathf.PerlinNoise(n, n) - 0.5f) * s * 9f));

        fovPunch = Mathf.Lerp(fovPunch, 0, 1 - Mathf.Exp(-4.5f * Time.deltaTime));
        cam.fieldOfView = baseFov + fovPunch;
    }
}
