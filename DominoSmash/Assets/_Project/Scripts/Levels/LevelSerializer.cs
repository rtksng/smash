using System;
using System.Collections.Generic;
using DominoSmash.Core;
using UnityEngine;

namespace DominoSmash.Levels
{
    /// <summary>JSON (de)serialization with schema migration and structural validation.</summary>
    public static class LevelSerializer
    {
        public static string ToJson(LevelDefinition level, bool pretty = true)
        {
            return JsonUtility.ToJson(level, pretty);
        }

        public static bool TryParse(string json, out LevelDefinition level, out string error)
        {
            level = null;
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Empty level JSON";
                return false;
            }

            try
            {
                level = JsonUtility.FromJson<LevelDefinition>(json);
            }
            catch (Exception e)
            {
                error = "Malformed level JSON: " + e.Message;
                return false;
            }

            if (level == null)
            {
                error = "Level JSON produced no data";
                return false;
            }

            if (!Migrate(level, out error))
            {
                level = null;
                return false;
            }

            return true;
        }

        public static LevelDefinition Parse(string json)
        {
            if (!TryParse(json, out LevelDefinition level, out string error)) throw new FormatException(error);
            return level;
        }

        public static string CatalogToJson(LevelCatalog catalog)
        {
            return JsonUtility.ToJson(catalog, true);
        }

        public static LevelCatalog ParseCatalog(string json)
        {
            LevelCatalog catalog = JsonUtility.FromJson<LevelCatalog>(json);
            if (catalog == null) throw new FormatException("Catalog JSON produced no data");
            return catalog;
        }

        /// <summary>Upgrades older schema versions in place. Add a case per schema bump.</summary>
        private static bool Migrate(LevelDefinition level, out string error)
        {
            error = null;
            if (level.schemaVersion > LevelSchema.CurrentVersion)
            {
                error = "Level " + level.id + " uses schema " + level.schemaVersion + " which is newer than this build supports (" + LevelSchema.CurrentVersion + ")";
                return false;
            }

            if (level.schemaVersion < 2)
            {
                level.ballLimit = level.world <= 2 ? 4 : level.world <= 4 ? 3 : 2;
                level.shotCooldown = 0.65f;
                level.schemaVersion = LevelSchema.CurrentVersion;
            }
            if (level.objects == null) level.objects = new List<LevelObjectDefinition>();
            if (level.links == null) level.links = new List<LinkDefinition>();
            if (level.cannon == null) level.cannon = new CannonDefinition();
            if (level.camera == null) level.camera = new CameraDefinition();
            if (level.arena == null) level.arena = new ArenaDefinition();
            if (level.objectives == null) level.objectives = new ObjectiveDefinition();
            if (level.solution == null) level.solution = new SolutionDefinition();
            if (level.solution.shots == null) level.solution.shots = new List<RecordedShot>();
            if (level.validation == null) level.validation = new ValidationRecord();
            for (int i = 0; i < level.objects.Count; i++)
            {
                if (level.objects[i].parameters == null) level.objects[i].parameters = new List<ParamEntry>();
            }

            return true;
        }
    }

    public static class LevelValidation
    {
        /// <summary>Structural checks that do not need physics: ids, types, sizes, ranges, links.</summary>
        public static List<string> Validate(LevelDefinition level)
        {
            var problems = new List<string>();
            if (level == null)
            {
                problems.Add("Level is null");
                return problems;
            }

            if (string.IsNullOrEmpty(level.id)) problems.Add("Missing level id");
            if (string.IsNullOrEmpty(level.name)) problems.Add("Missing level name");
            if (level.gravity > -1f || level.gravity < -60f) problems.Add("Gravity out of range: " + level.gravity);

            if (level.ballLimit < 1 || level.ballLimit > 20) problems.Add("Set a ball limit between 1 and 20");
            if (!(level.shotCooldown >= 0.3f && level.shotCooldown <= 5f)) problems.Add("Invalid shot cooldown");
            if (level.solution.shots.Count > level.ballLimit) problems.Add("Solution exceeds ball allowance");
            int previousStep = -1;
            foreach (var shot in level.solution.shots)
            {
                if (shot == null || (previousStep < 0 ? shot.step != 0 : shot.step - previousStep < Mathf.CeilToInt(level.shotCooldown * 60f - 0.001f)))
                    problems.Add("Invalid shot timing");
                else
                {
                    if (!(shot.yaw >= level.cannon.minYaw && shot.yaw <= level.cannon.maxYaw &&
                        shot.pitch >= level.cannon.minPitch && shot.pitch <= level.cannon.maxPitch &&
                        shot.power >= (level.cannon.allowPower ? level.cannon.minPower : 1f) && shot.power <= 1f))
                        problems.Add("Shot lies outside cannon limits");
                    if (shot.step > 60 * 300) problems.Add("Recording exceeds five minutes");
                    previousStep = shot.step;
                }
            }
            CannonDefinition c = level.cannon;
            if (c.minYaw >= c.maxYaw) problems.Add("Cannon yaw range is empty");
            if (c.minPitch >= c.maxPitch) problems.Add("Cannon pitch range is empty");
            if (c.speed < 5f || c.speed > 80f) problems.Add("Cannon speed out of range: " + c.speed);
            if (c.minPower <= 0f || c.minPower > 1f) problems.Add("Cannon minPower must be in (0,1]");
            if (c.previewFraction < 0f || c.previewFraction > 1f) problems.Add("previewFraction must be in [0,1]");

            var ids = new HashSet<string>();
            int targets = 0;
            for (int i = 0; i < level.objects.Count; i++)
            {
                LevelObjectDefinition o = level.objects[i];
                string label = string.IsNullOrEmpty(o.id) ? "#" + i : o.id;
                if (string.IsNullOrEmpty(o.id))
                {
                    problems.Add("Object " + i + " has no id");
                }
                else if (!ids.Add(o.id))
                {
                    problems.Add("Duplicate object id: " + o.id);
                }

                if (!LevelObjectTypes.IsKnown(o.type)) problems.Add(label + ": unknown type '" + o.type + "'");
                if (!MaterialIds.IsKnown(o.material)) problems.Add(label + ": unknown material '" + o.material + "'");
                if (o.size.x <= 0.01f || o.size.y <= 0.01f || o.size.z <= 0.01f) problems.Add(label + ": size must be positive");
                if (o.size.x > 60f || o.size.y > 60f || o.size.z > 60f) problems.Add(label + ": size is unreasonably large");
                if (o.position.y < level.arena.killY) problems.Add(label + ": starts below the kill height");
                if (o.EffectiveRole == ObjectRoles.Target) targets++;
            }

            if (level.objectives.clearAllTargets && targets == 0 && level.mode != LevelModes.Endless)
            {
                problems.Add("Level requires clearing targets but has none");
            }

            for (int i = 0; i < level.links.Count; i++)
            {
                LinkDefinition link = level.links[i];
                if (!ids.Contains(link.from)) problems.Add("Link " + i + " source '" + link.from + "' does not exist");
                if (!ids.Contains(link.to)) problems.Add("Link " + i + " destination '" + link.to + "' does not exist");
                if (link.delay < 0f) problems.Add("Link " + i + " has a negative delay");
            }

            return problems;
        }
    }
}
