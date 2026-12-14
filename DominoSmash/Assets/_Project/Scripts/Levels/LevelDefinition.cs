using System;
using System.Collections.Generic;
using UnityEngine;

namespace DominoSmash.Levels
{
    /// <summary>
    /// Serializable description of one puzzle. Stored as JSON (JsonUtility-compatible: public fields,
    /// lists, nested serializable classes, no dictionaries or polymorphism) so levels can be authored
    /// in the editor tool, diffed in version control and delivered as content updates.
    /// </summary>
    [Serializable]
    public sealed class LevelDefinition
    {
        public int schemaVersion = LevelSchema.CurrentVersion;
        public string id = "new-level";
        public string name = "New Level";
        public int world = 1;
        public int index = 1;
        public string mode = LevelModes.Classic;
        public int difficulty = 1;
        public int ballLimit = 3;
        public float shotCooldown = 0.65f;
        public int campaignNumber;
        public string DifficultyName => campaignNumber > 0
            ? (campaignNumber <= 20 ? "Easy" : campaignNumber <= 45 ? "Medium" : campaignNumber <= 75 ? "Hard" : "Extreme")
            : (difficulty <= 2 ? "Easy" : difficulty <= 4 ? "Medium" : difficulty <= 7 ? "Hard" : "Extreme");
        public string theme = "workshop";
        public string hint = "";
        public string teaches = "";
        public float gravity = -15f;
        public CannonDefinition cannon = new CannonDefinition();
        public CameraDefinition camera = new CameraDefinition();
        public ArenaDefinition arena = new ArenaDefinition();
        public ObjectiveDefinition objectives = new ObjectiveDefinition();
        public List<LevelObjectDefinition> objects = new List<LevelObjectDefinition>();
        public List<LinkDefinition> links = new List<LinkDefinition>();
        public SolutionDefinition solution = new SolutionDefinition();
        public ValidationRecord validation = new ValidationRecord();

