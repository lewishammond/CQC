using Eflatun.SceneReference;
using UnityEngine;

namespace CQC.Game.Menu.Transitions
{
    /// <summary>Inspector-configurable "go to this scene" with the stepped wipe. Call <see cref="Trigger"/> from code or a UnityEvent.</summary>
    [AddComponentMenu("CQC/Menu/Scene Transition Trigger")]
    public sealed class SceneTransitionTrigger : MonoBehaviour
    {
        [SerializeField, Tooltip("Scene to load next. Must be in the active Build Profile scene list.")]
        private SceneReference nextScene;

        public SceneReference NextScene { get => nextScene; set => nextScene = value; }

        public void Trigger() => TryTrigger();

        public bool TryTrigger() => SceneTransitioner.Instance.TryTransitionTo(nextScene);
    }
}
