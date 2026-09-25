using System.Collections.Generic;
using CQC.Game.Splitscreen;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerJoinUIPlacer : MonoBehaviour
    {
        [SerializeField] private SplitscreenController splitscreen;
        [SerializeField] private GameObject defaultState;
        [SerializeField] private Dictionary<int, GameObject> stateOverrides;
        
        private void OnEnable()
        {
            splitscreen.PlayerCountChanged += OnPlayerCountChanged;
            OnPlayerCountChanged(splitscreen.PlayerCount);
        }

        private void OnDisable()
        {
            splitscreen.PlayerCountChanged -= OnPlayerCountChanged;
        }

        private void OnPlayerCountChanged(int count)
        {
            SetAllOff();

            if (count == 0 || count >= PlayerCount.Max || count is 3 or 5 or 7)
            {
                return;
            }

            if (stateOverrides.ContainsKey(count))
            {
                stateOverrides[count]?.SetActive(true);
            }
            else
            {
                defaultState.SetActive(true);
            }
        }

        private void SetAllOff()
        {
            defaultState.SetActive(false);
            foreach (var stateOverridesValue in stateOverrides.Values)
            {
                stateOverridesValue?.SetActive(false);
            }
        }
    }
}
