using UnityEngine;

namespace CQC.Game.Menu.MapSelect
{
    public static class StripLayout
    {
        /// <summary>
        /// X position for a left-anchored strip's content that centres item <paramref name="index"/> in the viewport,
        /// clamped so neither end of the content pulls away from the viewport edge. Content that fits returns 0.
        /// </summary>
        public static float CenteredOffset(int index, int count, float itemWidth, float spacing,
            float paddingLeft, float paddingRight, float viewportWidth)
        {
            if (count <= 0)
                return 0f;
            float contentWidth = paddingLeft + paddingRight + count * itemWidth + (count - 1) * spacing;
            if (contentWidth <= viewportWidth)
                return 0f;
            index = Mathf.Clamp(index, 0, count - 1);
            float centre = paddingLeft + index * (itemWidth + spacing) + itemWidth * 0.5f;
            return Mathf.Clamp(viewportWidth * 0.5f - centre, viewportWidth - contentWidth, 0f);
        }
    }
}
