using System;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.PowerUps.Presentation.Debugging
{
    /// <summary>
    /// Drives buoy views in the PowerUpVisualsDebug scene without any gameplay: a dummy ship sweeps back and forth and
    /// "collects" each ready buoy it passes, which then recharges and respawns. Keys: 1 collect all, 2 respawn all,
    /// 3 snap all ready, Space pause the sweep.
    /// </summary>
    public sealed class PowerUpVisualsDebugDriver : MonoBehaviour
    {
        [Serializable]
        private struct Buoy
        {
            public PowerUpBuoyView view;
            public Sprite icon;
            public Superficial35Swatch colour;
        }

        [SerializeField] private Buoy[] buoys = Array.Empty<Buoy>();
        [SerializeField] private Transform dummyShip;
        [SerializeField] private float sweepHalfWidth = 14f;
        [SerializeField] private float sweepSpeed = 6f;
        [SerializeField] private float collectRadius = 1.2f;
        [SerializeField] private float respawnSeconds = 4f;
        [SerializeField] private bool sweep = true;

        private float[] m_RechargeLeft;
        private float m_SweepT;

        private void Start()
        {
            m_RechargeLeft = new float[buoys.Length];
            for (int i = 0; i < buoys.Length; i++)
            {
                buoys[i].view.Configure(buoys[i].icon, Superficial35PaletteUtility.Get(buoys[i].colour));
                buoys[i].view.ShowReady(true);
            }
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame)
                    for (int i = 0; i < buoys.Length; i++) Collect(i);
                if (keyboard.digit2Key.wasPressedThisFrame)
                    for (int i = 0; i < buoys.Length; i++) Respawn(i, false);
                if (keyboard.digit3Key.wasPressedThisFrame)
                    for (int i = 0; i < buoys.Length; i++) Respawn(i, true);
                if (keyboard.spaceKey.wasPressedThisFrame)
                    sweep = !sweep;
            }

            if (sweep && dummyShip != null)
            {
                m_SweepT += Time.deltaTime * sweepSpeed / (sweepHalfWidth * 2f);
                float x = Mathf.PingPong(m_SweepT * 2f, 2f) - 1f;
                Vector3 previous = dummyShip.position;
                dummyShip.position = new Vector3(x * sweepHalfWidth, previous.y, previous.z);
                Vector2 heading = (Vector2)(dummyShip.position - previous);
                if (heading.sqrMagnitude > 1e-6f)
                    dummyShip.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg);

                for (int i = 0; i < buoys.Length; i++)
                {
                    if (m_RechargeLeft[i] <= 0f && Vector2.Distance(dummyShip.position, buoys[i].view.transform.position) < collectRadius)
                        Collect(i);
                }
            }

            for (int i = 0; i < buoys.Length; i++)
            {
                if (m_RechargeLeft[i] <= 0f)
                    continue;
                m_RechargeLeft[i] -= Time.deltaTime;
                buoys[i].view.SetRecharge01(1f - m_RechargeLeft[i] / respawnSeconds);
                if (m_RechargeLeft[i] <= 0f)
                    Respawn(i, false);
            }
        }

        private void Collect(int i)
        {
            if (m_RechargeLeft[i] > 0f)
                return;
            m_RechargeLeft[i] = respawnSeconds;
            Vector2 at = dummyShip != null ? (Vector2)dummyShip.position : (Vector2)buoys[i].view.transform.position;
            buoys[i].view.PlayCollected(at);
        }

        private void Respawn(int i, bool instant)
        {
            m_RechargeLeft[i] = 0f;
            buoys[i].view.ShowReady(instant);
        }
    }
}
