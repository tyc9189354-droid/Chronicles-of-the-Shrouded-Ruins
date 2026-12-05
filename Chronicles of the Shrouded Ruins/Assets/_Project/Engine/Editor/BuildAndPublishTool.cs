using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ShroudedRuins.Engine.Editor
{
    /// <summary>
    /// Provides one-click Windows build and GitHub Release publishing via Launcher/Publish-Release.ps1.
    /// </summary>
    public static class BuildAndPublishTool
    {
        private const string ExecutableName = "Chronicles of the Shrouded Ruins.exe";

        [MenuItem("ShroudedRuins/Build & Publish Release (AutoBump)")]
        public static void BuildAndPublishMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("無法打包", "請先停止 Play Mode 再執行打包與發布。", "確定");
                return;
            }

            if (!BuildWindowsPlayer(out string repoRoot, out string error))
            {
                EditorUtility.DisplayDialog("打包失敗", error, "確定");
                return;
            }

            string scriptPath = Path.Combine(repoRoot, "Launcher", "Publish-Release.ps1");
            if (!File.Exists(scriptPath))
            {
                EditorUtility.DisplayDialog("找不到發布腳本", $"路徑不存在：{scriptPath}", "確定");
                return;
            }

            string args = $"-NoExit -ExecutionPolicy Bypass -File \"{scriptPath}\" -AutoBump -PushManifest";
            Process.Start(new ProcessStartInfo("powershell.exe", args)
            {
                WorkingDirectory = repoRoot,
                UseShellExecute = true
            });
        }

        /// <summary>
        /// Entry point for Unity -batchmode -executeMethod headless builds.
        /// </summary>
        public static void BuildWindowsCli()
        {
            if (!BuildWindowsPlayer(out _, out string error))
            {
                UnityEngine.Debug.LogError($"[BuildAndPublishTool] {error}");
                EditorApplication.Exit(1);
            }
        }

        private static bool BuildWindowsPlayer(out string repoRoot, out string error)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            repoRoot = Path.GetFullPath(Path.Combine(projectRoot, ".."));
            string buildDir = Path.Combine(repoRoot, "Build");
            Directory.CreateDirectory(buildDir);

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                error = "EditorBuildSettings 中沒有任何已啟用的場景。";
                return false;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(buildDir, ExecutableName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                error = $"BuildPipeline 失敗：{report.summary.result}（錯誤數：{report.summary.totalErrors}）";
                return false;
            }

            error = string.Empty;
            UnityEngine.Debug.Log($"[BuildAndPublishTool] 打包完成：{options.locationPathName} ({report.summary.totalSize / (1024f * 1024f):0.00} MB)");
            return true;
        }
    }
}
