using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DominoSmash.App;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using NUnit.Framework;
using UnityEngine;

namespace DominoSmash.Tests.EditMode
{
    /// <summary>
    /// Integrity checks over the level content that ships in Assets/_Project/Content/Levels (catalog.json plus one
    /// "&lt;id&gt;.json" per level, written by the content pipeline's merge step). Reads the files from disk.
    /// </summary>
    [Category("ShippedContent")]
    public sealed class ShippedContentTests
    {
        private const int ExpectedWorlds = 8;

        private readonly Dictionary<string, LevelDefinition> _levels = new Dictionary<string, LevelDefinition>();
        private readonly List<string> _loadProblems = new List<string>();
        private string _folder;
        private LevelCatalog _catalog;
        private string _catalogProblem;

        [OneTimeSetUp]
        public void LoadContent()
        {
            // The same folder LevelContentLoader falls back to in the editor.
            _folder = Path.GetFullPath(Path.Combine(Application.dataPath, LevelContentLoader.EditorContentFolder));
            string catalogPath = Path.Combine(_folder, "catalog.json");
            if (!File.Exists(catalogPath))
            {
                _catalogProblem = "No level catalog at " + catalogPath + ". The shipped level content has not been generated yet: " +
                                  "run the content pipeline (Domino Smash > Content: write candidates, validate, merge) and re-run these tests.";
                return;
            }

            try
            {
                _catalog = LevelSerializer.ParseCatalog(File.ReadAllText(catalogPath));
            }
            catch (Exception e)
            {
                _catalogProblem = "catalog.json at " + catalogPath + " does not parse: " + e.GetType().Name + ": " + e.Message;
                return;
            }

            foreach (string id in _catalog.OrderedLevelIds())
            {
                if (string.IsNullOrEmpty(id) || _levels.ContainsKey(id)) continue;
                string path = Path.Combine(_folder, id + ".json");
                try
                {
                    if (!File.Exists(path)) _loadProblems.Add(id + ": no level file at " + path);
                    else if (LevelSerializer.TryParse(File.ReadAllText(path), out LevelDefinition level, out string error)) _levels[id] = level;
                    else _loadProblems.Add(id + ": " + error);
                }
                catch (Exception e)
                {
                    _loadProblems.Add(id + ": " + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        private LevelCatalog RequireCatalog()
        {
            if (_catalog == null) Assert.Fail(_catalogProblem ?? "The level catalog could not be loaded.");
            return _catalog;
        }

        private void RequireLevels()
        {
            RequireCatalog();
            if (_levels.Count == 0) Assert.Fail("None of the catalog's levels could be loaded from " + _folder + ".");
        }

        private static void FailIfAny(List<string> problems, string what)
        {
            if (problems.Count == 0) return;
            const int Shown = 25;
            string list = string.Join("\n  ", problems.Take(Shown));
            if (problems.Count > Shown) list += "\n  ... and " + (problems.Count - Shown) + " more";
            Assert.Fail(problems.Count + " " + what + ":\n  " + list);
        }

        [Test]
        public void Catalog_ExistsAndParses()
        {
            LevelCatalog catalog = RequireCatalog();
            Assert.Greater(catalog.TotalLevels, 0, "The catalog lists no levels");
        }

        [Test]
        public void Catalog_HasEightWorlds_NumberedInOrder_AndNoneEmpty()
        {
            LevelCatalog catalog = RequireCatalog();

            Assert.AreEqual(ExpectedWorlds, catalog.worlds.Count, "Number of worlds in catalog.json");
            CollectionAssert.AreEqual(Enumerable.Range(1, ExpectedWorlds).ToArray(), catalog.worlds.Select(w => w.number).ToArray(), "World numbers");
            List<string> empty = catalog.worlds.Where(w => w.levels.Count == 0).Select(w => "world " + w.number + " (" + w.name + ") has no levels").ToList();
            FailIfAny(empty, "empty worlds");
        }

        [Test]
        public void Catalog_LevelIds_AreUniqueAndNonEmpty()
        {
            LevelCatalog catalog = RequireCatalog();
            var problems = new List<string>();
            var seen = new HashSet<string>();
            foreach (WorldEntry world in catalog.worlds)
            {
                foreach (string id in world.levels)
                {
                    if (string.IsNullOrEmpty(id)) problems.Add("world " + world.number + " lists an empty level id");
                    else if (!seen.Add(id)) problems.Add("'" + id + "' is listed more than once (again in world " + world.number + ")");
                }
            }

            FailIfAny(problems, "catalog id problems");
        }

        [Test]
        public void Catalog_DailyPool_OnlyReferencesCatalogLevels()
        {
            LevelCatalog catalog = RequireCatalog();
            var campaign = new HashSet<string>(catalog.OrderedLevelIds());
            List<string> problems = catalog.dailyPool.Where(id => !campaign.Contains(id)).Select(id => "daily pool entry '" + id + "' is not a catalog level").ToList();
            problems.AddRange(catalog.dailyPool.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => "daily pool lists '" + g.Key + "' " + g.Count() + " times"));
            FailIfAny(problems, "daily pool problems");
        }

        [Test]
        public void EveryCatalogLevel_HasAFileThatParses()
        {
            RequireCatalog();
            FailIfAny(_loadProblems, "catalog levels are missing or unreadable");
            Assert.Greater(_levels.Count, 0, "No levels were loaded");
        }

        [Test]
        public void EveryLevelFile_MatchesItsCatalogEntry()
        {
            LevelCatalog catalog = RequireCatalog();
            RequireLevels();
            var problems = new List<string>();
            foreach (WorldEntry world in catalog.worlds)
            {
                foreach (string id in world.levels)
                {
                    if (string.IsNullOrEmpty(id) || !_levels.TryGetValue(id, out LevelDefinition level)) continue;
                    if (level.id != id) problems.Add(id + ".json declares id '" + level.id + "'");
                    if (level.world != world.number) problems.Add(id + " says world " + level.world + " but the catalog lists it in world " + world.number);
                }
            }

            FailIfAny(problems, "level files that disagree with the catalog");
        }

        [Test]
        public void EveryLevel_PassesStructuralValidation()
        {
            RequireLevels();
            var problems = new List<string>();
            foreach (KeyValuePair<string, LevelDefinition> pair in _levels)
            {
                foreach (string problem in LevelValidation.Validate(pair.Value)) problems.Add(pair.Key + ": " + problem);
            }

            FailIfAny(problems, "structural problems");
        }

        [Test]
        public void EveryLevel_IsValidated_WithARecordedSolution()
        {
            RequireLevels();
            var problems = new List<string>();
            foreach (KeyValuePair<string, LevelDefinition> pair in _levels)
            {
                ValidationRecord record = pair.Value.validation;
                var missing = new List<string>();
                if (!record.validated) missing.Add("validated");
                if (!record.stable) missing.Add("stable");
                if (!record.solvable) missing.Add("solvable");
                if (!record.deterministicReplay) missing.Add("deterministicReplay");
                if (!pair.Value.solution.hasSolution) missing.Add("solution.hasSolution");
                if (missing.Count > 0) problems.Add(pair.Key + ": " + string.Join(", ", missing) + " not set");
            }

            FailIfAny(problems, "levels without a complete validation record");
        }

        [Test]
        public void EveryLevel_ValidationIsCurrent()
        {
            RequireLevels();
            var problems = new List<string>();
            foreach (KeyValuePair<string, LevelDefinition> pair in _levels)
            {
                LevelDefinition level = pair.Value;
                if (LevelValidator.IsCurrent(level)) continue;
                problems.Add(pair.Key + ": validator version '" + level.validation.validatorVersion + "' (current " + LevelValidator.Version + "), recorded hash '" +
                             level.validation.contentHash + "' vs content hash '" + LevelValidator.ContentHash(level) + "'");
            }

            FailIfAny(problems, "levels whose validation record no longer matches their content");
        }
    }
}
