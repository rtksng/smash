using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace DominoSmash.EditorTools.Content
{
    /// <summary>
    /// Starts the Play Mode content validator (DominoSmash.Tests.ContentValidationRunner) on whatever
    /// Library/DominoSmash/validation/queue.txt lists. The same test runs headless from the CLI:
    /// <c>unity command test run -- --mode playmode --filter ContentValidation --filter-type Category --include-explicit true</c>.
    /// </summary>
    public static class ValidationLauncher
    {
        public const string TestName = "DominoSmash.Tests.ContentValidationRunner.ValidateQueue";

        [MenuItem("Domino Smash/Content/2. Validate Queue (Play Mode)", priority = 21)]
        public static void ValidateQueueMenu()
        {
            Run();
        }

        public static bool Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Domino Smash", "Leave Play Mode before validating levels.", "OK");
                return false;
            }

            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            var filter = new Filter { testMode = TestMode.PlayMode, testNames = new[] { TestName } };
            api.Execute(new ExecutionSettings(filter));
            return true;
        }
    }
}
