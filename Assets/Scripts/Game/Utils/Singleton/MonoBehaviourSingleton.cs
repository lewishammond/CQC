using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Utils.Singleton {
    /// <summary>
    /// Generic MonoBehaviour singleton. Lifetime is chosen by marker type:
    /// <c>class Foo : MonoBehaviourSingleton&lt;Foo, Persistent&gt;</c> or
    /// <c>class Bar : MonoBehaviourSingleton&lt;Bar, SceneScoped&gt;</c>.
    /// Override <see cref="OnSingletonAwake"/> / <see cref="OnSingletonDestroy"/> instead of Awake/OnDestroy.
    /// </summary>
    [AutoStaticsCleanup]
    public abstract partial class MonoBehaviourSingleton<T, TLifetime> : MonoBehaviour
        where T : MonoBehaviourSingleton<T, TLifetime>
        where TLifetime : struct, ISingletonLifetime {
        static T instance;
        static bool quitting;

        public static bool IsPersistent => default(TLifetime).DontDestroyOnLoad;

        /// <summary>True if an instance is registered (never creates one).</summary>
        public static bool HasInstance => instance != null;

        /// <summary>
        /// The instance. Finds an existing one or creates it on demand.
        /// Returns null while the application is quitting so teardown code can't resurrect it.
        /// </summary>
        public static T Instance {
            get {
                if (instance != null) {
                    return instance;
                }
                if (quitting || !Application.isPlaying) {
                    return null;
                }

                T found = FindAnyObjectByType<T>(FindObjectsInactive.Include);
                if (found != null) {
                    found.Register();
                    return instance;
                }

                new GameObject($"[{typeof(T).Name}]").AddComponent<T>(); // Awake registers it.
                return instance;
            }
        }

        /// <summary>Gets the instance without creating one.</summary>
        public static bool TryGetInstance(out T result) {
            result = instance;
            return result != null;
        }

        protected virtual void OnSingletonAwake() { }

        protected virtual void OnSingletonDestroy() { }

        void Awake() {
            if (instance != null && instance != this) {
                Debug.LogWarning($"Duplicate {typeof(T).Name} on '{name}' destroyed.", this);
                Destroy(this);
                return;
            }
            Register();
        }

        void Register() {
            if (instance == this) {
                return;
            }
            instance = (T)this;
            quitting = false;

            if (IsPersistent) {
                if (transform.parent != null) {
                    transform.SetParent(null, true); // DontDestroyOnLoad only works on root objects.
                }
                DontDestroyOnLoad(gameObject);
            }
            OnSingletonAwake();
        }

        void OnApplicationQuit() {
            quitting = true;
        }

        void OnDestroy() {
            if (instance != this) {
                return;
            }
            OnSingletonDestroy();
            instance = null;
        }
    }
}
