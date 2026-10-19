using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// A place bots can choose to go: a flag, a capture zone, a pickup, a patrol spot. Point actions score every
    /// point (or every point of their kind). Game modes add these; the AI needs nothing else to use them.
    /// </summary>
    public sealed class PointOfInterest : MonoBehaviour
    {
        [Tooltip("What sort of point this is, e.g. \"Patrol\", \"Flag\", \"Hill\". Point actions can filter by it.")]
        [SerializeField] private string kind = "Patrol";
        [Tooltip("0 = belongs to nobody. Game modes can use it for team objectives.")]
        [SerializeField] private int team;
        [Tooltip("How valuable the point is (0..1), readable by the Point Value input.")]
        [SerializeField, Range(0f, 1f)] private float value = 1f;
        [Tooltip("How close counts as being there.")]
        [SerializeField, Min(0.1f)] private float radius = 2f;

        public string Kind { get => kind; set => kind = value; }
        public int Team { get => team; set => team = value; }
        public float Value { get => value; set => this.value = value; }
        public float Radius => radius;
        public Vector2 Position => transform.position;

        private void OnEnable()
        {
            if (BotWorld.Current != null)
                BotWorld.Current.AddPoint(this);
        }

        private void OnDisable()
        {
            if (BotWorld.Current != null)
                BotWorld.Current.RemovePoint(this);
        }

        public bool Matches(string filter) => string.IsNullOrEmpty(filter) || string.Equals(kind, filter, System.StringComparison.OrdinalIgnoreCase);
    }
}
