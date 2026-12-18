using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Puts the webcam tracker next to the finished game, so hand control works in a build too, with or without internet.</summary>
class TrackerBuild : IPostprocessBuildWithReport
{
    static readonly string[] Files = { "tracker.py", "requirements.txt", "start_tracker.bat" };

    public int callbackOrder => 0;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform == BuildTarget.WebGL) return; // the web page brings its own tracker
        string from = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "tracker"));
        string to = Path.Combine(Path.GetDirectoryName(report.summary.outputPath), "tracker");
        if (!File.Exists(Path.Combine(from, Files[0]))) throw new BuildFailedException("The tracker folder is missing: " + from);
        Directory.CreateDirectory(to);
        foreach (string f in Files) File.Copy(Path.Combine(from, f), Path.Combine(to, f), true);
        CopyFolder(Path.Combine(from, "models"), Path.Combine(to, "models"));

        string app = Path.Combine(from, "app"), exe = Path.Combine(app, "tracker.exe");
        if (!File.Exists(exe) || File.GetLastWriteTimeUtc(exe) < File.GetLastWriteTimeUtc(Path.Combine(from, Files[0])))
            Debug.LogWarning("The packed tracker is missing or older than tracker.py. Run tracker/pack_tracker.bat and build again, or players will need Python and the internet once.");
        if (Directory.Exists(Path.Combine(to, "app"))) Directory.Delete(Path.Combine(to, "app"), true);
        CopyFolder(app, Path.Combine(to, "app"));
    }

    static void CopyFolder(string from, string to)
    {
        if (!Directory.Exists(from)) return;
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (string d in Directory.GetDirectories(from)) CopyFolder(d, Path.Combine(to, Path.GetFileName(d)));
    }
}
