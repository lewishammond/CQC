using CQC.Game.Props;
using CQC.Game.Destruction;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Levels.Editor
{
    /// <summary>
    /// Starting settings for a new prop prefab of each category, from the art list: size in ships, components, height
    /// map shape and placeholder look. After that the prefab is yours to edit.
    /// </summary>
    public static class PropCategoryDefaults
    {
        /// <summary>Placeholder colours that tell categories apart at a glance.</summary>
        public static PlaceholderColour DefaultColour(PropCategory category) => category switch
        {
            PropCategory.Asteroid => PlaceholderColour.Rock,
            PropCategory.NavBeacon => PlaceholderColour.Signal,
            PropCategory.Gate => PlaceholderColour.Royal,
            PropCategory.Satellite => PlaceholderColour.Steel,
            PropCategory.Cargo => PlaceholderColour.Cargo,
            PropCategory.Debris => PlaceholderColour.Rust,
            PropCategory.Station or PropCategory.StationLayout => PlaceholderColour.Ice,
            PropCategory.Pickup => PlaceholderColour.Signal,
            _ => PlaceholderColour.Moss,
        };

        /// <summary>The components a new prop of <paramref name="category"/> starts with.</summary>
        public static PropBehaviour Behaviour(PropCategory category)
        {
            PropBehaviour behaviour = PropBehaviour.Default;
            switch (category)
            {
                case PropCategory.Gate:
                case PropCategory.Station:
                case PropCategory.StationLayout:
                    behaviour.body = PropBody.Static;
                    break;
                case PropCategory.Satellite:
                case PropCategory.Cargo:
                    behaviour.fracture = true;
                    break;
                case PropCategory.Pickup:
                    behaviour.body = PropBody.None; // ships fly through it; its script reacts
                    break;
            }

            return behaviour;
        }

        /// <summary>How much of a new prop's middle can never be shot away.</summary>
        public static float IndestructibleCore(PropCategory category) => IsStation(category) ? 0.5f : 0.2f;

        /// <summary>Station pieces and whole station layouts: static, authored upright.</summary>
        public static bool IsStation(PropCategory category) =>
            category == PropCategory.Station || category == PropCategory.StationLayout;

        /// <summary>Categories the palette's "All" tab leaves out; pick their own tab to see them.</summary>
        public static bool HiddenFromAll(PropCategory category) => category == PropCategory.StationLayout;

        /// <summary>The placeholder drawing for a new prop of <paramref name="category"/>.</summary>
        public static PlaceholderSpec Placeholder(PropCategory category)
        {
            PlaceholderSpec spec = PlaceholderSpec.Default;
            switch (category)
            {
                case PropCategory.Asteroid:
                    spec.shape = PlaceholderShape.Blob;
                    break;
                case PropCategory.NavBeacon:
                    spec.shape = PlaceholderShape.Capsule;
                    spec.sizeInShips = 1f / 3f;
                    spec.aspect = 1.6f;
                    break;
                case PropCategory.Gate:
                    spec.shape = PlaceholderShape.Capsule;
                    spec.sizeInShips = 1f / 8f;
                    spec.aspect = 2f;
                    spec.keyColourTop = true;
                    break;
                case PropCategory.Satellite:
                    spec.shape = PlaceholderShape.Box;
                    spec.sizeInShips = 0.25f;
                    break;
                case PropCategory.Cargo:
                    spec.shape = PlaceholderShape.Box;
                    spec.sizeInShips = 0.25f;
                    spec.aspect = 0.7f;
                    break;
                case PropCategory.Debris:
                    spec.shape = PlaceholderShape.Blob;
                    spec.sizeInShips = 0.5f;
                    break;
                case PropCategory.Station:
                case PropCategory.StationLayout:
                    spec.shape = PlaceholderShape.Ring;
                    spec.sizeInShips = 4f;
                    break;
                case PropCategory.Pickup:
                    spec.shape = PlaceholderShape.Ring;
                    spec.sizeInShips = 0.5f;
                    break;
            }

            spec.colour = DefaultColour(category);
            return spec;
        }

        /// <summary>Sets a new prop's height map shape and key colour use for <paramref name="category"/>.</summary>
        public static void Apply(LevelProp prop, PropCategory category)
        {
            float roundness = category switch
            {
                PropCategory.Asteroid => 0.7f,
                PropCategory.NavBeacon => 0.35f,
                PropCategory.Satellite => 0.25f,
                PropCategory.Cargo => 0.2f,
                PropCategory.Station => 0.4f,
                _ => 0.3f,
            };
            prop.EditorSetHeight(roundness, category == PropCategory.Asteroid ? 0.15f : 0.5f);
            prop.EditorSetUsesKeyColour(category == PropCategory.Gate);
        }

        /// <summary>Category extras that need the prop's components in place first.</summary>
        public static void ApplyComponents(GameObject root, PropCategory category)
        {
            if (category == PropCategory.Asteroid)
                ApplyAsteroid(root);
        }

        /// <summary>Asteroids spin slowly and shrug off light bumps; bullets and hard rams still dig.</summary>
        public static void ApplyAsteroid(GameObject root)
        {
            if (root.GetComponent<PhysicsPose>() != null && root.GetComponent<AsteroidSpin>() == null)
                root.AddComponent<AsteroidSpin>();

            var destruction = root.GetComponent<DestructionObject>();
            if (destruction == null)
                return;

            var so = new SerializedObject(destruction);
            so.FindProperty("destructionMultiplier").floatValue = 0.6f;
            so.FindProperty("minImpactSpeed").floatValue = 6f;
            so.FindProperty("fullImpactSpeed").floatValue = 18f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
