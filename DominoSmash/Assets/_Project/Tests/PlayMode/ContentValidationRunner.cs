using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Physics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DominoSmash.Tests
{
    /// <summary>
    /// Content pipeline step (not a regular test): validates every candidate level listed in
    /// Library/DominoSmash/validation/queue.txt in Play Mode and writes the validated level JSON and a report for
    /// each. Started from the editor menu "Domino Smash/Content/Validate Queue" or the CLI test runner with the
    /// ContentValidation category. Results are merged into the shipped content by the editor afterwards.
    /// </summary>
    public sealed class ContentValidationRunner
    {
        public static string WorkDirectory => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "DominoSmash", "validation"));

        [UnityTest]
        [Explicit("Content pipeline step; run on demand")]
        [Category("ContentValidation")]
        [Timeout(int.MaxValue)]
        public IEnumerator ValidateQueue()
        {
            string queuePath = Path.Combine(WorkDirectory, "queue.txt");
            Assert.That(File.Exists(queuePath), "No validation queue at " + queuePath);
            var items = new List<string[]>();
            foreach (string line in File.ReadAllLines(queuePath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split('|');
                if (parts.Length >= 3) items.Add(parts);
            }

            var settings = new ValidationSettings();
            string settingsPath = Path.Combine(WorkDirectory, "settings.json");
            if (File.Exists(settingsPath)) JsonUtility.FromJsonOverwrite(File.ReadAllText(settingsPath), settings);

            Layers.Resolve();
            PhysicsSetup.ConfigureLayerMatrix();
            string progressPath = Path.Combine(WorkDirectory, "progress.txt");
            int passed = 0;
            for (int i = 0; i < items.Count; i++)
            {
                string[] item = items[i];
                ValidationReport report;
                try
                {
                    LevelDefinition level = LevelSerializer.Parse(File.ReadAllText(item[0]));
                    LevelDefinition validated;
                    // A new solver (fresh physics scene) per level: the verdict must not depend on the levels validated
                    // before it, so a batch run and the level editor's single-level run agree.
                    using (var solver = new LevelSolver())
                    {
                        report = LevelValidator.Validate(solver, level, settings, out validated);
                    }

                    if (validated != null)
                    {
                        File.WriteAllText(item[1], LevelSerializer.ToJson(validated));
                        passed++;
                    }
                    else if (File.Exists(item[1]))
                    {
                        File.Delete(item[1]);
                    }
                }
                catch (Exception e)
                {
                    report = new ValidationReport { levelId = Path.GetFileNameWithoutExtension(item[0]) };
                    report.problems.Add("Exception: " + e.GetType().Name + ": " + e.Message);
                    Debug.LogException(e);
                }

                File.WriteAllText(item[2], JsonUtility.ToJson(report, true));
                File.AppendAllText(progressPath, (i + 1) + "/" + items.Count + " " + report.levelId + " " + (report.passed ? "PASS" : "FAIL") + " " +
                                                 report.seconds.ToString("0.0") + "s sims=" + report.simulations + " tol=" + report.tolerance.ToString("0.00") +
                                                 (report.passed ? "" : " :: " + string.Join(" ; ", report.problems)) + "\n");
                // Let the frame end so destroyed solver scenes are released.
                yield return null;
            }

            File.AppendAllText(progressPath, "DONE " + passed + "/" + items.Count + "\n");
            Debug.Log("[ContentValidation] " + passed + "/" + items.Count + " levels passed");
        }
    }
}
