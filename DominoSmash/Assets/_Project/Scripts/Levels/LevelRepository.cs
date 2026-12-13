using System;
using System.Collections.Generic;
using DominoSmash.Core;

namespace DominoSmash.Levels
{
    /// <summary>Source of level content. Implementations: Addressables (runtime), in-memory (tests, editor).</summary>
    public interface ILevelRepository
    {
        bool IsReady { get; }
        LevelCatalog Catalog { get; }
        bool Contains(string levelId);
        /// <summary>Returns a fresh copy each call so gameplay may mutate it safely.</summary>
        LevelDefinition Load(string levelId);
    }

    /// <summary>Repository over already-loaded JSON strings (keyed by level id).</summary>
    public class JsonLevelRepository : ILevelRepository
    {
        private readonly Dictionary<string, string> _json = new Dictionary<string, string>();
        private readonly Dictionary<string, LevelDefinition> _parsed = new Dictionary<string, LevelDefinition>();

        public bool IsReady { get; protected set; }
        public LevelCatalog Catalog { get; protected set; }

        public void SetCatalog(LevelCatalog catalog)
        {
            Catalog = catalog;
        }

        public void AddLevelJson(string levelId, string json)
        {
            _json[levelId] = json;
            _parsed.Remove(levelId);
        }

        public void MarkReady()
        {
            if (Catalog == null) Catalog = new LevelCatalog();
            IsReady = true;
        }

        public bool Contains(string levelId)
        {
            return levelId != null && _json.ContainsKey(levelId);
        }

        public LevelDefinition Load(string levelId)
        {
            if (!_parsed.TryGetValue(levelId, out LevelDefinition level))
            {
                if (!_json.TryGetValue(levelId, out string json))
                {
                    throw new KeyNotFoundException("Level not found: " + levelId);
                }

                if (!LevelSerializer.TryParse(json, out level, out string error))
                {
                    throw new FormatException("Level " + levelId + " failed to load: " + error);
                }

                List<string> problems = LevelValidation.Validate(level);
                for (int i = 0; i < problems.Count; i++) Log.Warn("Levels", levelId + ": " + problems[i]);
                _parsed[levelId] = level;
            }

            return level.Clone();
        }
    }
}
