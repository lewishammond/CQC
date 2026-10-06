using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.BotSetup
{
    /// <summary>
    /// Keeps a row's value text tinted like its label. The row button fades only its own label (CanvasRenderer
    /// CrossFadeColor), so the value copies that tint each frame.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class BotSetupValueTint : MonoBehaviour
    {
        private Graphic m_Source;
        private Graphic m_Target;

        public void Init(Graphic source)
        {
            m_Source = source;
            m_Target = GetComponent<Graphic>();
            m_Target.color = Color.white;
        }

        private void LateUpdate()
        {
            if (m_Source != null)
                m_Target.canvasRenderer.SetColor(m_Source.canvasRenderer.GetColor());
        }
    }
}
