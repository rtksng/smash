using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>
    /// Supplies render materials to the level builder. The physics layer never references shaders or
    /// art assets directly, so the headless validator and edit-mode tests can build levels without them.
    /// </summary>
    public interface IVisualProvider
    {
        /// <summary>Shared, vertex-coloured material for props made of <paramref name="material"/>.</summary>
        Material GetPropMaterial(MaterialDef material);

        /// <summary>Named material for mechanism parts and effects (see <see cref="SpecialMaterials"/>).</summary>
        Material GetSpecialMaterial(string key);

        /// <summary>Theme colour slot (see <see cref="ThemeSlots"/>).</summary>
        Color GetThemeColor(string theme, string slot);
    }

    public static class SpecialMaterials
    {
        public const string Arena = "arena";
        public const string Rope = "rope";
        public const string Belt = "belt";
        public const string Field = "field";
        public const string Glow = "glow";
        public const string Mechanism = "mechanism";
    }

    public static class ThemeSlots
    {
        public const string ArenaTop = "arenaTop";
        public const string ArenaSide = "arenaSide";
        public const string Accent = "accent";
    }

    /// <summary>Material-less provider for tests and the headless validator.</summary>
    public sealed class NullVisualProvider : IVisualProvider
    {
        public static readonly NullVisualProvider Instance = new NullVisualProvider();

        public Material GetPropMaterial(MaterialDef material)
        {
            return null;
        }

        public Material GetSpecialMaterial(string key)
        {
            return null;
        }

        public Color GetThemeColor(string theme, string slot)
        {
            return slot == ThemeSlots.ArenaSide ? new Color(0.55f, 0.45f, 0.4f) : new Color(0.85f, 0.78f, 0.68f);
        }
    }
}
