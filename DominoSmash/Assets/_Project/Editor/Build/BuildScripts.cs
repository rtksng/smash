using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using UnityEditor;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DominoSmash.EditorTools.Build
{
    /// <summary>
    /// Player builds for every target, from the menu or the command line:
    /// <code>Unity -batchmode -quit -projectPath DominoSmash -executeMethod DominoSmash.EditorTools.Build.BuildScripts.AndroidApk</code>
    /// Every build: switches the active target, refuses stale level content (every shipped level must carry a current
    /// validation record), builds Addressables content for the target, builds the player into ../Builds/&lt;target&gt;/ and
    /// writes a build report next to it. Signing secrets are read from environment variables only, never stored in
    /// the project (see Docs/Deployment.md).
    /// Command-line switches: -development (development build with profiler connection), -allowStaleContent,
    /// -screenTour (adds the screen tour, see App/Dev/ScreenTour.cs, to a release-style player for screenshots).
    /// </summary>
    public static class BuildScripts
    {
        private const string Menu = "Domino Smash/Build/";

        public static string BuildsRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds"));

        [MenuItem(Menu + "Android APK (sideload / QA)", false, 1)]
        public static void AndroidApk()
        {
            Run(BuildTarget.Android, BuildTargetGroup.Android, aab: false);
        }

        [MenuItem(Menu + "Android App Bundle (Google Play)", false, 2)]
        public static void AndroidAab()
        {
            Run(BuildTarget.Android, BuildTargetGroup.Android, aab: true);
        }

        [MenuItem(Menu + "iOS Xcode Project", false, 3)]
        public static void IosXcode()
        {
            Run(BuildTarget.iOS, BuildTargetGroup.iOS, aab: false);
        }

        [MenuItem(Menu + "Windows (desktop QA build)", false, 4)]
        public static void Windows()
        {
            Run(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, aab: false);
        }

        [MenuItem(Menu + "Addressables Content Only (active target)", false, 20)]
        public static void ContentOnly()
        {
            BuildContent();
        }

        // ------------------------------------------------------------------ pipeline

        public static BuildSummary Run(BuildTarget target, BuildTargetGroup group, bool aab)
        {
            bool development = HasArg("-development");
            string boot = DominoSmash.EditorTools.AssetGenerator.BootSceneProblem();
            if (boot != null) Fail(boot + ". Run Domino Smash > Setup > Generate Assets.");
            string stale = CheckContent();
            if (stale != null)
            {
                if (HasArg("-allowStaleContent")) Debug.LogWarning("[Build] Building with stale content: " + stale);
                else Fail("Level content is not validated: " + stale + "\nRun Domino Smash > Content > Validate, then Merge (or pass -allowStaleContent).");
            }

            if (EditorUserBuildSettings.activeBuildTarget != target && Application.isBatchMode)
            {
                // A switch inside a batch run leaves the scripts uncompiled for the new target, and the Addressables
                // build then fails with "Unable to build with the current configuration".
                Fail("Start Unity on the target platform: add -buildTarget " + CommandLineName(target) + " to the command line");
            }

            if (EditorUserBuildSettings.activeBuildTarget != target)
            {
                Debug.Log("[Build] Switching active build target to " + target);
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(group, target)) Fail("Could not switch the build target to " + target + " (is the module installed?)");
            }

            ApplyVersion(target);
            string output = OutputPath(target, aab);
            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? BuildsRoot);

            var restore = new List<Action>();
            try
            {
                if (target == BuildTarget.Android) ConfigureAndroid(aab, restore);
                if (target == BuildTarget.iOS) ConfigureIos();
                if (target == BuildTarget.StandaloneWindows64) ConfigureDesktop(restore);

                BuildContent();

                string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0) Fail("No enabled scenes in the build settings (run Domino Smash > Setup > Generate Assets)");
                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = target,
                    targetGroup = group,
                    options = development ? BuildOptions.Development | BuildOptions.ConnectWithProfiler : BuildOptions.None
                };
                // Screenshot builds: a release player (no development watermark) that includes the screen tour.
                if (HasArg("-screenTour")) options.extraScriptingDefines = new[] { "DS_SCREEN_TOUR" };

                Debug.Log("[Build] Building " + target + (aab ? " (AAB)" : "") + (development ? " development" : " release") + " → " + output);
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                WriteReport(report, output, aab, development);
                if (summary.result != BuildResult.Succeeded)
                {
                    Fail("Build " + summary.result + " with " + summary.totalErrors + " error(s); see " + ReportPath(output));
                }

                Debug.Log("[Build] Succeeded: " + output + " (" + FormatBytes(OutputSize(output)) + ", " + summary.totalTime.TotalMinutes.ToString("0.0") + " min)");
                return summary;
            }
            finally
            {
                foreach (Action undo in restore) undo();
            }
        }

        /// <summary>Builds the Addressables content (level catalog and levels) for the active build target.</summary>
        public static void BuildContent()
        {
            AddressableAssetSettings settings = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) Fail("No Addressables settings (run Domino Smash > Content > Merge Validated Levels)");
            AddressableAssetSettings.CleanPlayerContent(settings.ActivePlayerDataBuilder);
            AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
            if (!string.IsNullOrEmpty(result.Error)) Fail("Addressables content build failed: " + result.Error);
            Debug.Log("[Build] Addressables content built in " + result.Duration.ToString("0.0") + " s");
        }

        /// <summary>Null when every shipped level is validated against the current validator and content; otherwise why not.</summary>
        public static string CheckContent()
        {
            string folder = Path.Combine(Application.dataPath, "_Project", "Content", "Levels");
            string catalogPath = Path.Combine(folder, "catalog.json");
            if (!File.Exists(catalogPath)) return "no catalog.json";
            LevelCatalog catalog = LevelSerializer.ParseCatalog(File.ReadAllText(catalogPath));
            var problems = new List<string>();
            foreach (string id in catalog.OrderedLevelIds())
            {
                string path = Path.Combine(folder, id + ".json");
                if (!File.Exists(path))
                {
                    problems.Add(id + " missing");
                    continue;
                }

                if (!LevelSerializer.TryParse(File.ReadAllText(path), out LevelDefinition level, out string error)) problems.Add(id + " invalid: " + error);
                else if (!LevelValidator.IsCurrent(level)) problems.Add(id + " not validated");
            }

            if (catalog.TotalLevels == 0) problems.Add("catalog is empty");
            return problems.Count == 0 ? null : string.Join(", ", problems.Take(12)) + (problems.Count > 12 ? " … (" + problems.Count + " total)" : "");
        }

        // ------------------------------------------------------------------ platform settings

        private static void ConfigureAndroid(bool aab, List<Action> restore)
        {
            bool previousAab = EditorUserBuildSettings.buildAppBundle;
            EditorUserBuildSettings.buildAppBundle = aab;
            restore.Add(() => EditorUserBuildSettings.buildAppBundle = previousAab);

            string keystore = Environment.GetEnvironmentVariable("DS_ANDROID_KEYSTORE");
            if (!string.IsNullOrEmpty(keystore))
            {
                // Secrets come from the environment for this build only and are put back afterwards, so nothing is
                // written into ProjectSettings.
                bool previousCustom = PlayerSettings.Android.useCustomKeystore;
                string previousName = PlayerSettings.Android.keystoreName;
                string previousAlias = PlayerSettings.Android.keyaliasName;
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("DS_ANDROID_KEYSTORE_PASS") ?? "";
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("DS_ANDROID_KEY_ALIAS") ?? "";
                PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("DS_ANDROID_KEY_PASS") ?? "";
                restore.Add(() =>
                {
                    PlayerSettings.Android.useCustomKeystore = previousCustom;
                    PlayerSettings.Android.keystoreName = previousName;
                    PlayerSettings.Android.keyaliasName = previousAlias;
                    PlayerSettings.Android.keystorePass = "";
                    PlayerSettings.Android.keyaliasPass = "";
                });
            }
            else
            {
                Debug.LogWarning("[Build] DS_ANDROID_KEYSTORE is not set: the " + (aab ? "bundle" : "APK") +
                                 " is signed with the Android debug key (fine for testing, not accepted by Google Play).");
            }
        }

        private static void ConfigureIos()
        {
            string team = Environment.GetEnvironmentVariable("DS_IOS_TEAM_ID");
            if (!string.IsNullOrEmpty(team))
            {
                PlayerSettings.iOS.appleDeveloperTeamID = team;
                PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            }
            else
            {
                Debug.LogWarning("[Build] DS_IOS_TEAM_ID is not set: choose the signing team in Xcode.");
            }
        }

        private static void ConfigureDesktop(List<Action> restore)
        {
            // The game is portrait: a phone-shaped resizable window for desktop QA. Put back afterwards, so a desktop
            // build leaves the project settings as they were.
            FullScreenMode previousMode = PlayerSettings.fullScreenMode;
            int previousWidth = PlayerSettings.defaultScreenWidth;
            int previousHeight = PlayerSettings.defaultScreenHeight;
            bool previousResizable = PlayerSettings.resizableWindow;
            restore.Add(() =>
            {
                PlayerSettings.fullScreenMode = previousMode;
                PlayerSettings.defaultScreenWidth = previousWidth;
                PlayerSettings.defaultScreenHeight = previousHeight;
                PlayerSettings.resizableWindow = previousResizable;
            });
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = true;
        }

        private static string CommandLineName(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.Android: return "Android";
                case BuildTarget.iOS: return "iOS";
                case BuildTarget.StandaloneWindows64: return "Win64";
                default: return target.ToString();
            }
        }

        private static void ApplyVersion(BuildTarget target)
        {
            string number = Environment.GetEnvironmentVariable("DS_BUILD_NUMBER");
            if (string.IsNullOrEmpty(number) || !int.TryParse(number, out int build) || build <= 0) return;
            if (target == BuildTarget.Android) PlayerSettings.Android.bundleVersionCode = build;
            if (target == BuildTarget.iOS) PlayerSettings.iOS.buildNumber = build.ToString();
        }

        // ------------------------------------------------------------------ output and reports

        private static string OutputPath(BuildTarget target, bool aab)
        {
            string version = PlayerSettings.bundleVersion;
            switch (target)
            {
                case BuildTarget.Android:
                    return Path.Combine(BuildsRoot, "Android", "DominoSmash-" + version + "-" + PlayerSettings.Android.bundleVersionCode + (aab ? ".aab" : ".apk"));
                case BuildTarget.iOS:
                    return Path.Combine(BuildsRoot, "iOS", "Xcode");
                default:
                    return Path.Combine(BuildsRoot, "Windows", "DominoSmash.exe");
            }
        }

        private static string ReportPath(string output)
        {
            return Path.Combine(Path.GetDirectoryName(output) ?? BuildsRoot, Path.GetFileNameWithoutExtension(output) + "-build-report.txt");
        }

        private static long OutputSize(string output)
        {
            if (File.Exists(output)) return new FileInfo(output).Length;
            if (!Directory.Exists(output)) return 0;
            return new DirectoryInfo(output).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        }

        private static void WriteReport(BuildReport report, string output, bool aab, bool development)
        {
            BuildSummary s = report.summary;
            var text = new StringBuilder();
            text.AppendLine("Domino Smash build report");
            text.AppendLine("Target:        " + s.platform + (aab ? " (App Bundle)" : "") + (development ? ", development" : ", release"));
            text.AppendLine("Result:        " + s.result);
            text.AppendLine("Output:        " + output);
            text.AppendLine("Output size:   " + FormatBytes(OutputSize(output)));
            text.AppendLine("Version:       " + PlayerSettings.bundleVersion + " (Android code " + PlayerSettings.Android.bundleVersionCode + ", iOS build " + PlayerSettings.iOS.buildNumber + ")");
            text.AppendLine("Unity:         " + Application.unityVersion);
            text.AppendLine("Started (UTC): " + s.buildStartedAt.ToUniversalTime().ToString("u"));
            text.AppendLine("Duration:      " + s.totalTime);
            text.AppendLine("Errors:        " + s.totalErrors + ", warnings: " + s.totalWarnings);
            text.AppendLine();
            text.AppendLine("Steps:");
            foreach (BuildStep step in report.steps) text.AppendLine("  " + step.duration.ToString(@"hh\:mm\:ss") + "  " + step.name);

            List<BuildStepMessage> messages = report.steps.SelectMany(step => step.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception).ToList();
            if (messages.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("Errors:");
                foreach (BuildStepMessage m in messages.Take(40)) text.AppendLine("  " + m.content);
            }

            File.WriteAllText(ReportPath(output), text.ToString());
        }

        private static string FormatBytes(long bytes)
        {
            return bytes >= 1 << 20 ? (bytes / 1048576.0).ToString("0.0") + " MB" : (bytes / 1024.0).ToString("0") + " KB";
        }

        private static bool HasArg(string name)
        {
            return Environment.GetCommandLineArgs().Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
        }

        private static void Fail(string message)
        {
            Debug.LogError("[Build] " + message);
            throw new BuildFailedException(message);
        }
    }
}
