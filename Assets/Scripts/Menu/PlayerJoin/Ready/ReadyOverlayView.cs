using System.Collections.Generic;
using Game.Player;
using TMPro;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>
    /// Shows the ReadyOverlay of every layout (1/2/4 player) while this view's player is ready, with the
    /// player's pilot name. All layouts are driven together so the state survives layout swaps. Sits on the
    /// JoinUI root next to PlayerJoinUI, same as ReadyUp.
    /// </summary>
    public class ReadyOverlayView : MonoBehaviour
    {
        [SerializeField] private PlayerJoinUI playerJoinUI;
        [SerializeField] private PlayerReadyManager readyManager;

        private const string OverlayName = "ReadyOverlay";
        private const string NameTextName = "Name";
        private const string NamePrefix = "callsign ";

        private readonly List<GameObject> overlays = new();
        private readonly List<TMP_Text> nameTexts = new();

        private void OnEnable()
        {
            if (playerJoinUI == null)
                playerJoinUI = GetComponentInParent<PlayerJoinUI>();
            if (readyManager == null)
                readyManager = FindAnyObjectByType<PlayerReadyManager>();
            CollectOverlays();

            if (readyManager != null)
                readyManager.ReadyChanged += OnReadyChanged;
            if (playerJoinUI != null)
                playerJoinUI.PlayerChanged += Refresh;

            Refresh();
        }

        private void OnDisable()
        {
            if (readyManager != null)
                readyManager.ReadyChanged -= OnReadyChanged;
            if (playerJoinUI != null)
                playerJoinUI.PlayerChanged -= Refresh;
        }

        // The overlay lives in every layout prefab, so it is found by name rather than serialized
        // (a root-level reference into a nested prefab instance would be fragile).
        private void CollectOverlays()
        {
            if (overlays.Count > 0)
                return;

            foreach (var child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name != OverlayName)
                    continue;

                overlays.Add(child.gameObject);
                var label = child.Find(NameTextName);
                if (label != null && label.TryGetComponent(out TMP_Text text))
                    nameTexts.Add(text);
            }
        }

        private void OnReadyChanged(IPlayer player, bool ready)
        {
            if (ReferenceEquals(player, playerJoinUI.Player))
                Refresh();
        }

        // Also runs on PlayerChanged: views are pooled, so a reused view must pick up its new player's state.
        private void Refresh()
        {
            var player = playerJoinUI != null ? playerJoinUI.Player : null;
            var ready = player != null && readyManager != null && readyManager.IsReady(player);

            if (ready)
            {
                foreach (var text in nameTexts)
                {
                    if (text != null)
                        text.text = NamePrefix + player.PilotName;
                }
            }

            foreach (var overlay in overlays)
            {
                if (overlay != null)
                    overlay.SetActive(ready);
            }
        }
    }
}
