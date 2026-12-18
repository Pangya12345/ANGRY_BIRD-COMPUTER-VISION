using System;
using UnityEngine;

/// <summary>
/// The player's hands, as seen by the camera. Lives for the whole session, so restarting a level never interrupts it.
/// On a computer a separate tracker program does the seeing; in a web browser the page does.
/// </summary>
[DefaultExecutionOrder(-200)]
public partial class TrackerLink : MonoBehaviour
{
    [Serializable]
    public class Packet
    {
        public float aim_x;
        public float aim_y;
        public float pull_strength;
        [Tooltip("The target is locked.")] public bool is_pinched;
        public bool tracked = true; // stays true when a sender omits the field
        public string status = "ok";
        public string style = "";
        public bool ready;
        public string hint = "";
        public int fps;
    }

    public enum CameraState { Off, NotInstalled, Installing, Starting, NoCamera, Dark, NoModel, Failed, NoHands, Tracking }

    public static TrackerLink Instance { get; private set; }

    const string EnabledKey = "camera.enabled";

    /// <summary>Newest camera picture with the tracking drawn on it; null until one arrives.</summary>
    public Texture2D View { get; private set; }
    public CameraState State { get; private set; } = CameraState.Off;
    /// <summary>"palm" while a hand is in control.</summary>
    public string Style { get; private set; } = "";
    public int Fps { get; private set; }
    /// <summary>The player is in the right position to shoot: a fist now sends the bird to the target.</summary>
    public bool Ready { get; private set; }
    /// <summary>A fist has locked the target.</summary>
    public bool Locked { get; private set; }
    /// <summary>The player's next step, in words.</summary>
    public string Hint { get; private set; } = "";
    public bool Enabled { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (Instance) return;
        var go = new GameObject("Tracker Link");
        DontDestroyOnLoad(go);
        go.AddComponent<TrackerLink>();
    }

    static bool TryParse(string json, out Packet packet)
    {
        packet = null;
        try { packet = JsonUtility.FromJson<Packet>(json); }
        catch (ArgumentException) { return false; } // damaged
        if (packet == null || !IsFinite(packet.aim_x) || !IsFinite(packet.aim_y) || !IsFinite(packet.pull_strength)) return false;
        Instance.Note(packet);
        return true;
    }

    void Note(Packet p)
    {
        lastPacket = Time.realtimeSinceStartup;
        Style = p.style ?? "";
        Fps = p.fps;
        Ready = p.ready && p.tracked;
        Locked = p.is_pinched && p.tracked;
        Hint = p.tracked ? p.hint ?? "" : "";
        State = p.status switch
        {
            "no_camera" => CameraState.NoCamera,
            "no_model" => CameraState.NoModel,
            "starting" => CameraState.Starting,
            "dark" => CameraState.Dark,
            _ => p.tracked ? CameraState.Tracking : CameraState.NoHands,
        };
    }

    static bool IsFinite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
}
