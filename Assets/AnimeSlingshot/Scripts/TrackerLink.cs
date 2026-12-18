using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Starts the webcam tracker (tracker/tracker.py), keeps it running, and receives its aim data and camera picture.
/// Lives for the whole session, so restarting a level never interrupts the camera. Only talks to this computer.
/// </summary>
[DefaultExecutionOrder(-200)]
public class TrackerLink : MonoBehaviour
{
    [Serializable]
    public class Packet
    {
        public float aim_x;
        public float aim_y;
        public float pull_strength;
        public bool is_pinched;
        public bool tracked = true; // stays true when a sender omits the field
        public string status = "ok";
        public string style = "";
        public int fps;
    }

    public enum CameraState { Off, NotInstalled, Installing, Starting, NoCamera, Dark, NoModel, Failed, NoHands, Tracking }

    public static TrackerLink Instance { get; private set; }

    public const int Port = 5055, PortRange = 4;
    const string EnabledKey = "camera.enabled";
    const int MaxView = 60000, MaxPicture = 1280;
    static readonly byte[] ViewMagic = Encoding.ASCII.GetBytes("FFCAM1");

    /// <summary>Newest camera picture with the tracking drawn on it; null until one arrives.</summary>
    public Texture2D View { get; private set; }
    public CameraState State { get; private set; } = CameraState.Off;
    /// <summary>"bow", "hands" or "solo": how the player is controlling the sling.</summary>
    public string Style { get; private set; } = "";
    public int Fps { get; private set; }
    public bool Enabled { get; private set; }

    readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
    byte[] newestView;
    UdpClient udp;
    Thread listener;
    volatile bool running;
    volatile IPEndPoint sender;
    int boundPort;

