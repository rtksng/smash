using DominoSmash.Physics;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace DominoSmash.EditorTools
{
    /// <summary>
    /// Applies the project settings the game depends on: physics layers and collision matrix, solver and timestep,
    /// and mobile player settings. Idempotent; safe to run on every setup.
    /// </summary>
    public static class ProjectSetup
    {
        public const string ApplicationId = "com.dominosmash.game";

        private static readonly string[] RequiredLayers =
        {
            Layers.StructureName, Layers.DebrisName, Layers.ProjectileName, Layers.EnvironmentName, Layers.SensorName
        };

        [MenuItem("Domino Smash/Setup/1. Configure Project Settings", priority = 1)]
        public static void ConfigureAll()
        {
            ConfigureLayers();
            ConfigurePhysics();
            ConfigureTime();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Project settings configured.");
        }

        public static void ConfigureLayers()
        {
            Object tagManagerAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
            var tagManager = new SerializedObject(tagManagerAsset);
            SerializedProperty layers = tagManager.FindProperty("layers");
            foreach (string name in RequiredLayers)
            {
                bool exists = false;
                for (int i = 0; i < layers.arraySize; i++)
                {
                    if (layers.GetArrayElementAtIndex(i).stringValue == name) exists = true;
                }

                if (exists) continue;
                for (int i = 8; i < layers.arraySize; i++)
                {
                    SerializedProperty slot = layers.GetArrayElementAtIndex(i);
                    if (!string.IsNullOrEmpty(slot.stringValue)) continue;
                    slot.stringValue = name;
                    break;
                }
            }

            tagManager.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Layers.ResetCache();
            Layers.Resolve();
        }

        public static void ConfigurePhysics()
        {
            UnityEngine.Physics.gravity = new Vector3(0f, -15f, 0f);
            UnityEngine.Physics.defaultSolverIterations = PhysicsSetup.SolverIterations;
            UnityEngine.Physics.defaultSolverVelocityIterations = PhysicsSetup.SolverVelocityIterations;
            UnityEngine.Physics.sleepThreshold = 0.008f;
            UnityEngine.Physics.bounceThreshold = 1.4f;
            UnityEngine.Physics.defaultMaxDepenetrationVelocity = 3f;
            UnityEngine.Physics.defaultContactOffset = 0.01f;
            UnityEngine.Physics.queriesHitTriggers = false;
            UnityEngine.Physics.autoSyncTransforms = false;

            Layers.ResetCache();
            Layers.Resolve();
            int sensor = Layers.Sensor;
            if (sensor > 0)
            {
                for (int layer = 0; layer < 32; layer++)
                {
                    bool collides = layer == Layers.Projectile || layer == Layers.Debris;
                    UnityEngine.Physics.IgnoreLayerCollision(sensor, layer, !collides);
                }
            }

            Object dynamics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0];
            var so = new SerializedObject(dynamics);
            SetInt(so, "m_EnableEnhancedDeterminism", 1);
            SetInt(so, "m_SolverType", 1); // Temporal Gauss-Seidel: stiffer stacks and joints.
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigureTime()
        {
            Object timeAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0];
            var so = new SerializedObject(timeAsset);
            SerializedProperty step = so.FindProperty("Fixed Timestep");
            if (step != null && step.propertyType == SerializedPropertyType.Float) step.floatValue = PhysicsSetup.FixedDeltaTime;
            SerializedProperty max = so.FindProperty("Maximum Allowed Timestep");
            if (max != null && max.propertyType == SerializedPropertyType.Float) max.floatValue = PhysicsSetup.FixedDeltaTime * 4f;
            so.ApplyModifiedPropertiesWithoutUndo();
            Time.fixedDeltaTime = PhysicsSetup.FixedDeltaTime;
            Time.maximumDeltaTime = PhysicsSetup.FixedDeltaTime * 4f;
        }

        public static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Domino Smash";
            PlayerSettings.productName = "Domino Smash";
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1" || PlayerSettings.bundleVersion == "1.0") PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, ApplicationId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.runInBackground = false;
            PlayerSettings.gcIncremental = true;

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetOSVersionString = "16.0";
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS, ManagedStrippingLevel.Low);
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.statusBarHidden = true;
        }

        private static void SetInt(SerializedObject so, string property, int value)
        {
            SerializedProperty p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogWarning("[Setup] Project setting '" + property + "' not found; set it manually in Project Settings > Physics.");
                return;
            }

            if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value != 0;
            else p.intValue = value;
        }
    }
}
