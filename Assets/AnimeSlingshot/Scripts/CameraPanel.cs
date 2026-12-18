using UnityEngine;
using UnityEngine.UI;

/// <summary>Top-right window: the player on camera with the live tracking, and plain-language help when something is missing.</summary>
public class CameraPanel : MonoBehaviour
{
    public RawImage picture;
    public AspectRatioFitter shape;
    public Text message, caption, hint;
    public Image light;
    public Button actionButton, centerButton, switchButton;
    public Text actionLabel;

    Button screenButton;

    static readonly Color Good = new Color(0.45f, 1f, 0.6f), Waiting = new Color(1f, 0.85f, 0.35f), Bad = new Color(1f, 0.5f, 0.45f);
    static readonly Color Right = new Color(0.3f, 1f, 0.5f), Wrong = new Color(1f, 0.55f, 0.5f); // like the line in the picture

    void Awake()
    {
        actionButton.onClick.AddListener(Act);
        centerButton.onClick.AddListener(() => TrackerLink.Instance.Center());
        switchButton.onClick.AddListener(() => TrackerLink.Instance.NextCamera());
        // The dark window is one big ON button while the camera is off: easier to hit, above all with a thumb.
        var window = picture.transform.parent.GetComponent<Image>();
        window.raycastTarget = true;
        screenButton = window.gameObject.AddComponent<Button>();
        screenButton.transition = Selectable.Transition.None;
        screenButton.onClick.AddListener(Act);
    }

    void Act()
    {
        var link = TrackerLink.Instance;
        if (link.State == TrackerLink.CameraState.NotInstalled) link.Install();
        else link.SetEnabled(!link.Enabled);
    }

    void LateUpdate()
    {
        var link = TrackerLink.Instance;
        if (!link) return;
        Texture2D view = link.View;
        picture.enabled = view;
        if (view)
        {
            picture.texture = view;
            shape.aspectRatio = (float)view.width / view.height;
        }

        var (text, color) = Describe(link);
        message.text = text;
        message.color = color == Good ? Color.white : color;
        light.color = color * (color == Waiting ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f) : 1f);
        bool tracking = link.State == TrackerLink.CameraState.Tracking;
        caption.text = tracking ? "TRACKING" : "CAMERA";
        hint.text = tracking ? link.Hint : "";
        hint.color = !link.Locked ? Color.white : link.Ready || link.Hint.StartsWith("LOCKED") ? Right : Wrong;
        actionLabel.text = link.State == TrackerLink.CameraState.NotInstalled ? "SET UP" : link.Enabled ? "OFF" : "ON";
        bool live = link.Enabled && link.State >= TrackerLink.CameraState.NoHands || link.State == TrackerLink.CameraState.Dark;
        centerButton.gameObject.SetActive(live);
        screenButton.interactable = !link.Enabled;
        switchButton.gameObject.SetActive(live || link.State == TrackerLink.CameraState.NoCamera);
    }

    static (string, Color) Describe(TrackerLink link)
    {
        switch (link.State)
        {
            case TrackerLink.CameraState.Tracking: return ("", Good);
            case TrackerLink.CameraState.NoHands: return ("", Waiting); // the picture speaks for itself
            case TrackerLink.CameraState.Starting: return ("STARTING THE CAMERA...", Waiting);
            case TrackerLink.CameraState.Installing: return ("SETTING UP...\n<size=22>this takes a few minutes, once</size>", Waiting);
            case TrackerLink.CameraState.NotInstalled: return ("HAND CONTROL\n<size=22>press SET UP once (needs internet), or use the mouse</size>", Waiting);
            case TrackerLink.CameraState.NoCamera: return (Application.platform == RuntimePlatform.WebGLPlayer
                ? "NO CAMERA\n<size=22>allow it next to the web address, or use the mouse</size>" : "NO CAMERA FOUND\n<size=22>plug one in - the mouse works too</size>", Bad);
            case TrackerLink.CameraState.Dark: return ("THE PICTURE IS BLACK\n<size=22>open the lens cover or switch camera</size>", Bad);
            case TrackerLink.CameraState.NoModel: return ("TRACKING FILES MISSING\n<size=22>connect to the internet once - the mouse works</size>", Bad);
            case TrackerLink.CameraState.Failed: return ("CAMERA UNAVAILABLE\n<size=22>the mouse works - see tracker/tracker.log</size>", Bad);
            default: return (Application.platform == RuntimePlatform.WebGLPlayer
                ? $"PLAY WITH YOUR HANDS\n<size=22>{(Application.isMobilePlatform ? "tap here" : "press ON")} to use your camera\nthe picture stays on your {(Application.isMobilePlatform ? "phone" : "computer")}</size>" : "CAMERA OFF\n<size=22>playing with the mouse</size>", new Color(0.8f, 0.85f, 1f));
        }
    }
}
