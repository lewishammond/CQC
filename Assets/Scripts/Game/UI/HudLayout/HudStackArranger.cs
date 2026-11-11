using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.UI.HudLayout
{
    /// <summary>
    /// Keeps a split view's corner HUD on the view's outer screen edge, so the inner corners stay clear for the
    /// shared HUD that sits where views meet (minimap, team score, match clock). When the view doesn't span the whole
    /// screen width, the player's status items stack down from the top corner and the mode info items sit in the bottom corner, on the left edge
    /// for views on the left, mirrored to the right edge for views on the right. A full-width view keeps the authored
    /// layout. Goes on the player HUD's SafeArea; mode HUD prefabs spawned into it are picked up automatically.
    /// </summary>
    public sealed class HudStackArranger : MonoBehaviour
    {
        private const float FullWidthTolerance = 0.001f;

        private readonly List<HudStackItem> m_Items = new();
        private Canvas m_Canvas;
        private bool m_ItemsDirty = true;
        private int m_Side; // 0 = authored, -1 = left edge, 1 = right edge

        private static readonly System.Comparison<HudStackItem> s_ByOrder = (a, b) => a.Order.CompareTo(b.Order);

        private void OnEnable()
        {
            m_Canvas = GetComponentInParent<Canvas>();
            m_ItemsDirty = true;
        }

        private void OnDisable()
        {
            SetSide(0);
        }

        private void OnTransformChildrenChanged() => m_ItemsDirty = true;

        private void LateUpdate()
        {
            if (m_ItemsDirty)
                RefreshItems();

            SetSide(SideFor(m_Canvas != null ? m_Canvas.worldCamera : null));
            if (m_Side == 0)
                return;

            var self = (RectTransform)transform;
            Rect area = self.rect;
            var corner = new Vector2(m_Side > 0 ? 1f : 0f, 1f);
            float edgeX = m_Side > 0 ? area.xMax : area.xMin;
            Stack(self, HudStackEdge.Top, edgeX, area.yMax, corner);
            Stack(self, HudStackEdge.Bottom, edgeX, area.yMin + StackHeight(HudStackEdge.Bottom), corner);
        }

        /// <summary>Lays one edge's items top-down in order, the first one's top at <paramref name="top"/>.</summary>
        private void Stack(RectTransform self, HudStackEdge edge, float edgeX, float top, Vector2 pivot)
        {
            float y = top;
            for (int i = 0; i < m_Items.Count; i++)
            {
                HudStackItem item = m_Items[i];
                if (item == null || item.Edge != edge || !item.isActiveAndEnabled)
                    continue;
                RectTransform rect = item.Rect;
                var parent = rect.parent as RectTransform;
                if (parent == null)
                    continue;
                // Items live in their own corner containers; place each in this area's space, then convert.
                Vector2 local = parent.InverseTransformPoint(self.TransformPoint(new Vector3(edgeX, y, 0f)));
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.pivot = pivot;
                rect.anchoredPosition = local - parent.rect.min;
                float height = item.Height;
                if (height > 0f)
                    y -= height + item.GapBelow;
            }
        }

        private float StackHeight(HudStackEdge edge)
        {
            float total = 0f;
            for (int i = 0; i < m_Items.Count; i++)
            {
                HudStackItem item = m_Items[i];
                if (item == null || item.Edge != edge || !item.isActiveAndEnabled)
                    continue;
                float height = item.Height;
                if (height > 0f)
                    total += height + item.GapBelow;
            }
            return total;
        }

        /// <summary>-1 left edge, 1 right edge, 0 when the view is full width (or unknown).</summary>
        public static int SideFor(Camera viewCamera)
        {
            if (viewCamera == null)
                return 0;
            Rect view = viewCamera.rect;
            if (view.xMin <= FullWidthTolerance && view.xMax >= 1f - FullWidthTolerance)
                return 0;
            return view.center.x > 0.5f ? 1 : -1;
        }

        private void RefreshItems()
        {
            m_ItemsDirty = false;
            int side = m_Side;
            SetSide(0);
            GetComponentsInChildren(true, m_Items);
            m_Items.Sort(s_ByOrder);
            for (int i = 0; i < m_Items.Count; i++)
            {
                HudStackItem item = m_Items[i];
                if (item.HasAuthored)
                    continue;
                RectTransform rect = item.Rect;
                item.HasAuthored = true;
                item.AuthoredAnchorMin = rect.anchorMin;
                item.AuthoredAnchorMax = rect.anchorMax;
                item.AuthoredPivot = rect.pivot;
                item.AuthoredPosition = rect.anchoredPosition;
            }
            SetSide(side, force: true);
        }

        private void SetSide(int side, bool force = false)
        {
            if (side == m_Side && !force)
                return;
            m_Side = side;
            for (int i = 0; i < m_Items.Count; i++)
            {
                HudStackItem item = m_Items[i];
                if (item == null)
                    continue;
                if (side == 0 && item.HasAuthored)
                {
                    RectTransform rect = item.Rect;
                    rect.anchorMin = item.AuthoredAnchorMin;
                    rect.anchorMax = item.AuthoredAnchorMax;
                    rect.pivot = item.AuthoredPivot;
                    rect.anchoredPosition = item.AuthoredPosition;
                }
                item.ShowOnEdge(side != 0, side > 0);
                item.Client?.OnArranged(side != 0, side > 0);
            }
        }
    }
}
