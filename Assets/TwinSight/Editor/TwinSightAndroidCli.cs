using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TwinSight.Editor
{
    public static class TwinSightAndroidCli
    {
        const string ScenePath = "Assets/TwinSight/Scenes/BulankotronLab.unity";
        const string OutputPath = "Build/TwinSightQuest.apk";

        [MenuItem("TwinSight/Build Quest APK")]
        static void BuildFromMenu()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (EditorUtility.DisplayDialog("Build Quest APK",
                    "The project must switch to Android first. This can take several minutes. Run this menu item again when it finishes.", "Switch to Android", "Cancel"))
                    EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.Android, BuildTarget.Android);
                return;
            }
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (Build()) EditorUtility.RevealInFinder(OutputPath);
        }

        // Batch mode: Unity -batchmode -buildTarget Android -executeMethod TwinSight.Editor.TwinSightAndroidCli.BuildApk
        public static void BuildApk() { EditorApplication.Exit(Build() ? 0 : 1); }

        static bool Build()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });

            bool succeeded = report.summary.result == BuildResult.Succeeded;
            if (succeeded) Debug.Log("TwinSight Quest build succeeded: " + Path.GetFullPath(OutputPath));
            else Debug.LogError("TwinSight Quest build failed: " + report.summary.result + " errors=" + report.summary.totalErrors);
            return succeeded;
        }
    }
}