        public LevelObjectDefinition FindObject(string objectId)
        {
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i].id == objectId) return objects[i];
            }

            return null;
        }

        public int CountRole(string role)
        {
            int count = 0;
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i].EffectiveRole == role) count++;
            }

            return count;
        }

        public LevelDefinition Clone()
        {
            return JsonUtility.FromJson<LevelDefinition>(JsonUtility.ToJson(this));
        }
    }

    [Serializable]
    public sealed class CannonDefinition
    {
        public Vector3 position = new Vector3(0f, 0f, -13f);
        /// <summary>Yaw of the neutral aim, degrees around +Y (0 looks down +Z).</summary>
        public float baseYaw;
        public float startYaw;
        public float startPitch = 6f;
        public float minYaw = -22f;
        public float maxYaw = 22f;
        public float minPitch = -4f;
        public float maxPitch = 32f;
        /// <summary>Muzzle speed in m/s at full power.</summary>
        public float speed = 26f;
        public bool allowPower;
        public float minPower = 0.55f;
        public string projectile = "standard";
        /// <summary>Fraction (0..1) of the predicted arc that is drawn: aim assist without revealing the puzzle.</summary>
        public float previewFraction = 1f;
    }

    [Serializable]
    public sealed class CameraDefinition
    {
        public bool autoFrame = true;
        public Vector3 focus;
        public float distanceScale = 1f;
        public float pitch = 20f;
        public float fieldOfView = 50f;
    }

    [Serializable]
    public sealed class ArenaDefinition
    {
        /// <summary>pedestal | tabletop | island | none</summary>
        public string style = "tabletop";
        /// <summary>Top-surface centre of the play platform (its surface is at center.y).</summary>
        public Vector3 center = Vector3.zero;
        /// <summary>Platform footprint (x, z) and thickness (y).</summary>
        public Vector3 size = new Vector3(16f, 1f, 12f);
        /// <summary>Anything that falls below this height is removed (targets count as cleared).</summary>
        public float killY = -8f;
        public bool cannonDeck = true;
    }

    [Serializable]
    public sealed class ObjectiveDefinition
    {
        public bool toppleBlocks;
        public bool clearAllTargets = true;
        public bool protectAll = true;
        public bool requireAllMechanisms;
        /// <summary>Fraction of destructible scenery that must be broken or knocked over (0 = none).</summary>
        public float minDestruction;
        /// <summary>Destruction fraction that awards the second star.</summary>
        public float twoStarDestruction = 0.45f;
        public float maxSimulationTime = 22f;
        public float settleSeconds = 1.1f;
    }

    [Serializable]
    public sealed class LevelObjectDefinition
    {
        public string id = "";
        public string type = LevelObjectTypes.Block;
        public string material = MaterialIds.Wood;
        public string role = ObjectRoles.Auto;
        public Vector3 position;
        public Vector3 rotation;
        public Vector3 size = Vector3.one;
        public bool isStatic;
        public bool chainLink;
        public int colorVariant;
        public List<ParamEntry> parameters = new List<ParamEntry>();

        public string EffectiveRole
        {
            get
            {
                if (role != ObjectRoles.Auto && !string.IsNullOrEmpty(role)) return role;
                switch (type)
                {
                    case LevelObjectTypes.Target: return ObjectRoles.Target;
                    case LevelObjectTypes.Protected: return ObjectRoles.Protected;
                    default: return ObjectRoles.Scenery;
                }
            }
        }

        public float GetFloat(string key, float fallback)
        {
            for (int i = 0; i < parameters.Count; i++)
            {
                if (parameters[i].key == key) return parameters[i].value;
            }

            return fallback;
        }

        public string GetText(string key, string fallback)
        {
            for (int i = 0; i < parameters.Count; i++)
            {
                if (parameters[i].key == key && !string.IsNullOrEmpty(parameters[i].text)) return parameters[i].text;
            }

            return fallback;
        }

        public bool HasParam(string key)
        {
            for (int i = 0; i < parameters.Count; i++)
            {
                if (parameters[i].key == key) return true;
            }

            return false;
        }

        public LevelObjectDefinition Set(string key, float value)
        {
            for (int i = 0; i < parameters.Count; i++)
            {
                if (parameters[i].key == key)
                {
                    parameters[i] = new ParamEntry { key = key, value = value, text = parameters[i].text };
                    return this;
                }
            }

            parameters.Add(new ParamEntry { key = key, value = value });
            return this;
        }

        public LevelObjectDefinition SetText(string key, string text)
        {
            for (int i = 0; i < parameters.Count; i++)
            {
                if (parameters[i].key == key)
                {
                    parameters[i] = new ParamEntry { key = key, value = parameters[i].value, text = text };
                    return this;
                }
            }

            parameters.Add(new ParamEntry { key = key, text = text });
            return this;
        }

        public Quaternion RotationQuaternion => Quaternion.Euler(rotation);
    }

    [Serializable]
    public struct ParamEntry
    {
        public string key;
        public float value;
        public string text;
    }

    [Serializable]
    public sealed class LinkDefinition
    {
        public string from = "";
        public string to = "";
        /// <summary>activate | deactivate | toggle</summary>
        public string action = "activate";
        public float delay;
    }

    [Serializable]
    public sealed class RecordedShot
    {
        public int step;
        public string target;
        public float yaw;
        public float pitch;
        public float power = 1f;
    }

    [Serializable]
    public sealed class SolutionDefinition
    {
        public List<RecordedShot> shots = new List<RecordedShot>();
        public bool hasSolution;
        public float yaw;
        public float pitch;
        public float power = 1f;
        /// <summary>Angular radius (degrees) around the solution in which shots still succeed.</summary>
        public float toleranceDegrees;
        public string recordedBy = "";
        public string recordedAtUtc = "";
    }

    [Serializable]
    public sealed class ValidationRecord
    {
        public bool validated;
        public bool stable;
        public bool solvable;
        public bool deterministicReplay;
        /// <summary>Fraction of the sampled aim space that wins — a difficulty proxy.</summary>
        public float successRatio;
        public int samples;
        public int wins;
        public float meanSettleSeconds;
        public int bodyCount;
        public int peakActiveBodies;
        public float peakStepMs;
        public string notes = "";
        public string validatorVersion = "";
        /// <summary>Hash of the level content (everything except solution and validation) that was validated.</summary>
        public string contentHash = "";
        public string validatedAtUtc = "";
    }

    public static class LevelSchema
    {
        public const int CurrentVersion = 2;
    }

    public static class LevelModes
    {
        public const string Classic = "classic";
        public const string PerfectReaction = "perfect";
        public const string Precision = "precision";
        public const string Endless = "endless";
        public const string Daily = "daily";
        public const string Expert = "expert";
    }

    public static class ObjectRoles
    {
        public const string Auto = "auto";
        public const string Scenery = "scenery";
        public const string Target = "target";
        public const string Protected = "protected";
    }

    public static class LevelObjectTypes
    {
        public const string Block = "block";
        public const string Domino = "domino";
        public const string Plank = "plank";
        public const string Pillar = "pillar";
        public const string Ball = "ball";
        public const string Ramp = "ramp";
        public const string Jar = "jar";
        public const string Target = "target";
        public const string Protected = "protected";
        public const string Pendulum = "pendulum";
        public const string Seesaw = "seesaw";
        public const string Gear = "gear";
        public const string Spring = "spring";
        public const string Conveyor = "conveyor";
        public const string Mover = "mover";
        public const string Plate = "plate";
        public const string Magnet = "magnet";
        public const string PopCrate = "popcrate";
        public const string GravityZone = "gravity";
        public const string Rope = "rope";
        public const string Weight = "weight";
        public const string Bridge = "bridge";

        public static readonly string[] All =
        {
            Block, Domino, Plank, Pillar, Ball, Ramp, Jar, Target, Protected, Pendulum, Seesaw, Gear, Spring,
            Conveyor, Mover, Plate, Magnet, PopCrate, GravityZone, Rope, Weight, Bridge
        };

        public static bool IsKnown(string type)
        {
            return Array.IndexOf(All, type) >= 0;
        }
    }

    public static class MaterialIds
    {
        public const string Wood = "wood";
        public const string Glass = "glass";
        public const string Ceramic = "ceramic";
        public const string Stone = "stone";
        public const string Concrete = "concrete";
        public const string Metal = "metal";
        public const string Crystal = "crystal";
        public const string Ice = "ice";
        public const string Rubber = "rubber";
        public const string Porcelain = "porcelain";

        public static readonly string[] All = { Wood, Glass, Ceramic, Stone, Concrete, Metal, Crystal, Ice, Rubber, Porcelain };

        public static bool IsKnown(string id)
        {
            return Array.IndexOf(All, id) >= 0;
        }
    }
}
