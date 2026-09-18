using System.Collections.Generic;
using CQC.Game.Splitscreen;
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

            if (count == 0)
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
