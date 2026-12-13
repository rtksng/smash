using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Tests.EditMode
{
    /// <summary>Small builders shared by the EditMode tests.</summary>
    internal static class TestData
    {
        /// <summary>Level id used by <see cref="Catalog"/>, e.g. "w2-07".</summary>
        public static string LevelId(int world, int index)
        {
            return "w" + world + "-" + index.ToString("00");
        }

        /// <summary>A catalog of <paramref name="worlds"/> worlds with <paramref name="levelsPerWorld"/> levels each, in play order.</summary>
        public static LevelCatalog Catalog(int worlds, int levelsPerWorld)
        {
            var catalog = new LevelCatalog();
            for (int w = 1; w <= worlds; w++)
            {
                var entry = new WorldEntry { number = w, id = "world" + w, name = "World " + w };
                for (int i = 1; i <= levelsPerWorld; i++) entry.levels.Add(LevelId(w, i));
                catalog.worlds.Add(entry);
            }

            return catalog;
        }

        /// <summary>A structurally valid level that fills every serialized section with non-default values.</summary>
        public static LevelDefinition SampleLevel()
        {
            var level = new LevelDefinition
            {
                id = "test-level",
                name = "Test Level",
                world = 2,
                index = 5,
                mode = LevelModes.Precision,
                difficulty = 3,
                theme = "glacier",
                hint = "Aim for the base",
                teaches = "ice",
                gravity = -12.5f
            };

            level.cannon.position = new Vector3(1f, 0.5f, -12f);
            level.cannon.speed = 30f;
            level.cannon.startPitch = 8.5f;
            level.cannon.allowPower = true;
            level.cannon.previewFraction = 0.5f;
            level.camera.fieldOfView = 55f;
            level.arena.style = "pedestal";
            level.arena.killY = -6f;
            level.objectives.protectAll = false;
            level.objectives.minDestruction = 0.25f;

            level.objects.Add(new LevelObjectDefinition
            {
                id = "target-1",
                type = LevelObjectTypes.Target,
                material = MaterialIds.Glass,
                position = new Vector3(0f, 1.5f, 2f),
                rotation = new Vector3(0f, 45f, 0f),
                size = new Vector3(0.5f, 1f, 0.5f)
            });
            level.objects.Add(new LevelObjectDefinition
            {
                id = "plate-1",
                type = LevelObjectTypes.Plate,
                material = MaterialIds.Metal,
                isStatic = true
            }.Set("radius", 1.25f).SetText("label", "go"));
            level.objects.Add(new LevelObjectDefinition
            {
                id = "mover-1",
                type = LevelObjectTypes.Mover,
                material = MaterialIds.Wood,
                position = new Vector3(-2f, 0.5f, 1f),
                chainLink = true,
                colorVariant = 2
            });
            level.links.Add(new LinkDefinition { from = "plate-1", to = "mover-1", action = "toggle", delay = 0.25f });

            level.solution.hasSolution = true;
            level.solution.yaw = 3.5f;
            level.solution.pitch = 12.25f;
            level.solution.toleranceDegrees = 0.5f;
            level.solution.recordedBy = "unit test";
            level.validation.validated = true;
            level.validation.samples = 49;
            level.validation.wins = 20;
            level.validation.contentHash = "0123456789abcdef";
            return level;
        }
    }
}
