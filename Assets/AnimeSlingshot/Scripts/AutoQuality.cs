using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Keeps the game smooth on weak graphics: draws at a lower resolution, then without the costly extras, until the frame rate holds.</summary>
public class AutoQuality : MonoBehaviour
{
#if UNITY_WEBGL
    const float Good = 1f / 56f, Bad = 1f / 50f, Lowest = 0.5f; // browsers show 60 pictures a second, and anything uneven is easy to see
#else
    const float Good = 1f / 50f, Bad = 1f / 38f, Lowest = 0.55f;
#endif

    float highest = 1f;

    float measured, seconds;
    int frames, calm;

#if !UNITY_EDITOR // in the Editor this would change the project's own settings
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => DontDestroyOnLoad(new GameObject("Auto Quality", typeof(AutoQuality)));
#endif

#if UNITY_WEBGL && !UNITY_EDITOR
    /// <summary>A browser draws more slowly than the desktop game, so it starts with lighter shadows and edges and a sensible number of pixels.</summary>
    void Start()
    {
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp)) return;
        rp.supportsCameraOpaqueTexture = false; // nothing here looks through the picture, so the copy was wasted
        rp.msaaSampleCount = 2;
        rp.mainLightShadowmapResolution = 2048;
        rp.shadowCascadeCount = 2;
        rp.shadowDistance = 65f;
        rp.renderScale = Mathf.Clamp(Mathf.Sqrt(1600f * 900f / Mathf.Max(1, Screen.width * Screen.height)), Lowest, 1f); // a strong card climbs from here
    }
#endif

    /// <summary>Switches off the soft contact shading. False if it was off already.</summary>
    static bool DropShading(UniversalRenderPipelineAsset rp)
    {
        bool dropped = false;
        foreach (ScriptableRendererData data in rp.rendererDataList)
            foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                if (feature && feature.isActive && feature.name == "ScreenSpaceAmbientOcclusion") { feature.SetActive(false); dropped = true; }
        return dropped;
    }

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
            if (calm < 0) highest = Mathf.Max(Lowest, rp.renderScale / 1.06f); // the last step up was too much: do not try it again
            calm = 0;
            if (DropShading(rp)) rp.supportsCameraDepthTexture = false; // costs the most and shows the least
            else if (rp.renderScale > 0.8f * highest) rp.renderScale = Mathf.Max(Mathf.Max(Lowest, 0.8f * highest), rp.renderScale * Mathf.Clamp(Mathf.Sqrt(Good / measured), 0.7f, 0.92f));
            else if (rp.msaaSampleCount > 1) rp.msaaSampleCount = 1;
            else if (rp.renderScale > Lowest) rp.renderScale = Mathf.Max(Lowest, rp.renderScale * 0.88f);
            else if (rp.shadowDistance > 50f) rp.shadowDistance = 50f;
        }
        else if (measured < Good && rp.renderScale < highest && ++calm >= 6) // patient on the way up, so it does not flicker between two settings
        {
            calm = -1;
            rp.renderScale = Mathf.Min(highest, rp.renderScale * 1.06f);
        }
        else if (calm < 0) calm = 0;
    }
}
