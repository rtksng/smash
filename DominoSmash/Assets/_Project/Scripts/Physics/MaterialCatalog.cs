using System.Collections.Generic;
using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Physics
{
    public enum ImpactSound
    {
        None,
        Wood,
        Glass,
        Ceramic,
        Stone,
        Metal,
        Crystal,
        Ice,
        Rubber
    }

    /// <summary>
    /// Physical and presentational properties of a material. Densities are in "game kilograms" per m³,
    /// scaled down from reality but ratio-preserving so PhysX stacks stay stable (mass ratios under ~1:6).
    /// Break thresholds are expressed as the velocity change (impulse / mass) an impact causes, which makes
    /// strength independent of object size: glass shatters from a 3 m/s jolt, stone needs ~14 m/s.
    /// </summary>
    public sealed class MaterialDef
    {
        public string Id;
        public string DisplayName;
        public float Density;
        public float StaticFriction;
        public float DynamicFriction;
        public float Bounciness;
        public PhysicsMaterialCombine FrictionCombine = PhysicsMaterialCombine.Average;
        public PhysicsMaterialCombine BounceCombine = PhysicsMaterialCombine.Average;
        public bool Breakable;
        public float BreakDeltaV;
        public float Toughness;
        public int MinPieces;
        public int MaxPieces;
        public FractureStyle Fracture;
        /// <summary>How much of a projectile's speed survives smashing through (glass: most of it).</summary>
        public float PassThrough;
        public bool Ferrous;
        public bool Transparent;
        public ImpactSound Sound;
        public Color BaseColor;
        public Color InnerColor;
        public float UvScale = 0.5f;

        private PhysicsMaterial _physicsMaterial;

        public PhysicsMaterial PhysicsMaterial
        {
            get
            {
                if (_physicsMaterial == null)
                {
                    _physicsMaterial = new PhysicsMaterial("PM_" + Id)
                    {
                        staticFriction = StaticFriction,
                        dynamicFriction = DynamicFriction,
                        bounciness = Bounciness,
                        frictionCombine = FrictionCombine,
                        bounceCombine = BounceCombine
                    };
                }

                return _physicsMaterial;
            }
        }
    }

    public static class MaterialCatalog
    {
        private static Dictionary<string, MaterialDef> _byId;

        public static MaterialDef Get(string id)
        {
            EnsureBuilt();
            if (id != null && _byId.TryGetValue(id, out MaterialDef def)) return def;
            return _byId[MaterialIds.Wood];
        }

        public static IEnumerable<MaterialDef> All
        {
            get
            {
                EnsureBuilt();
                return _byId.Values;
            }
        }

        private static void EnsureBuilt()
        {
            if (_byId != null) return;
            _byId = new Dictionary<string, MaterialDef>();
            Add(new MaterialDef
            {
                Id = MaterialIds.Wood, DisplayName = "Wood", Density = 5f, StaticFriction = 0.62f, DynamicFriction = 0.52f, Bounciness = 0.04f,
                Breakable = true, BreakDeltaV = 9.5f, Toughness = 15f, MinPieces = 3, MaxPieces = 6, Fracture = FractureStyle.Splinter, PassThrough = 0.35f,
                Sound = ImpactSound.Wood, BaseColor = ColorUtil.FromHex("#E8B27A"), InnerColor = ColorUtil.FromHex("#F6D7A8"), UvScale = 0.45f
            });
            Add(new MaterialDef
            {
                Id = MaterialIds.Glass, DisplayName = "Glass", Density = 6f, StaticFriction = 0.36f, DynamicFriction = 0.3f, Bounciness = 0.08f,
                Breakable = true, BreakDeltaV = 3.4f, Toughness = 4.5f, MinPieces = 7, MaxPieces = 12, Fracture = FractureStyle.Shatter, PassThrough = 0.8f,
                Transparent = true, Sound = ImpactSound.Glass, BaseColor = ColorUtil.FromHex("#8FE3F5"), InnerColor = ColorUtil.FromHex("#D7F7FF"), UvScale = 0.4f
            });
            Add(new MaterialDef
            {
                Id = MaterialIds.Ceramic, DisplayName = "Ceramic", Density = 5.5f, StaticFriction = 0.55f, DynamicFriction = 0.48f, Bounciness = 0.04f,
                Breakable = true, BreakDeltaV = 4.2f, Toughness = 5.5f, MinPieces = 5, MaxPieces = 8, Fracture = FractureStyle.Shatter, PassThrough = 0.6f,
                Sound = ImpactSound.Ceramic, BaseColor = ColorUtil.FromHex("#E07B4F"), InnerColor = ColorUtil.FromHex("#F2B48E"), UvScale = 0.5f
            });
            Add(new MaterialDef
            {
                Id = MaterialIds.Porcelain, DisplayName = "Porcelain", Density = 5.5f, StaticFriction = 0.5f, DynamicFriction = 0.42f, Bounciness = 0.05f,
                Breakable = true, BreakDeltaV = 3.6f, Toughness = 4.5f, MinPieces = 6, MaxPieces = 9, Fracture = FractureStyle.Shatter, PassThrough = 0.6f,
                Sound = ImpactSound.Ceramic, BaseColor = ColorUtil.FromHex("#F7F4EE"), InnerColor = ColorUtil.FromHex("#FFFFFF"), UvScale = 0.5f
            });
            Add(new MaterialDef
            {
                Id = MaterialIds.Stone, DisplayName = "Stone", Density = 13f, StaticFriction = 0.8f, DynamicFriction = 0.68f, Bounciness = 0.02f,
                Breakable = true, BreakDeltaV = 14f, Toughness = 26f, MinPieces = 3, MaxPieces = 5, Fracture = FractureStyle.Chunk, PassThrough = 0.08f,
                Sound = ImpactSound.Stone, BaseColor = ColorUtil.FromHex("#A7A9B4"), InnerColor = ColorUtil.FromHex("#C9CAD1"), UvScale = 0.4f
            });
            Add(new MaterialDef
            {
                Id = MaterialIds.Concrete, DisplayName = "Concrete", Density = 11f, StaticFriction = 0.85f, DynamicFriction = 0.72f, Bounciness = 0.02f,
                Breakable = true, BreakDeltaV = 12f, Toughness = 22f, MinPieces = 4, MaxPieces = 6, Fracture = FractureStyle.Chunk, PassThrough = 0.1f,
                Sound = ImpactSound.Stone, BaseColor = ColorUtil.FromHex("#C4BFB6"), InnerColor = ColorUtil.FromHex("#DAD5CC"), UvScale = 0.35f
            });
            Add(new MaterialDef
            {
                Id = MaterialIds.Metal, DisplayName = "Metal", Density = 22f, StaticFriction = 0.45f, DynamicFriction = 0.35f, Bounciness = 0.14f,
                Breakable = false, Ferrous = true, Sound = ImpactSound.Metal,
                BaseColor = ColorUtil.FromHex("#7E8FA6"), InnerColor = ColorUtil.FromHex("#9FB0C4"), UvScale = 0.6f
            });
            Add(new MaterialDef
            {
                Id = MaterialIds.Crystal, DisplayName = "Crystal", Density = 4f, StaticFriction = 0.5f, DynamicFriction = 0.42f, Bounciness = 0.1f,
                Breakable = true, BreakDeltaV = 3f, Toughness = 3.6f, MinPieces = 6, MaxPieces = 10, Fracture = FractureStyle.Shatter, PassThrough = 0.85f,
                Sound = ImpactSound.Crystal, BaseColor = ColorUtil.FromHex("#FF4FA3"), InnerColor = ColorUtil.FromHex("#FFC2E1"), UvScale = 0.5f
            });
            Add(new MaterialDef
            {
                Id = MaterialIds.Ice, DisplayName = "Ice", Density = 5f, StaticFriction = 0.04f, DynamicFriction = 0.02f, Bounciness = 0.05f,
                FrictionCombine = PhysicsMaterialCombine.Minimum,
                Breakable = true, BreakDeltaV = 6.5f, Toughness = 9f, MinPieces = 5, MaxPieces = 8, Fracture = FractureStyle.Shatter, PassThrough = 0.55f,
                Transparent = true, Sound = ImpactSound.Ice, BaseColor = ColorUtil.FromHex("#BFE8FF"), InnerColor = ColorUtil.FromHex("#EAF8FF"), UvScale = 0.4f
            });
            Add(new MaterialDef
            {
                Id = MaterialIds.Rubber, DisplayName = "Rubber", Density = 4f, StaticFriction = 0.95f, DynamicFriction = 0.85f, Bounciness = 0.86f,
                BounceCombine = PhysicsMaterialCombine.Maximum, Breakable = false, Sound = ImpactSound.Rubber,
                BaseColor = ColorUtil.FromHex("#FF6B5B"), InnerColor = ColorUtil.FromHex("#FF9A8E"), UvScale = 0.5f
            });
        }

        private static void Add(MaterialDef def)
        {
            _byId[def.Id] = def;
        }
    }
}
