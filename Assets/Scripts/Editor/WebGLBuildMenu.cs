#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OneSecondDelivery.Editor
{
    public static class WebGLBuildMenu
    {
        public static void BuildWebGLBatch()
        {
            FullGameSceneSetupMenu.SetupFullGameSceneBatch();

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = true;

            string buildDir = @"D:\DeliveryIncremental\docs";
            if (Directory.Exists(buildDir))
            {
                Directory.Delete(buildDir, true);
            }
            Directory.CreateDirectory(buildDir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = buildDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.Exception($"[WebGLBuild] Build failed: {report.summary.result}, errors={report.summary.totalErrors}");
            }

            Debug.Log($"[WebGLBuild] Succeeded: {buildDir} ({report.summary.totalSize} bytes, {report.summary.totalTime.TotalSeconds:F1}s)");
        }
    }
}
#endif
