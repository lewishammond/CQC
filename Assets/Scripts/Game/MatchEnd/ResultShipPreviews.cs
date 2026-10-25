using System;
using System.Collections.Generic;
using Game.Player;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using ShipDefinitionAsset = CQC.Game.ShipDefinition.ShipDefinition;
using SpawnedShipDefinition = CQC.Game.ShipDefinition.SpawnedShipDefinition;

namespace CQC.Game.MatchEnd
{
    /// <summary>
    /// Loads the preview sprite of every pilot's ship while the match runs, so the results can show them. Players get
    /// the ship they spawned in, bots the ship they fly. Release with <see cref="Dispose"/>.
    /// </summary>
    public sealed class ResultShipPreviews : IDisposable
    {
        private readonly Dictionary<IScoreable, ShipDefinitionAsset> m_ShipByPilot = new();
        private readonly Dictionary<ShipDefinitionAsset, AsyncOperationHandle<Sprite>> m_Handles = new();

        public void Load(IEnumerable<IScoreable> pilots)
        {
            foreach (var pilot in pilots)
            {
                var definition = pilot switch
                {
                    IPlayer player => SpawnedShipDefinition.Of(player.SpawnedShip) ?? player.SelectedShip,
                    BotScoreable bot => bot.Ship,
                    _ => null,
                };
                if (definition is not ShipDefinitionAsset ship || ship.PreviewSprite == null ||
                    !ship.PreviewSprite.RuntimeKeyIsValid())
                    continue;

                m_ShipByPilot[pilot] = ship;
                if (!m_Handles.ContainsKey(ship))
                    m_Handles.Add(ship, Addressables.LoadAssetAsync<Sprite>(ship.PreviewSprite.RuntimeKey));
            }
        }

        /// <summary>The pilot's ship sprite, or null if it has none or it hasn't loaded yet.</summary>
        public Sprite Get(IScoreable pilot)
        {
            if (pilot == null || !m_ShipByPilot.TryGetValue(pilot, out var ship) ||
                !m_Handles.TryGetValue(ship, out var handle))
                return null;
            return handle.IsValid() && handle.Status == AsyncOperationStatus.Succeeded ? handle.Result : null;
        }

        public void Dispose()
        {
            foreach (var handle in m_Handles.Values)
            {
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            m_Handles.Clear();
            m_ShipByPilot.Clear();
        }
    }
}
