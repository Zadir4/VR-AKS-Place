using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.XR.OpenXR;

namespace VRRange.EditorTools
{
    /// <summary>Сборка APK для Meta Quest 3 (Android, IL2CPP, ARM64, Vulkan, ASTC).</summary>
    public static class ApkBuilder
    {
        public const string OutPath = "Builds/AKS-VR-Range.apk";

        [MenuItem("Tools/VRRange/7. Build APK (Quest 3)")]
        public static void Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.development = false;

            // Фовеация через SRP (её может сбросить автопроверка OpenXR) — подтверждаем перед сборкой.
            var xr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (xr != null && xr.foveatedRenderingApi != OpenXRSettings.BackendFovationApi.SRPFoveation)
            {
                xr.foveatedRenderingApi = OpenXRSettings.BackendFovationApi.SRPFoveation;
                EditorUtility.SetDirty(xr);
                AssetDatabase.SaveAssets();
            }

            Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { P.ScenePath },
                locationPathName = OutPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[VRRange] APK build: {s.result}, size {s.totalSize / (1024f * 1024f):F1} MB, time {s.totalTime}, errors {s.totalErrors}, warnings {s.totalWarnings} -> {Path.GetFullPath(OutPath)}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
