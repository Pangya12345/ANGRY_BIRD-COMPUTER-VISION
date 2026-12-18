#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>Browser half: the page (WebGLTemplates/FuriousFuel/hands) finds the hands; the picture never leaves the player's computer.</summary>
public partial class TrackerLink
{
    [DllImport("__Internal")] static extern void FuriousHandsStart();
    [DllImport("__Internal")] static extern void FuriousHandsStop();
    [DllImport("__Internal")] static extern void FuriousHandsNext();
    [DllImport("__Internal")] static extern void FuriousHandsCenter();
    [DllImport("__Internal")] static extern void FuriousHandsUnlock();
    [DllImport("__Internal")] static extern string FuriousHandsRead();
    [DllImport("__Internal")] static extern int FuriousHandsViewSize();
    [DllImport("__Internal")] static extern void FuriousHandsDraw(int texture);

    float lastPacket = -99f;

    // The browser asks for the camera, so that waits until the player presses ON.
    void Awake() => Instance = this;

    void OnDestroy() => FuriousHandsStop();

    public bool TryRead(out Packet packet)
    {
        packet = null;
        if (!Enabled) return false;
        for (string json = FuriousHandsRead(); !string.IsNullOrEmpty(json); json = FuriousHandsRead())
            if (TryParse(json, out packet)) return Enabled;
        return false;
    }

    public void SetEnabled(bool on)
    {
        Enabled = on;
        if (on) { State = CameraState.Starting; lastPacket = Time.realtimeSinceStartup; FuriousHandsStart(); return; }
        FuriousHandsStop();
        State = CameraState.Off;
        Hide();
    }

    public void NextCamera() => FuriousHandsNext();
    public void Center() => FuriousHandsCenter();
    /// <summary>Back to aiming: the fist was meant for something else.</summary>
    public void Unlock() => FuriousHandsUnlock();
    public void Install() { }

    void Hide()
    {
        if (View) Destroy(View);
        View = null;
    }

    void LateUpdate()
    {
        if (!Enabled) return;
        int size = FuriousHandsViewSize(), width = size >> 16, height = size & 0xFFFF;
        if (size == 0) { Hide(); return; }
        if (!View || View.width != width || View.height != height)
        {
            Hide();
            View = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Camera View", wrapMode = TextureWrapMode.Clamp };
            View.Apply(false, true);
        }
        FuriousHandsDraw((int)View.GetNativeTexturePtr());
    }
}
#endif
