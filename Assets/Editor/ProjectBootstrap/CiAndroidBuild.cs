using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectBootstrap
{
    public static class CiAndroidBuild
    {
        public static void BuildApk()
        {
            if (!DemoScenes.EnsureAll())
            {
                Debug.LogError("[CiAndroidBuild] DemoScenes.EnsureAll() failed.");
                EditorApplication.Exit(1);
                return;
            }

            var scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = "build/Android/CardboardXR.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("[CiAndroidBuild] Build failed: " + report.summary.result);
                EditorApplication.Exit(1);
            }
        }
    }
}
