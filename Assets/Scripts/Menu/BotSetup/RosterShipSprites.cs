using System;
using System.Collections.Generic;
using CQC.Game.ShipDefinition;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace CQC.Game.Menu.BotSetup
{
    /// <summary>
    /// Loads each ship's preview sprite once for the Roster's hangar bays and releases them all on
    /// <see cref="Dispose"/>. Loaded by runtime key, like the join screen's ship browser, so loading the same ship for
    /// several bays is safe.
    /// </summary>
    internal sealed class RosterShipSprites : IDisposable
    {
        private readonly Dictionary<ShipDefinition.ShipDefinition, AsyncOperationHandle<Sprite>> m_Handles = new();

        /// <summary>Raised when a sprite finishes loading, so the bays can be refreshed.</summary>
        public event Action Loaded;

        /// <summary>The ship's sprite if it has loaded; otherwise starts loading it and returns null.</summary>
        public Sprite Get(IShipDefinition definition)
        {
            if (definition is not ShipDefinition.ShipDefinition ship)
                return null;
            if (!m_Handles.TryGetValue(ship, out var handle)) {
                var reference = ship.PreviewSprite;
                if (reference == null || !reference.RuntimeKeyIsValid()) {
                    m_Handles.Add(ship, default);
                    return null;
                }
                handle = Addressables.LoadAssetAsync<Sprite>(reference.RuntimeKey);
                m_Handles.Add(ship, handle);
                if (!handle.IsDone) {
                    handle.Completed += _ => Loaded?.Invoke();
                    return null;
                }
            }
            return handle.IsValid() && handle.Status == AsyncOperationStatus.Succeeded ? handle.Result : null;
        }

        public void Dispose()
        {
            foreach (var handle in m_Handles.Values) {
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            m_Handles.Clear();
            Loaded = null;
        }
    }
}
