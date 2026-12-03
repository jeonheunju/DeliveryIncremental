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
            PlayerSettings.WebGL.template = "PROJECT:Delivery";

            // 프로젝트 실제 위치 기준으로 빌드 (다른 PC에서도 동작)
            DirectoryInfo parent = Directory.GetParent(Application.dataPath);
            string projectRoot = parent != null ? parent.FullName : Application.dataPath;
            string buildDir = Path.Combine(projectRoot, "docs");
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

            File.WriteAllText(Path.Combine(buildDir, ".nojekyll"), string.Empty);

            Debug.Log($"[WebGLBuild] Succeeded: {buildDir} ({report.summary.totalSize} bytes, {report.summary.totalTime.TotalSeconds:F1}s)");
        }
    }
}
#endif
