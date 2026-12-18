using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Builds the browser version into Builds/Web. Used from the menu, by publish_web.bat and by GitHub (see .github/workflows).</summary>
public static class WebBuild
{
    const string Folder = "Builds/Web", Scene = "Assets/AnimeSlingshot/AnimeSlingshot.unity";

    [MenuItem("Tools/Anime Slingshot/Build For The Web")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PlayerSettings.WebGL.template = "PROJECT:FuriousFuel";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true; // simple web hosts do not announce compressed files
        PlayerSettings.WebGL.nameFilesAsHashes = true;     // a new version never meets old files in the browser's cache
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
        PlayerSettings.SplashScreen.show = false;           // the page has its own loading screen
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
        PlayerSettings.WebGL.initialMemorySize = 128;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
        PlayerSettings.SetIl2CppCodeGeneration(UnityEditor.Build.NamedBuildTarget.WebGL, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize); // a third less to download

#if UNITY_WEBGL // this setting only exists where web support is installed
        UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.RuntimeSpeed; // the small kind made every picture 4 ms slower
#endif

        ShrinkPictures();
        MeshDeformation deformation = PlayerSettings.meshDeformation;
        PlayerSettings.meshDeformation = MeshDeformation.GPU; // the batched way needs a feature browsers lack, and would fall back to the processor

        int[] shadows = SoftShadows(null);
        ScriptableRendererFeature[] shading = ContactShading();

        BuildReport report;
        Dictionary<string, byte[]> levels;
        try
        {
            EditorSceneManager.OpenScene(Scene);
            levels = MeshShipping.Pack(Object.FindAnyObjectByType<GameModes>());
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Folder,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.UncompressedAssetBundle, // the download is squeezed as a whole afterwards, which works far better on plain data
            });
        }
        finally
        {
            MeshShipping.Restore();
            PlayerSettings.meshDeformation = deformation;
            SoftShadows(shadows);
            foreach (ScriptableRendererFeature feature in shading) { feature.SetActive(true); EditorUtility.SetDirty(feature); }
            AssetDatabase.SaveAssets();
        }
        bool good = report.summary.result == BuildResult.Succeeded;
        if (good)
        {
            File.WriteAllText(Folder + "/.nojekyll", ""); // GitHub Pages then serves every file as it is
            if (Directory.Exists(Folder + "/Levels")) Directory.Delete(Folder + "/Levels", true);
            Directory.CreateDirectory(Folder + "/Levels");
            foreach (var file in levels) File.WriteAllBytes(Folder + "/" + file.Key, file.Value);
        }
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

    /// <summary>Switches off the soft contact shading, which costs browsers more than anything else. Returns what was switched off.</summary>
    static ScriptableRendererFeature[] ContactShading()
    {
        var off = AssetDatabase.FindAssets("t:UniversalRendererData").Select(g => AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(g)))
            .SelectMany(d => d.rendererFeatures).Where(f => f && f.isActive && f.name == "ScreenSpaceAmbientOcclusion").ToArray();
        foreach (ScriptableRendererFeature feature in off) { feature.SetActive(false); EditorUtility.SetDirty(feature); }
        AssetDatabase.SaveAssets();
        return off;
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
            bool portrait = path.Contains("/Portraits/");
            if (web.overridden && web.format == TextureImporterFormat.DXT5Crunched && importer.mipmapEnabled == portrait) continue;
            importer.mipmapEnabled = portrait; // smaller copies are only possible for sizes like 512; without this the others stayed uncompressed
            web.overridden = true;
            web.maxTextureSize = 512;
            web.format = TextureImporterFormat.DXT5Crunched;
            web.compressionQuality = 85;
            importer.SetPlatformTextureSettings(web);
            importer.SaveAndReimport();
        }
    }
}
