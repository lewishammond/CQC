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
        [SerializeField] private AssetReferenceSprite previewSpriteRef;
        
        [Header("Runtime")]
        [SerializeField] private AssetReferenceGameObject shipGameObject;
        [SerializeField, HideInInspector] private ShipMovementProfile shipMovement;
        
        
        public AssetReferenceGameObject ShipGameObject => shipGameObject;
    }
}
