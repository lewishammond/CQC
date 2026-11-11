using TMPro;
using UnityEngine;

namespace CQC.Game.UI.HudLayout
{
    /// <summary>
    /// Lets a <see cref="HudStackItem"/> report its own height and react to being placed, for HUD built in code whose
    /// RectTransform doesn't size to its content (e.g. the power-up row).
    /// </summary>
    public interface IHudStackClient
    {
        /// <summary>Height taken in the stack right now; 0 when there is nothing to show.</summary>
        float StackHeight { get; }

        /// <summary>
        /// Called whenever the arranger takes over (<paramref name="arranged"/>) or hands back the authored layout.
        /// <paramref name="mirrored"/> is true on the right edge: content should grow leftwards.
        /// </summary>
        void OnArranged(bool arranged, bool mirrored);
    }

    /// <summary>
    /// One block of a split view's top-corner HUD (pip rail, power-ups, kills, place...). In a split view the
    /// <see cref="HudStackArranger"/> stacks every item down the view's outer screen edge, in <see cref="Order"/>.
    /// </summary>
    public enum HudStackEdge { Top, Bottom }

    [RequireComponent(typeof(RectTransform))]
    public sealed class HudStackItem : MonoBehaviour
    {
        [Tooltip("Top: the player's own status (pip rail, power-ups). Bottom: mode info (kills, place, hold time).")]
        [SerializeField] private HudStackEdge edge;
        [Tooltip("Lower comes first, reading top to bottom within its edge. Pip rail 0, power-ups 10, place 20, kills 30.")]
        [SerializeField] private int order;
        [Tooltip("Gap below this item when it is stacked (reference px).")]
        [SerializeField] private float gapBelow = 8f;
        [Tooltip("Which edge this block was designed for. When it is stacked on the other edge its children and text " +
            "alignment are mirrored (leave off for blocks whose layout is driven by a layout group or by code).")]
        [SerializeField] private bool designedForRightEdge;
        [SerializeField] private bool mirrorContent;

        private bool m_ContentMirrored;

        private IHudStackClient m_Client;
        private bool m_ClientLooked;

        public HudStackEdge Edge => edge;
        public int Order => order;
        public float GapBelow => gapBelow;
        public RectTransform Rect => (RectTransform)transform;

        internal bool HasAuthored;
        internal Vector2 AuthoredAnchorMin, AuthoredAnchorMax, AuthoredPivot, AuthoredPosition;

        internal IHudStackClient Client
        {
            get
            {
                if (!m_ClientLooked)
                {
                    m_ClientLooked = true;
                    TryGetComponent(out m_Client);
                }
                return m_Client;
            }
        }

        /// <summary>Places the content for the edge it is stacked on (<paramref name="rightEdge"/>), or as authored.</summary>
        internal void ShowOnEdge(bool arranged, bool rightEdge)
        {
            bool mirror = mirrorContent && arranged && rightEdge != designedForRightEdge;
            if (mirror == m_ContentMirrored)
                return;
            m_ContentMirrored = mirror;
            foreach (Transform child in transform)
            {
                if (child is RectTransform rect)
                {
                    Vector2 min = rect.anchorMin, max = rect.anchorMax;
                    rect.anchorMin = new Vector2(1f - max.x, min.y);
                    rect.anchorMax = new Vector2(1f - min.x, max.y);
                    rect.pivot = new Vector2(1f - rect.pivot.x, rect.pivot.y);
                    rect.anchoredPosition = new Vector2(-rect.anchoredPosition.x, rect.anchoredPosition.y);
                }
                if (child.TryGetComponent(out TMP_Text text))
                {
                    text.horizontalAlignment = text.horizontalAlignment switch
                    {
                        HorizontalAlignmentOptions.Left => HorizontalAlignmentOptions.Right,
                        HorizontalAlignmentOptions.Right => HorizontalAlignmentOptions.Left,
                        _ => text.horizontalAlignment,
                    };
                }
            }
        }

        public float Height => Client != null ? Client.StackHeight : Mathf.Abs(Rect.rect.height);
    }
}