    Process tracker, installer;
    int crashes;
    float nextHello, nextStart, startedAt, lastPacket = -99f, lastView = -99f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (Instance) return;
        var go = new GameObject("Tracker Link");
        DontDestroyOnLoad(go);
        go.AddComponent<TrackerLink>();
    }

    void Awake()
    {
        Instance = this;
        Enabled = PlayerPrefs.GetInt(EnabledKey, 1) == 1;
        Listen();
    }

    void OnApplicationQuit() => Close();
    void OnDisable() => Close(); // also runs when scripts are reloaded in the Editor

    void Close()
    {
        StopTracker();
        running = false;
        listener?.Join(600); // closing while Receive is blocked would leak the port
        listener = null;
        udp?.Close();
        udp = null;
        if (View) Destroy(View);
        View = null;
    }

    // ---------------------------------------------------------------- what the rest of the game uses

    /// <summary>Next unread aim packet. Damaged packets are dropped here.</summary>
    public bool TryRead(out Packet packet)
    {
        while (inbox.TryDequeue(out string json))
        {
            try { packet = JsonUtility.FromJson<Packet>(json); }
            catch (ArgumentException) { continue; }
            if (packet == null || !IsFinite(packet.aim_x) || !IsFinite(packet.aim_y) || !IsFinite(packet.pull_strength)) continue;
            Note(packet);
            return true;
        }
        packet = null;
        return false;
    }

    public void SetEnabled(bool on)
    {
        Enabled = on;
        PlayerPrefs.SetInt(EnabledKey, on ? 1 : 0);
        crashes = 0;
        nextStart = 0;
        if (!on) StopTracker();
    }

    public void NextCamera() => Send("camera");
    public void Center() => Send("center");

    /// <summary>First-time setup in a visible window: creates the Python environment next to the tracker.</summary>
    public void Install()
    {
        if (State != CameraState.NotInstalled && State != CameraState.Failed) return;
        if (Application.platform != RuntimePlatform.WindowsEditor && Application.platform != RuntimePlatform.WindowsPlayer)
        {
            Debug.LogWarning("Set the tracker up by hand on this system: see the top of tracker/tracker.py.");
            return;
        }
        try
        {
            installer = Process.Start(new ProcessStartInfo(Path.Combine(Folder, "start_tracker.bat"), "--setup") { UseShellExecute = true, WorkingDirectory = Folder });
            crashes = 0;
        }
        catch (Exception e) { Debug.LogWarning("Could not start the camera setup: " + e.Message); }
    }

    // ---------------------------------------------------------------- tracker process

    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "tracker"));
    static string Script => Path.Combine(Folder, "tracker.py");
    /// <summary>The packed tracker that ships with the game: needs no Python, no setup and no internet.</summary>
    static string Packed => Path.Combine(Folder, "app", "tracker.exe");
    static string Python => Path.Combine(Folder, ".venv", Path.DirectorySeparatorChar == '\\' ? "Scripts/python.exe" : "bin/python");
    /// <summary>The note is written last, so a setup that lost its connection halfway does not count.</summary>
    static bool PythonReady => File.Exists(Python) && File.Exists(Script) && (Path.DirectorySeparatorChar != '\\' || File.Exists(Path.Combine(Folder, ".venv", "installed.txt")));
    bool packedFails;

    /// <summary>Packed unless it cannot run here, or the script was edited after packing.</summary>
    bool UsePacked
    {
        get
        {
            if (packedFails || Path.DirectorySeparatorChar != '\\' || !File.Exists(Packed)) return false;
            return !PythonReady || File.GetLastWriteTimeUtc(Packed) >= File.GetLastWriteTimeUtc(Script);
        }
    }

    static bool HasExited(Process p)
    {
        try { return p.HasExited; }
        catch (InvalidOperationException) { return true; }
    }

    void StartTracker()
    {
        bool packed = UsePacked;
        string options = $"--game --port {boundPort}";
        try
        {
            tracker = Process.Start(new ProcessStartInfo(packed ? Packed : Python, packed ? options : "tracker.py " + options)
            {
                WorkingDirectory = Folder,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true, // the tracker stops by itself when this pipe closes, even if the game crashes
            });
            startedAt = Time.realtimeSinceStartup;
            State = CameraState.Starting;
        }
        catch (Exception e) // missing or blocked program, or a platform without processes: the mouse still works
        {
            if (packed && PythonReady) { packedFails = true; return; } // second chance with Python
            crashes = 99;
            State = CameraState.Failed;
            Debug.LogWarning("Could not start the webcam tracker: " + e.Message);
        }
    }

    void StopTracker()
    {
        if (tracker == null) return;
        try
        {
            tracker.StandardInput.Close();
            if (!tracker.WaitForExit(300)) tracker.Kill();
        }
        catch (Exception e) when (e is InvalidOperationException || e is IOException || e is System.ComponentModel.Win32Exception) { }
        tracker.Dispose();
        tracker = null;
        sender = null;
        lastPacket = lastView = -99f;
        State = CameraState.Off;
    }

    void Supervise(float now)
    {
        bool heard = now - lastPacket < 2f; // also true for a tracker the player started by hand
        if (!Enabled) { if (!heard) State = CameraState.Off; return; }
        if (installer != null)
        {
            State = CameraState.Installing;
            if (!HasExited(installer)) return;
            installer.Dispose();
            installer = null;
        }
        if (tracker != null)
        {
            if (!HasExited(tracker))
            {
                if (!heard) State = now - startedAt < 60f ? CameraState.Starting : CameraState.Failed;
                return;
            }
            if (now - startedAt > 120f) crashes = 0;
            crashes++;
            tracker.Dispose();
            tracker = null;
            nextStart = now + 2f * crashes;
            return;
        }
        if (heard || now < nextStart || udp == null) return;
        if (crashes >= 4) { State = CameraState.Failed; return; }
        if (!UsePacked && !File.Exists(Script)) { State = CameraState.Failed; return; }
        if (!UsePacked && !PythonReady) { State = CameraState.NotInstalled; nextStart = now + 1f; return; }
        StartTracker();
    }

    void Note(Packet p)
    {
        lastPacket = Time.realtimeSinceStartup;
        Style = p.style ?? "";
        Fps = p.fps;
        State = p.status switch
        {
            "no_camera" => CameraState.NoCamera,
            "no_model" => CameraState.NoModel,
            "starting" => CameraState.Starting,
            "dark" => CameraState.Dark,
            _ => p.tracked ? CameraState.Tracking : CameraState.NoHands,
        };
    }

    // ---------------------------------------------------------------- network

    void Listen()
    {
        // Exclusive, so a stale socket can never swallow the packets.
        for (int p = Port; p < Port + PortRange && udp == null; p++)
        {
            var client = new UdpClient();
            try
            {
                client.Client.ExclusiveAddressUse = true;
                client.Client.ReceiveTimeout = 200; // lets the thread notice a stop request
                client.Client.ReceiveBufferSize = 1 << 19;
                client.Client.Bind(new IPEndPoint(IPAddress.Loopback, p)); // not reachable from the network
                if (Path.DirectorySeparatorChar == '\\') client.Client.IOControl(-1744830452, new byte[4], null); // SIO_UDP_CONNRESET: a closed tracker must not raise errors here
                udp = client;
                boundPort = p;
            }
            catch (SocketException) { client.Close(); }
        }
        if (udp == null)
        {
            Debug.LogWarning($"UDP ports {Port}-{Port + PortRange - 1} are all busy; mouse control only.");
            return;
        }
        running = true;
        listener = new Thread(Receive) { IsBackground = true, Name = "TrackerUDP" };
        listener.Start();
    }

    void Receive()
    {
        var socket = udp;
        var from = new IPEndPoint(IPAddress.Any, 0);
        while (running)
        {
            try
            {
                byte[] data = socket.Receive(ref from);
                if (!IPAddress.IsLoopback(from.Address)) continue;
                if (IsView(data)) { Interlocked.Exchange(ref newestView, data); continue; }
                if (data.Length > 1024 || inbox.Count >= 256) continue;
                sender = new IPEndPoint(from.Address, from.Port);
                inbox.Enqueue(Encoding.UTF8.GetString(data));
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { return; }
        }
    }

    static bool IsView(byte[] data)
    {
        if (data.Length <= ViewMagic.Length || data.Length > MaxView + ViewMagic.Length) return false;
        for (int i = 0; i < ViewMagic.Length; i++) if (data[i] != ViewMagic[i]) return false;
        return true;
    }

    /// <summary>Tells the tracker that somebody is watching, which switches its camera picture on.</summary>
    void Send(string command)
    {
        var to = sender;
        if (udp == null || to == null) return;
        byte[] data = Encoding.UTF8.GetBytes("{\"hello\":1,\"cmd\":\"" + command + "\"}");
        try { udp.Send(data, data.Length, to); }
        catch (Exception e) when (e is SocketException || e is ObjectDisposedException) { }
    }

    void Update()
    {
        float now = Time.realtimeSinceStartup;
        if (now >= nextHello) { nextHello = now + 0.8f; Send(""); }
        Supervise(now);

        byte[] data = Interlocked.Exchange(ref newestView, null);
        if (data != null && Enabled) Show(data, now);
        else if (View && now - lastView > 2f) { Destroy(View); View = null; }
    }

    void Show(byte[] data, float now)
    {
        var jpeg = new byte[data.Length - ViewMagic.Length];
        Buffer.BlockCopy(data, ViewMagic.Length, jpeg, 0, jpeg.Length);
        if (!SaneJpeg(jpeg)) return;
        if (!View) View = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Camera View", wrapMode = TextureWrapMode.Clamp };
        if (View.LoadImage(jpeg, false)) lastView = now;
    }

    /// <summary>Reads the size from the JPEG header, so a broken packet cannot ask for a gigantic texture.</summary>
    static bool SaneJpeg(byte[] d)
    {
        if (d.Length < 12 || d[0] != 0xFF || d[1] != 0xD8) return false;
        for (int i = 2; i + 9 < d.Length;)
        {
            if (d[i] != 0xFF) return false;
            int marker = d[i + 1], length = d[i + 2] << 8 | d[i + 3];
            if (marker >= 0xC0 && marker <= 0xC2)
            {
                int height = d[i + 5] << 8 | d[i + 6], width = d[i + 7] << 8 | d[i + 8];
                return width > 0 && height > 0 && width <= MaxPicture && height <= MaxPicture;
            }
            if (length < 2) return false;
            i += 2 + length;
        }
        return false;
    }

    static bool IsFinite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
}
