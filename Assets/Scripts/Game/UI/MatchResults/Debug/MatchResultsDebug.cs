using System;
using System.Collections.Generic;
using System.Threading;
using CQC.Game.MatchResults;
using CQC.Game.Splitscreen;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.MatchResults.Debug
{
    /// <summary>
    /// Plays the results screen from the first <see cref="IMatchResultsSource"/> that has data: the live scoreboard
    /// when this scene is loaded into a running match (CQC ▸ Debug ▸ Show Match Results), otherwise mock data. Works on
    /// its own too: open the scene and press Play.
    /// Keys: R replay · N next match · M next mode · 1–4 players · D draw · P playlist on/off · L live/mock.
    /// </summary>
    public sealed class MatchResultsDebug : MonoBehaviour
    {
        [SerializeField] private MatchResultsScreen screen;
        [SerializeField, Tooltip("Components implementing IMatchResultsSource, tried in order. Swap in a real one here.")]
        private MonoBehaviour[] sources = Array.Empty<MonoBehaviour>();
        [SerializeField, Tooltip("Only for running this scene on its own; turned off when the game already has a camera.")]
        private Camera backdropCamera;
        [SerializeField] private bool playOnStart = true;
        [SerializeField, Tooltip("Replay automatically this many seconds after the screen closes. 0 to wait for R.")]
        [Min(0f)] private float autoReplayDelay = 1.5f;

        private readonly List<GameObject> m_HudRoots = new();
        private CancellationTokenSource m_PlayCancellation;
        private bool m_SkipLive;

        private void Awake()
        {
            if (backdropCamera != null)
            {
                foreach (var camera in Camera.allCameras)
                {
                    if (camera != backdropCamera)
                    {
                        backdropCamera.gameObject.SetActive(false);
                        break;
                    }
                }
            }
        }

        private void Start()
        {
            if (playOnStart)
                Replay();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            var mock = Find<MockMatchResultsSource>();
            if (keyboard.rKey.wasPressedThisFrame)
                Replay();
            else if (keyboard.lKey.wasPressedThisFrame)
            {
                m_SkipLive = !m_SkipLive;
                Replay();
            }
            else if (mock != null)
            {
                bool changed = true;
                if (keyboard.nKey.wasPressedThisFrame)
                    mock.NextMatch();
                else if (keyboard.mKey.wasPressedThisFrame)
                    mock.NextMode();
                else if (keyboard.dKey.wasPressedThisFrame)
                    mock.ToggleDraw();
                else if (keyboard.pKey.wasPressedThisFrame)
                    mock.TogglePlaylist();
                else if (keyboard.digit1Key.wasPressedThisFrame)
                    mock.SetPlayerCount(1);
                else if (keyboard.digit2Key.wasPressedThisFrame)
                    mock.SetPlayerCount(2);
                else if (keyboard.digit3Key.wasPressedThisFrame)
                    mock.SetPlayerCount(3);
                else if (keyboard.digit4Key.wasPressedThisFrame)
                    mock.SetPlayerCount(4);
                else
                    changed = false;
                if (changed)
                    Replay();
            }
        }

        [ContextMenu("Replay Results")]
        public void Replay()
        {
            m_PlayCancellation?.Cancel();
            m_PlayCancellation?.Dispose();
            m_PlayCancellation = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            _ = PlayAsync(m_PlayCancellation.Token);
        }

        private async Awaitable PlayAsync(CancellationToken cancellationToken)
        {
            try
            {
                // Let a cancelled run tear down before the next one builds its overlay.
                do
                    await Awaitable.NextFrameAsync(cancellationToken);
                while (screen.IsPlaying);

                if (!TryGetReport(out var report, out var source))
                {
                    UnityEngine.Debug.LogWarning($"{name}: no results source has data.", this);
                    return;
                }
                UnityEngine.Debug.Log($"[MatchResultsDebug] {source.GetType().Name}: {report.ModeName} " +
                                      $"({report.Result.Format}, {report.Result.Entries.Count} entries" +
                                      $"{(report.Result.IsTeamResult ? ", teams" : string.Empty)}" +
                                      $"{(report.Standings != null ? $", playlist {report.Standings.MatchesPlayed}/{report.Standings.MatchCount}" : string.Empty)})",
                    this);

                CollectHudRoots();
                await screen.PlayAsync(report, m_HudRoots, cancellationToken);

                if (autoReplayDelay > 0f)
                {
                    await Awaitable.WaitForSecondsAsync(autoReplayDelay, cancellationToken);
                    Replay();
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private bool TryGetReport(out MatchResultsReport report, out IMatchResultsSource used)
        {
            foreach (var behaviour in sources)
            {
                if (behaviour is not IMatchResultsSource source || !behaviour.isActiveAndEnabled)
                    continue;
                if (m_SkipLive && source is LiveScoreboardResultsSource)
                    continue;
                if (source.TryGetReport(out report))
                {
                    used = source;
                    return true;
                }
            }
            report = null;
            used = null;
            return false;
        }

        // In a running match, the players' HUDs hide while the results show.
        private void CollectHudRoots()
        {
            m_HudRoots.Clear();
            foreach (var hud in FindObjectsByType<SplitscreenPlayerUI>(FindObjectsInactive.Exclude))
                m_HudRoots.Add(hud.gameObject);
        }

        private T Find<T>() where T : class
        {
            foreach (var behaviour in sources)
            {
                if (behaviour is T found)
                    return found;
            }
            return null;
        }

        private void OnDestroy()
        {
            m_PlayCancellation?.Cancel();
            m_PlayCancellation?.Dispose();
        }
    }
}
