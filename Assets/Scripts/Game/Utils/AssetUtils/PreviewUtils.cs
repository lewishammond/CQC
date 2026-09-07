using System;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace CQC.Game.Utils.AssetUtils
{
    [Serializable]
    public sealed class PreviewAsset<T> : IDisposable
        where T : UnityEngine.Object
    {
        private readonly AssetReferenceT<T> m_Reference;
        private AsyncOperationHandle<T> m_Handle;
        private bool m_IsLoaded;
        private bool m_IsDisposed;

        private T Asset { get; set; }

        public PreviewAsset(AssetReferenceT<T> reference)
        {
            m_Reference = reference;
        }

        public bool GetAsset(out T asset)
        {
            if (!m_IsLoaded || m_IsDisposed)
            {
                asset = null;
                return false;
            }
            
            asset = Asset;
            return true;
        }

        public async Awaitable<T> LoadAssetAsync()
        {
            if (m_IsDisposed)
                throw new ObjectDisposedException(nameof(PreviewAsset<T>));

            if (m_IsLoaded)
                return Asset;

            m_Handle = Addressables.LoadAssetAsync<T>(m_Reference);

            try
            {
                Asset = await m_Handle;

                if (!m_Handle.IsValid() ||
                    m_Handle.Status != AsyncOperationStatus.Succeeded)
                {
                    throw m_Handle.OperationException ??
                          new InvalidOperationException("Failed to load preview asset.");
                }

                m_IsLoaded = true;
                return Asset;
            }
            catch
            {
                if (m_Handle.IsValid())
                    Addressables.Release(m_Handle);

                m_Handle = default;
                throw;
            }
        }

        public void Dispose()
        {
            if (m_IsDisposed)
                return;

            m_IsDisposed = true;

            if (m_Handle.IsValid())
                Addressables.Release(m_Handle);

            Asset = null;
            m_Handle = default;
            m_IsLoaded = false;
        }
    }
}
