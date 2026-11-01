using System;
using Unity.Scripting.LifecycleManagement;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>
    /// Mouse stepping for a "◀ value ▶" label: a click left of the text's centre steps -1, right of it +1. Sits on the
    /// value text, so the click doesn't reach the row (which would submit); the press still selects the row.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    [AutoStaticsCleanup]
    public sealed partial class ValueClickStepper : MonoBehaviour, IPointerClickHandler
    {
        /// <summary>Raised with -1 (left half) or +1 (right half).</summary>
        public event Action<int> Stepped;

        /// <summary>Any stepper stepped (for feedback listeners that cannot subscribe to runtime-created steppers).</summary>
        public static event Action<int> AnyStepped;

        private TMP_Text m_Text;

        private void Awake()
        {
            m_Text = GetComponent<TMP_Text>();
            m_Text.raycastTarget = true;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Text.rectTransform, eventData.position,
                    eventData.pressEventCamera, out Vector2 local))
            {
                return;
            }

            int direction = local.x < m_Text.textBounds.center.x ? -1 : 1;
            Stepped?.Invoke(direction);
            AnyStepped?.Invoke(direction);
        }
    }
}
