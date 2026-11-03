using CQC.Game.DebugMenu;
using CQC.Game.Menu.PlayerJoin.NameSelection;
using Game.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>
    /// Marks the local player ready from the JoinUI Ready action. Un-readying happens through the shared
    /// leave action instead of a dedicated button - see PlayerLeaveMonitor, which un-readies a ready
    /// player rather than removing them. Sits on the JoinUI root next to PlayerJoinUI/PlayerInput, same
    /// as NameSelectionFlow.
    /// </summary>
    public class ReadyUp : MonoBehaviour
    {
        private const string JoinMap = "JoinUI";

        [SerializeField] private PlayerInput input;
        [SerializeField] private PlayerJoinUI playerJoinUI;
        [SerializeField] private NameSelectionFlow nameSelectionFlow;
        [SerializeField] private PlayerReadyManager readyManager;

        private InputAction ready;

        public bool IsReady => HasValidPlayer() && readyManager != null && readyManager.IsReady(playerJoinUI.Player);

        private bool HasValidPlayer() =>
            playerJoinUI != null && playerJoinUI.Player != null && playerJoinUI.Player.InputUser.valid;

        private void OnEnable()
        {
            if (input == null)
                input = GetComponentInParent<PlayerInput>();
            if (playerJoinUI == null)
                playerJoinUI = GetComponentInParent<PlayerJoinUI>();
            if (nameSelectionFlow == null)
                nameSelectionFlow = GetComponentInChildren<NameSelectionFlow>(true);
            if (readyManager == null)
                readyManager = FindAnyObjectByType<PlayerReadyManager>();

            // Looked up here, not in Awake: PlayerInput may swap in its own copy of the actions when it enables.
            ready = input.actions[JoinMap + "/Ready"];
            ready.performed += OnReadyPerformed;

            if (nameSelectionFlow != null)
                nameSelectionFlow.Exited += OnNameSelectionExited;
        }

        private void OnDisable()
        {
            ready.performed -= OnReadyPerformed;

            if (nameSelectionFlow != null)
                nameSelectionFlow.Exited -= OnNameSelectionExited;
        }

        private void OnReadyPerformed(InputAction.CallbackContext context)
        {
            if (readyManager == null || !HasValidPlayer())
                return;

            // Ready locks in the current callsign/ship choice - ignore Ready while the name UI is open.
            if (nameSelectionFlow != null && nameSelectionFlow.IsOpen)
                return;

            var player = playerJoinUI.Player;
            if (readyManager.IsReady(player))
                return;

            #if CQC_DEBUG_PLAYER_READY && EXT_DEBUG_ENABLE
            extDebug.Notifications.DN.Notify(this, $"Player {player.PlayerID} pressed Ready.", DebugNotify.Brief);
            #endif
            readyManager.SetReady(player, true);
        }

        // Defensive: an Exit from the name UI shares its Leave binding with the global leave action
        // PlayerLeaveMonitor listens on, so make sure that shared press can't also remove the player.
        private void OnNameSelectionExited()
        {
            if (readyManager == null || !HasValidPlayer())
                return;

            readyManager.ConsumeLeave(playerJoinUI.Player);
        }
    }
}
