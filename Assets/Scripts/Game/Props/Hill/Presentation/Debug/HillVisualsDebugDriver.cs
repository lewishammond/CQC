using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Props.Hill.Presentation.Debugging
{
    /// <summary>
    /// Drives the hill visuals in the HillVisualsDebug scene without any gameplay. Several hills sit side by side; one is
    /// the current hill. Keys: 1 pick the next hill (pending, then live after the delay), 2 blue takes it, 3 red takes it
    /// (a steal if blue held it), 4 contested, 5 empty (neutral), 6 move now, 7 toggle Fixed (no life arc), A auto demo,
    /// R reset. While held, its life drains and the hill moves on its own when it runs out (Random).
    /// </summary>
    public sealed class HillVisualsDebugDriver : MonoBehaviour
    {
        [SerializeField] private HillZoneView[] hills = System.Array.Empty<HillZoneView>();
        [SerializeField] private Superficial35Swatch blue = Superficial35Swatch.Blue;
        [SerializeField] private Superficial35Swatch red = Superficial35Swatch.Red;
        [SerializeField] private float hillRadius = 8f;
        [SerializeField] private float activationSeconds = 3f;
        [SerializeField, Tooltip("Held seconds before a Random hill moves.")] private float lifeSeconds = 8f;
        [SerializeField, Tooltip("Seconds between the auto demo's steps.")] private float autoStepSeconds = 2.5f;

        private int m_Current = -1;
        private float m_ActivationLeft;
        private float m_LifeLeft;
        private bool m_Fixed;
        private bool m_Auto;
        private float m_AutoClock;
        private int m_AutoStep;

        private HillZoneView Current => m_Current >= 0 && m_Current < hills.Length ? hills[m_Current] : null;

        private void Start() => ResetAll();

        private void ResetAll() {
            foreach (var hill in hills) {
                if (hill == null)
                    continue;
                hill.SetRadius(hillRadius);
                hill.SetState(HillVisualState.Hidden);
                hill.SetLifeProgress(-1f);
            }
            m_Current = -1;
            m_AutoStep = 0;
            m_AutoClock = 0f;
            PickNext();
        }

        private void Update() {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null) {
                if (keyboard.digit1Key.wasPressedThisFrame) PickNext();
                if (keyboard.digit2Key.wasPressedThisFrame) Take(blue);
                if (keyboard.digit3Key.wasPressedThisFrame) Take(red);
                if (keyboard.digit4Key.wasPressedThisFrame) SetLiveState(HillVisualState.Contested);
                if (keyboard.digit5Key.wasPressedThisFrame) Empty();
                if (keyboard.digit6Key.wasPressedThisFrame) MoveNow();
                if (keyboard.digit7Key.wasPressedThisFrame) ToggleFixed();
                if (keyboard.aKey.wasPressedThisFrame) m_Auto = !m_Auto;
                if (keyboard.rKey.wasPressedThisFrame) ResetAll();
            }

            UpdateActivation();
            UpdateLife();
            UpdateAuto();
        }

        private void PickNext() {
            if (hills.Length == 0)
                return;
            if (Current != null)
                Current.PlayMoved();
            int next = hills.Length == 1 ? 0 : (m_Current + 1 + Random.Range(0, hills.Length - 1)) % hills.Length;
            if (m_Current < 0)
                next = 0;
            m_Current = next;
            m_ActivationLeft = activationSeconds;
            m_LifeLeft = lifeSeconds;
            Current.SetActivationProgress(0f);
            Current.SetLifeProgress(m_Fixed ? -1f : 1f);
            Current.SetState(HillVisualState.Pending);
        }

        private void Take(Superficial35Swatch holder) {
            if (Current == null || Current.State is HillVisualState.Hidden or HillVisualState.Pending)
                return;
            Current.SetHolderColour(holder);
            Current.SetState(HillVisualState.Held);
            Current.PlayCaptured(holder);
        }

        private void Empty() {
            SetLiveState(HillVisualState.Neutral);
        }

        private void SetLiveState(HillVisualState visualState) {
            if (Current == null || Current.State is HillVisualState.Hidden or HillVisualState.Pending)
                return;
            Current.SetState(visualState);
        }

        private void MoveNow() => PickNext();

        private void ToggleFixed() {
            m_Fixed = !m_Fixed;
            if (Current != null)
                Current.SetLifeProgress(m_Fixed ? -1f : m_LifeLeft / Mathf.Max(0.01f, lifeSeconds));
        }

        private void UpdateActivation() {
            if (Current == null || Current.State != HillVisualState.Pending)
                return;
            m_ActivationLeft -= Time.deltaTime;
            Current.SetActivationProgress(1f - m_ActivationLeft / Mathf.Max(0.01f, activationSeconds));
            if (m_ActivationLeft <= 0f)
                Current.SetState(HillVisualState.Neutral);
        }

        private void UpdateLife() {
            if (m_Fixed || Current == null || Current.State != HillVisualState.Held)
                return;
            m_LifeLeft -= Time.deltaTime;
            Current.SetLifeProgress(m_LifeLeft / Mathf.Max(0.01f, lifeSeconds));
            if (m_LifeLeft <= 0f)
                PickNext();
        }

        // Pending → live → blue takes → contested → red steals → empty → blue takes until it moves.
        private void UpdateAuto() {
            if (!m_Auto || Current == null || Current.State == HillVisualState.Pending)
                return;
            m_AutoClock += Time.deltaTime;
            if (m_AutoClock < autoStepSeconds)
                return;
            m_AutoClock = 0f;
            switch (m_AutoStep++ % 5) {
                case 0: Take(blue); break;
                case 1: SetLiveState(HillVisualState.Contested); break;
                case 2: Take(red); break;
                case 3: Empty(); break;
                case 4: Take(blue); break;
            }
        }
    }
}
