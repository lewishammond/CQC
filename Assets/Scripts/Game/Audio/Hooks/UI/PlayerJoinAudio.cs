using CQC.Game.Menu.PlayerJoin;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Join menu sounds: a player joins, readies up or un-readies. Lives on the GlobalAudio prefab. Only
    /// listens while the join menu's PlayerReadyManager exists, so players added by debug match launches stay quiet.
    /// </summary>
    public sealed class PlayerJoinAudio : MonoBehaviour
    {
        [Tooltip("A player joins the game in the join menu.")]
        [SerializeField] private SoundCue joined;
        [Tooltip("A player readies up.")]
        [SerializeField] private SoundCue readied;
        [Tooltip("A player cancels their ready. Leave empty for silence.")]
        [SerializeField] private SoundCue unreadied;

        private ObjectWatcher<PlayerReadyManager> m_ReadyManager;
        private IPlayerDatabase m_Players;

        private void Awake() => m_ReadyManager = new ObjectWatcher<PlayerReadyManager>(OnMenuFound, OnMenuLost);

        private void OnDisable()
        {
            m_ReadyManager.Release();
            UnwatchPlayers();
        }

        private void Update() => m_ReadyManager.Tick();

        private void OnMenuFound(PlayerReadyManager manager)
        {
            manager.ReadyChanged += OnReadyChanged;
            m_Players = IPlayerDatabase.Get();
            m_Players.PlayerAdded += OnPlayerAdded;
        }

        private void OnMenuLost(PlayerReadyManager manager)
        {
            if (manager != null)
                manager.ReadyChanged -= OnReadyChanged;
            UnwatchPlayers();
        }

        private void UnwatchPlayers()
        {
            if (m_Players != null)
                m_Players.PlayerAdded -= OnPlayerAdded;
            m_Players = null;
        }

        private void OnPlayerAdded(IPlayer _) => Sound.Player.Play(joined, Vector2.zero, this);

        private void OnReadyChanged(IPlayer _, bool ready) =>
            Sound.Player.Play(ready ? readied : unreadied, Vector2.zero, this);
    }
}
