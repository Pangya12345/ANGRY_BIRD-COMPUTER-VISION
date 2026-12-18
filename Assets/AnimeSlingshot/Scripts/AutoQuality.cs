using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Keeps the game smooth on weak graphics: draws at a lower resolution, then without the costly extras, until the frame rate holds.</summary>
public class AutoQuality : MonoBehaviour
{
    const float Good = 1f / 50f, Bad = 1f / 38f, Lowest = 0.55f;

    float measured, seconds;
    int frames, calm;

#if !UNITY_EDITOR // in the Editor this would change the project's own settings
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => DontDestroyOnLoad(new GameObject("Auto Quality", typeof(AutoQuality)));
#endif

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (Time.timeSinceLevelLoad < 1.5f || dt > 0.5f) { measured = seconds = frames = 0; return; } // loading, or the window was hidden
        seconds += dt;
        frames++;
        if (seconds < 1.5f) return;
        measured = seconds / frames;
        seconds = frames = 0;
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp)) return;

        if (measured > Bad)
        {
            calm = 0;
            if (rp.renderScale > Lowest) rp.renderScale = Mathf.Max(Lowest, rp.renderScale * Mathf.Clamp(Mathf.Sqrt(Good / measured), 0.7f, 0.92f));
            else if (rp.msaaSampleCount > 1) rp.msaaSampleCount = 1;
            else if (rp.shadowDistance > 50f) rp.shadowDistance = 50f;
        }
        else if (measured < Good && rp.renderScale < 1f && ++calm >= 6) // patient on the way up, so it does not flicker between two settings
        {
            calm = 0;
            rp.renderScale = Mathf.Min(1f, rp.renderScale * 1.06f);
        }
    }
}
