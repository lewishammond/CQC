using CQC.Game.Loading;
using CQC.Game.Menu.Transitions;
using Eflatun.SceneReference;
using UnityEngine;

namespace CQC.Game.MatchEnd
{
    /// <summary>
    /// Where the game goes once a match's results have closed: the playlist's next match, or back to game mode select
    /// when the playlist is finished or the match was a one-off. Call <see cref="Continue"/> when the results close.
    /// </summary>
    public sealed class MatchEndFlow : MonoBehaviour
    {
        [SerializeField, Tooltip("Loads the next match from GameStartupInfo.")]
        private SceneReference loadingScene;
        [SerializeField, Tooltip("Where players go after the playlist's last match or a one-off match.")]
        private SceneReference gameModeSelectScene;
        [SerializeField, Tooltip("Material for the wipe curtain. Empty keeps the default.")]
        private Material curtainMaterial;

        private bool m_Continued;

        public void Continue()
        {
            if (m_Continued)
                return;

            var playlist = GameStartupInfo.CurrentPlaylist;
            int next = GameStartupInfo.PlaylistIndex + 1;
            bool hasNextMatch = playlist != null && next < playlist.Count;
            m_Continued = SceneTransitioner.Instance.TryTransitionTo(hasNextMatch ? loadingScene : gameModeSelectScene,
                curtainMaterial);
            if (!m_Continued)
                return;

            // The loading scene reads the playlist once it has loaded, after this.
            if (hasNextMatch)
                GameStartupInfo.PlaylistIndex = next;
            else
                GameStartupInfo.ClearPlaylist();
        }
    }
}
