using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace DominoSmash.EditorTools.Content
{
    /// <summary>
    /// Level content pipeline:
    /// 1. <see cref="WriteCandidates"/>: handcrafted + generated levels are written to Library/DominoSmash/validation
    ///    and every level whose physics content changed since its last validation is queued.
    /// 2. The ContentValidation play-mode step validates the queue (solve, tolerance map, stability, replay).
    /// 3. <see cref="Merge"/>: validated levels are copied into Assets/_Project/Content/Levels, the catalog is built
    ///    (worlds filled with handcrafted levels first, generated ones by measured difficulty) and registered with
    ///    Addressables. Levels that failed are left out and listed in the report.
    /// </summary>
    public static class ContentPipeline
    {
        public const string ContentDir = "Assets/_Project/Content/Levels";
        public const string CatalogAsset = ContentDir + "/catalog.json";
        public const string CatalogAddress = "level-catalog";
        public const string LevelLabel = "levels";
        public const string GroupName = "Levels";
        public const int LevelsPerWorld = 17;

        public static string WorkDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "DominoSmash", "validation"));
        public static string CandidateDir => Path.Combine(WorkDir, "candidates");
        public static string OutputDir => Path.Combine(WorkDir, "validated");
        public static string ReportDir => Path.Combine(WorkDir, "reports");
        public static string DocsDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Docs"));

        public static readonly WorldInfo[] Worlds =
        {
            new WorldInfo(1, "workshop", "Toy Workshop", "Where every chain reaction begins.", "Dominoes, towers and careful aim"),
            new WorldInfo(2, "glacier", "Frost Peaks", "Slippery ice and fragile glass.", "Ice slides and glass panes"),
            new WorldInfo(3, "garden", "Clockwork Garden", "Swing, tip and tick.", "Pendulums, pressure plates and gears"),
            new WorldInfo(4, "canyon", "Sunset Canyon", "Let gravity do the work.", "Ramps, boulders and bridges"),
            new WorldInfo(5, "harbor", "Rope Harbor", "Cut the line, drop the cargo.", "Ropes and hanging weights"),
            new WorldInfo(6, "factory", "Spring Factory", "Bounce it, belt it, press it.", "Springs, conveyors and movers"),
            new WorldInfo(7, "lab", "Magnet Lab", "Bend the shot, defy gravity.", "Magnets and gravity fields"),
            new WorldInfo(8, "festival", "Pop Festival", "One spark, total chaos.", "Pop crates and grand finales")
        };

        public sealed class WorldInfo
        {
            public readonly int Number;
            public readonly string Theme;
            public readonly string Name;
            public readonly string Tagline;
            public readonly string Mechanic;

            public WorldInfo(int number, string theme, string name, string tagline, string mechanic)
            {
                Number = number;
                Theme = theme;
                Name = name;
                Tagline = tagline;
                Mechanic = mechanic;
            }
        }

        // ------------------------------------------------------------------ step 1

        [MenuItem("Domino Smash/Content/1. Write Candidates", priority = 20)]
        public static void WriteCandidatesMenu()
        {
            var catalog = File.Exists(CatalogAsset) ? LevelSerializer.ParseCatalog(File.ReadAllText(CatalogAsset)) : null;
            var source = catalog != null && catalog.schemaVersion >= 2
                ? catalog.OrderedLevelIds().Select(id => LevelSerializer.Parse(File.ReadAllText(Path.Combine(ContentDir, id + ".json"))))
                : AllCandidates();
            int queued = WriteCandidates(source, false);
            Debug.Log("[Content] Queued " + queued + " levels for validation.");
        }

        public static List<LevelDefinition> AllCandidates(int generatedPerWorld = 20)
        {
            var list = new List<LevelDefinition>(HandcraftedLevels.All());
            for (int w = 1; w <= Worlds.Length; w++)
            {
                for (int seed = 1; seed <= generatedPerWorld; seed++) list.Add(LevelGenerator.Generate(w, seed));
            }

            return list;
        }

        /// <summary>Writes candidates and queues those whose physics changed since they were last validated.</summary>
        public static int WriteCandidates(IEnumerable<LevelDefinition> candidates, bool forceAll)
        {
            Directory.CreateDirectory(CandidateDir);
            Directory.CreateDirectory(OutputDir);
            Directory.CreateDirectory(ReportDir);
            var queue = new StringBuilder();
            int queued = 0;
            foreach (LevelDefinition level in candidates)
            {
                List<string> problems = LevelValidation.Validate(level);
                if (problems.Count > 0)
                {
                    Debug.LogWarning("[Content] " + level.id + " has structural problems: " + string.Join("; ", problems));
                }

                string candidatePath = Path.Combine(CandidateDir, level.id + ".json");
                string outputPath = Path.Combine(OutputDir, level.id + ".json");
                string reportPath = Path.Combine(ReportDir, level.id + ".json");
                File.WriteAllText(candidatePath, LevelSerializer.ToJson(level));

                if (!forceAll && TryReuse(level, outputPath)) continue;
                queue.Append(candidatePath).Append('|').Append(outputPath).Append('|').Append(reportPath).Append('\n');
                queued++;
            }

            File.WriteAllText(Path.Combine(WorkDir, "queue.txt"), queue.ToString());
            File.WriteAllText(Path.Combine(WorkDir, "progress.txt"), "");
            return queued;
        }

        /// <summary>
        /// A level does not need validation again when an earlier validated copy (in the work folder or the
        /// shipped content) has identical physics content; its solution is carried over to the new metadata.
        /// </summary>
        private static bool TryReuse(LevelDefinition level, string outputPath)
        {
            string hash = LevelValidator.ContentHash(level);
            foreach (string path in new[] { outputPath, Path.Combine(ContentDir, level.id + ".json") })
            {
                if (!File.Exists(path)) continue;
                if (!LevelSerializer.TryParse(File.ReadAllText(path), out LevelDefinition previous, out _)) continue;
                if (!LevelValidator.IsCurrent(previous) || previous.validation.contentHash != hash) continue;
                LevelDefinition merged = level.Clone();
                merged.solution = previous.solution;
                merged.validation = previous.validation;
                File.WriteAllText(outputPath, LevelSerializer.ToJson(merged));
                return true;
            }

            return false;
        }

        // ------------------------------------------------------------------ step 3

        [MenuItem("Domino Smash/Content/3. Merge Validated Levels", priority = 22)]
        public static void MergeMenu()
        {
            Debug.Log("[Content] " + Merge());
        }

        public static string Merge()
        {
            var handcrafted = new HashSet<string>(HandcraftedLevels.All().Select(l => l.id));
            var validated = new List<LevelDefinition>();
            if (Directory.Exists(OutputDir))
            {
                foreach (string path in Directory.GetFiles(OutputDir, "*.json"))
                {
                    if (!LevelSerializer.TryParse(File.ReadAllText(path), out LevelDefinition level, out string error))
                    {
                        Debug.LogWarning("[Content] Skipping " + path + ": " + error);
                        continue;
                    }

                    if (LevelValidator.IsCurrent(level)) validated.Add(level);
                }
            }

            Directory.CreateDirectory(ContentDir);
            // Never replace a curated campaign with a spread of old generator candidates.
            // A single-level validation may only have one entry in OutputDir.
            if (File.Exists(CatalogAsset))
            {
                var current = LevelSerializer.ParseCatalog(File.ReadAllText(CatalogAsset));
                if (current.schemaVersion >= 2)
                {
                    int changed = 0;
                    foreach (var level in validated)
                    {
                        if (!current.TryLocate(level.id, out int world, out int index)) continue;
                        if (level.world != world || level.index != index + 1 || level.campaignNumber <= 0)
                            throw new InvalidDataException("Unexpected campaign position for " + level.id);
                        string path = Path.Combine(ContentDir, level.id + ".json");
                        string json = LevelSerializer.ToJson(level);
                        if (File.Exists(path) && File.ReadAllText(path) == json) continue;
                        File.WriteAllText(path, json);
                        changed++;
                    }
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    RegisterAddressables(current);
                    return changed + " validated campaign levels updated in place. Catalog order preserved.";
                }
            }
            var catalog = new LevelCatalog { contentVersion = PlayerSettings.bundleVersion };
            var keep = new HashSet<string>();
            var shortfall = new List<string>();
            foreach (WorldInfo info in Worlds)
            {
                var entry = new WorldEntry { number = info.Number, id = info.Theme, name = info.Name, tagline = info.Tagline, theme = info.Theme, mechanic = info.Mechanic };
                List<LevelDefinition> crafted = validated.Where(l => l.world == info.Number && handcrafted.Contains(l.id)).OrderBy(l => l.index).ToList();
                List<LevelDefinition> generated = validated.Where(l => l.world == info.Number && !handcrafted.Contains(l.id))
                    .OrderBy(l => Difficulty(l)).ThenBy(l => l.id, StringComparer.Ordinal).ToList();
                int room = Mathf.Max(0, LevelsPerWorld - crafted.Count);
                if (generated.Count > room) generated = SpreadPick(generated, room);
                List<LevelDefinition> ordered = Interleave(crafted, generated);
                for (int i = 0; i < ordered.Count; i++)
                {
                    LevelDefinition level = ordered[i];
                    level.world = info.Number;
                    level.index = i + 1;
                    level.theme = info.Theme;
                    if (!handcrafted.Contains(level.id)) level.difficulty = DifficultyLabel(Difficulty(level));
                    entry.levels.Add(level.id);
                    keep.Add(level.id);
                    File.WriteAllText(Path.Combine(ContentDir, level.id + ".json"), LevelSerializer.ToJson(level));
                }

                if (ordered.Count < LevelsPerWorld) shortfall.Add(info.Name + " " + ordered.Count + "/" + LevelsPerWorld);
                catalog.worlds.Add(entry);
            }

            // Daily challenges and endless runs draw from everything past the tutorial levels.
            foreach (WorldEntry world in catalog.worlds)
            {
                for (int i = 0; i < world.levels.Count; i++)
                {
                    if (world.number == 1 && i < 5) continue;
                    catalog.dailyPool.Add(world.levels[i]);
                }
            }

            foreach (string path in Directory.GetFiles(ContentDir, "*.json"))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (id == "catalog" || keep.Contains(id)) continue;
                AssetDatabase.DeleteAsset(ContentDir + "/" + id + ".json");
            }

            File.WriteAllText(CatalogAsset, LevelSerializer.CatalogToJson(catalog));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            RegisterAddressables(catalog);
            string report = WriteReport(catalog, validated, handcrafted);
            return catalog.TotalLevels + " levels in " + catalog.worlds.Count + " worlds" + (shortfall.Count > 0 ? "; short: " + string.Join(", ", shortfall) : "") +
                   ". Report: " + report;
        }

        /// <summary>
        /// Picks <paramref name="count"/> items spread evenly over a list sorted by difficulty, so a world ramps from its
        /// easiest to its hardest validated level instead of keeping only the easiest ones.
        /// </summary>
        private static List<LevelDefinition> SpreadPick(List<LevelDefinition> sorted, int count)
        {
            var picked = new List<LevelDefinition>(count);
            for (int i = 0; i < count; i++)
            {
                int index = count == 1 ? 0 : (int)Math.Round(i * (sorted.Count - 1) / (double)(count - 1));
                picked.Add(sorted[index]);
            }

            return picked;
        }

        /// <summary>Handcrafted levels keep their intended slot (their index); generated ones fill the gaps.</summary>
        private static List<LevelDefinition> Interleave(List<LevelDefinition> crafted, List<LevelDefinition> generated)
        {
            int total = crafted.Count + generated.Count;
            var slots = new LevelDefinition[total];
            var rest = new List<LevelDefinition>();
            foreach (LevelDefinition level in crafted)
            {
                int slot = Mathf.Clamp(level.index - 1, 0, total - 1);
                while (slot < total && slots[slot] != null) slot++;
                if (slot < total) slots[slot] = level;
                else rest.Add(level);
            }

            int g = 0;
            for (int i = 0; i < total; i++)
            {
                if (slots[i] != null) continue;
                if (g < generated.Count) slots[i] = generated[g++];
                else if (rest.Count > 0)
                {
                    slots[i] = rest[0];
                    rest.RemoveAt(0);
                }
            }

            return slots.Where(s => s != null).ToList();
        }

        // Configurable authoring heuristic. Tune against consented player outcomes, never as a win probability.
        [Serializable]
        public sealed class DifficultyWeights
        {
            public float precision = 0.17f, sensitivity = 0.13f, structure = 0.13f, targets = 0.09f;
            public float diversity = 0.07f, timing = 0.10f, protection = 0.10f, chains = 0.09f, budget = 0.12f;
        }

        public static float Difficulty(LevelDefinition level, DifficultyWeights weights = null)
        {
            var w = weights ?? new DifficultyWeights();
            int columns = level.objects.Where(o => !o.isStatic).Select(o => Mathf.RoundToInt(o.position.x / 1.5f)).Distinct().Count();
            int links = level.links.Count + level.objects.Count(o => o.chainLink);
            int timed = level.objects.Count(o => o.type == LevelObjectTypes.Mover || o.type == LevelObjectTypes.Pendulum ||
                o.type == LevelObjectTypes.Conveyor || o.type == LevelObjectTypes.Gear);
            int options = level.objects.Count(o => !o.isStatic && o.EffectiveRole != ObjectRoles.Protected);
            float branching = Mathf.Clamp01((options + columns + links) / 22f);
            float need = Mathf.Max(1, level.solution.shots.Count);
            float precision = Mathf.InverseLerp(0.8f, 0.25f, level.solution.toleranceDegrees);
            float diversity = Mathf.Clamp01((level.objects.Select(o => o.material).Distinct().Count() - 1) / 4f);
            float score = w.precision * precision + w.sensitivity * (1 - Mathf.Clamp01(level.validation.successRatio))
                + w.structure * branching + w.targets * Mathf.Clamp01(level.CountRole(ObjectRoles.Target) / 7f)
                + w.diversity * diversity + w.timing * Mathf.Clamp01(timed)
                + w.protection * Mathf.Clamp01(level.CountRole(ObjectRoles.Protected) / 2f)
                + w.chains * Mathf.Clamp01(links / 5f) + w.budget * Mathf.Clamp01(need / Mathf.Max(1, level.ballLimit));
            return Mathf.Clamp01(score);
        }

        public static int DifficultyLabel(float difficulty)
        {
            return Mathf.Clamp(1 + Mathf.FloorToInt(difficulty * 5f), 1, 5);
        }

        private static void RegisterAddressables(LevelCatalog catalog)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            AddressableAssetGroup group = settings.FindGroup(GroupName);
            if (group == null)
            {
                group = settings.CreateGroup(GroupName, false, false, true, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            }

            settings.AddLabel(LevelLabel);
            var wanted = new HashSet<string>();
            string catalogGuid = AssetDatabase.AssetPathToGUID(CatalogAsset);
            AddressableAssetEntry catalogEntry = settings.CreateOrMoveEntry(catalogGuid, group, false, false);
            catalogEntry.address = CatalogAddress;
            catalogEntry.SetLabel(LevelLabel, false, true, false);
            wanted.Add(catalogGuid);
            foreach (string id in catalog.OrderedLevelIds())
            {
                string guid = AssetDatabase.AssetPathToGUID(ContentDir + "/" + id + ".json");
                if (string.IsNullOrEmpty(guid)) continue;
                AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, group, false, false);
                entry.address = id;
                entry.SetLabel(LevelLabel, true, true, false);
                wanted.Add(guid);
            }

            foreach (AddressableAssetEntry entry in group.entries.ToList())
            {
                if (!wanted.Contains(entry.guid)) group.RemoveAssetEntry(entry, false);
            }

            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            AssetDatabase.SaveAssets();
        }

        private static string WriteReport(LevelCatalog catalog, List<LevelDefinition> validated, HashSet<string> handcrafted)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Level validation report");
            sb.AppendLine();
            sb.AppendLine("Generated by `ContentPipeline.Merge` from the Play Mode validator (LevelValidator " + LevelValidator.Version + ").");
            sb.AppendLine("Every shipped level passed these checks, each level in fresh physics scenes:");
            sb.AppendLine("- structural checks;");
            sb.AppendLine("- a 4 s run without a shot, starting with every body awake, in which nothing may move, break or fall;");
            sb.AppendLine("- a solver search;");
            sb.AppendLine("- a 7×7 aim map at 0.2° spacing;");
            sb.AppendLine("- two bit-identical replays of the stored shot in new scenes;");
            sb.AppendLine("- four replays after scene history (each in a new scene that first hosts a decoy attempt), which the stored shot must win.");
            sb.AppendLine();
            sb.AppendLine("The stored shot is the most central winning aim on the map that passed every replay.");
            sb.AppendLine("Its tolerance (the distance to the nearest losing aim, minus half a grid cell) must be at least ±0.25°.");
            sb.AppendLine("Timings are desktop editor measurements on the development PC, **not** mobile device measurements.");
            sb.AppendLine();
            sb.AppendLine("| World | Level | Name | Source | Diff. | Tolerance | Map wins | Bodies | Peak awake | Peak step (ms, desktop) | Notes |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            var byId = validated.ToDictionary(l => l.id);
            foreach (WorldEntry world in catalog.worlds)
            {
                foreach (string id in world.levels)
                {
                    LevelDefinition l = byId[id];
                    ValidationRecord v = l.validation;
                    sb.AppendLine("| " + world.number + " | " + l.index + " | " + l.name + " | " + (handcrafted.Contains(id) ? "handcrafted" : "generated") + " | " + l.difficulty +
                                  " | ±" + l.solution.toleranceDegrees.ToString("0.00") + "° | " + v.wins + "/" + v.samples + " | " + v.bodyCount + " | " + v.peakActiveBodies +
                                  " | " + v.peakStepMs.ToString("0.00") + " | " + v.notes + " |");
                }
            }

            sb.AppendLine();
            sb.AppendLine("## Candidates that did not ship");
            sb.AppendLine();
            if (Directory.Exists(ReportDir))
            {
                foreach (string path in Directory.GetFiles(ReportDir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
                {
                    var report = JsonUtility.FromJson<ValidationReport>(File.ReadAllText(path));
                    if (report == null || report.passed) continue;
                    sb.AppendLine("- `" + report.levelId + "`: " + string.Join("; ", report.problems));
                }
            }

            Directory.CreateDirectory(DocsDir);
            string file = Path.Combine(DocsDir, "level-validation-report.md");
            File.WriteAllText(file, sb.ToString());
            return file;
        }
    }
}
