using System;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace CQC.Game.Utils.AssetUtils
{
    /// <summary>
    /// Owns an Addressables instantiation handle for the lifetime of this GameObject.
    /// </summary>
    public sealed class ReleaseAddressableInstanceOnDestroy : MonoBehaviour
    {
        private AsyncOperationHandle<GameObject> m_Handle;
        private bool m_HasHandle;
        private bool m_HasReleased;

        public static ReleaseAddressableInstanceOnDestroy Attach(
            GameObject instance,
            AsyncOperationHandle<GameObject> handle)
        {
            if (instance == null)
                throw new ArgumentNullException(nameof(instance));

            var releaser = instance.GetComponent<ReleaseAddressableInstanceOnDestroy>();
            if (releaser == null)
                releaser = instance.AddComponent<ReleaseAddressableInstanceOnDestroy>();

            releaser.Initialize(handle);
            return releaser;
        }

        public void Initialize(AsyncOperationHandle<GameObject> handle)
        {
            if (!handle.IsValid())
                throw new ArgumentException("The Addressables instance handle must be valid.", nameof(handle));
            if (m_HasHandle)
                throw new InvalidOperationException("This instance already owns an Addressables handle.");

            m_Handle = handle;
            m_HasHandle = true;
        }

        private void OnDestroy()
        {
            Release();
        }

        private void Release()
        {
            if (m_HasReleased || !m_HasHandle)
                return;

            m_HasReleased = true;
            if (m_Handle.IsValid())
                Addressables.Release(m_Handle);

            m_Handle = default;
            m_HasHandle = false;
        }
    }
}
