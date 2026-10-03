using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>
    /// Runs a countdown once every joined player is ready, showing the EveryoneIsReadyCanvas while it runs.
    /// The countdown is cancelled if anyone stops being ready (e.g. a player leaves or a new one joins).
    /// Hook the UnityEvents up in the Inspector, or subscribe to the C# events from code.
    /// </summary>
    public sealed class EveryoneIsReadyCountdown : MonoBehaviour
    {
        [SerializeField] private PlayerReadyManager readyManager;
        [SerializeField] private TMP_Text countdownText;
        [SerializeField, Min(1)] private int countdownSeconds = 3;
        [Tooltip("Enabled only while the countdown runs. Defaults to the Canvas on this object.")]
        [SerializeField] private Canvas canvas;

        [Header("Events")]
        public UnityEvent onCountdownStarted;
        public UnityEvent onCountdownFinished;
        public UnityEvent onCountdownCancelled;

        public event System.Action CountdownStarted;
        public event System.Action CountdownFinished;
        public event System.Action CountdownCancelled;

        private Coroutine countdown;

        public bool IsCounting => countdown != null;

        private void Awake()
        {
            if (canvas == null)
                canvas = GetComponent<Canvas>();
            SetVisible(false);
        }

        private void OnEnable()
        {
            if (readyManager == null)
                readyManager = FindAnyObjectByType<PlayerReadyManager>();
            if (readyManager != null)
                readyManager.OnEveryoneReady.AddListener(StartCountdown);
        }

        private void OnDisable()
        {
            if (readyManager != null)
                readyManager.OnEveryoneReady.RemoveListener(StartCountdown);
            if (countdown != null)
                CancelCountdown();
        }

        public void StartCountdown()
        {
            if (countdown != null)
                return;

            countdown = StartCoroutine(RunCountdown());
        }

        public void CancelCountdown()
        {
            if (countdown == null)
                return;

            StopCoroutine(countdown);
            countdown = null;
            SetVisible(false);
            onCountdownCancelled?.Invoke();
            CountdownCancelled?.Invoke();
        }

        private IEnumerator RunCountdown()
        {
            SetVisible(true);
            onCountdownStarted?.Invoke();
            CountdownStarted?.Invoke();

            for (var remaining = countdownSeconds; remaining > 0; remaining--)
            {
                if (countdownText != null)
                    countdownText.text = remaining.ToString();

                var end = Time.unscaledTime + 1f;
                while (Time.unscaledTime < end)
                {
                    if (!readyManager.AllReady)
                    {
                        CancelCountdown();
                        yield break;
                    }

                    yield return null;
                }
            }

            countdown = null;
            SetVisible(false);
            onCountdownFinished?.Invoke();
            CountdownFinished?.Invoke();
            readyManager.NotifyReadyToLoad();
        }

        private void SetVisible(bool visible)
        {
            // A root canvas drives its own RectTransform (the scaler resets its scale), so toggle the Canvas.
            if (canvas != null)
                canvas.enabled = visible;
        }
    }
}
