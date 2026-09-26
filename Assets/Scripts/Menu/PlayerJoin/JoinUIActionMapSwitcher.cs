using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>
    /// Drives the JoinUI's PlayerInput: uses the NameUI action map while the name selection UI is open
    /// (active in the hierarchy) and the JoinUI action map otherwise.
    /// </summary>
    [RequireComponent(typeof(PlayerInput))]
    public class JoinUIActionMapSwitcher : MonoBehaviour
    {
        private const string JoinMap = "JoinUI";
        private const string NameMap = "NameUI";

        [SerializeField] private GameObject nameSelectionUi;

        private PlayerInput playerInput;
        private bool nameSelectionOpen;

        private void Awake()
        {
            playerInput = GetComponent<PlayerInput>();
        }

        private void OnEnable()
        {
            nameSelectionOpen = IsNameSelectionOpen();
            Apply();
        }

        private void Update()
        {
            var open = IsNameSelectionOpen();
            if (open == nameSelectionOpen)
                return;

            nameSelectionOpen = open;
            Apply();
        }

        private bool IsNameSelectionOpen()
        {
            return nameSelectionUi != null && nameSelectionUi.activeInHierarchy;
        }

        private void Apply()
        {
            if (playerInput == null || playerInput.actions == null)
                return;

            playerInput.SwitchCurrentActionMap(nameSelectionOpen ? NameMap : JoinMap);
        }
    }
}
