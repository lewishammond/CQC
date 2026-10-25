using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>Holds the scene's <see cref="ShipLifecycleFxSettings"/>. One lives in Game.unity.</summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    [AutoStaticsCleanup]
    public sealed partial class ShipLifecycleFxGlobalSettings : MonoBehaviour
    {
        private static ShipLifecycleFxGlobalSettings s_instance;

        [SerializeField] private ShipLifecycleFxSettings settings;

        /// <summary>The scene's settings, or false when the scene has none (e.g. a dev scene); ships then play no effects.</summary>
        public static bool TryGetSettings(out ShipLifecycleFxSettings settings)
        {
            if (s_instance == null)
                s_instance = FindAnyObjectByType<ShipLifecycleFxGlobalSettings>(FindObjectsInactive.Include);

            settings = s_instance != null ? s_instance.settings : null;
            return settings != null;
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(this);
                return;
            }

            s_instance = this;
        }

        private void OnDestroy()
        {
            if (s_instance == this)
                s_instance = null;
        }
    }
}
