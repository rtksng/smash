using System.Collections.Generic;
using DominoSmash.Levels;
using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    public sealed class ProjectileDef
    {
        public string Id;
        public string DisplayName;
        public float Radius;
        public float Mass;
        public string Material;
        public float SpeedScale = 1f;
        public Color Color;
        public Color TrailColor;

        public MaterialDef MaterialDef => MaterialCatalog.Get(Material);
        public bool Ferrous => MaterialDef.Ferrous;
    }

    /// <summary>Cannonball types. "standard" is the default; the others come from boosters or level settings.</summary>
    public static class ProjectileCatalog
    {
        public const string Standard = "standard";
        public const string Heavy = "heavy";
        public const string Bouncy = "bouncy";

        private static readonly Dictionary<string, ProjectileDef> ById = new Dictionary<string, ProjectileDef>
        {
            {
                Standard, new ProjectileDef
                {
                    Id = Standard, DisplayName = "Iron Ball", Radius = 0.32f, Mass = 3.2f, Material = MaterialIds.Metal,
                    Color = ColorUtil.FromHex("#3E4A5C"), TrailColor = new Color(1f, 1f, 1f, 0.55f)
                }
            },
            {
                Heavy, new ProjectileDef
                {
                    Id = Heavy, DisplayName = "Heavy Ball", Radius = 0.42f, Mass = 7.5f, Material = MaterialIds.Metal, SpeedScale = 0.9f,
                    Color = ColorUtil.FromHex("#262B36"), TrailColor = new Color(1f, 0.85f, 0.4f, 0.6f)
                }
            },
            {
                Bouncy, new ProjectileDef
                {
                    Id = Bouncy, DisplayName = "Bouncy Ball", Radius = 0.3f, Mass = 2.2f, Material = MaterialIds.Rubber,
                    Color = ColorUtil.FromHex("#FF5D8F"), TrailColor = new Color(1f, 0.5f, 0.75f, 0.6f)
                }
            }
        };

        public static ProjectileDef Get(string id)
        {
            return id != null && ById.TryGetValue(id, out ProjectileDef def) ? def : ById[Standard];
        }

        public static IEnumerable<ProjectileDef> All => ById.Values;
    }
}
