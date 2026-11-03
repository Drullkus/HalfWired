using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

/// <summary>
/// Builds an uncompressed Web player for the browser tests in <c>Tests/Web</c>.
/// </summary>
/// <remarks>Written by Claude Code; conversation transcript: <c>llm/transcripts/transcript_2026-11-03_09-17_947466ec-4ff3-4e0f-ba6e-e16d37978d59.md</c>.</remarks>
public static class WebTestBuild
{
    private const string OutputArgument = "-buildOutput";
    private const string DefaultOutput = "Builds/WebTest";

    // Entry point for: Unity -batchmode -quit -buildTarget WebGL -executeMethod WebTestBuild.Build -buildOutput <dir>
    public static void Build()
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, OutputArgument);
        string output = index >= 0 && index + 1 < args.Length ? args[index + 1] : DefaultOutput;

        WebGLCompressionFormat compression = PlayerSettings.WebGL.compressionFormat;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        try
        {
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
        finally
        {
            PlayerSettings.WebGL.compressionFormat = compression;
        }
    }
}
