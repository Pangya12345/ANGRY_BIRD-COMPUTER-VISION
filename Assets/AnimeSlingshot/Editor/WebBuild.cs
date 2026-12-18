using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Builds the browser version into Builds/Web. Used from the menu, by publish_web.bat and by GitHub (see .github/workflows).</summary>
public static class WebBuild
{
    const string Folder = "Builds/Web";

    [MenuItem("Tools/Anime Slingshot/Build For The Web")]
    public static void Build()
    {
        PlayerSettings.WebGL.template = "PROJECT:FuriousFuel";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true; // simple web hosts do not announce compressed files
        PlayerSettings.WebGL.nameFilesAsHashes = true;     // a new version never meets old files in the browser's cache
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
        PlayerSettings.WebGL.initialMemorySize = 128;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/AnimeSlingshot/AnimeSlingshot.unity" },
            locationPathName = Folder,
            target = BuildTarget.WebGL,
            targetGroup = BuildTargetGroup.WebGL,
        });
        bool good = report.summary.result == BuildResult.Succeeded;
        if (good) File.WriteAllText(Folder + "/.nojekyll", ""); // GitHub Pages then serves every file as it is
        Debug.Log($"Web build {report.summary.result}: {report.summary.totalErrors} errors, {report.summary.totalSize / 1048576} MB, {report.summary.totalTime}");
        if (Application.isBatchMode) EditorApplication.Exit(good ? 0 : 1);
    }
}
