using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Put this on an explosion prefab (BulletExplosion, ShipExplosion, or a new blast) and it plays
    /// its cue each time the pooled explosion is spawned. Every explosion prefab can sound different.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExplosionAudio : MonoBehaviour
    {
        [Tooltip("The blast. Played where the explosion appears.")]
        [SerializeField] private SoundCue blast;

        private bool m_Pending;

        // The spawner moves a pooled explosion after enabling it, so play on the first Update, not OnEnable.
        private void OnEnable() => m_Pending = true;

        private void Update()
        {
            if (!m_Pending)
                return;
            m_Pending = false;
            Sound.Player.Play(blast, (Vector2)transform.position, this);
        }
    }
}
