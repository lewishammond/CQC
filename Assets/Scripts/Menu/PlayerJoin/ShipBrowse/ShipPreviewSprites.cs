using System;
using System.Collections.Generic;
using CQC.Game.ShipDefinition;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace CQC.Game.Menu.PlayerJoin.ShipBrowse
{
    /// <summary>
    /// Loads and owns the preview sprite of every ship in a roster. Handles are loaded by runtime key
    /// rather than through AssetReference.LoadAssetAsync, which throws when the same reference is loaded
    /// twice - and every player's view loads the same roster.
    /// </summary>
    internal sealed class ShipPreviewSprites : IDisposable
    {
        private readonly List<AsyncOperationHandle<Sprite>> handles = new();
        private ShipRoster roster;

        /// <summary>Raised with the roster index once that ship's sprite has finished loading.</summary>
        public event Action<int> Loaded;

        public void Load(ShipRoster newRoster)
        {
            if (ReferenceEquals(roster, newRoster))
                return;

            Dispose();
            roster = newRoster;
            if (roster == null)
                return;

            for (var i = 0; i < roster.Count; i++)
            {
                var index = i;
                var reference = roster[i].PreviewSprite;
                if (reference == null || !reference.RuntimeKeyIsValid())
                {
                    handles.Add(default);
                    continue;
                }

                var handle = Addressables.LoadAssetAsync<Sprite>(reference.RuntimeKey);
                handle.Completed += _ => Loaded?.Invoke(index);
                handles.Add(handle);
            }
        }

        public bool TryGet(int index, out Sprite sprite)
        {
            sprite = null;
            if (index < 0 || index >= handles.Count)
                return false;

            var handle = handles[index];
            if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded)
                return false;

            sprite = handle.Result;
            return sprite != null;
        }

        public void Dispose()
        {
            foreach (var handle in handles)
            {
                if (handle.IsValid())
                    Addressables.Release(handle);
            }

            handles.Clear();
            roster = null;
        }
    }
}
