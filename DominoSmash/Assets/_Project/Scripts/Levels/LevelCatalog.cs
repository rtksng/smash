using System;
using System.Collections.Generic;

namespace DominoSmash.Levels
{
    /// <summary>Ordered list of worlds and the level ids they contain. Shipped as catalog.json.</summary>
    [Serializable]
    public sealed class LevelCatalog
    {
        public int schemaVersion = LevelSchema.CurrentVersion;
        public string contentVersion = "1.0.0";
        public List<WorldEntry> worlds = new List<WorldEntry>();
        public List<string> dailyPool = new List<string>();

        public int TotalLevels
        {
            get
            {
                int total = 0;
                for (int i = 0; i < worlds.Count; i++) total += worlds[i].levels.Count;
                return total;
            }
        }

        public WorldEntry FindWorld(int number)
        {
            for (int i = 0; i < worlds.Count; i++)
            {
                if (worlds[i].number == number) return worlds[i];
            }

            return null;
        }

        /// <summary>All level ids in play order (world by world).</summary>
        public List<string> OrderedLevelIds()
        {
            var ids = new List<string>(TotalLevels);
            for (int w = 0; w < worlds.Count; w++) ids.AddRange(worlds[w].levels);
            return ids;
        }

        public bool TryLocate(string levelId, out int worldNumber, out int indexInWorld)
        {
            for (int w = 0; w < worlds.Count; w++)
            {
                int index = worlds[w].levels.IndexOf(levelId);
                if (index >= 0)
                {
                    worldNumber = worlds[w].number;
                    indexInWorld = index;
                    return true;
                }
            }

            worldNumber = 0;
            indexInWorld = -1;
            return false;
        }

        public string NextLevelId(string levelId)
        {
            List<string> ordered = OrderedLevelIds();
            int index = ordered.IndexOf(levelId);
            if (index < 0 || index + 1 >= ordered.Count) return null;
            return ordered[index + 1];
        }
    }

    [Serializable]
    public sealed class WorldEntry
    {
        public int number;
        public string id = "";
        public string name = "";
        public string tagline = "";
        public string theme = "workshop";
        public string mechanic = "";
        public List<string> levels = new List<string>();
    }
}
