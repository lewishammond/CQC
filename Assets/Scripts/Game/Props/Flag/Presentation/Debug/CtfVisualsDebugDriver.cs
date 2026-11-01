using System;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Props.CTF.Presentation.Debugging
{
    /// <summary>
    /// Drives the CTF visuals in the CtfVisualsDebug scene without any gameplay. Two bases face each other; a dummy ship
    /// grabs one flag, tows it across and captures it at the other base, then the captured flag counts down and respawns.
    /// Keys: 1 blue captures red, 2 red captures blue, 3 match start (both count down), 4 toggle blue's flag away,
    /// 5 drop the towed flag, 6 capture now (blue scores, no flight), R reset.
    /// </summary>
    public sealed class CtfVisualsDebugDriver : MonoBehaviour
    {
        [Serializable]
        private struct Side
        {
            public FlagBaseView baseView;
            public FlagView flag;
            public Superficial35Swatch colour;
        }

        [SerializeField] private Side blue;
        [SerializeField] private Side red;
        [SerializeField] private Transform dummyShip;
        [SerializeField] private float baseRadius = 6f;
        [SerializeField] private float shipSpeed = 14f;
        [SerializeField] private float towDistance = 2.2f;
        [SerializeField] private float respawnSeconds = 4f;
        [SerializeField] private float matchStartSeconds = 3f;

        // One run: the scorer's ship flies to the enemy flag, tows it home and captures it.
        private enum Run { None, ToFlag, Towing, Capturing }

        private Run m_Run;
        private bool m_RedScores;
        private float m_CountdownLeft;
        private float m_CountdownTotal;
        private Side m_CountingSide;
        private bool m_BothCounting;

        private void Start() {
            Configure(blue);
            Configure(red);
            if (dummyShip != null)
                dummyShip.position = Vector3.zero;
        }

        private void Configure(Side side) {
            side.baseView.SetTeamColour(side.colour);
            side.baseView.SetRadius(baseRadius);
            side.flag.SetTeamColour(side.colour);
            side.flag.transform.position = side.baseView.transform.position;
            side.flag.SetState(FlagVisualState.Docked, instant: true);
            side.baseView.SetFlagAway(false);
            side.baseView.SetCountdown(-1f);
        }

        private void Update() {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null) {
                if (keyboard.digit1Key.wasPressedThisFrame) StartRun(redScores: false);
                if (keyboard.digit2Key.wasPressedThisFrame) StartRun(redScores: true);
                if (keyboard.digit3Key.wasPressedThisFrame) MatchStart();
                if (keyboard.digit4Key.wasPressedThisFrame) blue.baseView.SetFlagAway(!blue.baseView.FlagAway);
                if (keyboard.digit5Key.wasPressedThisFrame) DropTowed();
                if (keyboard.digit6Key.wasPressedThisFrame) CaptureNow(redScores: false);
                if (keyboard.rKey.wasPressedThisFrame) ResetAll();
            }

            UpdateRun();
            UpdateCountdown();
        }

        private Side Scorer => m_RedScores ? red : blue;
        private Side Victim => m_RedScores ? blue : red;

        private void StartRun(bool redScores) {
            if (m_Run != Run.None || m_CountdownLeft > 0f)
                return;
            m_RedScores = redScores;
            m_Run = Run.ToFlag;
        }

        private void UpdateRun() {
            if (m_Run == Run.None || dummyShip == null)
                return;

            switch (m_Run) {
                case Run.ToFlag: {
                    Vector2 target = Victim.baseView.transform.position;
                    if (MoveShipTowards(target)) {
                        Victim.flag.SetState(FlagVisualState.Carried);
                        Victim.baseView.SetFlagAway(true);
                        m_Run = Run.Towing;
                    }
                    break;
                }
                case Run.Towing: {
                    Vector2 target = Scorer.baseView.transform.position;
                    bool arrived = MoveShipTowards(target);
                    Vector2 behind = (Vector2)dummyShip.position - (Vector2)dummyShip.right * towDistance;
                    Victim.flag.transform.position = behind;
                    if (arrived || Vector2.Distance(dummyShip.position, target) < baseRadius * 0.7f) {
                        m_Run = Run.Capturing;
                        Victim.flag.CaptureFinished += OnCaptureFinished;
                        Victim.flag.PlayCapture(target, Scorer.colour);
                        Scorer.baseView.PlayScored(Scorer.colour);
                    }
                    break;
                }
            }
        }

        private void OnCaptureFinished() {
            Victim.flag.CaptureFinished -= OnCaptureFinished;
            Victim.flag.transform.position = Victim.baseView.transform.position;
            m_Run = Run.None;
            BeginCountdown(Victim, respawnSeconds, both: false);
        }

        // Skips the flight: puts the enemy flag just outside the scorer's base and captures it at once.
        private void CaptureNow(bool redScores) {
            if (m_Run != Run.None || m_CountdownLeft > 0f)
                return;
            m_RedScores = redScores;
            Vector2 target = Scorer.baseView.transform.position;
            Vector2 victimBase = Victim.baseView.transform.position;
            Victim.flag.transform.position = target + (victimBase - target).normalized * baseRadius * 0.8f;
            Victim.flag.SetState(FlagVisualState.Carried, instant: true);
            Victim.baseView.SetFlagAway(true);
            m_Run = Run.Capturing;
            Victim.flag.CaptureFinished += OnCaptureFinished;
            Victim.flag.PlayCapture(target, Scorer.colour);
            Scorer.baseView.PlayScored(Scorer.colour);
        }

        private void DropTowed() {
            if (m_Run != Run.Towing)
                return;
            m_Run = Run.None;
            Victim.flag.SetState(FlagVisualState.Dropped);
        }

        private void MatchStart() {
            ResetAll();
            blue.flag.SetState(FlagVisualState.Respawning, instant: true);
            red.flag.SetState(FlagVisualState.Respawning, instant: true);
            BeginCountdown(blue, matchStartSeconds, both: true);
        }

        private void BeginCountdown(Side side, float seconds, bool both) {
            m_CountingSide = side;
            m_BothCounting = both;
            m_CountdownTotal = seconds;
            m_CountdownLeft = seconds;
            side.baseView.SetFlagAway(true);
            if (both)
                red.baseView.SetFlagAway(true);
        }

        private void UpdateCountdown() {
            if (m_CountdownLeft <= 0f)
                return;

            m_CountdownLeft -= Time.deltaTime;
            float progress = 1f - Mathf.Max(0f, m_CountdownLeft) / m_CountdownTotal;
            if (m_CountdownLeft > 0f) {
                m_CountingSide.baseView.SetCountdown(progress);
                if (m_BothCounting)
                    red.baseView.SetCountdown(progress);
                return;
            }

            Spawn(m_CountingSide);
            if (m_BothCounting)
                Spawn(red);
        }

        private static void Spawn(Side side) {
            side.baseView.SetCountdown(-1f);
            side.baseView.SetFlagAway(false);
            side.flag.PlayRespawn();
        }

        private void ResetAll() {
            if (m_Run == Run.Capturing)
                Victim.flag.CaptureFinished -= OnCaptureFinished;
            m_Run = Run.None;
            m_CountdownLeft = 0f;
            Configure(blue);
            Configure(red);
            if (dummyShip != null)
                dummyShip.position = Vector3.zero;
        }

        // Flies the dummy ship straight at the target; true once it is there.
        private bool MoveShipTowards(Vector2 target) {
            Vector2 at = dummyShip.position;
            Vector2 to = target - at;
            float step = shipSpeed * Time.deltaTime;
            if (to.sqrMagnitude > 1e-6f)
                dummyShip.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg);
            if (to.magnitude <= step) {
                dummyShip.position = target;
                return true;
            }
            dummyShip.position = at + to.normalized * step;
            return false;
        }
    }
}
