using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Build > WebGL for GitHub Pages: builds the game into Builds/WebGL, ready to publish as a static site.
/// GitHub Pages can't send "Content-Encoding" headers, so the build is gzip-compressed with
/// Decompression Fallback on (the loader unzips it in the browser), and a .nojekyll file is added.
/// From the command line (another copy of the project, or with the Editor closed):
///   Unity -batchmode -projectPath . -buildTarget WebGL -executeMethod WebGLBuild.BuildBatch -buildOutput Builds/WebGL -logFile build.log
/// </summary>
public static class WebGLBuild
{
    public const string DefaultOutput = "Builds/WebGL";

    [MenuItem("Tools/Build/WebGL for GitHub Pages")]
    public static void BuildFromMenu()
    {
        var report = Build(DefaultOutput);
        if (report.summary.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(Path.Combine(DefaultOutput, "index.html"));
    }

    /// <summary>Batch-mode entry point. Exits with 0 on success, 1 on failure.</summary>
    public static void BuildBatch()
    {
        string output = DefaultOutput;
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-buildOutput");
        if (i >= 0 && i + 1 < args.Length) output = args[i + 1];
        BuildReport report = null;
        try { report = Build(output); }
        catch (Exception e) { Debug.LogException(e); }
        EditorApplication.Exit(report != null && report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    public static BuildReport Build(string output)
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true; // GitHub Pages serves .gz without Content-Encoding
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.nameFilesAsHashes = false;

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) throw new BuildFailedException("No scenes are enabled in Build Settings.");

        if (Directory.Exists(output)) Directory.Delete(output, true);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });

        var sum = report.summary;
        Debug.Log($"[WebGLBuild] {sum.result}: {sum.totalErrors} errors, {sum.totalWarnings} warnings, " +
                  $"{sum.totalSize / 1048576f:F1} MB, {sum.totalTime.TotalMinutes:F1} min -> {Path.GetFullPath(output)}");
        if (sum.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(output, ".nojekyll"), "");
            foreach (var f in new DirectoryInfo(output).GetFiles("*", SearchOption.AllDirectories).OrderByDescending(f => f.Length).Take(6))
                Debug.Log($"[WebGLBuild]   {f.Length / 1048576f:F1} MB  {f.FullName.Substring(Path.GetFullPath(output).Length + 1)}");
        }
        return report;
    }
}

/// <summary>
/// Leaves the old deactivated MassiveAliendGround slabs (1M-vertex meshes, replaced by the ground blocks)
/// out of player builds. They stay in the scene in the Editor.
/// </summary>
class StripUnusedGroundFromBuild : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null) return; // entering Play mode, not a build
        int removed = 0;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                var go = t.gameObject;
                if (go.activeSelf || !go.name.StartsWith("MassiveAliendGround")) continue;
                UnityEngine.Object.DestroyImmediate(go);
                removed++;
            }
        if (removed > 0) Debug.Log($"[WebGLBuild] Left {removed} inactive MassiveAliendGround object(s) out of the build.");
    }
}
