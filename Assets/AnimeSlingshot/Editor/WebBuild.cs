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
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true; // simple web hosts do not announce compressed files
        PlayerSettings.WebGL.nameFilesAsHashes = true;     // a new version never meets old files in the browser's cache
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.SplashScreen.show = false;           // the page has its own loading screen
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
        PlayerSettings.WebGL.initialMemorySize = 128;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
        PlayerSettings.SetIl2CppCodeGeneration(UnityEditor.Build.NamedBuildTarget.WebGL, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize); // a third less to download

#if UNITY_WEBGL // this setting only exists where web support is installed
        UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.RuntimeSpeed; // slower to build, faster to play
#endif

        ShrinkPictures();
        MeshDeformation deformation = PlayerSettings.meshDeformation;
        PlayerSettings.meshDeformation = MeshDeformation.GPU; // the batched way needs a feature browsers lack, and would fall back to the processor

        int[] shadows = SoftShadows(null);

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/AnimeSlingshot/AnimeSlingshot.unity" },
            locationPathName = Folder,
            target = BuildTarget.WebGL,
            targetGroup = BuildTargetGroup.WebGL,
        });
        PlayerSettings.meshDeformation = deformation;
        SoftShadows(shadows);
        bool good = report.summary.result == BuildResult.Succeeded;
        if (good) File.WriteAllText(Folder + "/.nojekyll", ""); // GitHub Pages then serves every file as it is
        Debug.Log($"Web build {report.summary.result}: {report.summary.totalErrors} errors, {report.summary.totalSize / 1048576} MB, {report.summary.totalTime}");
        if (Application.isBatchMode) EditorApplication.Exit(good ? 0 : 1);
    }

    /// <summary>Gives browsers the quick kind of soft shadow edge, which looks nearly the same. Returns the project's own settings, to be put back.</summary>
    static int[] SoftShadows(int[] restore)
    {
        string[] found = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");
        var before = new int[found.Length];
        for (int i = 0; i < found.Length; i++)
        {
            var settings = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(found[i])));
            SerializedProperty quality = settings.FindProperty("m_SoftShadowQuality");
            before[i] = quality.intValue;
            quality.intValue = restore != null ? restore[i] : 1; // low
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssets();
        return before;
    }

    /// <summary>The level photos, medals and portraits take most of the picture data; only the web version squeezes them.</summary>
    static void ShrinkPictures()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/AnimeSlingshot/UI", "Assets/AnimeSlingshot/Portraits" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid), name = Path.GetFileName(path);
            if (!name.StartsWith("Photo") && !name.StartsWith("Medal") && !path.Contains("/Portraits/")) continue;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            TextureImporterPlatformSettings web = importer.GetPlatformTextureSettings("WebGL");
            if (web.overridden && web.format == TextureImporterFormat.DXT5Crunched) continue;
            web.overridden = true;
            web.maxTextureSize = 1024;
            web.format = TextureImporterFormat.DXT5Crunched;
            web.compressionQuality = 85;
            importer.SetPlatformTextureSettings(web);
            importer.SaveAndReimport();
        }
    }
}
