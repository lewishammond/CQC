using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Props
{
    /// <summary>
    /// A circle of scattered props, usually asteroids. Press Bake in its inspector (or use the Level Editor's field
    /// brush) to place real <see cref="LevelProp"/>s under it; they can then be moved or deleted by hand. Nothing is
    /// generated at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("CQC/Level/Asteroid Field")]
    public sealed partial class AsteroidField : MonoBehaviour
    {
        [SerializeField, Min(0.5f), Tooltip("Radius of the field in world units.")]
        private float radius = 12f;
        [SerializeField, Range(0.05f, 1f), Tooltip("How much of the field is covered: 0.1 is sparse, 0.5 is a dense belt.")]
        private float density = 0.2f;
        [SerializeField, Min(0.1f), Tooltip("Smallest prop width in ships.")]
        private float minSizeInShips = 0.5f;
        [SerializeField, Min(0.1f), Tooltip("Largest prop width in ships.")]
        private float maxSizeInShips = 2f;
        [SerializeField, Tooltip("Prop prefabs to pick from. Each placed prop picks one of these, or another look of it.")]
        private List<LevelProp> props = new();
        [SerializeField, Tooltip("Change for a different layout with the same settings.")]
        private int seed = 1;
        [SerializeField, Min(0f), Tooltip("Gap in ships kept clear around spawners and markers.")]
        private float keepClearShips = 2f;

        public float Radius
        {
            get => radius;
            set => radius = Mathf.Max(0.5f, value);
        }

        public float Density
        {
            get => density;
            set => density = Mathf.Clamp(value, 0.05f, 1f);
        }

        public float MinSizeInShips
        {
            get => minSizeInShips;
            set => minSizeInShips = Mathf.Max(0.1f, value);
        }

        public float MaxSizeInShips
        {
            get => maxSizeInShips;
            set => maxSizeInShips = Mathf.Max(0.1f, value);
        }

        public List<LevelProp> Props => props;

        public int Seed
        {
            get => seed;
            set => seed = value;
        }

        public float KeepClearShips
        {
            get => keepClearShips;
            set => keepClearShips = Mathf.Max(0f, value);
        }

        public Vector2 Centre => transform.position;
    }
}
