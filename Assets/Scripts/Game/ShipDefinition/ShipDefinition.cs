using System;
using CQC.Game.Ship;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace CQC.Game.ShipDefinition
{
    public interface IShipDefinition
    {
        AssetReferenceGameObject ShipGameObject { get; }
    }
    
    [CreateAssetMenu(fileName = "ShipDefinition", menuName = "CQC/Ship/Ship Definition")]
    public partial class ShipDefinition : ScriptableObject, IShipDefinition
    {
        [Header("Visuals")]
        [Tooltip("Menu preview. Can be a sprite, or an .aseprite file with the sprite picked as its sub-object.")]
        [SerializeField] private AssetReferenceShipPreview previewSpriteRef;

        [Header("Display")]
        [Tooltip("Name shown in the ship browser. Falls back to the asset name when empty.")]
        [SerializeField] private string displayName;
        [SerializeField] private ShipDisplayStats stats;

        [Header("Runtime")]
        [SerializeField] private AssetReferenceGameObject shipGameObject;
        [SerializeField, HideInInspector] private ShipMovementProfile shipMovement;


        public AssetReferenceGameObject ShipGameObject => shipGameObject;
        public AssetReferenceShipPreview PreviewSprite => previewSpriteRef;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public ShipDisplayStats Stats => stats;
    }
}
