using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AlienDefense.EditorTools.QA
{
    /// <summary>Owner-approved (Mail 6.0) separate Android DEVELOPMENT QA app that installs NEXT TO the real game:
    ///  package com.aliendefense3d.game.dev, name "AlienDefense3D DEV", Development build (Unity's "Development Build" watermark
    ///  is the build badge), ALIEN_UGS_DEV (development UGS only, never production).
    /// The production identity (com.aliendefense3d.game, product name) is applied ONLY for the duration of the build and is
    /// restored in a finally block, then verified. Signing is not touched (debug keystore unless the project already has a custom
    /// one configured - the production keystore secrets are never read or stored here). Not uploaded anywhere, not installed.</summary>
    public static class DevQaPackageBuild
    {
        public const string DevPackage = "com.aliendefense3d.game.dev";
        public const string DevName = "AlienDefense3D DEV";
        public const string ProductionPackage = "com.aliendefense3d.game";

        [MenuItem("AlienDefense/QA/Build Android DEV QA app (com.aliendefense3d.game.dev)")]
        private static void BuildMenu()
        {
            if (!EditorUtility.DisplayDialog("Build the DEV QA app",
                    "Builds a DEVELOPMENT APK with package " + DevPackage + " (installs next to the real game). Production settings are restored " +
                    "after the build. Nothing is installed or uploaded.", "Build", "Cancel"))
            {
                return;
            }

            Debug.Log("[DevQaBuild] " + Build("Builds/Android/QA/AlienDefense3D_DEV_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".apk"));
        }

        /// <returns>One-line summary (result, size, package, versionCode, signing, restore check).</returns>
        public static string Build(string apkPath)
        {
            if (EditorApplication.isPlaying) return "refused: Play mode";
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) return "refused: active build target is not Android";
            NamedBuildTarget android = NamedBuildTarget.Android;
            string originalId = PlayerSettings.GetApplicationIdentifier(android);
            string originalName = PlayerSettings.productName;
            bool originalAab = EditorUserBuildSettings.buildAppBundle;
            if (originalId != ProductionPackage) return "refused: unexpected production package '" + originalId + "' (expected " + ProductionPackage + ")";

            string line;
            try
            {
                PlayerSettings.SetApplicationIdentifier(android, DevPackage);
                PlayerSettings.productName = DevName;
                EditorUserBuildSettings.buildAppBundle = false;
                Directory.CreateDirectory(Path.GetDirectoryName(apkPath) ?? "Builds/Android/QA");
                var options = new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = apkPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.Development,
                    extraScriptingDefines = new[] { "ALIEN_UGS_DEV" },
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary s = report.summary;
                long bytes = File.Exists(apkPath) ? new FileInfo(apkPath).Length : 0;
                line = "result " + s.result + " | errors " + s.totalErrors + " | warnings " + s.totalWarnings + " | " + apkPath + " | " + bytes + " bytes" +
                       " | package " + DevPackage + " | name '" + DevName + "' | versionCode " + PlayerSettings.Android.bundleVersionCode + " | version " +
                       PlayerSettings.bundleVersion + " | signing " + (PlayerSettings.Android.useCustomKeystore ? "custom keystore (project setting)" : "Unity debug keystore");
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(android, originalId);
                PlayerSettings.productName = originalName;
                EditorUserBuildSettings.buildAppBundle = originalAab;
                AssetDatabase.SaveAssets();
            }

            bool restored = PlayerSettings.GetApplicationIdentifier(android) == originalId && PlayerSettings.productName == originalName &&
                            EditorUserBuildSettings.buildAppBundle == originalAab;
            line += " | production settings restored: " + (restored ? "YES (" + originalId + ", '" + originalName + "')" : "NO - CHECK PLAYER SETTINGS");
            Directory.CreateDirectory("Logs");
            File.AppendAllText("Logs/last_dev_package_build.txt", DateTime.UtcNow.ToString("u") + " " + line + "\n");
            return line;
        }
    }
}
