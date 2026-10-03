using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>Keeps the EventSystem's selected child in view so gamepad/keyboard navigation scrolls the list.</summary>
    [RequireComponent(typeof(ScrollRect))]
    public class ScrollToSelected : MonoBehaviour
    {
        private ScrollRect m_Scroll;
        private GameObject m_Last;
        private readonly Vector3[] m_Corners = new Vector3[4];

        private void Awake() => m_Scroll = GetComponent<ScrollRect>();

        private void LateUpdate()
        {
            var es = EventSystem.current;
            var selected = es != null ? es.currentSelectedGameObject : null;
            if (selected == m_Last)
                return;
            m_Last = selected;
            if (selected == null || !selected.transform.IsChildOf(m_Scroll.content))
                return;

            var viewport = (RectTransform)m_Scroll.transform;
            var content = m_Scroll.content;
            var item = (RectTransform)selected.transform;

            item.GetWorldCorners(m_Corners);
            float itemTop = viewport.InverseTransformPoint(m_Corners[1]).y;
            float itemBottom = viewport.InverseTransformPoint(m_Corners[0]).y;
            var vr = viewport.rect;

            float shift = 0f;
            if (itemTop > vr.yMax) shift = vr.yMax - itemTop;
            else if (itemBottom < vr.yMin) shift = vr.yMin - itemBottom;
            if (shift == 0f)
                return;

            var pos = content.anchoredPosition;
            pos.y = Mathf.Clamp(pos.y + shift, 0f, Mathf.Max(0f, content.rect.height - vr.height));
            content.anchoredPosition = pos;
        }
    }
}
